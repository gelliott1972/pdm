// PDM Desk: a small server on 127.0.0.1 that shows Grant the tickets and session status in C:\code\pdm\desk\
// and writes his answers back into the same files. Starting it again just opens the page.
using System.Diagnostics;
using System.Net;
using System.Text.Json.Nodes;
using Desk;

// settings.json beside the exe (or DESK_SETTINGS); PDM_DESK and PDM_DESK_PORT (for tests) override it. No file: as before.
var settings = Settings.Load();
var Port = settings.Port;
var url = $"http://127.0.0.1:{Port}/";
var root = settings.DataFolder;
var fileRoots = settings.Roots().ToArray(); // the only folders the Desk serves files from
var openPage = !args.Contains("--no-browser");

// Remote-ready, switched off (stage 2, item 8). The Desk listens on each of listenAddresses and always on 127.0.0.1
// (Start again and the start scripts use it). Fail closed: an address that isn't this PC only, while auth.mode is "none",
// or any auth mode but "none" (the only one built), and the Desk refuses to start, saying why in desk\desk-error.txt.
var listen = new List<IPAddress> { IPAddress.Loopback };
string? refuse = settings.AuthMode == "none" ? null : $"auth.mode \"{settings.AuthMode}\" isn't built; the only mode is \"none\" (this PC only)";
foreach (var a in settings.ListenAddresses)
{
    if (a.Equals("localhost", StringComparison.OrdinalIgnoreCase)) continue;
    if (!IPAddress.TryParse(a, out var ip)) { refuse ??= $"listenAddresses has \"{a}\", which isn't an IP address"; continue; }
    if (!IPAddress.IsLoopback(ip) && settings.AuthMode == "none")
        refuse ??= $"listenAddresses has {a}, which other computers could reach, and auth.mode is \"none\", so anyone reaching it could answer tickets";
    else if (!listen.Contains(ip)) listen.Add(ip);
}
var errorFile = Path.Combine(root, "desk-error.txt");
if (refuse != null)
{
    try { Directory.CreateDirectory(root); File.WriteAllText(errorFile, $"{Store.Now()} The Desk didn't start: {refuse}.{Environment.NewLine}Fix {(settings.File != null ? Path.GetFileName(settings.File) : "the settings")} beside PdmDesk.exe and start it again.{Environment.NewLine}"); } catch { }
    return 2;
}

if (await AlreadyRunning()) { if (openPage) Open(); return 0; }
try { File.Delete(errorFile); } catch { } // an old refusal no longer applies

var store = new Store(root);
store.Ensure();
var notices = new Notices(store, settings); // the owning session is told of each answer (desk\notices\<session>\)
notices.Prune();
var pulse = new Pulse(store, settings); // the Pulse tab's page and its headless runs (29 Nov)
pulse.StartTimer();
// Each PDF attachment's saved time when the Desk first saw it, for its "marked up" tag (see MarkedUp).
var attachSeenFile = Path.Combine(store.Root, "attachments-seen.json");
var attachSeen = new Dictionary<string, DateTime>();
try
{
    if (File.Exists(attachSeenFile) && JsonNode.Parse(File.ReadAllText(attachSeenFile)) is JsonObject seenJson)
        foreach (var (k, v) in seenJson)
            if (DateTime.TryParse((string?)v, null, System.Globalization.DateTimeStyles.RoundtripKind, out var when)) attachSeen[k] = when.ToUniversalTime();
}
catch { } // unreadable: start again; at worst a tag waits for the next save

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [], ContentRootPath = AppContext.BaseDirectory });
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(k => { foreach (var ip in listen) k.Listen(ip, Port); }); // 127.0.0.1 unless settings say more
var app = builder.Build();

// Every request: the Host must be one of allowedHosts (127.0.0.1/localhost), changes need the X-Desk header (another
// web site can't send that header without a preflight, which this server never allows), then Authorise. No endpoint
// does its own check.
// The endpoints that drive SOLIDWORKS or the PDM app on this PC: Authorise allows them only from this PC.
string[] LocalOnly = ["/api/pulse/run", "/api/open", "/api/sw/letthrough", "/api/sw/start", "/api/sw/step", "/api/sw/action", "/api/sw/finish", "/api/sw/pause", "/api/sw/handback"];
var allowedHosts = settings.AllowedHosts.Select(h => h.ToLowerInvariant()).ToHashSet();
app.Use(async (ctx, next) =>
{
    if (!allowedHosts.Contains(ctx.Request.Host.Host.ToLowerInvariant())) { ctx.Response.StatusCode = 403; return; }
    if (HttpMethods.IsPost(ctx.Request.Method) && ctx.Request.Headers["X-Desk"] != "1") { ctx.Response.StatusCode = 403; return; }
    var (user, refusal) = Authorise(ctx);
    if (user == null) { ctx.Response.StatusCode = 403; await ctx.Response.WriteAsJsonAsync(new { error = refusal }); return; }
    ctx.Items["user"] = user;
    ctx.Response.Headers.CacheControl = "no-store";
    try { await next(); }
    catch (Exception ex) when (!ctx.Response.HasStarted)
    {
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsJsonAsync(new { error = NoPaths($"The Desk hit an error: {ex.GetType().Name}: {ex.Message}") });
    }
});

// The one authorisation point: the user, or why not. In mode "none" (the only one built) it is settings' user
// ("grant") and nothing is refused, except that the this-PC-only actions need a connection from this PC.
(string? User, string? Refusal) Authorise(HttpContext ctx)
{
    if (settings.AuthMode != "none") return (null, "Not signed in.");
    var path = ctx.Request.Path.Value ?? "";
    if (LocalOnly.Contains(path, StringComparer.OrdinalIgnoreCase))
    {
        var from = ctx.Connection.RemoteIpAddress;
        if (from?.IsIPv4MappedToIPv6 == true) from = from.MapToIPv4();
        if (from == null || !IPAddress.IsLoopback(from)) return (null, "This only works at the Desk's own PC.");
    }
    return (settings.User, null);
}
string Who(HttpRequest req) => req.HttpContext.Items["user"] as string ?? settings.User;

// The Desk's name (settings deskName) is filled in on the server, so the page never shows the old name first.
var page = Named(ReadPage("index.html"));
var review = Named(ReadPage("review.html"));
// The pages' version: an open tab reloads itself when it changes (after an install or a settings change), so it never
// runs old code or old settings.
var pageVersion = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(page + review + settings.Text)))[..12];
string Named(string html) => html
    .Replace("{{deskNameJs}}", System.Text.Json.JsonSerializer.Serialize(settings.DeskName)) // a JS string; < > & ' escaped
    .Replace("{{deskName}}", WebUtility.HtmlEncode(settings.DeskName));
