namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// The work budget of a swimlane layout (of a graph type under <c>layout: swimlane</c>, and of the swimlane diagram type): the steps
/// of its loops that grow faster than its nodes and edges (ordering the edges, spreading their ends, finding line hops and
/// drawing them, placing labels, turning routes past boxes). The node and edge budgets bound a diagram's size, but a host may
/// raise them; this bounds the time, whatever they are. <see cref="Mermaid.Parsing.SceneParser"/> arms it for a diagram laid
/// out in lanes; a layout that spends it all stops with <see cref="Exhausted"/>, reported as <c>TooManyEdges</c>.
/// </summary>
internal static class LaneWork {
    /// <summary>
    /// Steps a layout may take: over two and a half times the most a graph type takes under the swimlane engine at Mermaid's
    /// limits (181 million: agentflow, 10,000 steps and 5,000 random edges), and over 30 times the most of the swimlane type's
    /// generated sources (15.7 million) and of the corpus (8,910). Spending it all takes about three seconds on one core.
    /// </summary>
    internal const long Budget = 500_000_000;

    [ThreadStatic]
    private static long t_left;
    [ThreadStatic]
    private static bool t_armed;
    [ThreadStatic]
    private static long t_spent;
    [ThreadStatic]
    private static long t_foreseen;
    /// <summary>The steps taken beyond the allowance, which are no one else's loss.</summary>
    [ThreadStatic]
    private static long t_beyond;
    [ThreadStatic]
    private static long t_allowance;
    [ThreadStatic]
    private static bool t_tidying;
    [ThreadStatic]
    private static int t_depth, t_plain, t_links;

    /// <summary>The steps the last armed layout on this thread took (for measuring).</summary>
    internal static long Spent => t_spent;

    /// <summary>Arms the meter for one layout (or none, for <paramref name="armed"/> false) and returns what to restore after.</summary>
    internal static (long Left, bool Armed, long Allowance, long Beyond, int Plain, int Links) Begin(bool armed) {
        (long, bool, long, long, int, int) saved = (t_left, t_armed, t_allowance, t_beyond, t_plain, t_links);
        // A diagram in another's label goes on with the steps its host has left.
        (t_left, t_armed, t_spent, t_foreseen) = (Budget, armed, t_depth++ > 0 ? t_spent : 0, 0);
        (t_allowance, t_beyond, t_tidying, t_plain, t_links) = (0, 0, false, 0, 0);
        return saved;
    }

    /// <summary>
    /// The steps the search for routes and the passes that tidy them share, by the drawing's size: what they take of
    /// ordinary drawings many times over. A step is about 10 ns, so the most is under two seconds.
    /// </summary>
    internal static long Allowance(int boxes, int links) => Math.Min(130_000_000, 20_000_000 + (55_000L * links) + (100_000L * boxes));

    /// <summary>
    /// What there is of it in this render: all, or under a <see cref="SecurityProfile"/> with a <see cref="SecurityProfile.Deadline"/>
    /// the same share as of a cell layout's steps (<see cref="GraphLayout.Router.StrictRenderSteps"/>), 4 of 13.
    /// </summary>
    internal static long Granted(int boxes, int links) => Allowance(boxes, links) / 1000 * GraphLayout.Router.RenderLimit / (GraphLayout.Router.RenderSteps / 1000);

    /// <summary>Sets the allowance for a drawing of this size, over the whole render: a second layout of it goes on with what the first left.</summary>
    internal static void Allow(int boxes, int links) => (t_allowance, t_beyond, t_links, t_plain) = (Granted(boxes, links), 0, 0, 0);

    /// <summary>
    /// The step that leading links off the boxes they run through may go on to, a quarter of the allowance from here: it comes last, when the
    /// search may have spent all. What it took is given back by <see cref="GiveBack"/>, so that all else has the steps it had.
    /// </summary>
    internal static long ReserveEnd => t_armed && t_allowance > 0 ? t_spent + (t_allowance / 4) : long.MaxValue;

