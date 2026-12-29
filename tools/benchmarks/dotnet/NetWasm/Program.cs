// netwasm-<engine> <file.mmd> [N]: renders the file N times inside the WebAssembly module and prints a JSON line with
// the first-render time and the warm per-render median, measured inside the module.
using System.Diagnostics;
using Diagramma.Benchmarks;

string source = args.Length > 0 ? (args[0].Contains('\n') ? args[0] : File.ReadAllText(args[0])) : "flowchart TD\nA[Start] --> B[End]";
int n = args.Length > 1 ? int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 10;
var engine = Engine.All[0];
long t0 = Stopwatch.GetTimestamp();
var output = engine.Render(source);
double first = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
var times = new double[n];
for (int i = 0; i < n; i++) { long t = Stopwatch.GetTimestamp(); GC.KeepAlive(engine.Render(source)); times[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds; }
Array.Sort(times);
Console.WriteLine($"{{\"engine\":\"{engine.Name}\",\"firstMs\":{first:F3},\"warmMedianMs\":{(n > 0 ? times[n / 2] : 0):F3},\"n\":{n},\"outputLength\":{output.Svg?.Length ?? output.Pixels}}}");