app.MapGet("/", () => Results.Content(page, "text/html; charset=utf-8"));
// The draft Review screen (Grant, 15 Nov): one draft at a time, the PDF large, Accept or Redo, then the next.
app.MapGet("/review", () => Results.Content(review, "text/html; charset=utf-8"));
// Mark-up (Grant, 28 Nov): commenting on a ticket's PDF or picture in the browser, for people away from this PC. The
// component (markup.js) is one file any portal can load; markup.html is the Desk's full-page use of it.
var markupJs = ReadPage("markup.js");
var markupPage = Named(ReadPage("markup.html"));
// Pulse: the page as the skill wrote it, for a frame with no scripts (sandbox, and a CSP that allows none), so whatever
// it contains can't act on the Desk.
app.MapGet("/pulse/page", (HttpContext ctx) =>
{
    if (!File.Exists(pulse.PagePath)) return Results.Content("<!doctype html><p style=\"font:14px sans-serif;color:#666\">No Pulse page yet. Press Get update.</p>", "text/html; charset=utf-8");
    ctx.Response.Headers["Content-Security-Policy"] = "sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:";
    ctx.Response.Headers["Cache-Control"] = "no-store";
    return Results.File(pulse.PagePath, "text/html; charset=utf-8");
});
app.MapGet("/api/pulse", () => Results.Ok(pulse.State()));
// Voice (Grant, APEX-A194, 29 Nov): a push-to-talk clip (16-bit PCM WAV from the page) becomes text on this PC with
// faster-whisper (voice.py beside the exe). One clip at a time; the model is loaded for the clip and gone after it
// (no resident process); refused while free commit memory is under 10 GB (Admin: SOLIDWORKS ran the PC out on 28 Nov).
// Nothing is sent anywhere else, and nothing is answered: the text goes into the box for Grant to check and send.
var voiceGate = new SemaphoreSlim(1, 1);
app.MapPost("/api/voice", async (HttpRequest req) =>
{
    var freeGb = FreeCommitGb();
    var needGb = double.TryParse(Environment.GetEnvironmentVariable("DESK_VOICE_MIN_GB"), out var ng) ? ng : 10; // tests only
    if (freeGb < needGb) return Fail($"Not enough free memory for voice right now ({freeGb:0.0} GB free, it needs {needGb:0}). SOLIDWORKS may be using it; try again later.");
    if (!await voiceGate.WaitAsync(0)) return Fail("Still turning the last clip into text; try again in a moment.");
    var wav = Path.Combine(Path.GetTempPath(), $"desk-voice-{Guid.NewGuid():N}.wav");
    try
    {
        using (var f = File.Create(wav))
        {
            await req.Body.CopyToAsync(f);
            if (f.Length < 1000) return Fail("That clip was empty; hold the button while you talk.");
            if (f.Length > 8_000_000) return Fail("That clip was too long (about 4 minutes at most).");
        }
        var psi = new System.Diagnostics.ProcessStartInfo("python") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("-I"); psi.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "voice.py")); psi.ArgumentList.Add(wav);
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        using var p = System.Diagnostics.Process.Start(psi)!;
        var outText = p.StandardOutput.ReadToEndAsync(); var errText = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(120_000)) { try { p.Kill(true); } catch { } return Fail("Turning the clip into text took too long."); }
        var line = (await outText).Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.StartsWith("{")) ?? "";
        JsonObject? r = null; try { r = JsonNode.Parse(line) as JsonObject; } catch { }
        try
        {
            Directory.CreateDirectory(Path.Combine(store.Root, "voice"));
            File.AppendAllText(Path.Combine(store.Root, "voice", "voice.log"),
                $"{Store.Now()}	{(string?)r?["model"]}	{(string?)r?["device"]}	{r?["seconds"]} s	peak {r?["peakMB"]} MB	free {freeGb:0.0} GB	{(((string?)r?["text"])?.Length ?? 0)} chars	{((bool?)r?["ok"] == true ? "ok" : (string?)r?["error"] ?? "no result")}{Environment.NewLine}");
        }
        catch { }
        if (r == null || (bool?)r["ok"] != true) return Fail("The speech-to-text didn't work: " + ((string?)r?["error"] ?? "no result"));
        return Results.Ok(new { text = (string?)r["text"] ?? "", model = (string?)r["model"], device = (string?)r["device"], seconds = r["seconds"]?.GetValue<double>() });
    }
    finally { try { File.Delete(wav); } catch { } voiceGate.Release(); }
});
app.MapPost("/api/pulse/run", () => Results.Ok(new { started = pulse.Run("button"), state = pulse.State() }));
app.MapGet("/markup", () => Results.Content(markupPage, "text/html; charset=utf-8"));
app.MapGet("/markup.js", () => Results.Content(markupJs, "text/javascript; charset=utf-8"));
app.MapGet("/api/ping", () => Results.Ok(new { desk = true }));

var prefixes = settings.Prefixes();
app.MapGet("/api/state", () =>
{
    pulse.Seen();
    var problems = new List<string>(settings.Problems);
    problems.AddRange(notices.Problems());
    var tickets = Tagged(store.Tickets, problems);
    var status = Tagged(store.Status, problems);
    var notes = Tagged(store.Inbox, problems)
        .OrderByDescending(n => (string?)n["createdAt"] ?? "").Take(5).ToList();
    var activity = Tagged(store.Activity, problems);
    var swLock = store.ReadOptional(Path.Combine(store.Sw, "lock.json"), problems);
    // A one-command lock whose SwCmd process has gone is stale (SwCmd takes it over): show SOLIDWORKS as free.
    if (swLock != null && (string?)swLock["kind"] == "command" && (int?)swLock["pid"] is int pid && !Running(pid)) swLock = null;
    // The SOLIDWORKS gate (docsriefs\sw-gate.md, 29 Nov): SwCmd's queue, and Grant's "let this one go next" while it waits.
    var swQueue = store.ReadOptional(Path.Combine(store.Sw, "queue.json"), problems);
    var swLet = store.ReadOptional(Path.Combine(store.Sw, "letthrough.json"), problems);
    var sw = new { @lock = swLock, pause = store.ReadOptional(Path.Combine(store.Sw, "pause.json"), problems), queue = swQueue, letthrough = swLet };
    // The Desk's name and session groups from settings (labels and order; headings only when the file sets groups).
    var desk = new { name = settings.DeskName, groups = settings.SessionGroups, grouped = settings.GroupsFromFile, gates = settings.Gates };
    // The id rule (app\desk.md): a ticket from a session with a prefix in settings has an id starting with it.
    // Only told, never enforced, and only for tickets still in play (existing tickets are never renamed).
    var warnings = new List<string>();
    foreach (var t in tickets)
    {
        var id = (string?)t["id"] ?? (string?)t["_file"] ?? "";
        if ((string?)t["status"] is "done" or "dismissed") continue;
        if ((string?)t["owner"] is { } owner && prefixes.TryGetValue(owner, out var px) && !id.StartsWith(px, StringComparison.OrdinalIgnoreCase))
            warnings.Add($"Ticket {id} is from {owner}, but its id doesn't start with \"{px}\".");
    }
    // No local paths to the browser: a PDF or drawing is only flagged (the PDF is served by id), attachments lose their
    // path. sw-job file paths stay: they are vault paths Grant reads on the card, and those jobs are this-PC-only.
    foreach (var t in tickets)
    {
        foreach (var k in new[] { "pdf", "drawing" })
            if (t[k] is JsonValue v && v.TryGetValue<string>(out var s) && s != "") t[k] = true;
        foreach (var a in (t["attachments"] as JsonArray ?? []).OfType<JsonObject>())
        {
            // A viewer (led's 3D view, 29 Nov): a url, shown in a frame, only from an origin in settings viewerOrigins.
            if (a["url"] is JsonValue && a["path"] == null)
            {
                var ok = ViewerOk((string?)a["url"]);
                a["kind"] = "viewer"; a["ok"] = ok;
                if (!ok) { a["why"] = "not from a viewer the Desk allows"; a.Remove("url"); }
                continue;
            }
            // The page is told whether the Desk can serve it, and as what (28 Nov), never where it is.
            var (_, type, why) = AttachmentFile((string?)a["path"]);
            a["ok"] = why == null;
            a["kind"] = type == null ? null : type.StartsWith("image/") ? "image" : "pdf";
            if (why != null) a["why"] = why;
            // Marked up (28 Nov): a PDF saved after it was attached (Grant marks it up in PDF-XChange and saves in place).
            // Against the attachment's fileTime when the poster wrote one, else the ticket's createdAt plus a minute.
            if (why == null && a["kind"]?.ToString() == "pdf" && MarkedUp(a, $"{t["_file"]}|{a["key"]}", (string?)a["path"]) is { } at)
            { a["markedUp"] = true; a["savedAt"] = at; }
            a.Remove("path");
        }
    }
    problems = problems.Select(NoPaths).ToList();
    // Answers a session hasn't picked up for 10 minutes or more: its notice watch isn't running (26 Nov).
    var noticeLag = notices.Lag();
    var sessions = SessionsLive();
    return Results.Ok(new { tickets, status, activity, sw, notes, problems, warnings, desk, noticeLag, sessions, now = Store.Now(), version = pageVersion });
});

