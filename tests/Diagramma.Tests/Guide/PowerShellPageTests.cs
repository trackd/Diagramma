using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Diagramma.Editor;

namespace Diagramma.Tests.Guide;

/// <summary>docs/guide/powershell-library.md, and the PowerShell of editor.md and charts.md (the module's own tests run powershell.md): a page's blocks run in a PowerShell process of their own, one after the other, and print what the page shows.</summary>
public sealed partial class PowerShellPageTests {
    [GeneratedRegex(@"^```(?<language>powershell|text)\n(?<code>.*?)^```\n", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Block();

    /// <summary>A test that is skipped where no PowerShell can load a library for .NET 10.</summary>
    private sealed class PowerShellFactAttribute : FactAttribute {
        private static readonly string? s_reason = Run("-NoProfile", "-Command", "[Environment]::Version.Major") is not { } version ? "PowerShell (pwsh) is not installed"
            : int.Parse(version, System.Globalization.CultureInfo.InvariantCulture) < 10 ? "This PowerShell runs on a .NET older than 10" : null;

        public PowerShellFactAttribute() {
            Skip = s_reason;
        }
    }

    [PowerShellFact]
    public void EveryBlock_RunsAndPrintsWhatThePageShows() {
        string powershell = Code("powershell-library.md", "powershell", out string shown);
        string folder = Directory.CreateTempSubdirectory("diagramma-guide-").FullName;
        try {
            Assert.Equal(Lines(shown), Lines(RunIn(folder, powershell)));
            Assert.StartsWith("<svg", File.ReadAllText(Path.Combine(folder, "diagram.svg")));
            Assert.StartsWith("<svg", File.ReadAllText(Path.Combine(folder, "orders.svg")));
            Assert.Contains("#ffd8a8", File.ReadAllText(Path.Combine(folder, "orange.svg")), StringComparison.OrdinalIgnoreCase);
            byte[] picture = File.ReadAllBytes(Path.Combine(folder, "diagram.png")), large = File.ReadAllBytes(Path.Combine(folder, "large.png"));
            Assert.Equal("PNG"u8.ToArray(), picture[1..4]);
            // The width, in the header of a PNG.
            Assert.Equal(2 * System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(picture.AsSpan(16)), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(large.AsSpan(16)));
        }
        finally {
            Directory.Delete(folder, recursive: true);
        }
    }

    [PowerShellFact]
    public void TheEditorPage_RunsAndPrintsWhatItShows() {
        string powershell = Code("editor.md", "powershell", out string shown);
        string folder = Directory.CreateTempSubdirectory("diagramma-guide-").FullName;
        try {
            Assert.Equal(Lines(shown), Lines(RunIn(folder, powershell)));
        }
        finally {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The PowerShell of charts.md, after what powershell-library.md says loads the library.</summary>
    [PowerShellFact]
    public void TheChartsPage_RunsInPowerShell() {
        string powershell = Code("charts.md", "powershell", out string shown);
        string folder = Directory.CreateTempSubdirectory("diagramma-guide-").FullName;
        try {
            Assert.Equal(Lines(shown), Lines(RunIn(folder, $"Add-Type -Path ./Diagramma.dll\n{powershell}")));
            string memory = File.ReadAllText(Path.Combine(folder, "memory.svg"));
            Assert.All(["Memory", "pwsh", "code", "800 MB"], text => Assert.Contains(text, memory, StringComparison.Ordinal));
            Assert.Equal("PNG"u8.ToArray(), File.ReadAllBytes(Path.Combine(folder, "pie.png"))[1..4]);
            Assert.Contains("width=\"640\"", File.ReadAllText(Path.Combine(folder, "visits.svg")), StringComparison.Ordinal);
        }
        finally {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A page's blocks in this language as one script, and all that the page shows after them.</summary>
    private static string Code(string page, string language, out string shown) {
        MatchCollection blocks = Block().Matches(GuidePageTests.Page(page));
        // Text before the first PowerShell block is of something else.
        int first = blocks.First(block => block.Groups["language"].Value == language).Index;
        shown = string.Concat(blocks.Where(block => block.Index > first && block.Groups["language"].Value == "text").Select(static block => block.Groups["code"].Value));
        return string.Concat(blocks.Where(block => block.Groups["language"].Value == language).Select(static block => block.Groups["code"].Value));
    }

    private static string RunIn(string folder, string code) {
        foreach (string library in new[] { typeof(MermaidDiagram).Assembly.Location, typeof(DiagramEditor).Assembly.Location })
            File.Copy(library, Path.Combine(folder, Path.GetFileName(library)));
        string script = Path.Combine(folder, "page.ps1");
        File.WriteAllText(script, $"$ErrorActionPreference = 'Stop'\n[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)\nSet-Location -LiteralPath $PSScriptRoot\n{code}", new UTF8Encoding(true));
        return Run("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script)!;
    }

    private static string[] Lines(string text) => [.. text.ReplaceLineEndings("\n").Split('\n').Select(static line => line.TrimEnd()).Where(static line => line.Length > 0)];

    /// <summary>What pwsh prints, or null where there is none; its errors fail the test.</summary>
    private static string? Run(params string[] arguments) {
        var start = new ProcessStartInfo("pwsh", arguments) { RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, UseShellExecute = false };
        Process? process;
        try {
            process = Process.Start(start);
        }
        catch (System.ComponentModel.Win32Exception) {
            return null;
        }
        using (process) {
            Task<string> error = process!.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0 && string.IsNullOrWhiteSpace(error.Result), $"pwsh ended with {process.ExitCode}: {error.Result}\n{output}");
            return output;
        }
    }
}
