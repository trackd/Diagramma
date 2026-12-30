using System.Runtime.InteropServices.JavaScript;

namespace Diagramma.Editor.Web;

// What the page calls; docs/internal/live-editor.md has the contract, EditorEngine the work.
public static partial class Program {
    private static readonly EditorEngine Engine = new();

    public static void Main() { }

    [JSExport("render")]
    public static byte[] Render(string source, string options) => Engine.Render(source, options);

    [JSExport("model")]
    public static byte[] Model(string source) => Engine.Model(source);

    [JSExport("edit")]
    public static byte[] Edit(string source, string edit) => Engine.Edit(source, edit);

    [JSExport("text")]
    public static string Text(string source, int width, bool ascii) => EditorEngine.Text(source, width, ascii);

    [JSExport("terminal")]
    public static string Terminal(string source, string protocol) => Engine.Terminal(source, protocol);

    [JSExport("png")]
    public static byte[] Png(string source, int scale, string background, bool includeSource) => Engine.Png(source, scale, background, includeSource);

    [JSExport("readSource")]
    public static byte[] ReadSource(byte[] picture) => Engine.ReadSource(picture);

    [JSExport("fixes")]
    public static byte[] Fixes(string source) => Engine.Fixes(source);

    [JSExport("complete")]
    public static byte[] Complete(string source, int position) => Engine.Complete(source, position);

    [JSExport("settings")]
    public static byte[] Settings(string source) => Engine.Settings(source);

    [JSExport("findId")]
    public static byte[] FindId(string source, int position) => Engine.FindId(source, position);

    [JSExport("csharp")]
    public static byte[] CSharp(string source) => Engine.CSharp(source);
}