// The board (stage 2, item 5): where each screen type is up to, read from the register in settings; polled by the
// main page every 10 seconds. Without register and steps in settings it is simply not shown.
var board = new Board(settings);
app.MapGet("/api/board", () =>
{
    if (!board.Enabled) return Results.Ok(new { enabled = false });
    var b = board.Build(store.All(store.Tickets, []));
    b["enabled"] = true;
    return Results.Ok(b);
});

// Gate tickets (stage 2, item 6): posted by apex-admin, one per screen and gate. Grant's answer is written to the ticket
// only; apex-admin updates the register (workflow.csv) and sets the ticket done. The Desk never writes the register.
app.MapPost("/api/gate", async (HttpRequest req) =>
{
    var body = await Body(req);
    var id = (string?)body?["id"];
    var choice = ((string?)body?["choice"] ?? "").Trim();
    var note = ((string?)body?["note"] ?? "").Trim();
    int? code = body?["code"] is JsonValue cv && cv.TryGetValue<int>(out var cn) ? cn : null;
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    if (note.Length > 4000) return Fail("The note is too long (4000 characters at most).");
    lock (store.Lock)
    {
        var file = store.TicketFile(id!);
        var t = store.Read(file, out var why);
        if (t == null) return Fail($"Couldn't read the ticket ({why}).");
        if ((string?)t["type"] != "gate") return Fail("Only gate tickets take this.");
        var status = (string?)t["status"] ?? "open";
        if (status is not ("open" or "discuss" or "answered" or "done")) return Fail($"This ticket is {status}.");
        var gateKey = (string?)t["gate"];
        if (settings.Gate(gateKey) is not { } gate) return Fail($"The gate \"{gateKey}\" isn't in the Desk's settings.");
        var outcome = settings.Outcome(gateKey, choice, code);
        if (outcome == null)
            return Fail((string?)gate["input"] == "code" ? "Type the code as a whole number" + ((gate["codes"] as JsonArray)?.Count > 0 ? ", one of the codes listed." : ".")
                : "That answer isn't on this gate any more. Reload and try again.");
        if (outcome.Value.NoteRequired && note == "") return Fail("This answer needs a note: say why.");
        // Asked on older steel: a passing (or not yet known) answer needs a confirm.
        var (screenPin, steel) = board.Current((string?)t["screen"]);
        if (outcome.Value.Passes != false && (bool?)body?["confirmed"] != true && Board.Utc(steel) > Board.Utc((string?)t["pin"]))
            return Fail("The steel has changed since this was asked. Confirm to answer anyway.");
        if (t["answer"] is JsonObject old) // a changed answer keeps the earlier one, with the same fields
        {
            if (t["history"] is not JsonArray history) { history = []; t["history"] = history; }
            var h = (JsonObject)old.DeepClone();
            h["answeredAt"] = (string?)t["answeredAt"];
            history.Add(h);
        }
        var answer = new JsonObject { ["choice"] = choice };
        if (code != null && choice == "code") answer["code"] = code;
        answer["note"] = note;
        answer["pin"] = (string?)t["pin"];
        answer["screenPin"] = screenPin;
        answer["by"] = Who(req);
        t["answer"] = answer;
        t["answeredAt"] = Store.Now();
        t["status"] = "answered";
        store.Write(file, t);
        notices.Tell(id!, t, Who(req));
    }
    return Results.Ok(new { ok = true });
});

// A ticket's attachment by ticket id and key (stage 2, items 6 and 8): only a .pdf, .png or .jpg under a fileRoots
// folder; the path itself never goes to the browser.
app.MapGet("/api/attachment", (string? id, string? key) =>
{
    if (!Store.IdOk(id) || string.IsNullOrEmpty(key)) return Results.NotFound();
    var t = store.Read(store.TicketFile(id!), out _);
    var a = (t?["attachments"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["key"] == key);
    var (full, type, why) = AttachmentFile((string?)a?["path"]);
    return why != null ? Results.NotFound() : Results.File(full!, type!, enableRangeProcessing: true);
});

// Opens a ticket's PDF attachment in this PC's default PDF app (Grant, 28 Nov: PDF-XChange, to mark it up and save in
// place). This PC only (LocalOnly), the same checks as serving it, and the path never goes to the browser.
app.MapPost("/api/open", async (HttpRequest req) =>
{
    var b = await Body(req);
    var id = (string?)b?["id"]; var key = (string?)b?["key"];
    if (!Store.IdOk(id) || string.IsNullOrEmpty(key)) return Fail("Unknown attachment.");
    var t = store.Read(store.TicketFile(id!), out _);
    var a = (t?["attachments"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["key"] == key);
    var (full, type, why) = AttachmentFile((string?)a?["path"]);
    if (why != null) return Fail($"Can't open it: {why}.");
    if (type != "application/pdf") return Fail("Only PDFs open in the PDF app; view this one in the browser.");
    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(full!) { UseShellExecute = true }); }
    catch (Exception ex) { return Fail($"Windows couldn't open it ({ex.GetType().Name})."); }
    return Results.Ok(new { ok = true });
});

