namespace Diagramma.Mermaid.Diagrams.Venn;

/// <summary>
/// The venn solver: areas in, circles and label points out. Ported from <c>diagram-venn/src/solver</c> of Mermaid 13.0.0, itself
/// ported from venn.js 2.0.0 and fmin 0.0.4 (ThirdPartyNotices.txt). One instance solves one drawing; its lists are reused.
/// </summary>
internal sealed class VennSolver {
    private const double Small = 1e-10;
    private const int MaxIterations = 500;
    /// <summary>What the overlaps of three and more sets may cost in all: a host's untrusted source stays bounded, and only one with
    /// hundreds of wide overlaps gets fewer steps than Mermaid's 500.</summary>
    private const double WideBudget = 2e8;

    internal struct Circle {
        internal double X, Y, Radius;
    }

    /// <summary>An area: its sets by index, in the order of their ids, and its size.</summary>
    internal readonly record struct Region(int[] Sets, double Size);

    private struct Crossing {
        internal double X, Y, Angle;
        internal int First, Second;
    }

    private readonly record struct Arc(Circle Circle, double Width, (double X, double Y) From);

    private readonly string[] _ids;
    private readonly int[] _keys;
    private readonly List<Crossing> _inner = [];
    private readonly List<Arc> _arcs = [];
    private readonly List<Circle> _interior = [], _exterior = [];
    private Circle[] _members = [];

    private VennSolver(string[] ids) {
        _ids = ids;
        _keys = Keys(Counted(ids.Length));
    }

    /// <summary>
    /// The circles by set and the text centre of each area, in a box with a padding on every side. An area whose circles do not
    /// meet has no centre.
    /// </summary>
    internal static (Circle[] Circles, (double X, double Y)?[] Centres) Solve(string[] ids, List<Region> areas, double width, double height, double padding) {
        var solver = new VennSolver(ids);
        Circle[] circles = solver.Fit(areas);
        int[] order = solver.Keys(solver.Normalize(circles));
        Scale(circles, width - (2 * padding), height - (2 * padding), padding);
        return (circles, solver.Centres(circles, order, areas));
    }

    private static int[] Counted(int count) {
        int[] order = new int[count];
        for (int i = 0; i < count; i++)
            order[i] = i;
        return order;
    }

