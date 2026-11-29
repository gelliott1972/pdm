// Pulse (Grant, 29 Nov): a one-page overview of every work stream, written by apex-admin's /pulse skill into
// <data>\pulse\pulse.html (and pulse.json). The Desk shows it on its Pulse tab and runs the skill headless: on "Get
// update", and every 30 minutes while someone has had a Desk page open lately, if settings pulse.auto is on (off unless
// Admin turns it on). One run at a time; each run is logged to pulse\runs.log. A failed run leaves the last page.
using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Desk;

public sealed class Pulse(Store store, Settings settings)
{
    public string Folder => Path.Combine(store.Root, "pulse");
    public string PagePath => Path.Combine(Folder, "pulse.html");
    readonly object gate = new();
    Process? running;
    DateTime? startedAt;
    JsonObject? lastRun;
    DateTime lastSeen = DateTime.MinValue; // a Desk page asked for the state
    Timer? timer;

    // The tools the headless run may use (Admin, 29 Nov): reads in C:\code only, git log in the two repos, writes only in
    // the pulse folder; secrets folders denied outright (a Read deny also covers Glob and Grep). No bypass flags.
    public static readonly string[] Args = ["-p", "/pulse", "--model", "sonnet",
        "--allowedTools", "Read(C:/code/**),Glob,Grep,Bash(git -C C:/code/pdm log:*),Bash(git -C C:/code/apex log:*),Bash(git -C C:/code/wireframe log:*),Bash(git log:*),Read(C:/PDM-work/sestp/runs/**/*.txt),Read(C:/PDM-work/sestp/runs/**/*.md),Bash(python C:/code/apex/.claude/skills/pulse/render.py),Bash(python C:\\code\\apex\\.claude\\skills\\pulse\\render.py),Edit(C:/code/pdm/desk/pulse/**)",
        "--disallowedTools", "Read(~/.aws/**),Read(~/.ssh/**),Read(~/.claude/**),Read(~/.config/**)"];

    public void Seen() => lastSeen = DateTime.UtcNow;

    public void StartTimer()
    {
        if (!settings.PulseAuto) return;
        var every = TimeSpan.FromMinutes(Math.Clamp(settings.PulseEveryMinutes, 10, 240));
        timer = new Timer(_ =>
        {
            // Only while someone is looking: a Desk page has asked for the state in the last 30 minutes.
            if (DateTime.UtcNow - lastSeen < TimeSpan.FromMinutes(30)) Run("timer");
        }, null, every, every);
    }

    public JsonObject State()
    {
        var o = new JsonObject();
        DateTime? gen = null;
        try
        {
            var j = store.Read(Path.Combine(Folder, "pulse.json"), out _);
            if (DateTime.TryParse((string?)j?["generatedAt"], null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var g)) gen = g;
            o["summary"] = (string?)j?["summary"];
        }
        catch { }
        if (gen == null && File.Exists(PagePath)) gen = File.GetLastWriteTimeUtc(PagePath);
        o["page"] = File.Exists(PagePath);
        o["generatedAt"] = gen?.ToString("yyyy-MM-ddTHH:mm:ssZ");
        lock (gate)
        {
            o["running"] = running != null;
            o["startedAt"] = startedAt?.ToString("yyyy-MM-ddTHH:mm:ssZ");
            o["lastRun"] = lastRun?.DeepClone();
        }
        o["auto"] = settings.PulseAuto;
        return o;
    }

    // Starts a run unless one is going. Returns false when one already is.
    public bool Run(string why)
    {
        lock (gate)
        {
            if (running != null) return false;
            var psi = new ProcessStartInfo(settings.PulseClaude)
            {
                WorkingDirectory = settings.PulseDir, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            };
            foreach (var a in Args) psi.ArgumentList.Add(a);
            psi.Environment["PYTHONIOENCODING"] = "utf-8";
            var start = DateTime.UtcNow;
            Process p;
            try { p = Process.Start(psi)!; p.StandardInput.Close(); }
            catch (Exception ex) { Finish(start, why, -1, "", $"couldn't start Claude ({ex.GetType().Name}: {ex.Message})"); return true; }
            running = p; startedAt = start;
            _ = Task.Run(async () =>
            {
                var outText = p.StandardOutput.ReadToEndAsync();
                var errText = p.StandardError.ReadToEndAsync();
                var done = p.WaitForExitAsync();
                var code = -1; string error = "";
                if (await Task.WhenAny(done, Task.Delay(TimeSpan.FromMinutes(10))) != done)
                {
                    try { p.Kill(true); } catch { }
                    error = "stopped after 10 minutes";
                }
                else code = p.ExitCode;
                var o = await outText; var e = await errText;
                // The run's own words, for when something goes wrong (overwritten each run).
                try { File.WriteAllText(Path.Combine(Folder, "last-run.txt"), $"exit {code}{Environment.NewLine}--- stdout ---{Environment.NewLine}{o}{Environment.NewLine}--- stderr ---{Environment.NewLine}{e}"); } catch { }
                var line = (o.Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.Contains("pulse:", StringComparison.OrdinalIgnoreCase)) ?? "").Trim('`', ' ');
                if (line.Length > 200) line = line[..200];
                // Done when it exits 0 and wrote a new page; the "pulse:" line is shown when the run prints one.
                var fresh = File.Exists(PagePath) && File.GetLastWriteTimeUtc(PagePath) >= start.AddSeconds(-1);
                if (error == "" && code != 0) error = $"exit {code}: " + (e.Split('\n').Select(x => x.Trim()).LastOrDefault(x => x != "") ?? o.Split('\n').Select(x => x.Trim()).LastOrDefault(x => x != "") ?? "");
                if (error == "" && !fresh) error = @"finished without writing a new page (see pulse\last-run.txt)";
                Finish(start, why, code, line, error);
            });
            return true;
        }
    }

    void Finish(DateTime start, string why, int code, string line, string error)
    {
        var end = DateTime.UtcNow;
        var rec = new JsonObject
        {
            ["start"] = start.ToString("yyyy-MM-ddTHH:mm:ssZ"), ["end"] = end.ToString("yyyy-MM-ddTHH:mm:ssZ"), ["why"] = why,
            ["exit"] = code, ["line"] = line, ["error"] = error == "" ? null : (error.Length > 300 ? error[..300] : error),
        };
        lock (gate) { running = null; startedAt = null; lastRun = rec; }
        try
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, "runs.log"), $"{rec["start"]}\t{rec["end"]}\t{why}\texit {code}\t{line}\t{error}{Environment.NewLine}");
        }
        catch { }
    }
}