// ---- Mark-up routes (markup.js talks only to these; a portal offers the same three). The file is found by ticket id and
// attachment key, with the attachment checks; no path goes to the browser. PyMuPDF does the reading and writing
// (pdfmark.py beside the exe), so the annotations are the standard ones PDF-XChange shows and desk.py markup reads.
var markupCache = Path.Combine(Path.GetTempPath(), "PDM-Desk-markup");
(string? Full, string? Why, string? Label, string? Title) MarkupFile(string? id, string? key)
{
    if (!Store.IdOk(id) || string.IsNullOrEmpty(key)) return (null, "unknown attachment", null, null);
    var t = store.Read(store.TicketFile(id!), out _);
    var a = (t?["attachments"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["key"] == key);
    var (full, _, why) = AttachmentFile((string?)a?["path"]);
    return (full, why, (string?)a?["label"] ?? key, (string?)t?["title"]);
}
(int Code, string Out) PdfMark(params string[] args)
{
    var psi = new System.Diagnostics.ProcessStartInfo("python") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
    psi.ArgumentList.Add("-I"); psi.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "pdfmark.py"));
    foreach (var a in args) psi.ArgumentList.Add(a);
    psi.Environment["PYTHONIOENCODING"] = "utf-8";
    try
    {
        using var p = System.Diagnostics.Process.Start(psi)!;
        var outText = p.StandardOutput.ReadToEndAsync(); var errText = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(90_000)) { try { p.Kill(true); } catch { } return (1, "It took too long."); }
        return (p.ExitCode, outText.Result.Trim());
    }
    catch (Exception ex) { return (1, $"Python couldn't be started on the Desk's PC ({ex.GetType().Name})."); }
}
app.MapGet("/api/markup/info", (HttpRequest req, string? id, string? key) =>
{
    var (full, why, label, title) = MarkupFile(id, key);
    if (why != null) return Fail($"Can't open it: {why}.");
    var (code, text) = PdfMark("info", full!);
    if (code != 0) return Fail(text);
    var info = JsonNode.Parse(text)!.AsObject();
    var image = (bool?)info["image"] == true;
    info["saveAs"] = image ? "copy" : "inplace"; // a picture's mark-ups go into a PDF beside it, added to the ticket
    info["version"] = File.GetLastWriteTimeUtc(full!).Ticks.ToString(); // page images change when the file does
    info["label"] = label; info["ticket"] = id; info["title"] = title; info["user"] = Who(req);
    return Results.Ok(info);
});
app.MapGet("/api/markup/page", (string? id, string? key, int n, double zoom) =>
{
    var (full, why, _, _) = MarkupFile(id, key);
    if (why != null) return Results.NotFound();
    zoom = Math.Clamp(zoom, 0.5, 4);
    Directory.CreateDirectory(markupCache);
    var stamp = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{full}|{File.GetLastWriteTimeUtc(full!).Ticks}|{n}|{zoom:0.00}")))[..24];
    var png = Path.Combine(markupCache, stamp + ".png");
    if (!File.Exists(png) && PdfMark("render", full!, n.ToString(), zoom.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), png).Code != 0) return Results.NotFound();
    return Results.File(png, "image/png");
});
app.MapPost("/api/markup/save", async (HttpRequest req) =>
{
    var b = await Body(req);
    var id = (string?)b?["id"]; var key = (string?)b?["key"];
    if (b?["annots"] is not JsonArray annots || annots.Count == 0) return Fail("Nothing to save: add a mark-up first.");
    if (annots.Count > 500) return Fail("Too many mark-ups in one save (500 at most).");
    var (full, why, _, _) = MarkupFile(id, key);
    if (why != null) return Fail($"Can't save: {why}.");
    var image = !full!.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
    // A picture: its mark-ups go into "<name> marked up.pdf" beside it (later rounds add to that copy).
    var target = image ? Path.Combine(Path.GetDirectoryName(full)!, Path.GetFileNameWithoutExtension(full) + " marked up.pdf") : full;
    var source = image && File.Exists(target) ? target : full;
    var json = Path.Combine(markupCache, Guid.NewGuid().ToString("N") + ".json");
    Directory.CreateDirectory(markupCache);
    File.WriteAllText(json, annots.ToJsonString());
    var who = Who(req);
    if (!image) MarkedUp(new JsonObject(), $"{id}|{key}", full); // its saved time before this save, so the tag shows after it
    var (code, text) = PdfMark("save", source, json, target, who);
    try { File.Delete(json); } catch { }
    if (code != 0) return Fail(text);
    string? newKey = null;
    if (image)
    {
        newKey = key + "-marked";
        lock (store.Lock)
        {
            var file = store.TicketFile(id!);
            var t = store.Read(file, out var rwhy);
            if (t == null) return Fail($"Saved, but the ticket couldn't be read to add the marked-up copy ({rwhy}).");
            var list = t["attachments"] as JsonArray ?? new JsonArray();
            var label = (string?)list.OfType<JsonObject>().FirstOrDefault(x => (string?)x["key"] == key)?["label"] ?? key;
            if (!list.OfType<JsonObject>().Any(x => (string?)x["key"] == newKey))
                list.Add(new JsonObject { ["key"] = newKey, ["label"] = label + " (marked up)", ["path"] = target, ["fileTime"] = "2000-01-01T00:00:00Z", ["markedBy"] = who });
            t["attachments"] = list;
            store.Write(file, t);
        }
    }
    return Results.Ok(new { ok = true, count = (int?)JsonNode.Parse(text)?["count"] ?? 0, key = newKey });
});

// Free commit memory (what Windows can still hand out, RAM plus page file), in GB.
static double FreeCommitGb()
{
    var m = new MemStatus { Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MemStatus>() };
    return GlobalMemoryStatusEx(ref m) ? m.AvailPageFile / 1073741824.0 : 999;
}
[System.Runtime.InteropServices.DllImport("kernel32.dll")]
static extern bool GlobalMemoryStatusEx(ref MemStatus m);

// When a PDF attachment was saved after it was attached (UTC ISO), or null. "Attached" is the attachment's fileTime when
// the poster wrote one, else the file's saved time when the Desk first saw it (kept in attachments-seen.json in the data
// folder): a PDF often lands after its ticket is posted, so the ticket's createdAt can't tell (28 Nov).
string? MarkedUp(JsonObject a, string seenKey, string? path)
{
    try
    {
        var saved = File.GetLastWriteTimeUtc(path!);
        DateTime since;
        if (DateTime.TryParse((string?)a["fileTime"], null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var ft)) since = ft.AddSeconds(2);
        else lock (attachSeen)
        {
            var k = seenKey + "|" + path;
            if (!attachSeen.TryGetValue(k, out since))
            {
                attachSeen[k] = since = saved;
                store.Write(attachSeenFile, new JsonObject(attachSeen.Select(x => KeyValuePair.Create(x.Key, (JsonNode?)JsonValue.Create(x.Value.ToString("o"))))));
            }
        }
        return saved > since ? saved.ToString("yyyy-MM-ddTHH:mm:ssZ") : null;
    }
    catch { return null; }
}

