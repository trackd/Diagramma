using System.Numerics;
using Diagramma.Layout.Pixels;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Usecase;

/// <summary>A note stands beside its target, before it or, where something else is in the way, after it (Mermaid 13.0.0, diagram-usecase layout/notes.ts).</summary>
public sealed class UsecaseNotePlaceTests {
    private const string InABoundary = "usecase-beta\ndirection LR\nsystemBoundary Auth\nactor User\nLogin[Sign in]\nend\nnote for Login \"Remember\"\n";
    private const string AmongOthers = "usecase-beta\ndirection LR\nactor Reviewer\nReviewer --> One\nReviewer --> Two\nReviewer --> Three\nnote for One \"Read the guide\"\n";

    private const string BehindItsActor = "usecase-beta\ndirection LR\nsystemBoundary Auth\nactor User\nLogin(Sign in)\nHelp[Get help]\nend\nUser --> Login\nUser --> Help\nnote for Login \"Remember\"\n";

    [Theory]
    [InlineData("layered", BehindItsActor, "Login", true)]
    [InlineData("compass", InABoundary, "Login", true)]
    [InlineData("tidy-tree", AmongOthers, "One", true)]
    [InlineData("layered", InABoundary, "Login", false)]
    public void ANote_StandsBesideItsTarget(string engine, string body, string target, bool after) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"---\nconfig:\n  layout: {engine}\n---\n{body}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        int note = Find(static part => part.Kind == ScenePartKind.Note), named = Find(part => part.Kind == ScenePartKind.Node && part.Id == target);
        Vector2 from = Middle(note), to = Middle(named);
        Assert.Equal(after, from.X > to.X);
        for (int i = 0; i < scene.Parts.Count; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            if (i != named && scene.Parts[i].Kind == ScenePartKind.Node)
                Assert.False(PixelRoutes.Crosses(from, to, min, max), scene.Parts[i].Id);
        }

        int Find(Func<ScenePart, bool> wanted) => Assert.Single(Enumerable.Range(0, scene.Parts.Count), i => wanted(scene.Parts[i]));
        Vector2 Middle(int part) => (scene.PartBounds(part).Min + scene.PartBounds(part).Max) / 2;
    }
}
