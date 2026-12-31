namespace Diagramma.Layout.Cells;

internal static partial class GraphLayout {
    internal sealed partial class Router {
        /// <summary>
        /// Whether a link that finds no way takes a plain route (<see cref="TryPlain"/>): in the last layout of a render, when all others
        /// failed at one. It has the steps held back for it (<see cref="PlainSteps"/>), what the layouts before left, and no link takes more than its share (<see cref="LinkShare"/>).
        /// </summary>
        [ThreadStatic]
        internal static bool t_plain;

        /// <summary>
        /// Whether that layout has the steps for one try only: a second, for whole titles or fewer columns, would route next to nothing.
        /// </summary>
        internal static bool OneTry => t_plain && t_spent >= RenderLimit / 2;

        // The steps that layout's searches took beyond those that found a way: once past PlainSteps no more are made.
        [ThreadStatic]
        private static long t_wasted;

        // The steps it took to choose plain routes and places for their labels: once past PlainSteps the first route will do.
        [ThreadStatic]
        private static long t_chosen;

        /// <summary>Whether a link took a plain route there because its steps, or the render's, were gone, not for want of a way.</summary>
        [ThreadStatic]
        internal static bool t_cutShort;

        /// <summary>
        /// Whether that layout still searches for a way: only while it pays. In a graph whose links have no room few find one, however
        /// many steps the layouts before left.
        /// </summary>
        internal bool Searches => !t_plain || (!Exhausted && t_wasted < PlainSteps);

        /// <summary>Notes what a link's searches took in that layout, and whether they found a way.</summary>
        internal void Searched(bool found) {
            long before = t_spent;
            Charge();
            if (t_plain)
                t_wasted += found ? before - t_spent : t_spent - before;
        }

        // What a cell costs a plain route: behind a box, a label or a head; along a line; at a corner or an end of one; across one; beside a box.
        private const int BehindCost = 30, AlongCost = 12, JointCost = 8, AcrossCost = 2;

        /// <summary>The cells this thread's plain links looked at for their routes and labels, for tests.</summary>
        [ThreadStatic]
        internal static long t_looks;

        /// <summary>Counts cells looked at as search steps, sixteen to a step as a table of distances does, up to what the render has left.</summary>
        internal static void Look(long cells) {
            t_looks += cells;
            if (t_plain)
                t_chosen += cells / 16;
            t_spent = Math.Max(t_spent, Math.Min(StepLimit, t_spent + (cells / 16)));
        }

        /// <summary>Whether a line over a cell would hide something: a box, a label or a head is there.</summary>
        internal bool Hidden(int cell) => (_cells[cell] & WallBit) != 0;

        /// <summary>
        /// A route of at most three straight pieces from one of the <paramref name="starts"/> to one of the <paramref name="goals"/>, whatever
        /// is in its way: the one that passes behind the least, and then runs along and across the fewest lines. False only when the grid
        /// has no room for a turn. Few places for the turn are tried, and what they look at counts as search steps; once those are gone, the first route will do.
        /// </summary>
        internal bool TryPlain(ReadOnlySpan<int> starts, ReadOnlySpan<int> goals, List<int> cells) {
            Span<int> leaving = stackalloc int[4], entering = stackalloc int[4], turns = stackalloc int[7 + PlainTurns];
            int leaves = Nearest(starts, goals, leaving), enters = Nearest(goals, starts, entering);
            int best = int.MaxValue, bestStart = 0, bestGoal = 0, bestTurn = 0;
            Charge();
            bool first = t_spent >= StepLimit || t_chosen >= PlainSteps;
            long looks = 0;
            foreach (int start in leaving[..leaves]) {
                foreach (int goal in entering[..enters]) {
                    int out_ = start & 3, into = goal & 3;
                    if (((out_ ^ into) & 1) == 1) {
                        if (Try(start, goal, 0, ref best))
                            return true;
                        continue;
                    }
                    bool across = (out_ & 1) == 1;
                    int from = across ? (start >> 2) % _width : (start >> 2) / _width, to = across ? (goal >> 2) % _width : (goal >> 2) / _width;
                    int ahead = out_ is 1 or 2 ? 1 : -1, before = into is 1 or 2 ? -1 : 1, size = across ? _width : _height;
                    turns[0] = (from + to) / 2;
                    for (int i = 1; i <= 3; i++)
                        (turns[(2 * i) - 1], turns[2 * i]) = (from + (i * ahead), to + (i * before));
                    for (int i = 0; i < PlainTurns; i++)
                        turns[7 + i] = i * (size - 1) / (PlainTurns - 1);
                    foreach (int turn in turns) {
                        if ((uint)turn < (uint)size && (turn - from) * ahead > 0 && (turn - to) * before > 0
                            && Try(start, goal, turn, ref best)) {
                            return true;
                        }
                    }
                }
            }
            Look(looks);
            if (best == int.MaxValue)
                return false;
            Walk(bestStart, bestGoal, bestTurn, cells, int.MaxValue);
            return true;

            // True when the route is taken as it is.
            bool Try(int start, int goal, int turn, ref int least) {
                if (first)
                    return Walk(start, goal, turn, cells, int.MaxValue) != int.MaxValue;
                // Every cell costs one at least: a route longer than the best one costs is not walked.
                int from = start >> 2, to = goal >> 2, across = from % _width, down = from / _width, x = to % _width, y = to / _width;
                int length = ((start ^ goal) & 1) == 1 ? Math.Abs(x - across) + Math.Abs(y - down)
                    : (start & 1) == 1 ? Math.Abs(turn - across) + Math.Abs(turn - x) + Math.Abs(y - down)
                    : Math.Abs(turn - down) + Math.Abs(turn - y) + Math.Abs(x - across);
                if (length >= least)
                    return false;
                int cost = Walk(start, goal, turn, null, least);
                looks += length + 1;
                if (cost < least)
                    (least, bestStart, bestGoal, bestTurn) = (cost, start, goal, turn);
                return false;
            }
        }

