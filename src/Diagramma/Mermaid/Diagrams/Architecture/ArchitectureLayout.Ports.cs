using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Architecture;

internal static partial class ArchitectureLayout {
    private static float EdgeClearance(Edge edge, PixelText? text) {
        if (edge.From != edge.To || text is null)
            return PixelRouter.Clear;
        float from = edge.FromPort is 'L' or 'R' ? text.Size.X : text.Size.Y;
        float to = edge.ToPort is 'L' or 'R' ? text.Size.X : text.Size.Y;
        return MathF.Max(PixelRouter.Clear, MathF.Ceiling((MathF.Max(from, to) / 2) + 4));
    }

    private static float UpperPortClearance(int node, List<Node> nodes, List<Edge> edges, EdgePlacement[] routes) {
        int count = 0;
        bool self = false;
        float clearance = PixelRouter.Clear;
        for (int index = 0; index < edges.Count; index++) {
            Edge edge = edges[index];
            bool from = edge.FromPort == 'T' && Owner(edge.From, edge.FromGroup) == node;
            bool to = edge.ToPort == 'T' && Owner(edge.To, edge.ToGroup) == node;
            count += (from ? 1 : 0) + (to ? 1 : 0);
            if (!from && !to)
                continue;
            self |= edge.From == edge.To;
            clearance = MathF.Max(clearance, EdgeClearance(edge, routes[index].Text));
        }
        return count > 1 || self ? clearance : 0;

        int Owner(int endpoint, bool group) {
            return group && nodes[endpoint].Parent >= 0 ? nodes[endpoint].Parent : endpoint;
        }
    }

    /// <summary>The ends that meet at one point on one side of a service, junction or group.</summary>
    private readonly record struct PortBundle(int Count, int Heads, int Captions, float Room, bool Loops) {
        /// <summary>How far apart the ends are when spread: 20 px, or as the widest caption needs.</summary>
        internal float Pitch => MathF.Max(20, Room);

        /// <summary>
        /// Whether the ends would tell different things on one trunk, so that they are spread along the side: some with an
        /// arrowhead there and some without, two captions, or both ends of one line. Lines that all end alike merge.
        /// </summary>
        internal bool Apart => (Heads != 0 && Heads != Count) || Captions > 1 || Loops;

        internal PortBundle With(bool head, bool caption, float room, bool loops) =>
            new(Count + 1, Heads + (head ? 1 : 0), Captions + (caption ? 1 : 0), MathF.Max(Room, room), Loops || loops);
    }

    /// <summary>
    /// How far a line has to be from the next on its side for its caption between them: beside the line where the two sides face
    /// (<see cref="Beside"/>), else on it. None between two like sides, whose line has its caption on the run beyond them.
    /// </summary>
    private static float CaptionRoom(Edge edge, PixelText? caption, char port) {
        if (caption is null || caption.Size == Vector2.Zero || edge.FromPort == edge.ToPort)
            return 0;
        Vector2 size = caption.Size;
        bool level = port is 'L' or 'R', facing = level == (edge.FromPort is 'L' or 'R') && level == (edge.ToPort is 'L' or 'R');
        // One longer than the gap between two rows stands across its line.
        return facing && (level || size.X <= CellGap) ? MathF.Max(size.Y + 8, caption.Font.Size + (size.Y / 2) + 4) : (level ? size.Y : size.X) + 8;
    }

    /// <summary>The room the ends spread along each side need; glyph size remains independent of the frame.</summary>
    private static Vector2 PortReserve(int node, List<Node> nodes, List<Edge> edges, EdgePlacement[] routes) {
        Buffer4<PortBundle> sides = default;
        for (int index = 0; index < edges.Count; index++) {
            Edge edge = edges[index];
            PixelText? caption = routes[index].Text;
            bool from = Owner(edge.From, edge.FromGroup) == node, to = Owner(edge.To, edge.ToGroup) == node;
            bool alike = edge.FromPort == edge.ToPort;
            if (from)
                Include(ref sides[Side(edge.FromPort)], edge.FromPort, edge.FromArrow, false);
            if (to)
                Include(ref sides[Side(edge.ToPort)], edge.ToPort, edge.Arrow, from && alike);

            void Include(ref PortBundle side, char port, bool head, bool loops) {
                side = side.With(head, caption is not null && caption.Size != Vector2.Zero, CaptionRoom(edge, caption, port), loops);
            }
        }
        return new(MathF.Max(Needed(sides[2]), Needed(sides[3])), MathF.Max(Needed(sides[0]), Needed(sides[1])));

        static float Needed(PortBundle side) {
            return side.Apart ? 20 + ((side.Count - 1) * side.Pitch) : 0;
        }

        static int Side(char port) {
            return port switch { 'L' => 0, 'R' => 1, 'T' => 2, _ => 3 };
        }

        int Owner(int endpoint, bool group) {
            return group && nodes[endpoint].Parent >= 0 ? nodes[endpoint].Parent : endpoint;
        }
    }
}