// A viewer url is allowed when its origin (scheme, host and port) is one of settings viewerOrigins, exactly.
bool ViewerOk(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https")
    && settings.ViewerOrigins.Any(o => string.Equals(o, u.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase));

// An attachment's file: (full path, content type, null) if the Desk may serve it, else (.., .., why not, for the page).
// Only a .pdf, .png, .jpg/.jpeg, .gif or .webp under a fileRoots folder, that exists.
(string? Full, string? Type, string? Why) AttachmentFile(string? path)
{
    if (string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path)) return (null, null, "no full path");
    string full;
    try { full = Path.GetFullPath(path); } catch { return (null, null, "not a usable path"); }
    var type = Path.GetExtension(full).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf", ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".gif" => "image/gif", ".webp" => "image/webp", _ => null
    };
    if (type == null) return (null, null, "only PDF and image files are shown");
    if (!fileRoots.Any(r => full.StartsWith(r, StringComparison.OrdinalIgnoreCase))) return (null, type, "not in a folder the Desk serves from");
    if (!File.Exists(full)) return (null, type, "file not found");
    return (full, type, null);
}

app.MapPost("/api/answer", async (HttpRequest req) =>
{
    var body = await Body(req);
    var id = (string?)body?["id"];
    var choice = ((string?)body?["choice"] ?? "").Trim();
    var note = ((string?)body?["note"] ?? "").Trim();
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    if (choice == "" && note == "") return Fail("Pick an option or type a note.");
    if (note.Length > 4000) return Fail("The note is too long (4000 characters at most).");
    lock (store.Lock)
    {
        var file = store.TicketFile(id!);
        var t = store.Read(file, out var why);
        if (t == null) return Fail($"Couldn't read the ticket ({why}).");
        if ((string?)t["type"] != "decision") return Fail("Only decision tickets take an answer.");
        var status = (string?)t["status"] ?? "open";
        if (status is not ("open" or "answered" or "done" or "discuss")) return Fail($"This ticket is {status}.");
        if (choice != "" &&!(t["options"] as JsonArray ?? []).Any(o => (string?)o?["key"] == choice))
            return Fail("That option isn't on the ticket any more. Reload and try again.");
        if (t["answer"] is JsonObject old) // a changed answer keeps the earlier one
        {
            if (t["history"] is not JsonArray history) { history = []; t["history"] = history; }
            history.Add(new JsonObject { ["choice"] = (string?)old["choice"], ["note"] = (string?)old["note"], ["answeredAt"] = (string?)t["answeredAt"] });
        }
        t["answer"] = new JsonObject { ["choice"] = choice, ["note"] = note };
        t["answeredAt"] = Store.Now();
        t["status"] = "answered";
        store.Write(file, t);
        notices.Tell(id!, t, Who(req));
    }
    return Results.Ok(new { ok = true });
});

// "Other, let's discuss": Grant's comment goes on the ticket's thread and the status becomes "discuss". The owner
// session replies by appending to the thread; picking an option later (/api/answer) closes it. The thread is kept.
app.MapPost("/api/discuss", async (HttpRequest req) =>
{
    var body = await Body(req);
    var id = (string?)body?["id"];
    var text = ((string?)body?["text"] ?? "").Trim();
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    if (text == "") return Fail("Type your comment first.");
    if (text.Length > 4000) return Fail("The comment is too long (4000 characters at most).");
    lock (store.Lock)
    {
        var file = store.TicketFile(id!);
        var t = store.Read(file, out var why);
        if (t == null) return Fail($"Couldn't read the ticket ({why}).");
        if ((string?)t["type"] is not ("decision" or "gate")) return Fail("Only decision and gate tickets can be discussed.");
        var status = (string?)t["status"] ?? "open";
        if (status is not ("open" or "answered" or "done" or "discuss")) return Fail($"This ticket is {status}.");
        if (t["thread"] is not JsonArray thread) { thread = []; t["thread"] = thread; }
        thread.Add(new JsonObject { ["from"] = Who(req), ["text"] = text, ["at"] = Store.Now() });
        t["status"] = "discuss";
        store.Write(file, t);
        notices.Tell(id!, t, Who(req), text);
    }
    return Results.Ok(new { ok = true });
});

// Draft reviews (Grant's D8, 15 Nov; docs\briefs\desk-drafts.md): one ticket per Draw draft. Accept, Redo (with what's
// wrong) or a review comment (thread, status discuss). Draw posts the next version on the same ticket.
app.MapPost("/api/draft", async (HttpRequest req) =>
{
    var body = await Body(req);
    var id = (string?)body?["id"];
    var action = (string?)body?["action"] ?? "";
    var text = ((string?)body?["text"] ?? "").Trim();
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    if (action is not ("accept" or "redo" or "comment" or "undo")) return Fail("Unknown action.");
    if (action is "redo" or "comment" && text == "") return Fail(action == "redo" ? "Say what's wrong, then press Redo." : "Type your comment first.");
    if (text.Length > 4000) return Fail("The note is too long (4000 characters at most).");
    lock (store.Lock)
    {
        var file = store.TicketFile(id!);
        var t = store.Read(file, out var why);
        if (t == null) return Fail($"Couldn't read the ticket ({why}).");
        if (action == "undo")
        {
            // Undo of the answer just given on the Review screen: the draft waits for Grant again. Only while it's still
            // "answered" on the same version (once Draw has taken it, or posted a new version, it's Draw's).
            if ((string?)t["type"] != "draft-review") return Fail("Only draft-review tickets take this.");
            if ((string?)t["status"] != "answered" || t["answer"] == null) return Fail(t["status"]?.ToString() == "done" ? "Draw has already taken this answer, so it can't be undone here. Use Change answer, or tell Draw." : "There's no answer to undo.");
            if ((int?)body?["version"] is int v && v != ((int?)t["version"] ?? 1)) return Fail("Draw has posted a new version since, so there's nothing to undo.");
            t.Remove("answer"); t.Remove("answeredAt");
            t["status"] = (t["thread"] as JsonArray)?.Count > 0 ? "discuss" : "open";
        }
        else if (!DraftAnswer(t, action, text, Who(req), out var refused)) return Fail(refused);
        store.Write(file, t);
        if (action != "undo") notices.Tell(id!, t, Who(req), action == "comment" ? text : null);
    }
    return Results.Ok(new { ok = true });
});

// Accept all remaining: every open or discussed draft of one batch.
app.MapPost("/api/draft/accept-batch", async (HttpRequest req) =>
{
    var batch = (string?)(await Body(req))?["batch"] ?? "";
    if (batch == "") return Fail("Which batch?");
    int n = 0;
    lock (store.Lock)
    {
        foreach (var file in Directory.GetFiles(store.Tickets, "*.json"))
        {
            var t = store.Read(file, out _);
            if (t == null || (string?)t["type"] != "draft-review" || (string?)t["batch"] != batch) continue;
            if ((string?)t["status"] is not (null or "open" or "discuss")) continue;
            if (DraftAnswer(t, "accept", "", Who(req), out _)) { store.Write(file, t); notices.Tell(Path.GetFileNameWithoutExtension(file), t, Who(req)); n++; }
        }
    }
    return Results.Ok(new { ok = true, accepted = n });
});

