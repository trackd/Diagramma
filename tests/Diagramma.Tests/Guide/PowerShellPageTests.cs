using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Diagramma.Tests.Guide;

/// <summary>docs/guide/powershell.md: its blocks run in a PowerShell process of their own, one after the other, and print what the page shows.</summary>
public sealed partial class PowerShellPageTests {
    [GeneratedRegex(@"^```(?<language>powershell|text)\n(?<code>.*?)^```\n", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Block();

    /// <summary>A test that is skipped where no PowerShell can load a library for .NET 10.</summary>
    private sealed class PowerShellFactAttribute : FactAttribute {
        private static readonly string? s_reason = Run("-NoProfile", "-Command", "[Environment]::Version.Major") is not { } version ? "PowerShell (pwsh) is not installed"
            : int.Parse(version, System.Globalization.CultureInfo.InvariantCulture) < 10 ? "This PowerShell runs on a .NET older than 10" : null;

        public PowerShellFactAttribute() => Skip = s_reason;
    }

    [PowerShellFact]
    public void EveryBlock_RunsAndPrintsWhatThePageShows() {
        MatchCollection blocks = Block().Matches(GuidePageTests.Page("powershell.md"));
        string Of(string language) => string.Concat(blocks.Where(block => block.Groups["language"].Value == language).Select(static block => block.Groups["code"].Value));
        string folder = Directory.CreateTempSubdirectory("diagramma-guide-").FullName;
        try {
            File.Copy(typeof(MermaidDiagram).Assembly.Location, Path.Combine(folder, "Diagramma.dll"));
            string script = Path.Combine(folder, "page.ps1");
            File.WriteAllText(script, $"$ErrorActionPreference = 'Stop'\n[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)\nSet-Location -LiteralPath $PSScriptRoot\n{Of("powershell")}", new UTF8Encoding(true));
            Assert.Equal(Lines(Of("text")), Lines(Run("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script)!));
            Assert.StartsWith("<svg", File.ReadAllText(Path.Combine(folder, "diagram.svg")));
            Assert.StartsWith("<svg", File.ReadAllText(Path.Combine(folder, "orders.svg")));
            Assert.Contains("#ffd8a8", File.ReadAllText(Path.Combine(folder, "orange.svg")), StringComparison.OrdinalIgnoreCase);
            byte[] picture = File.ReadAllBytes(Path.Combine(folder, "diagram.png")), large = File.ReadAllBytes(Path.Combine(folder, "large.png"));
            Assert.Equal("PNG"u8.ToArray(), picture[1..4]);
            // The width, in the header of a PNG.
            Assert.Equal(2 * System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(picture.AsSpan(16)), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(large.AsSpan(16)));
        } finally {
            Directory.Delete(folder, recursive: true);
        }

        static string[] Lines(string text) => [.. text.ReplaceLineEndings("\n").Split('\n').Select(static line => line.TrimEnd()).Where(static line => line.Length > 0)];
    }

    /// <summary>What pwsh prints, or null where there is none; its errors fail the test.</summary>
    private static string? Run(params string[] arguments) {
        var start = new ProcessStartInfo("pwsh", arguments) { RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, UseShellExecute = false };
        Process? process;
        try {
            process = Process.Start(start);
        } catch (System.ComponentModel.Win32Exception) {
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
