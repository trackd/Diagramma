namespace Diagramma.Layout.Cells;

internal static partial class GraphLayout {
    internal sealed partial class Router {
        /// <summary>The steps after which a search looks back from its goals for the first time, and then each time it has taken twice as many.</summary>
        private const int FirstLook = 1024;

        /// <summary>Another such number for this thread, for tests; 0 for the usual one.</summary>
        [ThreadStatic]
        internal static int t_firstLook;

        /// <summary>The states looked back over that count as one search step: they are marked and stacked, not weighed or sorted.</summary>
        private const int LooksPerStep = 4;

        /// <summary>What looking back from the goals has shown.</summary>
        private enum Back { Open, Reached, Shut }

        // Whether the last search found that no window, however wide, holds a way: neither end's region touched the edge of its own.
        private bool _shut;
        private bool _backClipped;
        private int _backCount;

        // By cell, the headings the look back has seen it entered with, and the states still to look back from; kept for the thread.
        [ThreadStatic]
        private static byte[]? t_back;
        [ThreadStatic]
        private static int[]? t_backStack;

        /// <summary>Starts to look back from the goals that may be entered, over a window.</summary>
        private void StartLookBack(int edge, ReadOnlySpan<int> goals, int left, int top, int right, int bottom) {
            if (t_back is null || t_back.Length < _width * _height)
                t_back = new byte[_width * _height];
            for (int y = top; y <= bottom; y++)
                t_back.AsSpan((y * _width) + left, right - left + 1).Clear();
            _backClipped = false;
            _backCount = 0;
            foreach (int goal in goals) {
                if (Enters(edge, goal))
                    PushBack(goal);
            }
        }

        /// <summary>
        /// Looks back over the states a route to a goal can come through, by the rules of the search itself, for at most
        /// <paramref name="steps"/> steps more. When none is left and no start was among them, there is no way.
        /// </summary>
        private Back LookBack(int edge, ReadOnlySpan<int> starts, ReadOnlySpan<int> goals, int left, int top, int right, int bottom, int steps) {
            long looks = Math.Min(steps, _budget) * LooksPerStep, given = looks;
            Back found = Back.Open;
            while (found == Back.Open && _backCount > 0 && looks-- > 0) {
                int state = t_backStack![--_backCount], heading = state & 3;
                int x = ((state >> 2) % _width) - s_dx[heading], y = ((state >> 2) / _width) - s_dy[heading];
                if (x < left || x > right || y < top || y > bottom) {
                    _backClipped |= Inside(x, y);
                    continue;
                }
                int from = (y * _width) + x;
                // A route leaves its port straight.
                if (starts.Contains((from * 4) + heading)) {
                    found = Back.Reached;
                    break;
                }
                // A cell another edge runs through is crossed straight.
                bool straight = (_cells[from] & Lines) != 0;
                for (int before = 0; before < 4; before++) {
                    int key = (from * 4) + before;
                    if (before != ((heading + 2) & 3) && (!straight || before == heading) && Enters(edge, key)
                        && ((_cells[from] & GoalBit) == 0 || goals.Contains(key))) {
                        PushBack(key);
                    }
                }
            }
            _budget -= (given - Math.Max(0, looks)) / LooksPerStep;
            if (found == Back.Open && _backCount == 0) {
                _shut = !_backClipped;
                return Back.Shut;
            }
            return found;
        }

        private void PushBack(int state) {
            ref byte seen = ref t_back![state >> 2];
            if ((seen & (1 << (state & 3))) != 0)
                return;
            seen |= (byte)(1 << (state & 3));
            t_backStack ??= new int[1024];
            if (_backCount == t_backStack.Length)
                Array.Resize(ref t_backStack, 2 * t_backStack.Length);
            t_backStack[_backCount++] = state;
        }

        /// <summary>Whether the search may step into a cell with a heading, as it decides it for each step.</summary>
        private bool Enters(int edge, int state) {
            int cell = state >> 2, lines = _cells[cell] & Lines;
            if (OverEnds && lines is (Horizontal | Fixed) or (Vertical | Fixed))
                lines &= ~Fixed;
            return (_cells[cell] & WallBit) == 0 && (_owner[cell] == 0 || _owner[cell] == edge)
                && (lines == 0 || lines == ((state & 1) == 0 ? Horizontal : Vertical));
        }
    }
}