// The draft's PDF, shown on the page. Only a PDF under a fileRoots folder (default: the repo's scratch and draw
// folders), named on a draft-review ticket.
app.MapGet("/api/pdf", (string? id) =>
{
    if (!Store.IdOk(id)) return Results.NotFound();
    var t = store.Read(store.TicketFile(id!), out _);
    if (t == null || (string?)t["type"] != "draft-review" || (string?)t["pdf"] is not { Length: > 0 } pdf) return Results.NotFound();
    string full;
    try { full = Path.GetFullPath(pdf); } catch { return Results.NotFound(); }
    var allowed = fileRoots;
    if (!Path.IsPathFullyQualified(pdf) || !allowed.Any(a => full.StartsWith(a, StringComparison.OrdinalIgnoreCase))
        || !full.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) return Results.NotFound();
    return Results.File(full, "application/pdf", enableRangeProcessing: true);
});

app.MapPost("/api/dismiss", async (HttpRequest req) =>
{
    var id = (string?)(await Body(req))?["id"];
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    lock (store.Lock)
    {
        var file = store.TicketFile(id!);
        var t = store.Read(file, out var why);
        if (t == null) return Fail($"Couldn't read the ticket ({why}).");
        if ((string?)t["type"] != "info") return Fail("Only info tickets can be dismissed.");
        t["status"] = "dismissed";
        t["answeredAt"] = Store.Now();
        store.Write(file, t);
    }
    return Results.Ok(new { ok = true });
});

// Snooze (Grant, via apex-admin, 28 Nov): an open ticket leaves the list and the counts for 1 to 24 hours, then comes back
// as it was. hours 0 wakes it now. Only snoozedUntil, snoozedAt and snoozedBy are written; the answer and status stay.
app.MapPost("/api/snooze", async (HttpRequest req) =>
{
    var b = await Body(req);
    var id = (string?)b?["id"];
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    var hours = b?["hours"] is JsonValue hv && hv.TryGetValue<int>(out var h) ? h : -1;
    if (hours is < 0 or > 24) return Fail("Snooze for 1 to 24 hours (0 wakes it).");
    lock (store.Lock)
    {
        var file = store.TicketFile(id!);
        var t = store.Read(file, out var why);
        if (t == null) return Fail($"Couldn't read the ticket ({why}).");
        if ((string?)t["status"] is not (null or "open" or "started" or "discuss")) return Fail("Only an open ticket can be snoozed.");
        if (hours == 0) { t.Remove("snoozedUntil"); t["wokenAt"] = Store.Now(); }
        else
        {
            t["snoozedUntil"] = DateTime.UtcNow.AddHours(hours).ToString("yyyy-MM-ddTHH:mm:ssZ");
            t["snoozedAt"] = Store.Now();
            t["snoozedBy"] = Who(req);
        }
        store.Write(file, t);
    }
    return Results.Ok(new { ok = true });
});

app.MapPost("/api/note", async (HttpRequest req) =>
{
    var text = ((string?)(await Body(req))?["text"] ?? "").Trim();
    if (text == "") return Fail("Type a note first.");
    if (text.Length > 4000) return Fail("The note is too long (4000 characters at most).");
    var id = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}";
    store.Write(Path.Combine(store.Inbox, id + ".json"), new JsonObject { ["id"] = id, ["text"] = text, ["createdAt"] = Store.Now() });
    return Results.Ok(new { ok = true, id });
});

// ---- sw-job tickets (phase 2): Start opens the files in SOLIDWORKS, Next/Back move through the steps, Done/Problem answer.
var sw = new SwTool { DeskDir = root };
var pauseFile = Path.Combine(store.Sw, "pause.json");

app.MapPost("/api/sw/start", async (HttpRequest req) =>
{
    var body = await Body(req);
    var id = (string?)body?["id"];
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    if ((bool?)body?["confirmed"] != true) return Fail("Confirm first: Start closes everything in SOLIDWORKS without saving.");
    var file = store.TicketFile(id!);
    JsonObject? t;
    lock (store.Lock) t = store.Read(file, out _);
    if (t == null || (string?)t["type"] != "sw-job") return Fail("Unknown SOLIDWORKS job.");
    if ((string?)t["status"] is not (null or "open" or "started")) return Fail($"This job is {(string?)t["status"]}.");
    var files = (t["files"] as JsonArray ?? []).Select(f => ((string?)f?["path"], (string?)f?["configuration"])).ToList();
    if (files.Count == 0) return Fail("The job lists no files.");
    var bad = files.Select(f => SwTool.Refusal(f.Item1)).FirstOrDefault(r => r != null);
    if (bad != null) return Fail($"Not started: {bad}.");
    if (!sw.TryBegin()) return Fail("SOLIDWORKS is busy with another job. Wait for it to finish.");

    var log = new System.Text.StringBuilder();
    var ok = true; var message = "";
    try
    {
        // Grant takes SOLIDWORKS first (lock.json as "grant"); a session holding it means Pause, then Start again.
        var held = await sw.Lock(id!);
        if (held.Code == 5) return Fail($"SOLIDWORKS is in use: {Last(held.Output)}. Press Pause automatic work, wait for \"You have SOLIDWORKS\", then Start again.");
        if (held.Code != 0) return Fail($"Couldn't take SOLIDWORKS: {Last(held.Output)}");
        // The first call may have to start SOLIDWORKS, so it gets longer (Dev: about 5 minutes).
        var first = true;
        TimeSpan Limit() { var l = first ? TimeSpan.FromMinutes(5) : TimeSpan.FromMinutes(3); first = false; return l; }
        var problems = 0;
        if ((bool?)t["closeAll"] != false)
        {
            var r = await sw.CloseAll(Limit());
            log.AppendLine("> close-all").Append(r.Output);
            if (r.Code >= 2) { ok = false; message = r.TimedOut ? "Closing documents timed out." : "Closing documents failed; nothing was opened."; }
            else if (r.Code == 1) problems++;
        }
        var opened = 0;
        foreach (var (path, cfg) in files)
        {
            if (!ok) break;
            var r = await sw.Open(path!, cfg, Limit());
            log.AppendLine($"> open {path}{(string.IsNullOrWhiteSpace(cfg) ? "" : $" --config {cfg}")}").Append(r.Output);
            if (r.Code >= 2) { ok = false; message = r.TimedOut ? $"Opening {Path.GetFileName(path)} timed out." : $"Couldn't open {Path.GetFileName(path)}."; }
            else { opened++; if (r.Code == 1) problems++; }
        }
        if (ok) message = $"Opened {opened} file{(opened == 1 ? "" : "s")}" + (problems > 0 ? $"; SOLIDWORKS reported problems (see details)." : ".");
        lock (store.Lock)
        {
            t = store.Read(file, out var why);
            if (t == null) return Fail($"Opened, but couldn't update the ticket ({why}).");
            var text = log.ToString();
            if (text.Length > 12000) text = "…" + text[^12000..];
            t["run"] = new JsonObject { ["at"] = Store.Now(), ["ok"] = ok, ["problems"] = problems, ["message"] = message, ["output"] = text };
            t["startedAt"] = Store.Now();
            t["status"] = "started";
            t["step"] ??= 0;
            store.Write(file, t);
        }
    }
    finally { sw.End(); }
    return Results.Ok(new { ok, message });
});

