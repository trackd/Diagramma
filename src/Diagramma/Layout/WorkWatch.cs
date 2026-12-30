using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Diagramma.Layout;

/// <summary>
/// What stops the work on this thread before it is done: a caller's <see cref="CancellationToken"/>, or the
/// <see cref="SecurityProfile.Deadline"/>. The loops that can get long call <see cref="Check()"/>, which costs one read of a
/// thread's own field when there is nothing to watch.
/// </summary>
/// <remarks>
/// A call sets the watch for as long as it runs, and a call inside it (a diagram embedded in another, a host's resolver) adds its own
/// to it. What stops the work is an exception: like the one of <see cref="Pixels.Swimlanes.LaneWork.Exhausted"/>, it passes the
/// <see langword="finally"/> blocks that give buffers back and reset what a thread keeps between drawings.
/// </remarks>
internal sealed class WorkWatch {
    [ThreadStatic] private static WorkWatch? t_watch;

    private readonly WorkWatch? _outer;
    private readonly CancellationToken _token;
    private readonly long _end;
    private readonly Action? _probe;
    // The clock is read at the first look and then at each _every-th, _wait looks from now.
    private const int MostLooks = 64;
    private int _wait = 1, _every = 1;
    private long _read;

    private WorkWatch(long end, Action? probe, CancellationToken token) => (_outer, _end, _probe, _token) = (t_watch, end, probe, token);

    /// <summary>Watches <paramref name="token"/> until the scope is disposed.</summary>
    /// <exception cref="OperationCanceledException">It is cancelled already.</exception>
    internal static Scope Begin(CancellationToken token) {
        token.ThrowIfCancellationRequested();
        return !token.CanBeCanceled || t_watch?._token == token ? new(t_watch) : new(new(long.MaxValue, null, token)); // a call passes its token on to those it makes
    }

    /// <summary>Stops the work with a <see cref="Late"/> once <paramref name="deadline"/> has passed, if there is one.</summary>
    internal static Scope Begin(TimeSpan? deadline) =>
        deadline is not { } time ? new(t_watch)
        : new(new(Stopwatch.GetTimestamp() + (long)Math.Min(time.TotalSeconds * Stopwatch.Frequency, long.MaxValue / 4), null, default));

    /// <summary>Calls <paramref name="probe"/> at each check, for a test.</summary>
    internal static Scope Begin(Action probe) => new(new(long.MaxValue, probe, default));

    /// <summary>Stops the work if it is to stop.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Check() {
        if (t_watch is { } watch)
            watch.Look();
    }

    /// <summary>The same in a loop whose rounds cost less than the check: only at each 256th.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Check(int round) {
        if ((byte)round == 0)
            Check();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Look() {
        for (WorkWatch? watch = this; watch is not null; watch = watch._outer) {
            watch._token.ThrowIfCancellationRequested();
            if (watch._end != long.MaxValue && --watch._wait == 0)
                watch.ReadClock();
            watch._probe?.Invoke();
        }
    }

    /// <summary>
    /// Stops the work after the deadline. The clock costs more than most looks are apart: in a browser each read is a call into JavaScript of a
    /// microsecond and more, which was a seventh of a drawing's time. So it is read about twice in a millisecond, and at each look where looks are far apart.
    /// </summary>
    private void ReadClock() {
        long now = Stopwatch.GetTimestamp();
        if (now > _end)
            throw new Late();
        long wanted = Stopwatch.Frequency / 2000, took = now - _read;
        _every = took < wanted ? Math.Min(_every * 2, MostLooks) : (int)Math.Max(_every * wanted / took, 1);
        (_read, _wait) = (now, _every);
    }

    /// <summary>Puts back what was watched before.</summary>
    internal readonly ref struct Scope {
        private readonly WorkWatch? _before = t_watch;

        internal Scope(WorkWatch? watch) => t_watch = watch;

        public void Dispose() => t_watch = _before;
    }

    /// <summary>A layout took longer than the profile's <see cref="SecurityProfile.Deadline"/>, which the call that set it reports.</summary>
    internal sealed class Late : Exception {
        internal Late() : base("The layout took longer than its deadline.") { }
    }
}
