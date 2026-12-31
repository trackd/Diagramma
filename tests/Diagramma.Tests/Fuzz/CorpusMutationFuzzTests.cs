using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml;
using Diagramma.Tests.Mermaid.Limits;

namespace Diagramma.Tests.Fuzz;

/// <summary>
/// The in-process corpus-mutation fuzzer of docs/internal/security.md. It mutates seeds from
/// the Mermaid 13 corpora with 1-4 edits and runs each result through parse, cells, arrange, SVG and PNG on a thread of its own, with
/// the oracles of the audit: no exception, no hang over 10 s, no allocation over 512 MB, well-formed SVG with no script, style,
/// foreignObject, event handler or unchecked href, and no terminal control in the cells. A source with an image in it
/// (<c>&lt;img</c> or <c>![</c>) is arranged a second time with <see cref="PixelLayoutOptions.ImageLabels"/> on and a resolver that
/// fails the case when a label image's URL that <c>SvgLinks.CheckImage</c> refuses reaches it; the SVG's <c>&lt;image&gt;</c> hrefs
/// must pass that check too. One mutation in six inserts an image node aimed at the check: <c>data:</c>, <c>//host</c>,
/// <c>\host</c>, scripts and their encoded forms.
/// </summary>
/// <remarks>
/// By default it runs a seeded batch of <see cref="DefaultCases"/> cases, a second or two of the suite. Set <c>DIAGRAMMA_FUZZ_SECONDS</c>
/// for a time-boxed campaign (run alone: <c>dotnet test --filter Category=Fuzz</c>), <c>DIAGRAMMA_FUZZ_SEED</c> for its seed,
/// <c>DIAGRAMMA_FUZZ_WORKERS</c> for parallel workers and <c>DIAGRAMMA_FUZZ_OUT</c> for a directory that receives stats.json and one
/// minimised repro per distinct failure. <c>--filter Category!=Fuzz</c> leaves it out.
/// </remarks>
[Trait("Category", "Fuzz")]
[Collection(HostileInput.Name)]
public sealed class CorpusMutationFuzzTests {
    private const int DefaultCases = 300;
    private static readonly TimeSpan Hang = TimeSpan.FromSeconds(10);
    private const long AllocationSpike = 512L * 1024 * 1024;

    private static readonly string[] Dictionary = [
        "\"", "[", "]", "(", ")", "{", "}", "|", ":", ";", "%%{init: {\"a\":1}}%%", "---", "end", "note", "subgraph", "@{", "}", "\\", "`",
        "**", "<b>", "&#27;", "#quot;", "#27;", "&Tab;", "-->", "click A href \"javascript:x\"", "$$", "1e308", "-1", "0", "99999999999",
        "\u202E", "\uD800", "\0", "\t", "\n", "\r\n", " ", "accTitle: x\n", "accDescr {", "direction TB\n", "style A fill:#f00", "classDef c x",
        "\u009B", "\u001B[31m", "\u2028", "1e7", "NaN", "Infinity", "\"\"", "''", "::", ":::", "%%", "\n---\nconfig:\n  a: 1\n---\n",
    ];

    /// <summary>
    /// Image URLs for the image mutation: allowed ones, and refused ones in the forms <c>checkImageUrl</c> must see through
    /// (other data types, protocol-relative and UNC hosts, scripts, entity, percent and Mermaid encodings, hidden characters).
    /// </summary>
    private static readonly string[] ImageUrls = [
        "https://example.com/a.png", "a.png", "./a/b.png", "data:image/png;base64,iVBORw0KGgo=", "data:image/gif,x", "data:image/webp;base64,UklG",
        "data:image/svg+xml,<svg onload=alert(1)>", "data:image/svg+xml;base64,PHN2Zz4=", "data:text/html,x", "DATA:IMAGE/PNG;BASE64,", "data&colon;image/png,x",
        "//evil.example/x.png", "///evil.example/x.png", "\\\\evil\\share\\x.png", "/\\evil/x.png", "\\/evil/x.png", "%2F%2Fevil/x.png", "&#47;&#47;evil/x.png",
        "%5C%5Cevil/x.png", "#47;#47;evil/x.png", "javascript:alert(1)", " JaVaScRiPt:x", "&#106;avascript:x", "&#x6A;avascript:x", "java%0ascript:x",
        "%6Aavascript:x", "java#115;cript:x", "java&Tab;script:x", "java\u200Bscript:x", "\u00A0javascript:x", "vbscript:x", "file:///etc/passwd",
        "http://169.254.169.254/x", "mailto:a@b.c", "<x.png>", "x.png?a=<b>", "",
    ];

