// exec --runs N [--discard K] [--timeout S] [--stdin FILE] -- program args...
// Runs a process N times (after K discarded launches, which absorb first-launch scanning and disk cache misses) and
// prints a JSON object: wall milliseconds per run (process creation to exit, so process start-up is included), the
// peak working set and peak commit of each run from GetProcessMemoryInfo on the exited process handle, exit codes and
// the last run's stdout length. Used for native CLIs (merman, mmdr, go-mermaid), mmdc and the probe executables.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

internal static partial class Exec {
    public static int Run(string[] args) {
        int runs = 5, discard = 1;
        double timeout = 120;
        string? stdin = null;
        int i = 0;
        for (; i < args.Length && args[i] != "--"; i++) {
            switch (args[i]) {
                case "--runs":
                    runs = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case "--discard":
                    discard = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case "--timeout":
                    timeout = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case "--stdin":
                    stdin = args[++i];
                    break;
            }
        }
        string[] command = args[(i + 1)..];
        var wall = new List<double>();
        var peak = new List<long>();
        var commit = new List<long>();
        var codes = new List<int>();
        string stdout = "", stderr = "";
        for (int run = 0; run < discard + runs; run++) {
            var info = new ProcessStartInfo(Path.GetFullPath(command[0])) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = stdin is not null, UseShellExecute = false };
            foreach (string a in command[1..])
                info.ArgumentList.Add(a);
            long t0 = Stopwatch.GetTimestamp();
            using var process = Process.Start(info)!;
            var outTask = process.StandardOutput.ReadToEndAsync();
            var errTask = process.StandardError.ReadToEndAsync();
            if (stdin is not null) {
                process.StandardInput.Write(File.ReadAllText(stdin));
                process.StandardInput.Close();
            }
            if (!process.WaitForExit(TimeSpan.FromSeconds(timeout))) {
                process.Kill(true);
                Console.WriteLine(JsonSerializer.Serialize(new { ok = false, error = $"timeout after {timeout} s", command = string.Join(' ', command) }));
                return 1;
            }
            double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            stdout = outTask.Result;
            stderr = errTask.Result;
            var counters = new ProcessMemoryCounters { Size = (uint)Marshal.SizeOf<ProcessMemoryCounters>() };
            GetProcessMemoryInfo(process.Handle, out counters, counters.Size);
            if (run < discard)
                continue;
            wall.Add(ms);
            peak.Add((long)counters.PeakWorkingSetSize);
            commit.Add((long)counters.PeakPagefileUsage);
            codes.Add(process.ExitCode);
        }
        Console.WriteLine(JsonSerializer.Serialize(new {
            ok = codes.All(c => c == 0),
            wallMs = wall,
            peakWorkingSet = peak,
            peakCommit = commit,
            exitCodes = codes,
            stdoutLength = stdout.Length,
            stdoutTail = stdout.Length > 400 ? stdout[^400..] : stdout,
            stderr = stderr.Length > 400 ? stderr[..400] : stderr,
        }));
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCounters {
        public uint Size, PageFaultCount;
        public nuint PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage, QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage;
    }

    [LibraryImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessMemoryInfo(IntPtr process, out ProcessMemoryCounters counters, uint size);
}
