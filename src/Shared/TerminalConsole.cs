using System.Runtime.InteropServices;

// Every argument here goes over as it is, so there is no code to generate, which would need unsafe blocks in the projects that share this file.
#pragma warning disable SYSLIB1054

namespace Diagramma.Shared;

/// <summary>
/// Puts a question to the terminal and hands what comes back to <see cref="TerminalAnswers"/>. What the user types meanwhile goes back into the input, and the
/// console is afterwards as it was. Whatever fails here is no answer.
/// </summary>
internal static class TerminalConsole {
    /// <summary>Asks, and waits for the last answer, at most so many milliseconds.</summary>
    internal static void Ask(string question, TerminalAnswers answers, int patience) => Read(question, answers, patience);

    /// <summary>Takes what is left of an answer out of the input, without waiting.</summary>
    internal static void TakeRest(TerminalAnswers answers) => Read(null, answers, 0);

    private static void Read(string? question, TerminalAnswers answers, int patience) {
        try {
            if (OperatingSystem.IsWindows())
                Windows.Read(question, answers, patience);
            else if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
                Unix.Read(question, answers, patience);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException or InvalidOperationException) {
            // The environment has to do.
        }
    }

    /// <summary>Makes a console of Windows take pictures and other sequences until it is disposed; elsewhere, and where it does already, this does nothing.</summary>
    internal static Restore TakeSequences() => OperatingSystem.IsWindows() ? Windows.TakeSequences() : default;

    private static void Send(string question, TerminalAnswers answers) {
        using Stream output = Console.OpenStandardOutput();
        answers.IsOwed = true;
        output.Write(System.Text.Encoding.ASCII.GetBytes(question));
        output.Flush();
    }