    /// <summary>Leaves the steps taken since <paramref name="spent"/> out of the allowance.</summary>
    internal static void GiveBack(long spent) => t_beyond += t_spent - spent;

    /// <summary>Whether the allowance is spent. Then the search gives up, and the router takes the plain path.</summary>
    internal static bool IsSpent => t_armed && t_allowance > 0 && t_spent - t_beyond >= t_allowance;

    /// <summary>
    /// Whether what comes after the search and the tidying has taken a quarter of the allowance on top of it. The labels not placed
    /// yet then stay on their links without a look at what else is there: the drawing is whole, and never refused for them.
    /// </summary>
    internal static bool IsDrained => t_armed && t_allowance > 0 && t_spent - t_beyond >= t_allowance + (t_allowance / 4);

    /// <summary>Whether another layout as dear as one that took so many steps fits in what is left.</summary>
    internal static bool Affords(long steps) => !t_armed || t_spent - t_beyond + steps < t_allowance;

    /// <summary>Notes a link that got the plain path, as the allowance was spent before the search found one.</summary>
    internal static void NotePlain() => t_plain++;

    /// <summary>Starts or ends the stretch in which <see cref="Spend"/> stops the tidying once the allowance is spent.</summary>
    internal static bool Tidying {
        set => t_tidying = value && t_armed && t_allowance > 0;
    }

    /// <summary>Notes that the tidying stopped, with the number of links in the drawing.</summary>
    internal static void NoteStopped(int links) => t_links = links;

    /// <summary>The links on a plain path, and those left untidied, in the last layout; 0 and 0 where the allowance sufficed.</summary>
    internal static (int Plain, int Untidied) Left => (t_plain, t_links);

    /// <summary>Puts back the meter of the layout that held it before (an embedding diagram's), which the steps taken count for too.</summary>
    internal static void End((long Left, bool Armed, long Allowance, long Beyond, int Plain, int Links) saved) =>
        (t_left, t_armed, t_allowance, t_beyond, t_plain, t_links, t_tidying, t_depth) = (saved.Left, saved.Armed, saved.Allowance, saved.Beyond, saved.Plain, saved.Links, false, t_depth - 1);

    /// <summary>Takes <paramref name="steps"/> from the budget; throws <see cref="Exhausted"/> when it is spent.</summary>
    internal static void Spend(long steps) {
        WorkWatch.Check();
        if (!t_armed)
            return;
        t_spent += steps;
        if ((t_left -= steps) < 0)
            throw new Exhausted();
        if (t_tidying && t_spent - t_beyond >= t_allowance)
            throw new Stopped();
    }

    /// <summary>
    /// Stops a layout that is certain to run out: <paramref name="steps"/> are the least that it is yet to <see cref="Spend"/>. It would come to
    /// the same end, only later.
    /// </summary>
    internal static void Foresee(long steps) {
        if (!t_armed)
            return;
        t_foreseen = Math.Max(t_foreseen, t_spent + steps);
        if (t_left < steps)
            throw new Exhausted();
    }

    /// <summary>Whether so many steps would be too many: only then is it worth working out how many <see cref="Foresee"/> can be sure of.</summary>
    internal static bool MayRunOut(long steps) => t_armed && t_left < steps;

    /// <summary>The most steps the last armed layout on this thread was foreseen to take, never more than it <see cref="Spent"/> if it was drawn (for measuring).</summary>
    internal static long Foreseen => t_foreseen;

    /// <summary>The passes that tidy routes ran out of <see cref="Allowance"/>; <see cref="LaneRoutes"/> goes back to its last good state.</summary>
    internal sealed class Stopped : Exception { }

    /// <summary>A layout in lanes took more than <see cref="Budget"/> steps.</summary>
    internal sealed class Exhausted : Exception {
        internal Exhausted() : base("The swimlane layout ran out of its work budget.") { }
    }
}