        /// <summary>The places evenly over the grid a plain route may turn at, besides those by its ends and half way.</summary>
        private const int PlainTurns = 16;

        /// <summary>Of each side's states the one nearest the middle of <paramref name="others"/>, on a free cell where the side has one.</summary>
        private int Nearest(ReadOnlySpan<int> states, ReadOnlySpan<int> others, Span<int> nearest) {
            long x = 0, y = 0;
            foreach (int other in others)
                (x, y) = (x + ((other >> 2) % _width), y + ((other >> 2) / _width));
            (x, y) = (x / Math.Max(1, others.Length), y / Math.Max(1, others.Length));
            Span<long> least = [long.MaxValue, long.MaxValue, long.MaxValue, long.MaxValue];
            Span<int> chosen = stackalloc int[4];
            foreach (int state in states) {
                int cell = state >> 2;
                long away = ((_cells[cell] & WallBit) != 0 ? 1L << 40 : (_cells[cell] & Lines) != 0 ? 1L << 20 : 0) + Math.Abs((cell % _width) - x) + Math.Abs((cell / _width) - y);
                if (away < least[state & 3])
                    (least[state & 3], chosen[state & 3]) = (away, state);
            }
            int count = 0;
            for (int side = 0; side < 4; side++) {
                if (least[side] != long.MaxValue)
                    nearest[count++] = chosen[side];
            }
            return count;
        }

        /// <summary>What a route costs that turns at <paramref name="turn"/>, or at the one corner its ends leave it, given up at <paramref name="most"/>; its cells go in <paramref name="cells"/>.</summary>
        private int Walk(int start, int goal, int turn, List<int>? cells, int most) {
            int x1 = (start >> 2) % _width, y1 = (start >> 2) / _width, x2 = (goal >> 2) % _width, y2 = (goal >> 2) / _width;
            int heading = start & 3, last = goal & 3;
            bool across = (heading & 1) == 1;
            if (((heading ^ last) & 1) == 1) {
                // One corner, where both ends run on to it the way they head.
                (int cx, int cy) = across ? (x2, y1) : (x1, y2);
                if ((((cx - x1) * s_dx[heading]) + ((cy - y1) * s_dy[heading])) <= 0 || (((x2 - cx) * s_dx[last]) + ((y2 - cy) * s_dy[last])) <= 0)
                    return int.MaxValue;
                turn = across ? x2 : y2;
            }
            int cost = 0, x = x1, y = y1;
            cells?.Add(start >> 2);
            cost += Cell(start >> 2, heading, false);
            if (across) {
                Run(turn, y1);
                Run(turn, y2);
            }
            else {
                Run(x1, turn);
                Run(x2, turn);
            }
            Run(x2, y2);
            return cost;

            void Run(int tx, int ty) {
                int direction = tx > x ? 1 : tx < x ? 3 : ty > y ? 2 : 0;
                while ((x != tx || y != ty) && cost < most) {
                    x += s_dx[direction];
                    y += s_dy[direction];
                    int cell = (y * _width) + x;
                    cells?.Add(cell);
                    cost += Cell(cell, direction, x == tx && y == ty);
                }
            }
        }

        private int Cell(int cell, int direction, bool turned) {
            byte there = _cells[cell];
            if ((there & WallBit) != 0)
                return BehindCost;
            int lines = there & Lines, own = direction is 0 or 2 ? Vertical : Horizontal;
            return 1 + ((there & HaloBit) != 0 ? 1 : 0)
                + (lines == 0 ? 0 : (lines & Fixed) != 0 || turned ? JointCost : (lines & own) != 0 ? AlongCost : AcrossCost);
        }
    }
}