app.MapPost("/api/sw/step", async (HttpRequest req) =>
{
    var body = await Body(req);
    var id = (string?)body?["id"];
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    lock (store.Lock)
    {
        var file = store.TicketFile(id!);
        var t = store.Read(file, out var why);
        if (t == null || (string?)t["type"] != "sw-job") return Fail("Unknown SOLIDWORKS job.");
        if ((string?)t["status"] is not (null or "open" or "started")) return Fail($"This job is {(string?)t["status"]}.");
        var steps = t["steps"] as JsonArray ?? [];
        var count = steps.Count;
        var step = Math.Clamp((int?)body?["step"] ?? 0, 0, Math.Max(0, count - 1));
        var now = Math.Clamp((int?)t["step"] ?? 0, 0, Math.Max(0, count - 1));
        // Moving on past a step with a PDM action needs that action done first (Next on such a step runs it).
        for (var i = now; i < step; i++)
            if (steps[i] is JsonObject so && so["action"] is JsonObject && (bool?)(t["actions"] as JsonObject)?[i.ToString()]?["ok"] != true)
                return Fail($"Step {i + 1}'s PDM action hasn't succeeded yet.");
        t["step"] = step;
        store.Write(file, t);
    }
    return Results.Ok(new { ok = true });
});

// A step's PDM action (download-latest, check-out, check-in) through the running PDM app, as its logged-in engineer.
// Moves to the next step only if every file ended up as asked; the result is kept in the ticket's "actions".
var pdm = new PdmApp();
var pdmBusy = new SemaphoreSlim(1, 1);
app.MapPost("/api/sw/action", async (HttpRequest req) =>
{
    var body = await Body(req);
    var id = (string?)body?["id"];
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    var file = store.TicketFile(id!);
    JsonObject? t;
    lock (store.Lock) t = store.Read(file, out _);
    if (t == null || (string?)t["type"] != "sw-job") return Fail("Unknown SOLIDWORKS job.");
    if ((string?)t["status"] is not (null or "open" or "started")) return Fail($"This job is {(string?)t["status"]}.");
    var steps = t["steps"] as JsonArray ?? [];
    var n = (int?)t["step"] ?? 0;
    if ((int?)body?["step"] != n) return Fail("The job moved on; reload the page.");
    if (n < 0 || n >= steps.Count || steps[n] is not JsonObject so || so["action"] is not JsonObject action) return Fail("This step has no PDM action.");
    var type = (string?)action["type"] ?? "";
    if (!PdmApp.Types.Contains(type)) return Fail($"Unknown PDM action \"{type}\".");
    var note = ((string?)action["note"] ?? "").Trim();
    if (type == "check-in" && note == "") return Fail("This check-in step has no note; the owner session needs to add one.");
    if (type == "check-in" && (bool?)body?["confirmed"] != true) return Fail("Confirm the check-in first.");
    var raw = (action["paths"] as JsonArray ?? []).Select(p => (string?)p).ToList();
    if (raw.Count == 0) return Fail("The step lists no files.");
    var keys = new List<string>();
    foreach (var p in raw)
    {
        var k = PdmApp.KeyOf(p);
        if (k == null) return Fail($"Not done: {p} isn't a vault file path under P:\\.");
        keys.Add(k);
    }

    if (!pdmBusy.Wait(0)) return Fail("A PDM step is already running.");
    try
    {
        var (who, why) = await pdm.Me();
        if (who == null) return Fail($"{why} {PdmApp.NotReady}");
        var (before, why2) = await pdm.Files();
        if (before == null) return Fail($"{why2} {PdmApp.NotReady}");
        var unknown = keys.Where(k => !before.ContainsKey(k)).ToList();
        if (unknown.Count > 0) return Fail($"Not done: not in the vault: {string.Join(", ", unknown)}.");

        var (log, why3) = await pdm.Act(type, keys, note);
        if (log == null) return Fail($"{why3} {PdmApp.NotReady}");
        var (after, why4) = await pdm.Files();
        var results = new JsonArray();
        var ok = after != null;
        foreach (var k in keys)
        {
            var name = Path.GetFileName(k);
            var outcome = after == null ? "couldn't check the result: " + why4 : PdmApp.Outcome(type, after.GetValueOrDefault(k));
            var said = log.Where(l => l.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (outcome != null) ok = false;
            // A check-in that uploaded nothing: PDM released it unchanged, or it wasn't checked out. Say so plainly,
            // so it doesn't look as if changes were dropped (SW6, 7 Nov).
            var nothingNew = type == "check-in" && outcome == null
                && !said.Any(l => l.StartsWith("Checked in ", StringComparison.Ordinal) || l.StartsWith("Added ", StringComparison.Ordinal));
            results.Add(new JsonObject
            {
                ["path"] = k, ["ok"] = outcome == null, ["why"] = outcome ?? "", ["log"] = string.Join(" / ", said),
                ["nothingNew"] = nothingNew
            });
        }
        var result = new JsonObject
        {
            ["at"] = Store.Now(), ["type"] = type, ["ok"] = ok, ["by"] = who, ["files"] = results,
            ["log"] = new JsonArray(log.Select(l => (JsonNode?)l).ToArray())
        };
        lock (store.Lock)
        {
            t = store.Read(file, out var whyRead);
            if (t == null) return Fail($"Done in PDM, but couldn't update the ticket ({whyRead}).");
            var actions = t["actions"] as JsonObject ?? new JsonObject();
            actions[n.ToString()] = result;
            t["actions"] = actions;
            if (ok && n < steps.Count - 1) t["step"] = n + 1;
            store.Write(file, t);
        }
        return Results.Ok(new { ok, result = result.DeepClone() });
    }
    finally { pdmBusy.Release(); }
});

app.MapPost("/api/sw/finish", async (HttpRequest req) =>
{
    var body = await Body(req);
    var id = (string?)body?["id"];
    var choice = (string?)body?["choice"] ?? "";
    var note = ((string?)body?["note"] ?? "").Trim();
    if (!Store.IdOk(id)) return Fail("Unknown ticket.");
    if (choice is not ("done" or "problem")) return Fail("Done or Problem only.");
    if (choice == "problem" && note == "") return Fail("Say what the problem is.");
    if (note.Length > 4000) return Fail("The note is too long (4000 characters at most).");
    lock (store.Lock)
    {
        var file = store.TicketFile(id!);
        var t = store.Read(file, out var why);
        if (t == null || (string?)t["type"] != "sw-job") return Fail("Unknown SOLIDWORKS job.");
        if ((string?)t["status"] is not (null or "open" or "started" or "answered" or "done")) return Fail($"This job is {(string?)t["status"]}.");
        if (t["answer"] is JsonObject old)
        {
            if (t["history"] is not JsonArray history) { history = []; t["history"] = history; }
            history.Add(new JsonObject { ["choice"] = (string?)old["choice"], ["note"] = (string?)old["note"], ["answeredAt"] = (string?)t["answeredAt"] });
        }
        t["answer"] = new JsonObject { ["choice"] = choice, ["note"] = note };
        t["answeredAt"] = Store.Now();
        t["status"] = "answered";
        store.Write(file, t);
        notices.Tell(id!, t, Who(req));
    }
    await HandBack(); // Done or Problem ends Grant's turn with SOLIDWORKS
    return Results.Ok(new { ok = true });
});

// ---- Pause automatic work / Hand back (Desk v2): pause.json asks the sessions to stop at a safe point; SwCmd refuses
// their commands (exit 4) while it exists, but not Grant's.
app.MapPost("/api/sw/pause", (HttpRequest req) =>
{
    Directory.CreateDirectory(store.Sw);
    if (!File.Exists(pauseFile)) store.Write(pauseFile, new JsonObject { ["requestedAt"] = Store.Now(), ["by"] = Who(req) });
    return Results.Ok(new { ok = true });
});
// Let through next (sw-gate brief): Grant asks for queue item <id> to go next. SwCmd applies it on its next call (moves it
// to the front, marks it urgent) and deletes the file. Only an item in the queue now, and one request at a time.
app.MapPost("/api/sw/letthrough", async (HttpRequest req) =>
{
    var id = (string?)(await Body(req))?["id"];
    if (string.IsNullOrWhiteSpace(id)) return Fail("Which job?");
    var queue = store.Read(Path.Combine(store.Sw, "queue.json"), out _);
    if (!(queue?["items"] as JsonArray ?? []).OfType<JsonObject>().Any(x => (string?)x["id"] == id)) return Fail("That job isn't in the SOLIDWORKS queue any more.");
    var letFile = Path.Combine(store.Sw, "letthrough.json");
    lock (store.Lock)
    {
        if (store.Read(letFile, out _) is { } pending && (string?)pending["id"] != id)
            return Fail($"Already asked for {(string?)pending["id"]} to go next; wait until SwCmd has picked that up.");
        store.Write(letFile, new JsonObject { ["id"] = id, ["by"] = Who(req), ["at"] = Store.Now() });
    }
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/sw/handback", async () =>
{
    var r = await HandBack();
    return r == null ? Results.Ok(new { ok = true }) : Fail(r);
});

async Task<string?> HandBack()
{
    try { File.Delete(pauseFile); } catch (IOException) { }
    var r = await sw.Unlock();
    return r.Code == 0 ? null : $"Couldn't release SOLIDWORKS: {Last(r.Output)}";
}

// The session launcher's view (APEX-A257/A262), for the Desk's session list (Grant, 30 Nov: running sessions at the
// top, sleeping ones greyed at the bottom). From desk\launcher\state.json, rewritten at least every minute while the
// launcher runs: open (a claude.exe with -n <name>), covered (opened automatically when work arrives). Plus, for every
// session, how many notices or messages wait in desk\notices\<name>\. No paths.
object SessionsLive()
{
    var live = false; JsonObject? sess = null;
    try
    {
        var st = JsonNode.Parse(File.ReadAllText(Path.Combine(store.Root, "launcher", "state.json"))) as JsonObject;
        if (st != null && DateTime.TryParse((string?)st["updatedAt"], null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var at)
            && (DateTime.UtcNow - at).TotalSeconds < 180 && (int?)st["pid"] is int lp && Running(lp))
        { live = true; sess = st["sessions"] as JsonObject; }
    }
    catch { }
    var waiting = new Dictionary<string, int>();
    try
    {
        foreach (var d in Directory.GetDirectories(Path.Combine(store.Root, "notices")))
        {
            var n = Directory.GetFiles(d, "*.json").Length;
            if (n > 0) waiting[Path.GetFileName(d).ToLowerInvariant()] = n;
        }
    }
    catch { }
    var list = new Dictionary<string, object>();
    if (sess != null)
        foreach (var (k, v) in sess)
            list[k.ToLowerInvariant()] = new { open = (bool?)v?["open"] ?? false, covered = (bool?)v?["covered"] ?? false, alwaysOn = (bool?)v?["alwaysOn"] ?? false };
    return new { launcher = live, list, waiting };
}

static bool Running(int pid)
{
    try { using var p = Process.GetProcessById(pid); return !p.HasExited; } catch { return false; }
}

static string Last(string output)
{
    var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(l => !l.StartsWith("Attached to", StringComparison.Ordinal)).ToArray();
    return lines.Length == 0 ? "no details" : string.Join(" / ", lines.TakeLast(2));
}

if (openPage) app.Lifetime.ApplicationStarted.Register(Open);
app.Run();
return 0;

// Each object carries its file name as _file, so the page answers the file it was shown.
List<JsonObject> Tagged(string dir, List<string> problems) => store.All(dir, problems);

static async Task<JsonNode?> Body(HttpRequest req)
{
    try { return await JsonNode.ParseAsync(req.Body); } catch { return null; }
}

static IResult Fail(string why) => Results.BadRequest(new { error = NoPaths(why) });

// A message without local folders: "C:\a\b\file.json" becomes "file.json" (error text can carry paths).
static string NoPaths(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"[A-Za-z]:\\(?:(?:(?!\.\s)[^\\/:*?""<>|()'\r\n])*\\)*", "");

// Grant's answer on a draft-review ticket. accept / redo set "answered" (an earlier answer on the same version moves to
// history, as Change answer does); comment adds to the thread and sets "discuss". Draw sets "done", or posts a new version.
static bool DraftAnswer(JsonObject t, string action, string text, string user, out string why)
{
    why = "";
    if ((string?)t["type"] != "draft-review") { why = "Only draft-review tickets take this."; return false; }
    var status = (string?)t["status"] ?? "open";
    if (status is not ("open" or "discuss" or "answered" or "done")) { why = $"This ticket is {status}."; return false; }
    if (action == "comment")
    {
        if (t["thread"] is not JsonArray thread) { thread = []; t["thread"] = thread; }
        thread.Add(new JsonObject { ["from"] = user, ["text"] = text, ["at"] = Store.Now() });
        t["status"] = "discuss";
        return true;
    }
    if (t["answer"] is JsonObject old)
    {
        if (t["history"] is not JsonArray history) { history = []; t["history"] = history; }
        history.Add(new JsonObject { ["version"] = (int?)t["version"] ?? 1, ["choice"] = (string?)old["choice"], ["note"] = (string?)old["note"], ["answeredAt"] = (string?)t["answeredAt"] });
    }
    t["answer"] = new JsonObject { ["choice"] = action, ["note"] = text };
    t["answeredAt"] = Store.Now();
    t["status"] = "answered";
    return true;
}

void Open()
{
    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
}

async Task<bool> AlreadyRunning()
{
    try
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
        var s = await http.GetStringAsync(url + "api/ping");
        return s.Contains("desk");
    }
    catch { return false; }
}

static string ReadPage(string name)
{
    using var s = typeof(Store).Assembly.GetManifestResourceStream(name)!;
    return new StreamReader(s).ReadToEnd();
}

[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
struct MemStatus
{
    public uint Length, MemoryLoad;
    public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
}