    /// <summary>The seeds: every source of the Mermaid 13 corpora, the ASCII goldens, the hostile repros and the inputs of the published advisories.</summary>
    private static readonly Lazy<string[]> Seeds = new(LoadSeeds);

    [Fact]
    public void MutatedCorpus_HoldsEveryOracle() {
        int seconds = Environment.GetEnvironmentVariable("DIAGRAMMA_FUZZ_SECONDS") is { } text && int.TryParse(text, out int value) ? value : 0;
        int seed = Environment.GetEnvironmentVariable("DIAGRAMMA_FUZZ_SEED") is { } seedText && int.TryParse(seedText, out int s) ? s : 1;
        int workers = Environment.GetEnvironmentVariable("DIAGRAMMA_FUZZ_WORKERS") is { } workerText && int.TryParse(workerText, out int w) ? Math.Max(1, w) : 1;
        string? output = Environment.GetEnvironmentVariable("DIAGRAMMA_FUZZ_OUT");
        Campaign campaign = Run(seed, seconds > 0 ? TimeSpan.FromSeconds(seconds) : null, seconds > 0 ? int.MaxValue : DefaultCases, workers);
        if (output is not null)
            campaign.Write(output);
        Assert.True(campaign.FailureCount == 0, campaign.Summary());
    }

    /// <summary>
    /// The image mutation's URLs, each in an <c>&lt;img&gt;</c> and a markdown image: no URL the image check refuses reaches the
    /// resolver. From an <c>&lt;img&gt;</c>, a URL the check refuses is not asked for at all, and one it keeps is asked for as the check
    /// writes it. A markdown destination is read first (<c>\\evil</c> is the escaped <c>\evil</c>, a path on the same host).
    /// </summary>
    [Fact]
    public void ImageUrls_ReachTheResolverOnlyWhenTheImageCheckKeepsThem() {
        foreach (string url in ImageUrls) {
            string? kept = SvgLinks.CheckImage(url.Trim(), relativeOnly: false);
            foreach (string label in (ReadOnlySpan<string>)[$"<img src='{url}'>", $"`![a](<{url}>)`"]) {
                bool tag = label[0] == '<';
                using var context = new MermaidParserContext();
                var resolver = new CheckingResolver();
                OrNull.Arrange(context.ParseReused($"flowchart LR\nI[\"{label}\"]"), new PixelLayoutOptions { ImageLabels = true, ImageResolver = resolver });
                Assert.Null(resolver.Refused);
                if (tag && kept is null)
                    Assert.Empty(resolver.Asked);
                else if (tag && !url.Contains('<'))
                    Assert.Equal([kept!], resolver.Asked);
            }
        }
    }

