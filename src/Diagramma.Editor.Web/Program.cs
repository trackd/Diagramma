using System.Runtime.InteropServices.JavaScript;

namespace Diagramma.Editor.Web;

// What the page calls; docs/internal/live-editor.md has the contract, EditorEngine the work.
public static partial class Program {
    private static readonly EditorEngine Engine = new();

    public static void Main() { }

    [JSExport("render")]
    public static string Render(string source, string options) => Engine.Render(source, options);

    [JSExport("model")]
    public static string Model(string source) => Engine.Model(source);

    [JSExport("edit")]
    public static string Edit(string source, string edit) => Engine.Edit(source, edit);

    [JSExport("text")]
    public static string Text(string source, int width, bool ascii) => EditorEngine.Text(source, width, ascii);

    [JSExport("terminal")]
    public static string Terminal(string source, string protocol) => Engine.Terminal(source, protocol);

    [JSExport("png")]
    public static byte[] Png(string source, int scale, string background) => Engine.Png(source, scale, background);

    [JSExport("csharp")]
    public static string CSharp(string source) => Engine.CSharp(source);
}
