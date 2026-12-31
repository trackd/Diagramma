// probe-<engine> <file.mmd> [--warm N] [--png]: one process, one engine, one source. With --png the render is source
// to PNG file bytes (engines with a PNG path), and the line also has pngBytes, width and height. Prints a JSON line:
//   startupMs     process start to Main (runtime start-up; Native AOT has no JIT here)
//   firstMs       first render in the process (cold: type loading, JIT, static initialisation)
//   startToFirstMs process start to the end of the first render
//   warm*         per-render time over N further renders; allocPerOp = managed bytes per warm render
//   peakWorkingSet peak working set of the whole process (Process.PeakWorkingSet64)
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Diagramma.Benchmarks;

var process = Process.GetCurrentProcess();
double startupMs = (DateTime.Now - process.StartTime).TotalMilliseconds;
string file = args[0];
int warm = args.Length > 2 && args[1] == "--warm" ? int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture) : 20;
bool png = args.Contains("--png");
var result = new ProbeResult { File = Path.GetFileNameWithoutExtension(file), StartupMs = startupMs };
try {
    string source = File.ReadAllText(file);
    Engine engine = Engine.All[0];
    result.Engine = engine.Name;
    long t0 = Stopwatch.GetTimestamp();
    if (png) {
        PngOutput image = engine.RenderPng(source);
        result.FirstMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        result.StartToFirstMs = (DateTime.Now - process.StartTime).TotalMilliseconds;
        (result.OutputLength, result.PngBytes, result.Width, result.Height) = (image.Png.Length, image.Png.Length, image.Width, image.Height);
    }
    else {
        RenderOutput output = engine.Render(source);
        result.FirstMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        result.StartToFirstMs = (DateTime.Now - process.StartTime).TotalMilliseconds;
        result.OutputLength = output.Svg?.Length ?? output.Pixels;
    }
    var times = new double[warm];
    long allocated = 0;
    for (int i = 0; i < warm; i++) {
        long before = GC.GetAllocatedBytesForCurrentThread();
        long t = Stopwatch.GetTimestamp();
        GC.KeepAlive(png ? engine.RenderPng(source) : engine.Render(source));
        times[i] = Stopwatch.GetElapsedTime(t).TotalMicroseconds;
        allocated += GC.GetAllocatedBytesForCurrentThread() - before;
    }
    Array.Sort(times);
    if (warm > 0) {
        result.WarmMedianUs = times[warm / 2];
        result.WarmMinUs = times[0];
        result.AllocPerOp = allocated / warm;
    }
    result.WarmN = warm;
    result.Ok = true;
}
catch (Exception ex) {
    result.Error = ex.GetType().Name + ": " + (ex.Message.Length > 300 ? ex.Message[..300] : ex.Message);
}
process.Refresh();
result.PeakWorkingSet = process.PeakWorkingSet64;
Console.WriteLine(JsonSerializer.Serialize(result, ProbeJson.Default.ProbeResult));
return result.Ok ? 0 : 1;

public sealed class ProbeResult {
    public string File { get; set; } = "";
    public string Engine { get; set; } = "";
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public double StartupMs { get; set; }
    public double FirstMs { get; set; }
    public double StartToFirstMs { get; set; }
    public double WarmMedianUs { get; set; }
    public double WarmMinUs { get; set; }
    public int WarmN { get; set; }
    public long AllocPerOp { get; set; }
    public long PeakWorkingSet { get; set; }
    public long OutputLength { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public long PngBytes { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Width { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Height { get; set; }
}

[JsonSerializable(typeof(ProbeResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal sealed partial class ProbeJson : JsonSerializerContext;