    private static string[] LoadSeeds() {
        var seeds = new List<string>();
        string fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        foreach (string file in new[] { "Conformance/mermaid13-corpus.json", "Conformance/mermaid13-docs-corpus.json" }) {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixtures, file)));
            foreach (JsonElement item in json.RootElement.GetProperty("cases").EnumerateArray()) {
                if (item.TryGetProperty("source", out JsonElement source) && source.GetString() is { Length: > 0 } text)
                    seeds.Add(text);
            }
        }
        foreach (string file in Directory.GetFiles(Path.Combine(fixtures, "Conformance"), "mermaid-ascii-*-goldens.json"))
            CollectSources(JsonDocument.Parse(File.ReadAllText(file)).RootElement, seeds);
        string repros = Path.Combine(fixtures, "Fuzz");
        if (Directory.Exists(repros)) {
            foreach (string file in Directory.GetFiles(repros, "*.mmd"))
                seeds.Add(File.ReadAllText(file));
        }

        foreach (object[] advisory in Imaging.Security.AdvisoryTests.Injections)
            seeds.Add((string)advisory[1]);
        return [.. seeds];
    }

    private static void CollectSources(JsonElement element, List<string> seeds) {
        switch (element.ValueKind) {
            case JsonValueKind.Object:
                foreach (JsonProperty property in element.EnumerateObject()) {
                    if (property.Value.ValueKind == JsonValueKind.String && property.Name is "source" or "input" or "mermaid")
                        seeds.Add(property.Value.GetString()!);
                    else
                        CollectSources(property.Value, seeds);
                }
                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                    CollectSources(item, seeds);
                break;
        }
    }

    internal static string Mutate(Random random, string seed) {
        var text = new StringBuilder(seed);
        int edits = random.Next(1, 5);
        for (int edit = 0; edit < edits; edit++) {
            int at = text.Length == 0 ? 0 : random.Next(text.Length + 1);
            switch (random.Next(6)) {
                case 0:
                    text.Insert(at, Dictionary[random.Next(Dictionary.Length)]);
                    break;
                case 1:
                    if (at < text.Length)
                        text.Remove(at, Math.Min(random.Next(1, 9), text.Length - at));
                    break;
                case 2:
                    if (at < text.Length) {
                        int length = Math.Min(random.Next(1, 41), text.Length - at);
                        text.Insert(at, text.ToString(at, length));
                    }
                    break;
                case 3:
                    if (at < text.Length)
                        text[at] = (char)random.Next(0x20, 0x7F);
                    break;
                case 4:
                    text.Length = at;
                    break;
                default:
                    text.Insert(at, ImageNode(random));
                    break;
            }
        }
        return text.ToString();
    }

    /// <summary>A node whose label holds an image: an <c>&lt;img&gt;</c> with any of its attributes, or a markdown image.</summary>
    private static string ImageNode(Random random) {
        string url = ImageUrls[random.Next(ImageUrls.Length)];
        string quote = random.Next(3) == 0 ? "\"" : "'";
        string image = random.Next(3) switch {
            0 => $"![alt {random.Next(9)}]({url}{(random.Next(2) == 0 ? " 't'" : "")})",
            1 => $"<img src={quote}{url}{quote}{(random.Next(2) == 0 ? " width='40' height='30'" : " width='4001' height='1e9'")} alt='a' title='t'{(random.Next(2) == 0 ? "/" : "")}>",
            _ => $"<IMG alt={quote}{url}{quote} SRC={url}>",
        };
        return random.Next(3) switch {
            0 => $"\nI[\"`{image}`\"]\n",
            1 => $"\nI[\"{image} x\"]\n",
            _ => image,
        };
    }

    private static Campaign Run(int seed, TimeSpan? budget, int cases, int workers) {
        string[] seeds = Seeds.Value;
        var campaign = new Campaign(seed, seeds.Length);
        var clock = Stopwatch.StartNew();
        int next = -1;
        var threads = new Thread[workers];
        for (int worker = 0; worker < workers; worker++) {
            threads[worker] = new Thread(() => {
                while (true) {
                    int index = Interlocked.Increment(ref next);
                    if (index >= cases || (budget is { } limit && clock.Elapsed > limit) || campaign.Hangs >= 8)
                        return;
                    // Each case is fixed by the seed and its index, whatever the worker and the timing.
                    var random = new Random(HashCode.Combine(seed, index));
                    string source = Mutate(random, seeds[random.Next(seeds.Length)]);
                    campaign.Record(source, Check(source));
                }
            }, 4 * 1024 * 1024) { IsBackground = true };
            threads[worker].Start();
        }
        foreach (Thread thread in threads)
            thread.Join();
        campaign.Elapsed = clock.Elapsed;
        return campaign;
    }

    /// <summary>One case on a thread of its own with a 1.5 MB stack: null when every oracle holds, else what failed.</summary>
    internal static Outcome? Check(string source) {
        Outcome? outcome = null;
        var thread = new Thread(() => {
            long before = GC.GetAllocatedBytesForCurrentThread();
            var clock = Stopwatch.StartNew();
            try {
                string? problem = Stages(source);
                if (problem is not null)
                    outcome = new Outcome("Oracle", problem, "");
            }
            catch (Exception exception) {
                outcome = new Outcome(exception.GetType().Name, exception.Message, FirstFrame(exception));
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            if (outcome is null && allocated > AllocationSpike)
                outcome = new Outcome("AllocationSpike", $"{allocated / (1024 * 1024)} MB", "");
            if (outcome is null && clock.Elapsed > Hang)
                outcome = new Outcome("Slow", $"{clock.Elapsed.TotalSeconds:0.0} s", "");
        }, 1536 * 1024) { IsBackground = true };
        thread.Start();
        if (!thread.Join(Hang))
            return new Outcome("Hang", $"over {Hang.TotalSeconds} s", "");
        return outcome;
    }

    /// <summary>C0 but line feed, DEL and C1: what a terminal could act on.</summary>
    private static readonly System.Buffers.SearchValues<char> TerminalControls = System.Buffers.SearchValues.Create(
        string.Concat(Enumerable.Range(0, 0xA0).Where(static c => c is (< 0x20 and not 0x0A) or >= 0x7F).Select(static c => (char)c)));

    private static string? Stages(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        if (OrNull.ArrangeText(document) is { } cells && cells.ToText().AsSpan().IndexOfAny(TerminalControls) is var c0 and >= 0)
            return $"cell control U+{(int)cells.ToText()[c0]:X4}";
        if (OrNull.Arrange(document, new PixelLayoutOptions { DataAst = true }) is { } scene && Draw(scene) is { } problem)
            return problem;
        if (!HasImage(source))
            return null;
        // Image labels on: the resolver sees each label image's URL, which must be one the image check keeps.
        var resolver = new CheckingResolver();
        if (OrNull.Arrange(document, new PixelLayoutOptions { DataAst = true, ImageLabels = true, ImageResolver = resolver }) is { } images
            && Draw(images) is { } imageProblem) {
            return imageProblem;
        }

        return resolver.Refused is { } refused ? $"refused image URL reached the resolver: {refused}" : null;
    }

    /// <summary>Whether <paramref name="source"/> may hold an image for <see cref="PixelLayoutOptions.ImageLabels"/>.</summary>
    internal static bool HasImage(string source) =>
        source.Contains("<img", StringComparison.OrdinalIgnoreCase) || source.Contains("![", StringComparison.Ordinal);

    /// <summary>
    /// A host's image lookup that answers a 1-pixel image for every other URL, and keeps the first label image URL (asked for with
    /// an empty span) that <c>SvgLinks.CheckImage</c> would refuse or change. Flowchart image metadata comes with its span and is
    /// passed as written (audit finding 12).
    /// </summary>
    internal sealed class CheckingResolver : IDiagramImageResolver {
        private static readonly byte[] s_pixel = [0x20, 0x40, 0x80, 0xFF];
        private int _count;
        public string? Refused { get; private set; }
        public List<string> Asked { get; } = [];

        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
            image = default;
            if (span.Length == 0) {
                string url = reference.ToString();
                Asked.Add(url);
                if (Refused is null && SvgLinks.CheckImage(url, relativeOnly: false) != url)
                    Refused = url;
            }
            if (_count++ % 2 != 0)
                return false;
            image = new GeometryImage(1, 1, s_pixel);
            return true;
        }
    }

    private static string? Draw(PixelScene scene) {
        var renderer = new ImageRenderer();
        var options = new ImageOptions { Svg = new SvgOptions { CssVariables = true, IdPrefix = "x\"><script>" } };
        string svg = renderer.RenderSvg(scene, options);
        // Well-formed, and no element or attribute a browser runs: the names are read as XML, so escaped text cannot match.
        using (var reader = XmlReader.Create(new StringReader(svg), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit })) {
            while (reader.Read()) {
                if (reader.NodeType != XmlNodeType.Element)
                    continue;
                if (reader.LocalName is "script" or "foreignObject" or "style" or "iframe" or "object" or "embed")
                    return $"unsafe element {reader.LocalName}";
                bool image = reader.LocalName == "image";
                while (reader.MoveToNextAttribute()) {
                    if (reader.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase))
                        return $"unsafe attribute {reader.LocalName}";
                    // Every href passes its check again: an image's the image check, any other the link check. The value is
                    // read as XML, so its entities are decoded.
                    if (reader.LocalName == "href" && !reader.Value.StartsWith("data:image/png;base64,", StringComparison.Ordinal)
                        && (image ? SvgLinks.CheckImage(reader.Value, relativeOnly: false) : SvgLinks.Check(reader.Value, relativeOnly: false)) is null) {
                        return $"unchecked {(image ? "image " : "")}href {reader.Value}";
                    }
                }
            }
        }
        (int width, int height) = scene.GetSize(options.Raster);
        if ((long)width * height <= 4_194_304)
            _ = renderer.RenderPng(scene, options);
        return null;
    }

    private static string FirstFrame(Exception exception) {
        foreach (StackFrame frame in new StackTrace(exception, false).GetFrames()) {
            if (frame.GetMethod() is { DeclaringType.Namespace: { } space } method && space.StartsWith("Diagramma", StringComparison.Ordinal)
                && !space.StartsWith("Diagramma.Tests", StringComparison.Ordinal)) {
                return $"{method.DeclaringType!.FullName}.{method.Name}";
            }
        }

        return "";
    }

    internal sealed record Outcome(string Kind, string Message, string Frame) {
        public string Key => $"{Kind} at {Frame}";
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private sealed class Campaign(int seed, int seeds) {
        private readonly Lock _gate = new();
        private readonly Dictionary<string, (Outcome Outcome, string Source, int Count)> _failures = [];
        private long _cases;
        private long _imageCases;
        public int Hangs;
        public TimeSpan Elapsed { get; set; }

        public int FailureCount => _failures.Count;

        public void Record(string source, Outcome? outcome) {
            Interlocked.Increment(ref _cases);
            if (HasImage(source))
                Interlocked.Increment(ref _imageCases);
            if (outcome is null)
                return;
            if (outcome.Kind == "Hang")
                Interlocked.Increment(ref Hangs);
            lock (_gate) {
                _failures[outcome.Key] = _failures.TryGetValue(outcome.Key, out (Outcome Outcome, string Source, int Count) known)
                    ? known with { Count = known.Count + 1, Source = source.Length < known.Source.Length ? source : known.Source }
                    : (outcome, source, 1);
            }
        }

        public string Summary() {
            var text = new StringBuilder($"{_cases} cases ({_imageCases} with images) in {Elapsed.TotalSeconds:0} s, seed {seed}, {seeds} seeds, {_failures.Count} distinct failures");
            foreach ((string? key, (Outcome Outcome, string Source, int Count) failure) in _failures)
                text.Append(CultureInfo.InvariantCulture, $"\n{key} x{failure.Count}: {failure.Outcome.Message}\n  {JsonSerializer.Serialize(failure.Source)}");
            return text.ToString();
        }

        public void Write(string directory) {
            Directory.CreateDirectory(directory);
            var found = new List<object>();
            int number = 0;
            foreach ((string? key, (Outcome Outcome, string Source, int Count) failure) in _failures) {
                // Hangs and allocation spikes are not minimised: each try would cost the full deadline.
                string minimal = failure.Outcome.Kind is "Hang" or "Slow" or "AllocationSpike" ? failure.Source : Minimise(failure.Source, key);
                string name = $"repro-{++number:00}.mmd";
                File.WriteAllText(Path.Combine(directory, name), minimal);
                found.Add(new { key, failure.Outcome.Kind, failure.Outcome.Message, failure.Count, repro = name, source = minimal });
            }
            File.WriteAllText(Path.Combine(directory, "stats.json"), JsonSerializer.Serialize(new {
                seed,
                seeds,
                cases = _cases,
                imageCases = _imageCases,
                seconds = Math.Round(Elapsed.TotalSeconds),
                perSecond = Math.Round(_cases / Math.Max(1, Elapsed.TotalSeconds)),
                failures = found,
            }, Indented));
        }
    }

    /// <summary>Delta debugging: drops ever smaller chunks while the same failure (kind and first frame) remains.</summary>
    internal static string Minimise(string source, string key) {
        for (int chunk = Math.Max(1, source.Length / 2); chunk >= 1; chunk /= 2) {
            for (int at = 0; at < source.Length;) {
                string shorter = source.Remove(at, Math.Min(chunk, source.Length - at));
                if (Check(shorter)?.Key == key)
                    source = shorter;
                else
                    at += chunk;
            }
        }
        return source;
    }
}
