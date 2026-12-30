using System.Runtime.InteropServices.JavaScript;
using NetWasm.Splitting;

namespace Diagramma.Editor.Web;

// What the page calls; docs/internal/live-editor.md has the contract, EditorEngine the work.
public static partial class Program {
    private static readonly EditorEngine Engine = new();

    // Everything that no first drawing needs is in one file of its own, Editor.later.lazy.wasm, which the first call that needs it loads; those calls give
    // a promise. The lambda has to stand in the call: only what nothing else reaches is cut off. Two parts would need twice the memory to build.
    private const string Later = "later";

    public static void Main() { }

    [JSExport("render")]
    public static byte[] Render(string source, string options) => Engine.Render(source, options);

    [JSExport("model")]
    public static byte[] Model(string source) => Engine.Model(source);

    [JSExport("edit")]
    public static Task<byte[]> Edit(string source, string edit) => LazyModule.LoadAsync(Later, () => Engine.Edit(source, edit));

    [JSExport("text")]
    public static Task<string> Text(string source, int width, bool ascii) => LazyModule.LoadAsync(Later, () => EditorEngine.Text(source, width, ascii));

    [JSExport("terminal")]
    public static Task<string> Terminal(string source, string protocol) => LazyModule.LoadAsync(Later, () => Engine.Terminal(source, protocol));

    [JSExport("png")]
    public static Task<byte[]> Png(string source, int scale, string background, bool includeSource) =>
        LazyModule.LoadAsync(Later, () => Engine.Png(source, scale, background, includeSource));

    [JSExport("readSource")]
    public static byte[] ReadSource(byte[] picture) => Engine.ReadSource(picture);

    [JSExport("fixes")]
    public static Task<byte[]> Fixes(string source) => LazyModule.LoadAsync(Later, () => Engine.Fixes(source));

    [JSExport("complete")]
    public static Task<byte[]> Complete(string source, int position) => LazyModule.LoadAsync(Later, () => Engine.Complete(source, position));

    [JSExport("settings")]
    public static byte[] Settings(string source) => Engine.Settings(source);

    [JSExport("findId")]
    public static byte[] FindId(string source, int position) => Engine.FindId(source, position);

    [JSExport("csharp")]
    public static Task<byte[]> CSharp(string source) => LazyModule.LoadAsync(Later, () => Engine.CSharp(source));
}