    /// <summary>Puts the console back, also when the program is ended meanwhile.</summary>
    internal readonly struct Restore : IDisposable {
        private readonly Action? _undo;
        private readonly PosixSignalRegistration? _interrupt, _terminate, _close;

        internal Restore(Action undo) {
            _undo = undo;
            _interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, _ => undo());
            _terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => undo());
            _close = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => undo());
        }

        public void Dispose() {
            _undo?.Invoke();
            _interrupt?.Dispose();
            _terminate?.Dispose();
            _close?.Dispose();
        }
    }

    /// <summary>Windows gives an answer as keys, whatever the mode of the input is, so that stays as it is.</summary>
    private static class Windows {
        private const uint Processed = 1, Sequences = 4;
        private const ushort Key = 1;

        /// <summary>Left Alt and left Ctrl. AltGr, with which many keyboards write a backslash, is the right Alt.</summary>
        private const uint AltAndCtrl = 2 | 8;

        [StructLayout(LayoutKind.Explicit, Size = 20)]
        private struct Record {
            [FieldOffset(0)] internal ushort Type;
            [FieldOffset(4)] internal int IsDown;
            [FieldOffset(14)] internal ushort Letter;
            [FieldOffset(16)] internal uint Modifiers;

            /// <summary>What Windows makes of a terminal's answer about kitty's pictures: nothing but its end, an Escape and a backslash, as a key with Alt.</summary>
            internal readonly bool IsRestOfAnswer => Letter == '\\' && Modifiers == AltAndCtrl;
        }

        internal static Restore TakeSequences() {
            nint output = GetStdHandle(-11);
            return GetConsoleMode(output, out uint mode) && (mode & Sequences) == 0 && SetConsoleMode(output, mode | Processed | Sequences)
                ? new(() => _ = SetConsoleMode(output, mode)) : default;
        }

        internal static void Read(string? question, TerminalAnswers answers, int patience) {
            nint input = GetStdHandle(-10), output = GetStdHandle(-11);
            if (!GetConsoleMode(input, out _) || !GetConsoleMode(output, out uint mode))
                return;
            var records = new Record[64];
            List<Record> typed = [], held = [];
            ushort taken = 0;
            using Restore restore = TakeSequences();
            try {
                if (question is not null) {
                    // An old console would show the question in place of answering it.
                    if (!GetConsoleMode(output, out mode) || (mode & Sequences) == 0)
                        return;
                    Send(question, answers);
                }
                for (long end = Environment.TickCount64 + patience; !answers.IsComplete;) {
                    if (WaitForSingleObject(input, (uint)Math.Max(0, end - Environment.TickCount64)) != 0 || !ReadConsoleInputW(input, records, (uint)records.Length, out uint count) || count == 0)
                        break;
                    foreach (Record record in records.AsSpan(0, (int)count)) {
                        // Whatever is no letter: the mouse, an arrow, the window, and the key of an answer that comes up again.
                        if (answers.IsComplete || record.Type != Key || record.Letter == 0 || record.IsDown == 0) {
                            if (record.Type != Key || record.IsDown != 0 || record.Letter == 0 || record.Letter != taken)
                                typed.Add(record);
                            continue;
                        }
                        if (record.IsRestOfAnswer) {
                            taken = record.Letter;
                            continue;
                        }
                        TerminalInput kind = answers.Read((char)record.Letter);
                        taken = kind == TerminalInput.Typed ? (ushort)0 : record.Letter;
                        if (kind is TerminalInput.Typed or TerminalInput.TypedBefore)
                            typed.AddRange(held);
                        if (kind != TerminalInput.Held)
                            held.Clear();
                        if (kind == TerminalInput.Typed)
                            typed.Add(record);
                        else if (kind != TerminalInput.Answer)
                            held.Add(record);
                    }
                    if (Environment.TickCount64 >= end)
                        break;
                }
            }
            finally {
                if (!answers.IsComplete && answers.EndsTyped())
                    typed.AddRange(held);
                if (typed.Count > 0) {
                    // They go to the end of the input, so what was typed after them goes there again too.
                    while (WaitForSingleObject(input, 0) == 0 && ReadConsoleInputW(input, records, (uint)records.Length, out uint more) && more > 0)
                        typed.AddRange(records.AsSpan(0, (int)more));
                    WriteConsoleInputW(input, [.. typed], (uint)typed.Count, out _);
                }
            }
        }

        [DllImport("kernel32")]
        private static extern nint GetStdHandle(int which);

        [DllImport("kernel32")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetConsoleMode(nint console, out uint mode);

        [DllImport("kernel32")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetConsoleMode(nint console, uint mode);

        [DllImport("kernel32")]
        private static extern uint WaitForSingleObject(nint console, uint milliseconds);

        [DllImport("kernel32")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ReadConsoleInputW(nint console, [Out] Record[] records, uint length, out uint count);

        [DllImport("kernel32")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool WriteConsoleInputW(nint console, [In] Record[] records, uint length, out uint count);
    }

    /// <summary>
    /// Linux and macOS give an answer as bytes of the input, which has to come at once and unseen for that. A key that is typed meanwhile can be put back only
    /// where the system lets a program do so; newer Linux kernels don't, and there a key of these few milliseconds is lost. One that was typed before is not:
    /// with something in the input nothing is asked.
    /// </summary>
    private static class Unix {
        private const int Input = 0, Now = 0, Interrupt = 2;

        /// <summary>More than the settings of a terminal have on any system: 60 bytes on Linux, 72 on macOS.</summary>
        private const int SettingsLength = 256;

        [StructLayout(LayoutKind.Sequential)]
        private struct Waiting {
            internal int File;
            internal short Wanted, Found;
        }

        internal static void Read(string? question, TerminalAnswers answers, int patience) {
            byte[] before = new byte[SettingsLength];
            // A program in the background would be stopped for touching the terminal.
            if (tcgetpgrp(Input) != getpgrp() || tcgetattr(Input, before) != 0)
                return;
            byte[] raw = [.. before];
            cfmakeraw(raw);
            List<byte> typed = [], held = [];
            using (new Restore(() => _ = tcsetattr(Input, Now, before))) {
                if (tcsetattr(Input, Now, raw) != 0)
                    return;
                if (question is not null) {
                    if (HasInput(0))
                        return;
                    Send(question, answers);
                }
                for (long end = Environment.TickCount64 + patience; !answers.IsComplete && HasInput((int)Math.Max(0, end - Environment.TickCount64));) {
                    byte next = 0;
                    if (read(Input, ref next, 1) != 1)
                        break;
                    TerminalInput kind = answers.Read((char)next);
                    if (kind is TerminalInput.Typed or TerminalInput.TypedBefore)
                        typed.AddRange(held);
                    if (kind != TerminalInput.Held)
                        held.Clear();
                    if (kind == TerminalInput.Typed)
                        typed.Add(next);
                    else if (kind != TerminalInput.Answer)
                        held.Add(next);
                }
                if (!answers.IsComplete && answers.EndsTyped())
                    typed.AddRange(held);
            }
            foreach (byte key in typed)
                PutBack(key);
        }

        private static bool HasInput(int milliseconds) {
            var waiting = new Waiting { File = Input, Wanted = 1 };
            return poll(ref waiting, 1, milliseconds) > 0 && (waiting.Found & 1) != 0;
        }

        private static void PutBack(byte key) {
            const byte CtrlC = 3;
            int done = OperatingSystem.IsLinux() ? ioctl(Input, 0x5412, ref key)
                // Apple's processors take what follows the two fixed arguments from the stack, which starts after eight.
                : RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? ioctl(Input, 0x80017472, 0, 0, 0, 0, 0, 0, ref key) : ioctl(Input, 0x80017472, ref key);
            // The whole group of programs gets it, as from the keyboard.
            if (done != 0 && key == CtrlC)
                _ = kill(0, Interrupt);
        }

#pragma warning disable IDE1006 // the names of the C library
        [DllImport("libc")]
        private static extern int tcgetpgrp(int file);

        [DllImport("libc")]
        private static extern int getpgrp();

        [DllImport("libc")]
        private static extern int tcgetattr(int file, [In, Out] byte[] settings);

        [DllImport("libc")]
        private static extern int tcsetattr(int file, int when, [In] byte[] settings);

        [DllImport("libc")]
        private static extern void cfmakeraw([In, Out] byte[] settings);

        [DllImport("libc")]
        private static extern int poll(ref Waiting waiting, nuint count, int milliseconds);

        [DllImport("libc")]
        private static extern nint read(int file, ref byte into, nuint length);

        [DllImport("libc")]
        private static extern int ioctl(int file, nuint request, ref byte value);

        [DllImport("libc")]
        private static extern int ioctl(int file, nuint request, nint a, nint b, nint c, nint d, nint e, nint f, ref byte value);

        [DllImport("libc")]
        private static extern int kill(int process, int signal);
#pragma warning restore IDE1006
    }
}