    /// <summary>The order a JavaScript object gives its keys in: whole numbers first, ascending, then the others as they came.</summary>
    private int[] Keys(int[] order) {
        int[] keys = new int[order.Length];
        int count = 0;
        foreach (int set in order) {
            if (Index(_ids[set]) is not { } index)
                continue;
            int at = count++;
            for (; at > 0 && Index(_ids[keys[at - 1]]) > index; at--)
                keys[at] = keys[at - 1];
            keys[at] = set;
        }
        foreach (int set in order) {
            if (Index(_ids[set]) is null)
                keys[count++] = set;
        }
        return keys;

        static uint? Index(string id) {
            return id is ['0'] ? 0 : id is [>= '1' and <= '9', ..] && uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out uint value) && value < uint.MaxValue ? value : null;
        }
    }

    private Circle[] Fit(List<Region> areas) {
        List<Region> all = AddMissing(areas);
        Circle[] circles = Initial(all);
        double[] at = new double[circles.Length * 2];
        for (int i = 0; i < _keys.Length; i++)
            (at[2 * i], at[(2 * i) + 1]) = (circles[_keys[i]].X, circles[_keys[i]].Y);
        double wide = 0;
        foreach (Region area in all)
            wide += area.Sets.Length > 2 ? Math.Pow(area.Sets.Length, 3) : 0;
        int iterations = wide * MaxIterations > WideBudget ? (int)(WideBudget / wide) : MaxIterations;
        double[] best = Minimize(Loss, at, iterations, 1e-6, 1e-5);
        Place(best);
        return circles;

        void Place(double[] from) {
            for (int i = 0; i < _keys.Length; i++)
                (circles[_keys[i]].X, circles[_keys[i]].Y) = (from[2 * i], from[(2 * i) + 1]);
        }

        double Loss(double[] from) {
            WorkWatch.Check();
            Place(from);
            return this.Loss(circles, all, pairsOnly: false);
        }
    }

    /// <summary>Two sets the source does not relate share nothing.</summary>
    private List<Region> AddMissing(List<Region> areas) {
        var all = new List<Region>(areas);
        int count = _ids.Length;
        bool[] pairs = new bool[count * count];
        foreach (Region area in areas) {
            if (area.Sets is [int a, int b])
                pairs[(a * count) + b] = pairs[(b * count) + a] = true;
        }
        int[] sorted = Counted(count);
        Array.Sort(sorted, (a, b) => string.CompareOrdinal(_ids[a], _ids[b]));
        for (int i = 0; i < count; i++) {
            for (int j = i + 1; j < count; j++) {
                if (!pairs[(sorted[i] * count) + sorted[j]])
                    all.Add(new([sorted[i], sorted[j]], 0));
            }
        }
        return all;
    }

    private Circle[] Initial(List<Region> areas) {
        Circle[] greedy = Greedy(areas);
        if (areas.Count < 8)
            return greedy;
        Circle[] constrained = Constrained(areas);
        return Loss(constrained, areas, pairsOnly: false) + 1e-8 < Loss(greedy, areas, pairsOnly: false) ? constrained : greedy;
    }

    private double[] Sizes(List<Region> areas) {
        double[] sizes = new double[_ids.Length];
        foreach (Region area in areas) {
            if (area.Sets is [int only])
                sizes[only] = area.Size;
        }
        return sizes;
    }

    private Circle[] Greedy(List<Region> areas) {
        WorkWatch.Check();
        int count = _ids.Length;
        double[] sizes = Sizes(areas);
        var circles = new Circle[count];
        var overlaps = new List<(int Set, double Size, double Weight)>[count];
        for (int i = 0; i < count; i++) {
            circles[i] = new() { X = 1e10, Y = 1e10, Radius = Math.Sqrt(sizes[i] / Math.PI) };
            overlaps[i] = [];
        }
        foreach (Region area in areas) {
            if (area.Sets is not [int left, int right])
                continue;
            double weight = area.Size + Small >= Math.Min(sizes[left], sizes[right]) ? 0 : 1;
            overlaps[left].Add((right, area.Size, weight));
            overlaps[right].Add((left, area.Size, weight));
        }
        var most = new List<(int Set, double Size, double Weight)>(count);
        foreach (int set in _keys) {
            double size = 0;
            foreach ((_, double shared, double weight) in overlaps[set])
                size += shared * weight;
            most.Add((set, size, 1));
        }
        LargestFirst(most);
        bool[] positioned = new bool[count];
        circles[most[0].Set] = circles[most[0].Set] with { X = 0, Y = 0 };
        positioned[most[0].Set] = true;
        var points = new List<(double X, double Y)>();
        var known = new List<(int Set, double Size, double Weight)>();
        for (int i = 1; i < most.Count; i++) {
            int set = most[i].Set;
            double radius = circles[set].Radius;
            known.Clear();
            foreach ((int Set, double Size, double Weight) overlap in overlaps[set]) {
                if (positioned[overlap.Set])
                    known.Add(overlap);
            }
            LargestFirst(known);
            points.Clear();
            for (int j = 0; j < known.Count; j++) {
                Circle one = circles[known[j].Set];
                double reach = DistanceOf(radius, one.Radius, known[j].Size);
                points.Add((one.X + reach, one.Y));
                points.Add((one.X - reach, one.Y));
                points.Add((one.X, one.Y + reach));
                points.Add((one.X, one.Y - reach));
                for (int k = j + 1; k < known.Count; k++) {
                    Circle other = circles[known[k].Set];
                    if (Cross(one with { Radius = reach }, other with { Radius = DistanceOf(radius, other.Radius, known[k].Size) }, out (double X, double Y) first, out (double X, double Y) second)) {
                        points.Add(first);
                        points.Add(second);
                    }
                }
            }
            double best = 1e50;
            (double X, double Y) at = points[0];
            foreach ((double X, double Y) point in points) {
                (circles[set].X, circles[set].Y) = point;
                double loss = Loss(circles, areas, pairsOnly: true);
                if (loss < best)
                    (best, at) = (loss, point);
            }
            (circles[set].X, circles[set].Y) = at;
            positioned[set] = true;
        }
        return circles;
    }

    private static void LargestFirst(List<(int Set, double Size, double Weight)> items) {
        for (int i = 1; i < items.Count; i++) {
            (int Set, double Size, double Weight) item = items[i];
            int at = i;
            for (; at > 0 && item.Size - items[at - 1].Size > 0; at--)
                items[at] = items[at - 1];
            items[at] = item;
        }
    }

    private Circle[] Constrained(List<Region> areas) {
        int count = _ids.Length;
        double[] sizes = Sizes(areas), distances = new double[count * count];
        int[] limits = new int[count * count];
        foreach (Region area in areas) {
            if (area.Sets is not [int left, int right])
                continue;
            double smaller = Math.Min(sizes[left], sizes[right]);
            distances[(left * count) + right] = distances[(right * count) + left] =
                DistanceOf(Math.Sqrt(sizes[left] / Math.PI), Math.Sqrt(sizes[right] / Math.PI), area.Size);
            limits[(left * count) + right] = limits[(right * count) + left] = area.Size + Small >= smaller ? 1 : area.Size <= Small ? -1 : 0;
        }
        double norm = Norm(distances) / count;
        for (int i = 0; i < distances.Length; i++)
            distances[i] /= norm;
        uint seed = 0x2f6b5a1d;
        (double[] At, double Loss) best = ([], 0);
        for (int restart = 0; restart < 10; restart++) {
            double[] initial = new double[count * 2];
            for (int i = 0; i < initial.Length; i++)
                initial[i] = Random(ref seed);
            (double[] at, double loss) = Descend(Gradient, initial);
            if (restart == 0 || loss < best.Loss)
                best = (at, loss);
        }
        var circles = new Circle[count];
        for (int i = 0; i < count; i++)
            circles[i] = new() { X = best.At[2 * i] * norm, Y = best.At[(2 * i) + 1] * norm, Radius = Math.Sqrt(sizes[i] / Math.PI) };
        return circles;

        double Gradient(double[] at, double[] slope) {
            Array.Clear(slope);
            double loss = 0;
            for (int i = 0; i < count; i++) {
                for (int j = i + 1; j < count; j++) {
                    double wanted = distances[(i * count) + j], x = at[2 * i] - at[2 * j], y = at[(2 * i) + 1] - at[(2 * j) + 1];
                    int limit = limits[(i * count) + j];
                    double squared = (x * x) + (y * y), apart = Math.Sqrt(squared), delta = squared - (wanted * wanted);
                    if ((limit > 0 && apart <= wanted) || (limit < 0 && apart >= wanted))
                        continue;
                    loss += 2 * delta * delta;
                    slope[2 * i] += 4 * delta * x;
                    slope[(2 * i) + 1] += 4 * delta * y;
                    slope[2 * j] -= 4 * delta * x;
                    slope[(2 * j) + 1] -= 4 * delta * y;
                }
            }
            return loss;
        }
    }

    private static double Random(ref uint state) {
        unchecked {
            state += 0x6d2b79f5;
            uint t = (state ^ (state >> 15)) * (state | 1);
            t ^= t + ((t ^ (t >> 7)) * (t | 61));
            return (t ^ (t >> 14)) / 4294967296.0;
        }
    }

    private double Loss(Circle[] circles, List<Region> areas, bool pairsOnly) {
        WorkWatch.Check();
        double loss = 0;
        foreach (Region area in areas) {
            double overlap;
            if (area.Sets is [int left, int right])
                overlap = Overlap(circles[left].Radius, circles[right].Radius, Distance(circles[left], circles[right]));
            else if (area.Sets.Length > 2 && !pairsOnly)
                overlap = Shared(Members(circles, area.Sets));
            else
                continue;
            loss += (overlap - area.Size) * (overlap - area.Size);
        }
        return loss;
    }

    private ReadOnlySpan<Circle> Members(Circle[] circles, int[] sets) {
        if (_members.Length < sets.Length)
            _members = new Circle[Math.Max(sets.Length, _ids.Length)];
        for (int i = 0; i < sets.Length; i++)
            _members[i] = circles[sets[i]];
        return _members.AsSpan(0, sets.Length);
    }

    /// <summary>The area every circle shares; <see cref="_arcs"/> holds what bounds it.</summary>
    private double Shared(ReadOnlySpan<Circle> circles) {
        _inner.Clear();
        _arcs.Clear();
        for (int i = 0; i < circles.Length; i++) {
            for (int j = i + 1; j < circles.Length; j++) {
                if (!Cross(circles[i], circles[j], out (double X, double Y) first, out (double X, double Y) second))
                    continue;
                if (InAll(first, circles))
                    _inner.Add(new() { X = first.X, Y = first.Y, First = i, Second = j });
                if (InAll(second, circles))
                    _inner.Add(new() { X = second.X, Y = second.Y, First = i, Second = j });
            }
        }
        if (_inner.Count > 1) {
            double x = 0, y = 0, arcs = 0, polygon = 0;
            foreach (Crossing point in _inner)
                (x, y) = (x + point.X, y + point.Y);
            (x, y) = (x / _inner.Count, y / _inner.Count);
            for (int i = 0; i < _inner.Count; i++) {
                Crossing point = _inner[i];
                point.Angle = Math.Atan2(point.X - x, point.Y - y);
                int at = i;
                for (; at > 0 && point.Angle > _inner[at - 1].Angle; at--)
                    _inner[at] = _inner[at - 1];
                _inner[at] = point;
            }
            Crossing previous = _inner[^1];
            foreach (Crossing point in _inner) {
                polygon += (previous.X + point.X) * (point.Y - previous.Y);
                if (Between(circles, point, previous) is not { } arc)
                    continue;
                _arcs.Add(arc);
                arcs += Segment(arc.Circle.Radius, arc.Width);
                previous = point;
            }
            return arcs + (polygon / 2);
        }
        Circle smallest = circles[0];
        foreach (Circle circle in circles) {
            if (circle.Radius < smallest.Radius)
                smallest = circle;
        }
        foreach (Circle circle in circles) {
            if (Distance(circle, smallest) > Math.Abs(smallest.Radius - circle.Radius))
                return 0;
        }
        _arcs.Add(new(smallest, smallest.Radius * 2, (smallest.X, smallest.Y + smallest.Radius)));
        return smallest.Radius * smallest.Radius * Math.PI;

        static bool InAll((double X, double Y) point, ReadOnlySpan<Circle> circles) {
            foreach (Circle circle in circles) {
                if (!(Distance(point.X, point.Y, circle) < circle.Radius + Small))
                    return false;
            }
            return true;
        }

        static Arc? Between(ReadOnlySpan<Circle> circles, in Crossing one, in Crossing two) {
            Arc? arc = null;
            for (int side = 0; side < 2; side++) {
                int parent = side == 0 ? one.First : one.Second;
                if (parent != two.First && parent != two.Second)
                    continue;
                Circle circle = circles[parent];
                double end = Math.Atan2(two.X - circle.X, two.Y - circle.Y), turn = end - Math.Atan2(one.X - circle.X, one.Y - circle.Y);
                if (turn < 0)
                    turn += 2 * Math.PI;
                (double sin, double cos) = Math.SinCos(end - (turn / 2));
                double width = Math.Min(circle.Radius * 2, Distance(circle.X + (circle.Radius * sin), circle.Y + (circle.Radius * cos),
                    new() { X = (one.X + two.X) / 2, Y = (one.Y + two.Y) / 2 }));
                if (arc is null || arc.Value.Width > width)
                    arc = new(circle, width, (one.X, one.Y));
            }
            return arc;
        }
    }

    private static double Segment(double radius, double width) =>
        (radius * radius * Math.Acos(1 - (width / radius))) - ((radius - width) * Math.Sqrt(width * ((2 * radius) - width)));

    private static double Distance(in Circle a, in Circle b) => Distance(a.X, a.Y, b);

    private static double Distance(double x, double y, in Circle to) => Math.Sqrt(((x - to.X) * (x - to.X)) + ((y - to.Y) * (y - to.Y)));

    /// <summary>The area two circles share.</summary>
    private static double Overlap(double a, double b, double distance) {
        if (distance >= a + b)
            return 0;
        double less = Math.Min(a, b);
        if (distance <= Math.Abs(a - b))
            return Math.PI * less * less;
        double first = a - (((distance * distance) - (b * b) + (a * a)) / (2 * distance)), second = b - (((distance * distance) - (a * a) + (b * b)) / (2 * distance));
        return Segment(a, first) + Segment(b, second);
    }

    private static bool Cross(in Circle one, in Circle two, out (double X, double Y) first, out (double X, double Y) second) {
        double apart = Distance(one, two), a = one.Radius, b = two.Radius;
        first = second = default;
        if (apart >= a + b || apart <= Math.Abs(a - b))
            return false;
        double along = ((a * a) - (b * b) + (apart * apart)) / (2 * apart), up = Math.Sqrt((a * a) - (along * along));
        double x = one.X + (along * (two.X - one.X) / apart), y = one.Y + (along * (two.Y - one.Y) / apart);
        double over = -(two.Y - one.Y) * (up / apart), down = -(two.X - one.X) * (up / apart);
        (first, second) = ((x + over, y - down), (x - over, y + down));
        return true;
    }

    /// <summary>How far apart two circles are whose overlap has that area.</summary>
    private static double DistanceOf(double a, double b, double area) {
        double less = Math.Min(a, b);
        if (less * less * Math.PI <= area + Small)
            return Math.Abs(a - b);
        double from = 0, delta = a + b, start = Overlap(a, b, 0) - area;
        if (start == 0)
            return 0;
        if (area == 0)
            return a + b;
        for (int i = 0; i < 100; i++) {
            delta /= 2;
            double middle = from + delta, value = Overlap(a, b, middle) - area;
            if (value * start >= 0)
                from = middle;
            if (Math.Abs(delta) < Small || value == 0)
                return middle;
        }
        return from + delta;
    }

    /// <summary>Nelder and Mead's downhill simplex, as fmin has it.</summary>
    private static double[] Minimize(Func<double[], double> of, double[] start, int iterations, double lossDelta, double tolerance) {
        int count = start.Length;
        var simplex = new (double[] At, double Loss)[count + 1];
        simplex[0] = (start, of(start));
        for (int i = 0; i < count; i++) {
            double[] point = [.. start];
            point[i] = point[i] is 0 or double.NaN ? 0.001 : point[i] * 1.05;
            simplex[i + 1] = (point, of(point));
        }
        double[] centroid = new double[count], reflected = new double[count], other = new double[count];
        for (int iteration = 0; iteration < iterations; iteration++) {
            Sort(simplex);
            double spread = 0;
            for (int i = 0; i < count; i++)
                spread = Math.Max(spread, Math.Abs(simplex[0].At[i] - simplex[1].At[i]));
            if (Math.Abs(simplex[0].Loss - simplex[count].Loss) < lossDelta && spread < tolerance)
                break;
            Array.Clear(centroid);
            for (int j = 0; j < count; j++) {
                double[] point = simplex[j].At;
                for (int i = 0; i < count; i++)
                    centroid[i] += point[i];
            }
            for (int i = 0; i < count; i++)
                centroid[i] /= count;
            ref (double[] At, double Loss) worst = ref simplex[count];
            double bounced = Try(reflected, 2, -1, worst.At);
            if (bounced < simplex[0].Loss) {
                double expanded = Try(other, 3, -2, worst.At);
                Take(ref worst, expanded < bounced ? other : reflected, Math.Min(expanded, bounced));
            }
            else if (bounced >= simplex[count - 1].Loss) {
                bool outside = bounced > worst.Loss;
                double contracted = Try(other, outside ? 0.5 : 1.5, outside ? 0.5 : -0.5, worst.At);
                if (contracted < (outside ? worst.Loss : bounced)) {
                    Take(ref worst, other, contracted);
                }
                else {
                    for (int j = 1; j < simplex.Length; j++) {
                        double[] point = simplex[j].At;
                        for (int i = 0; i < count; i++)
                            point[i] = (0.5 * simplex[0].At[i]) + (0.5 * point[i]);
                        simplex[j].Loss = of(point);
                    }
                }
            }
            else {
                Take(ref worst, reflected, bounced);
            }
        }
        Sort(simplex);
        return simplex[0].At;

        double Try(double[] to, double middle, double away, double[] worst) {
            for (int i = 0; i < to.Length; i++)
                to[i] = (middle * centroid[i]) + (away * worst[i]);
            return of(to);
        }

        static void Take(ref (double[] At, double Loss) worst, double[] from, double loss) {
            from.CopyTo(worst.At, 0);
            worst.Loss = loss;
        }

        static void Sort((double[] At, double Loss)[] simplex) {
            for (int i = 1; i < simplex.Length; i++) {
                (double[] At, double Loss) item = simplex[i];
                int at = i;
                for (; at > 0 && simplex[at - 1].Loss - item.Loss > 0; at--)
                    simplex[at] = simplex[at - 1];
                simplex[at] = item;
            }
        }
    }

    private static double Dot(double[] a, double[] b) {
        double sum = 0;
        for (int i = 0; i < a.Length; i++)
            sum += a[i] * b[i];
        return sum;
    }

    private static double Norm(double[] a) => Math.Sqrt(Dot(a, a));

    /// <summary>The conjugate gradient with a Wolfe line search, as fmin has it.</summary>
    private static (double[] At, double Loss) Descend(Func<double[], double[], double> of, double[] start) {
        int count = start.Length;
        double[] at = start, slope = new double[count], nextAt = new double[count], nextSlope = new double[count], way = new double[count];
        double loss = of(at, slope), nextLoss = 0, step = 1;
        for (int i = 0; i < count; i++)
            way[i] = -slope[i];
        for (int iteration = 0; iteration < MaxIterations; iteration++) {
            step = Search(step is 0 or double.NaN ? 1 : step);
            if (step is 0 or double.NaN) {
                for (int i = 0; i < count; i++)
                    way[i] = -slope[i];
            }
            else {
                double turned = 0;
                for (int i = 0; i < count; i++)
                    turned += (nextSlope[i] - slope[i]) * nextSlope[i];
                double keep = Math.Max(0, turned / Dot(slope, slope));
                for (int i = 0; i < count; i++)
                    way[i] = (keep * way[i]) - nextSlope[i];
                (at, nextAt, slope, nextSlope, loss, nextLoss) = (nextAt, at, nextSlope, slope, nextLoss, loss);
            }
            if (Norm(slope) <= 1e-5)
                break;
        }
        return (at, loss);

        double Go(double a) {
            for (int i = 0; i < count; i++)
                nextAt[i] = at[i] + (a * way[i]);
            nextLoss = of(nextAt, nextSlope);
            return Dot(nextSlope, way);
        }

        double Search(double a) {
            double fall = Dot(slope, way), oldLoss = loss, before = 0;
            for (int iteration = 0; iteration < 10; iteration++) {
                double now = Go(a);
                if (nextLoss > loss + (1e-6 * a * fall) || (iteration > 0 && nextLoss >= oldLoss))
                    return Zoom(before, a, oldLoss, fall);
                if (Math.Abs(now) <= -0.1 * fall)
                    return a;
                if (now >= 0)
                    return Zoom(a, before, nextLoss, fall);
                (oldLoss, before, a) = (nextLoss, a, a * 2);
            }
            return a;
        }

        double Zoom(double low, double high, double lowLoss, double fall) {
            for (int iteration = 0; iteration < 16; iteration++) {
                double a = (low + high) / 2, now = Go(a);
                if (nextLoss > loss + (1e-6 * a * fall) || nextLoss >= lowLoss) {
                    high = a;
                }
                else {
                    if (Math.Abs(now) <= -0.1 * fall)
                        return a;
                    if (now * (high - low) >= 0)
                        high = low;
                    (low, lowLoss) = (a, nextLoss);
                }
            }
            return 0;
        }
    }

    private struct Bounds {
        internal double Left, Top, Right, Bottom;
        internal readonly double Width => Right - Left;
        internal readonly double Height => Bottom - Top;

        internal static Bounds Of(Circle[] circles, List<int> sets) {
            Bounds all = new() { Left = double.PositiveInfinity, Top = double.PositiveInfinity, Right = double.NegativeInfinity, Bottom = double.NegativeInfinity };
            foreach (int set in sets) {
                Circle circle = circles[set];
                all.Left = Math.Min(all.Left, circle.X - circle.Radius);
                all.Top = Math.Min(all.Top, circle.Y - circle.Radius);
                all.Right = Math.Max(all.Right, circle.X + circle.Radius);
                all.Bottom = Math.Max(all.Bottom, circle.Y + circle.Radius);
            }
            return all;
        }
    }

    /// <summary>Turns each cluster its way up and packs the clusters; returns the sets in the order they were packed in.</summary>
    private int[] Normalize(Circle[] circles) {
        List<List<int>> clusters = Clusters(circles);
        var bounds = new Bounds[clusters.Count];
        for (int i = 0; i < clusters.Count; i++) {
            Orient(circles, clusters[i]);
            var of = Bounds.Of(circles, clusters[i]);
            List<int> cluster = clusters[i];
            int at = i;
            for (; at > 0 && (of.Width * of.Height) - (bounds[at - 1].Width * bounds[at - 1].Height) > 0; at--)
                (clusters[at], bounds[at]) = (clusters[at - 1], bounds[at - 1]);
            (clusters[at], bounds[at]) = (cluster, of);
        }
        List<int> packed = clusters[0];
        Bounds all = bounds[0];
        double spacing = all.Width / 50;
        for (int index = 1; index < clusters.Count; index += 3) {
            Add(index, right: true, bottom: false);
            Add(index + 1, right: false, bottom: true);
            Add(index + 2, right: true, bottom: true);
            all = Bounds.Of(circles, packed);
        }
        return [.. packed];

        void Add(int index, bool right, bool bottom) {
            if (index >= clusters.Count)
                return;
            Bounds of = bounds[index];
            double x = right ? all.Right - of.Left + spacing : all.Right - of.Right + Math.Min(0, (of.Width / 2) - (all.Width / 2));
            double y = bottom ? all.Bottom - of.Top + spacing : all.Bottom - of.Bottom + Math.Min(0, (of.Height / 2) - (all.Height / 2));
            foreach (int set in clusters[index]) {
                circles[set].X += x;
                circles[set].Y += y;
                packed.Add(set);
            }
        }
    }

    private List<List<int>> Clusters(Circle[] circles) {
        int[] parent = Counted(circles.Length);
        for (int i = 0; i < _keys.Length; i++) {
            for (int j = i + 1; j < _keys.Length; j++) {
                (int a, int b) = (_keys[i], _keys[j]);
                if (Distance(circles[a], circles[b]) + Small < circles[a].Radius + circles[b].Radius)
                    parent[Find(b)] = Find(a);
            }
        }
        var clusters = new List<List<int>>();
        int[] of = new int[circles.Length];
        foreach (int set in _keys) {
            int root = Find(set);
            if (of[root] == 0) {
                clusters.Add([]);
                of[root] = clusters.Count;
            }
            clusters[of[root] - 1].Add(set);
        }
        return clusters;

        int Find(int set) {
            while (parent[set] != set)
                set = parent[set] = parent[parent[set]];
            return set;
        }
    }

    /// <summary>The largest circle first, the next at its right and the third above them.</summary>
    private static void Orient(Circle[] circles, List<int> sets) {
        const double Orientation = Math.PI / 2;
        for (int i = 1; i < sets.Count; i++) {
            int set = sets[i], at = i;
            for (; at > 0 && circles[set].Radius - circles[sets[at - 1]].Radius > 0; at--)
                sets[at] = sets[at - 1];
            sets[at] = set;
        }
        (double x, double y) = (circles[sets[0]].X, circles[sets[0]].Y);
        foreach (int set in sets) {
            circles[set].X -= x;
            circles[set].Y -= y;
        }
        if (sets.Count < 2)
            return;
        ref Circle second = ref circles[sets[1]];
        if (sets.Count == 2) {
            Circle first = circles[sets[0]];
            if (Distance(first, second) < Math.Abs(second.Radius - first.Radius))
                (second.X, second.Y) = (first.X + first.Radius - second.Radius - Small, first.Y);
        }
        (double sin, double cos) = Math.SinCos(Math.Atan2(second.X, second.Y) - Orientation);
        foreach (int set in sets) {
            (x, y) = (circles[set].X, circles[set].Y);
            (circles[set].X, circles[set].Y) = ((cos * x) - (sin * y), (sin * x) + (cos * y));
        }
        if (sets.Count < 3)
            return;
        double angle = Math.Atan2(circles[sets[2]].X, circles[sets[2]].Y) - Orientation;
        if (angle < 0)
            angle += 2 * Math.PI;
        if (!(angle > Math.PI))
            return;
        double slope = second.Y / (Small + second.X);
        foreach (int set in sets) {
            double d = (circles[set].X + (slope * circles[set].Y)) / (1 + (slope * slope));
            (circles[set].X, circles[set].Y) = ((2 * d) - circles[set].X, (2 * d * slope) - circles[set].Y);
        }
    }

    private static void Scale(Circle[] circles, double width, double height, double padding) {
        var sets = new List<int>(circles.Length);
        for (int i = 0; i < circles.Length; i++)
            sets.Add(i);
        var all = Bounds.Of(circles, sets);
        if (all.Width == 0 || all.Height == 0)
            return;
        double scale = Math.Min(height / all.Height, width / all.Width);
        double left = padding + ((width - (all.Width * scale)) / 2), top = padding + ((height - (all.Height * scale)) / 2);
        for (int i = 0; i < circles.Length; i++)
            circles[i] = new() { X = left + ((circles[i].X - all.Left) * scale), Y = top + ((circles[i].Y - all.Top) * scale), Radius = circles[i].Radius * scale };
    }

    private (double X, double Y)?[] Centres(Circle[] circles, int[] order, List<Region> areas) {
        int count = circles.Length;
        // [a * count + b]: the circle a stands in b.
        bool[] within = new bool[count * count];
        for (int i = 0; i < count; i++) {
            for (int j = i + 1; j < count; j++) {
                (int a, int b) = (order[i], order[j]);
                double apart = Distance(circles[a], circles[b]);
                if (apart + circles[b].Radius <= circles[a].Radius + Small)
                    within[(b * count) + a] = true;
                else if (apart + circles[a].Radius <= circles[b].Radius + Small)
                    within[(a * count) + b] = true;
            }
        }
        var centres = new (double X, double Y)?[areas.Count];
        for (int at = 0; at < areas.Count; at++) {
            _interior.Clear();
            _exterior.Clear();
            int[] sets = areas[at].Sets;
            foreach (int set in order) {
                if (Array.IndexOf(sets, set) >= 0)
                    _interior.Add(circles[set]);
                else if (!HoldsOne(set, sets))
                    _exterior.Add(circles[set]);
            }
            centres[at] = Centre();
        }
        return centres;

        bool HoldsOne(int set, int[] sets) {
            foreach (int member in sets) {
                if (within[(member * count) + set])
                    return true;
            }
            return false;
        }
    }

    /// <summary>The point of an area farthest from every circle's edge.</summary>
    private (double X, double Y)? Centre() {
        (double X, double Y) from = default;
        double most = double.NegativeInfinity;
        foreach (Circle circle in _interior) {
            double half = circle.Radius / 2;
            From(circle.X, circle.Y);
            From(circle.X + half, circle.Y);
            From(circle.X - half, circle.Y);
            From(circle.X, circle.Y + half);
            From(circle.X, circle.Y - half);
        }
        double[] best = Minimize(at => -Margin(at[0], at[1]), [from.X, from.Y], MaxIterations, 1e-10, 1e-10);
        bool valid = true;
        foreach (Circle circle in _interior)
            valid &= !(Distance(best[0], best[1], circle) > circle.Radius);
        foreach (Circle circle in _exterior)
            valid &= !(Distance(best[0], best[1], circle) < circle.Radius);
        if (valid)
            return (best[0], best[1]);
        if (_interior.Count == 1)
            return (_interior[0].X, _interior[0].Y);
        _ = Shared(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_interior));
        if (_arcs.Count == 0)
            return null;
        if (_arcs.Count == 1)
            return (_arcs[0].Circle.X, _arcs[0].Circle.Y);
        if (_exterior.Count > 0) {
            _exterior.Clear();
            return Centre();
        }
        double x = 0, y = 0;
        foreach (Arc arc in _arcs)
            (x, y) = (x + arc.From.X, y + arc.From.Y);
        return (x / _arcs.Count, y / _arcs.Count);

        void From(double x, double y) {
            double margin = Margin(x, y);
            if (margin >= most)
                (from, most) = ((x, y), margin);
        }

        double Margin(double x, double y) {
            double margin = double.PositiveInfinity;
            foreach (Circle circle in _interior)
                margin = Math.Min(margin, circle.Radius - Distance(x, y, circle));
            foreach (Circle circle in _exterior)
                margin = Math.Min(margin, Distance(x, y, circle) - circle.Radius);
            return margin;
        }
    }
}
