using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

internal sealed partial class FlowchartPixelLowering {
    /// <summary>A node that holds an embedded diagram: its frame with the diagram in it, or the folded box. False for other nodes.</summary>
    private bool DrawEmbedded(PixelSceneBuilder scene, Box box, Vector2 center) {
        if (box.Embedded is not { } picture)
            return false;
        DiagramTheme? theme = _options.Theme;
        if (picture.IsFolded) {
            int stroke = box.Style.Stroke.IsDefault || box.Stroke == PixelScene.GradientOutline ? theme?.NodeStroke ?? 0 : box.Style.Stroke.Paint;
            int background = theme?.Background ?? 0xffffff;
            picture.DrawFolded(scene, center, stroke, box.StrokeWidth, box.Color, ThemeVariables.Mix(stroke, background, 0.65));
            return true;
        }
        DrawNodeShadow(scene, box, center, picture.Size);
        DrawBody(scene, box, center, picture.Size, box.StrokeWidth);
        picture.Draw(scene, center, box.CornerRadius ?? 0, theme?.Background);
        return true;
    }

    /// <summary>The parts of the embedded diagrams, after all of the flowchart's own.</summary>
    private void EmbeddedParts(PixelSceneBuilder scene, Vector2 shift) {
        for (int i = 0; i < _boxes.Count; i++)
            _boxes[i].Embedded?.AddParts(scene, Graph.Items[i].Center + shift);
    }
}
