using System.Runtime.InteropServices;

namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>
/// Mermaid 13's column spacing (diagram-zenuml/src/layout/span-positions.ts): the narrowest drawing in which every pair keeps
/// its distance, with the room of a wide text shared evenly by the gaps it spans.
/// </summary>
internal static class ZenUmlColumnSpacing {
    private const double Close = 1e-6;
    /// <summary>Distances looked at before the spacing is taken as it is: every step of it keeps all distances.</summary>
    private const int Budget = 4_000_000;

    /// <summary>Column <paramref name="to"/> stands at least <paramref name="distance"/> right of column <paramref name="from"/>.</summary>
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct Constraint(int from, int to, float distance) : IComparable<Constraint> {
        internal readonly int From = from, To = to;
        internal readonly float Distance = distance;
        public int CompareTo(Constraint other) =>
            To != other.To ? To.CompareTo(other.To) : From != other.From ? From.CompareTo(other.From) : other.Distance.CompareTo(Distance);
    }

    private struct Place {
        internal double At, Gap;
        /// <summary>The growing gaps on the longest way here, and the column before on it; -1 for the gap itself.</summary>
        internal int Speed, Before;
        internal bool Fixed;
    }

    /// <summary>
    /// Spaces <paramref name="count"/> columns from 0. All gaps grow together; one stops when growing it more would move the last column.
    /// <paramref name="constraints"/> are sorted.
    /// </summary>
    internal static void Solve<TState>(int count, Span<Constraint> constraints, TState state, Action<TState, int, float> place) {
        constraints.Sort();
        int kept = 0;
        for (int i = 0; i < constraints.Length; i++) { // the widest of each pair comes first
            if (kept == 0 || constraints[i].To != constraints[kept - 1].To || constraints[i].From != constraints[kept - 1].From)
                constraints[kept++] = constraints[i];
        }

        ReadOnlySpan<Constraint> distances = constraints[..kept];
        Place[] rented = ArrayPool<Place>.Shared.Rent(count);
        try {
            Span<Place> places = rented.AsSpan(0, count);
            places.Clear();
            double gap = 0;
            for (int work = 0; work < Budget; work += count + kept) {
                double step = Measure(places, distances, gap);
                if (places[^1].Speed > 0)
                    Fix(places, gap);
                else if (double.IsFinite(step))
                    gap += step;
                else
                    break;
            }
            // A gap fixed last may have moved columns after it back.
            _ = Measure(places, distances, gap);
            for (int i = 0; i < count; i++)
                place(state, i, (float)places[i].At);
        }
        finally {
            ArrayPool<Place>.Shared.Return(rented);
        }
    }

    /// <summary>Finds the longest way to each column; returns how much the gaps can grow before one changes.</summary>
    private static double Measure(Span<Place> places, ReadOnlySpan<Constraint> distances, double gap) {
        double step = double.PositiveInfinity;
        int first = 0;
        for (int i = 1; i < places.Length; i++) {
            ref Place place = ref places[i];
            double at = places[i - 1].At + (place.Fixed ? place.Gap : gap);
            int speed = places[i - 1].Speed + (place.Fixed ? 0 : 1), before = -1, end = first;
            for (; end < distances.Length && distances[end].To == i; end++) {
                ref readonly Place from = ref places[distances[end].From];
                double other = from.At + distances[end].Distance;
                if (other > at + Close || (other > at - Close && from.Speed > speed))
                    (at, speed, before) = (other, from.Speed, distances[end].From);
            }
            (place.At, place.Speed, place.Before) = (at, speed, before);
            Meet(places[i - 1].At + (place.Fixed ? place.Gap : gap), places[i - 1].Speed + (place.Fixed ? 0 : 1));
            for (; first < end; first++)
                Meet(places[distances[first].From].At + distances[first].Distance, places[distances[first].From].Speed);

            void Meet(double other, int otherSpeed) {
                if (otherSpeed > speed)
                    step = Math.Min(step, Math.Max(Close, (at - other) / (otherSpeed - speed)));
            }
        }
        return step;
    }

    /// <summary>Stops the gaps on the longest way to the last column.</summary>
    private static void Fix(Span<Place> places, double gap) {
        for (int i = places.Length - 1; i > 0;) {
            ref Place place = ref places[i];
            if (place.Before >= 0) {
                i = place.Before;
                continue;
            }
            if (!place.Fixed)
                (place.Fixed, place.Gap) = (true, gap);
            i--;
        }
    }
}
