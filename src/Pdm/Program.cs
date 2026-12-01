using Amazon;
using Amazon.DynamoDBv2;
using Amazon.Runtime;
using Amazon.Runtime.CredentialManagement;
using Amazon.S3;
using Pdm;

// No arguments: the page. "shell" is the test command line for the engine.
Velopack.VelopackApp.Build() // first: lets the installer and updater run their install/update steps
    .OnRestarted(v => Updater.UpdatedTo = v.ToString())
    .Run();
var settings = Settings.Load();
var command = args.Length > 0 ? args[0].ToLowerInvariant() : "page";

// An option the command doesn't know stops it before it does anything (18 Nov: "pdm load --help" ran a real load).
if (args.Skip(1).FirstOrDefault(a => (a.StartsWith('-') || a.StartsWith('/')) && a.Length > 1 && !a.Contains('\\') && !a.Contains(':')
        && !Options(command).Contains(a, StringComparer.OrdinalIgnoreCase) && !IsOptionValue(args, a)) is { } unknown)
{
    Console.WriteLine($"Unknown option {unknown} for \"{command}\": nothing done. \"pdm help\" lists the commands and their options.");
    return 2;
}

// Commands that write this PC's root or state.json take the PC lock first (PcLock.cs; 27 Nov, two gets at once).
string[] writers = ["load", "move", "remove", "restore", "checkin", "checkout", "get", "unlock", "release-file", "release-folders"];
PcLock? pcLock = null;
if (writers.Contains(command))
{
    pcLock = PcLock.Take(settings.LocalRoot, "pdm " + command, TimeSpan.FromSeconds(30), out var busy);
    if (pcLock == null) { Console.WriteLine(busy); return 1; }
}
try
{
    switch (command)
    {
        case "page":
            Tray.LogToFile(); // the tray icon replaces the console window; output goes to the log file
            return await new Page(settings).RunAsync(openBrowser: !args.Contains("--no-open"));
        case "shell":
            return await Shell(settings);
        case "selftest":
            // Checks that need no login, vault or files (1 Dec): who counts as "mine" for the page and the admin CLI.
            return SelfTest();
        case "load":
            return await Load(settings, args.Contains("--dry"), Arg(args, "--note"));
        case "move" when args.Length >= 2:
            return await Admin(settings, async (index, vault, engine) =>
                await new Mover(settings, index, vault, AdminEmail, AdminName, Console.WriteLine).RunAsync(Path.GetFullPath(args[1]), Arg(args, "--note") ?? "", args.Contains("--dry")));
        case "remove" when args.Length >= 2:
            return await Admin(settings, async (index, vault, engine) =>
            {
                var note = Arg(args, "--note") ?? "";
                foreach (var f in Files(settings, args, r => r.Action == "retired")) await engine.RemoveAsync(f, note, args.Contains("--dry"));
                return 0;
            });
        case "restore" when args.Length >= 2:
            return await Admin(settings, async (index, vault, engine) =>
            {
                foreach (var f in Files(settings, args, null)) await engine.RestoreAsync(f);
                return 0;
            });
        case "checkin" when args.Length >= 2:
            // Only the files named (a load would also check in every other file this login has out here).
            return await Admin(settings, async (index, vault, engine) =>
            {
                var note = Arg(args, "--note")?.Trim() ?? "";
                if (note == "") { Console.WriteLine("Give a note (--note \"...\"): it's recorded with the new version."); return 2; }
                foreach (var f in Files(settings, args, null)) await engine.CheckInAsync(f, note);
                return 0;
            });
        case "checkout" when args.Length >= 2:
            return await Admin(settings, async (index, vault, engine) =>
            {
                await engine.CheckOutAsync(Files(settings, args, null), args.Contains("--dry"));
                return 0;
            });
        case "get":
            // Download latest with the admin login: for the admin PC, and for test copies standing in for an engineer's PC.
            return await Admin(settings, async (index, vault, engine) => { await engine.GetAsync(null); return 0; });
        case "unlock" when args.Length >= 2:
            return await Admin(settings, async (index, vault, engine) =>
            {
                await engine.ReleaseAsync(Files(settings, args, null), args.Contains("--dry"));
                return 0;
            });
        case "inspect" when args.Length == 2:
            var info = new DocReader().Read(Path.GetFullPath(args[1]));
            foreach (var r in info.References) Console.WriteLine($"ref     {r}");
            foreach (var p in info.PartNos) Console.WriteLine($"partno  {(p.Config == "" ? "(file)" : p.Config)} = {p.PartNo} {p.Status}");
            if (args[1].EndsWith(".slddrw", StringComparison.OrdinalIgnoreCase))
            {
                var dm = new DocReader();
                var tb = dm.TitleBlockModel(Path.GetFullPath(args[1]));
                Console.WriteLine($"title block model  {tb?.ToString() ?? "(none)"}");
                var model = tb == null ? null : info.References.FirstOrDefault(r => Path.GetFileName(r).Equals(tb.Value.Model, StringComparison.OrdinalIgnoreCase));
                if (model != null)
                    foreach (var p in new[] { "Description", "PartNo" }) Console.WriteLine($"title block {p}  {dm.ModelProp(model, tb!.Value.Config, p) ?? "(none)"}");
            }
            return 0;
        case "map" when args.Length == 2:
            return Drive.Map(settings.LocalRoot, args[1], Console.WriteLine);
        case "release-file" when args.Length >= 2:
            // The release step's real run: files the PDFs a dry run passed (its work folder) into the vault.
            // Several work folders (a first dry run and its top-ups) file as one release: PDFs, set packages, register.
            return await Admin(settings, (index, vault, engine) =>
                new ReleaseFiler(settings, index, vault, AdminName, Console.WriteLine, AdminEmail).RunAsync(
                    args.Skip(1).TakeWhile(a => !a.StartsWith("--")).ToList(), args.Contains("--dry"), args.Contains("--incomplete"),
                    Arg(args, "--reissue"), Arg(args, "--only")));
        case "release-folders" when args.Length >= 3:
            // One-off (Grant, 9 Nov): a release filed in the old layout moved into one folder per set.
            return await Admin(settings, (index, vault, engine) =>
                new ReleaseFiler(settings, index, vault, AdminName, Console.WriteLine, AdminEmail).RelayoutAsync(args[1], args[2], args.Contains("--dry")));
        case "activity":
            // The Activity tab's lines (admin): pdm activity [--days 14] [--before yyyy-mm-dd]
            return await Admin(settings, async (index, vault, engine) =>
            {
                var d = await Activity.QueryAsync(vault, Path.Combine(Path.GetTempPath(), "pdm-activity-cache.json"), Arg(args, "--before") ?? "", int.TryParse(Arg(args, "--days"), out var n) ? n : 14);
                Console.WriteLine($"NZ days {d.From} to {d.To} (not including): {d.Events.Count} events");
                foreach (var l in Activity.Summary(d)) Console.WriteLine(l);
                return 0;
            });
        case "coverage":
            // The Activity tab's drawing progress per folder and forecast (admin): pdm coverage
            return await Admin(settings, async (index, vault, engine) =>
            {
                var r = await Coverage.ComputeAsync(settings, await index.AllAsync(), vault,
                    Path.Combine(Path.GetTempPath(), "pdm-activity-cache.json"), Path.Combine(Path.GetTempPath(), "pdm-titleblock-cache.json"));
                foreach (var l in Coverage.Summary(r)) Console.WriteLine(l);
                return 0;
            });
        case "activity-backfill":
            // One-off fill of the activity log from the vault's history (S3 versions, moves, removals); --since yyyy-mm-dd.
            return await Admin(settings, (index, vault, engine) => new ActivityBackfill(settings, index, vault, Console.WriteLine)
                .RunAsync(args.Contains("--dry"), Arg(args, "--since") is { } since ? DateTime.SpecifyKind(DateTime.Parse(since), DateTimeKind.Utc) : null));
        case "pdf" when args.Length >= 2:
            // Make PDFs only, no release (Grant, 20 Nov): pdm pdf <drawing, model or folder/> ... [--local]. Nothing is
            // written to P:\ or the vault. Without --local, a drawing whose files on this PC aren't the vault's latest is skipped.
            return await Admin(settings, async (index, vault, engine) =>
            {
                var run = new PdfRun(settings, await index.AllAsync(), Console.WriteLine);
                var keys = args.Skip(1).TakeWhile(a => !a.StartsWith("--")).Select(a => a.Replace('\\', '/')).ToList();
                var items = run.Plan(keys);
                Console.WriteLine($"{items.Count} drawing(s).");
                foreach (var i in items.Where(i => i.NotLatest.Count > 0))
                    Console.WriteLine($"Not the vault's latest on this PC, for {i.Name}: {string.Join(", ", i.NotLatest.Select(f => f.Path))}");
                var job = await run.StartAsync(items, args.Contains("--local"));
                if (job == null) return 1;
                await run.FinishAsync(job, (n, total, name) => Console.WriteLine($"({n} of {total}) {name}"));
                return 0;
            });
        case "needs-drawing":
            // The page's Needs drawing tab (Grant, 21 Nov), read-only: pdm needs-drawing
            return await Admin(settings, async (index, vault, engine) =>
            {
                var all = await index.AllAsync();
                var r = NeedsDrawing.Compute(all, settings.LocalRoot, await vault.GetTextOrNullAsync(NeedsDrawing.RulesKey));
                r = r with { Older = await Resaved.MarkAsync(r.Older, all, vault, settings.LocalRoot, Console.WriteLine) };
                foreach (var l in NeedsDrawing.Summary(r)) Console.WriteLine(l);
                return 0;
            });
        case "relink":
            // One-off repair (21 Nov): references recorded as missing that now find a file in the vault. Shows what it
            // would change; --write writes it.
            return await Admin(settings, async (index, vault, engine) =>
            {
                var write = args.Contains("--write");
                var n = await engine.RelinkAsync(null, dryRun: !write);
                Console.WriteLine(write ? $"{n} reference(s) linked." : $"{n} reference(s) would be linked. Dry run: nothing written (--write writes it).");
                return 0;
            });
        case "output" when args.Length >= 2:
            // PDM Outputs (brief docs\briefs\outputs.md, 22 Nov): admin adds, lists and removes output sets.
            return await AdminOutputs(settings, async outputs =>
            {
                switch (args[1].ToLowerInvariant())
                {
                    case "add" when args.Length >= 4:
                    {
                        var added = await outputs.AddAsync(args[2], Arg(args, "--pin") ?? "", Arg(args, "--kind") ?? "",
                            args.Skip(3).TakeWhile(a => !a.StartsWith("--")).ToList(), Arg(args, "--note") ?? "", AdminName, args.Contains("--dry"), Console.WriteLine);
                        if (added != null && !args.Contains("--dry")) await outputs.MirrorAsync(settings.OutputsMirror, added, false, Console.WriteLine);
                        return added == null ? 1 : 0;
                    }
                    case "mirror":
                        await outputs.MirrorAsync(settings.OutputsMirror, null, args.Contains("--dry"), Console.WriteLine);
                        return 0;
                    case "list":
                        var sets = await outputs.ListAsync(args.Length >= 3 && !args[2].StartsWith("--") ? args[2].ToUpperInvariant() : null);
                        if (sets.Count == 0) Console.WriteLine("No output sets.");
                        foreach (var x in sets)
                            Console.WriteLine($"{x.Screen}  pin {x.Pin}  {x.Kind,-5}  {x.Files.Count} file(s), {Outputs.Size(x.Files.Sum(f => f.Size))}  added by {x.AddedBy}, {Engine.Local(x.AddedAt)}: {x.Note}"
                                + (x.RemovedAt != null ? $"  [REMOVED by {x.RemovedBy}, {Engine.Local(x.RemovedAt)}: {x.RemovedReason}]" : ""));
                        return 0;
                    case "remove" when args.Length >= 3:
                    {
                        var gone = await outputs.RemoveAsync(args[2], Arg(args, "--pin") ?? "", Arg(args, "--kind") ?? "", Arg(args, "--reason") ?? "", AdminName, args.Contains("--dry"), Console.WriteLine);
                        if (gone != null && !args.Contains("--dry")) await outputs.MirrorAsync(settings.OutputsMirror, gone, false, Console.WriteLine);
                        return gone == null ? 1 : 0;
                    }
                }
                Console.WriteLine("pdm output add <screen> <file> [<file> ...] --pin <UTC> --kind STEP|Revit|Calc --note \"...\" [--dry]");
                Console.WriteLine("pdm output list [<screen>]");
                Console.WriteLine("pdm output remove <screen> --pin <UTC> --kind <kind> --reason \"...\" [--dry]");
                Console.WriteLine("pdm output mirror [--dry]");
                return 2;
            });
        case "release" when args.Length >= 3:
            return await ReleaseDry(settings, args);
        default:
            Console.WriteLine("Usage: pdm              open the PDM page");
            Console.WriteLine("       pdm shell        log in and type commands");
            Console.WriteLine("       pdm load [--dry] [--note \"...\"]");
            Console.WriteLine("                        admin: load P:\\ into the vault (uses the pdm-admin SSO login); the note goes on new and changed files");
            Console.WriteLine("       pdm move <list.txt> --note \"...\" [--dry]");
            Console.WriteLine("                        admin: move vault files, one \"old path -> new path\" per line; all lines checked first");
            Console.WriteLine("       pdm remove <file> [<file> ...] --note \"why\" [--dry]   admin: remove from the vault (Restore brings back)");
            Console.WriteLine("       pdm restore <file> [<file> ...]   admin: bring removed files back into the vault (get puts them on this PC)");
            Console.WriteLine("       pdm checkin <file> [<file> ...] --note \"...\"   admin: check in just these files, checked out here as the admin login");
            Console.WriteLine("       pdm get          admin: Download latest for this PC's root, with the admin login");
            Console.WriteLine("       pdm selftest     checks that need no login (who counts as the admin's own check-outs)");
            Console.WriteLine("       pdm pdf <drawing|model|folder/> ... [--local]   admin: PDFs only, no release, into Documents\\PDM PDFs (nothing written to P:\\ or the vault)");
            Console.WriteLine("       pdm needs-drawing   admin: the Needs drawing lists (reads only)");
            Console.WriteLine("       pdm relink [--write]   admin: references recorded as missing that are in the vault now (shows them; --write records them)");
            Console.WriteLine("       pdm checkout <file> [<file> ...] [--dry]   admin: check out here, as the admin login");
            Console.WriteLine("       pdm unlock <file> [<file> ...] [--dry]     admin: release those check-outs, files left as they are");
            Console.WriteLine("                        move, remove, checkout and unlock also take a round list (round.csv: action,old_path,new_path,...)");
            Console.WriteLine("       pdm output add <screen> <file> [<file> ...] --pin <UTC> --kind STEP|Revit|Calc --note \"...\" [--dry]");
            Console.WriteLine("                        admin: add an output set (files made from the vault at that pin); a set is never changed");
            Console.WriteLine("       pdm output list [<screen>]   admin: the output sets");
            Console.WriteLine("       pdm output remove <screen> --pin <UTC> --kind <kind> --reason \"...\" [--dry]   admin: mark a set removed (files kept)");
            Console.WriteLine("       pdm output mirror [--dry]   admin: bring the Dropbox copy (outputsMirror) up to date; add and remove do it for their set");
            Console.WriteLine("       pdm map <folder> admin: map P: to <folder> permanently (run as administrator)");
            Console.WriteLine("       pdm release <folder> [<folder> ...] <code> --dry [--with-shared] [--shared-to scene|own] [--no-export] [--as role] [--only a,b|list.txt]");
            Console.WriteLine("                        [--accept-checkout|--accept-rev|--accept-partno|--accept-shaft|--accept-white \"NAME=reason\"]   Grant's exceptions, recorded in the set");
            Console.WriteLine("                        checks include: no white text or white lines in the PDF (they vanish on paper)");
            Console.WriteLine("                        admin: dry run of a release set on scratch copies (pdm-admin SSO, reads only); several folders make one set");
            Console.WriteLine("       pdm activity-backfill [--dry] [--since yyyy-mm-dd]   admin: fill the activity log from the vault's history");
            Console.WriteLine("       pdm activity [--days 14] [--before yyyy-mm-dd]   admin: the Activity tab's days, as text");
            Console.WriteLine("       pdm coverage     admin: drawing progress per folder and the finish forecast, as text");
            Console.WriteLine("       pdm release-file <dry run work folder> [<work folder> ...] [--dry] [--incomplete] [--reissue \"reason\" --only a,b]");
            Console.WriteLine("                        admin: files the checked PDFs, each set's ZIP and drawing list into the set's folder,");
            Console.WriteLine("                        <Scene>\\_Review\\<Set>_<code> (a shared drawing in each), and rewrites the scene's drawing register;");
            Console.WriteLine("                        nothing unless every set is complete");
            Console.WriteLine("                        --reissue: re-files the named drawings' PDFs (a release --reissue top-up) as new versions of the");
            Console.WriteLine("                        same release files, with new versions of their sets' packages and the register");
            Console.WriteLine("       pdm release-folders <scene> <code> [--dry]   admin, one-off: a release filed straight in _Review (packages in");
            Console.WriteLine("                        _Review\\_Sets) moved into one folder per set, lists re-made without the Notes column");
            return 2;
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
    return 1;
}
finally { pcLock?.Dispose(); }

static async Task<int> Shell(Settings s)
{
    Console.Write("Email: ");
    var email = Console.ReadLine()?.Trim() ?? "";
    var password = ReadHidden("Password: ");

    Session session;
    try
    {
        session = await Login.RunAsync(s, email, password, () =>
        {
            Console.WriteLine("First login: choose a new password (12+ characters, with a number).");
            while (true)
            {
                var first = ReadHidden("New password: ");
                if (first == ReadHidden("Again: ")) return first;
                Console.WriteLine("They don't match, try again.");
            }
        });
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Login failed: {ex.Message}");
        return 1;
    }
    Console.WriteLine($"Logged in as {session.Name}.{(session.SharedEditor ? " You may edit shared folders." : "")}");

    var region = RegionEndpoint.GetBySystemName(s.Region);
    using var s3 = new AmazonS3Client(session.Credentials, region);
    using var db = new AmazonDynamoDBClient(session.Credentials, region);
    var engine = new Engine(s, new Pdm.Index(db, s), new Vault(s3, s), session.Email, session.Name, session.SharedEditor, Console.WriteLine);

    Console.WriteLine("Commands: get [folder], status [folder], checkout <file> [<file> ...], checkin <file> [-m \"note\"], undo <file>, quit");
    Console.WriteLine($"Files can be given as full paths or relative to {s.LocalRoot}");
    while (true)
    {
        Console.Write("pdm> ");
        var line = Console.ReadLine();
        if (line == null) return 0;
        var words = Split(line);
        if (words.Count == 0) continue;
        var cmd = words[0].ToLowerInvariant();
        var rest = words.Skip(1).ToList();
        string Full(string p) => Path.IsPathRooted(p) ? p : Path.Combine(s.LocalRoot, p);
        PcLock? shellLock = null;
        try
        {
            if (cmd is "get" or "checkout" or "checkin" or "undo")
            {
                shellLock = PcLock.Take(s.LocalRoot, "pdm shell " + cmd, TimeSpan.FromSeconds(30), out var busy);
                if (shellLock == null) { Console.WriteLine(busy); continue; }
            }
            await session.RefreshAsync();
            engine.Known = null; // each command reads the index afresh
            switch (cmd)
            {
                case "quit" or "exit":
                    return 0;
                case "get":
                    await engine.GetAsync(rest.Count > 0 ? Full(rest[0]) : null);
                    break;
                case "status":
                    await engine.StatusAsync(rest.Count > 0 ? Full(rest[0]) : null);
                    break;
                case "checkout" when rest.Count > 0:
                    await engine.CheckOutAsync(rest.Select(Full));
                    break;
                case "checkin" when rest.Count > 0:
                    var m = rest.IndexOf("-m");
                    var note = m >= 0 && m + 1 < rest.Count ? rest[m + 1] : "";
                    await engine.CheckInAsync(Full(rest[0]), note);
                    break;
                case "undo" when rest.Count > 0:
                    await engine.UndoAsync(Full(rest[0]));
                    break;
                default:
                    Console.WriteLine("Commands: get [folder], status [folder], checkout <file> [<file> ...], checkin <file> [-m \"note\"], undo <file>, quit");
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }
        finally { shellLock?.Dispose(); }
    }
}

// Files named on the command line (vault keys or P:\ paths), or a round list's rows: those matching `pick`,
// or every file the round holds (changed, moved, moved+changed, retired) when pick is null.
static List<string> Files(Settings s, string[] args, Func<Round.Row, bool>? pick)
{
    var named = args.Skip(1).TakeWhile(a => !a.StartsWith("--")).ToList();
    if (named.Count == 1 && Round.IsRound(Path.GetFullPath(named[0])))
    {
        var file = Path.GetFullPath(named[0]);
        named = pick == null ? Round.Held(file) : Round.Read(file).Where(pick).Select(r => r.Old).ToList();
    }
    return named.Select(f => Path.IsPathRooted(f) ? f : Path.Combine(s.LocalRoot, f.Replace('/', '\\'))).ToList();
}

// The options each command takes; anything else starting with - or / is refused before the command runs.
// pdm selftest: the check-out ownership rule both ways for the admin, on made-up records (no login, nothing written).
static int SelfTest()
{
    string here = Environment.MachineName, elsewhere = here + "-OTHER";
    FileRecord Rec(string? by, string machine) => new() { Path = "TEST/x.SLDPRT", LockedBy = by, LockMachine = by == null ? null : machine };
    // (what, record, the engine's login, its alsoMine, expected Mine)
    var cases = new (string What, FileRecord F, string Email, string? Also, bool Want)[]
    {
        ("page check-out by Grant, admin CLI on the same PC (1 Dec bug: get set it read-only)", Rec(Activity.AdminEmail, here), AdminCliLogin, Activity.AdminEmail, true),
        ("admin CLI check-out, Grant's page on the same PC", Rec(AdminCliLogin, here), Activity.AdminEmail, AdminCliLogin, true),
        ("page check-out by Grant on another PC, admin CLI here", Rec(Activity.AdminEmail, elsewhere), AdminCliLogin, Activity.AdminEmail, false),
        ("someone else's check-out on this PC, admin CLI", Rec("james@example.com", here), AdminCliLogin, Activity.AdminEmail, false),
        ("someone else's check-out on this PC, Grant's page", Rec("james@example.com", here), Activity.AdminEmail, AdminCliLogin, false),
        ("not checked out, admin CLI", Rec(null, here), AdminCliLogin, Activity.AdminEmail, false),
        ("a non-admin page (no alsoMine), the admin CLI's check-out", Rec(AdminCliLogin, here), "james@example.com", null, false),
        ("a non-admin page, its own check-out", Rec("james@example.com", here), "james@example.com", null, true),
    };
    int bad = 0;
    foreach (var c in cases)
    {
        bool got = Engine.IsMine(c.F, here, c.Email, c.Also);
        if (got != c.Want) bad++;
        Console.WriteLine($"{(got == c.Want ? "OK  " : "FAIL")}  {c.What}: mine = {got}");
    }
    Console.WriteLine(bad == 0 ? $"selftest: all {cases.Length} passed" : $"selftest: {bad} of {cases.Length} FAILED");
    return bad == 0 ? 0 : 1;
}

static string[] Options(string command) => command switch
{
    "page" => ["--no-open"],
    "load" => ["--dry", "--note"],
    "move" or "remove" => ["--note", "--dry"],
    "checkin" => ["--note"],
    "checkout" or "unlock" or "release-folders" => ["--dry"],
    "release-file" => ["--dry", "--incomplete", "--reissue", "--only"],
    "pdf" => ["--local"],
    "relink" => ["--write"],
    "output" => ["--pin", "--kind", "--note", "--reason", "--dry"],
    "activity" => ["--days", "--before"],
    "activity-backfill" => ["--dry", "--since"],
    "release" => ["--dry", "--with-shared", "--shared-to", "--no-export", "--as", "--only", "--reissue",
        "--accept-checkout", "--accept-rev", "--accept-partno", "--accept-shaft", "--accept-white"],
    _ => [] // shell, get, inspect, map, coverage, and unknown commands (which print the usage)
};

// The word after an option that takes a value (--note "...") is that value, whatever it starts with.
static bool IsOptionValue(string[] args, string a)
{
    string[] withValue = ["--note", "--pin", "--kind", "--reason", "--reissue", "--only", "--days", "--before", "--since", "--as", "--shared-to",
        "--accept-checkout", "--accept-rev", "--accept-partno", "--accept-shaft", "--accept-white"];
    var i = Array.IndexOf(args, a);
    return i > 1 && withValue.Contains(args[i - 1], StringComparer.OrdinalIgnoreCase);
}

static string? Arg(string[] args, string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

// Admin jobs with Grant's SSO login (profile pdm-admin). Run "aws sso login --profile pdm-admin" first.
static async Task<int> Admin(Settings s, Func<Pdm.Index, Vault, Engine, Task<int>> job)
{
    if (!new CredentialProfileStoreChain().TryGetAWSCredentials("pdm-admin", out AWSCredentials credentials))
    {
        Console.WriteLine("No pdm-admin profile on this PC.");
        return 1;
    }
    var region = RegionEndpoint.GetBySystemName(s.Region);
    using var s3 = new AmazonS3Client(credentials, region);
    using var db = new AmazonDynamoDBClient(credentials, region);
    var index = new Pdm.Index(db, s);
    var vault = new Vault(s3, s);
    Console.WriteLine($"Vault: {s.Bucket}, {s.FilesTable}; local root {s.LocalRoot}");
    // alsoMine: Grant's page login, so his page check-outs on this PC are the admin CLI's own too (1 Dec: a CLI get set
    // GNRIC-PLP, checked out on the page, back to read-only). The page does the same the other way (Page.cs).
    return await job(index, vault, new Engine(s, index, vault, AdminEmail, AdminName, true, Console.WriteLine, alsoMine: Activity.AdminEmail));
}

// Output sets with Grant's SSO login (profile pdm-admin).
static async Task<int> AdminOutputs(Settings s, Func<Outputs, Task<int>> job)
{
    if (s.OutputsBucket == "") { Console.WriteLine("Outputs aren't set up for this vault (no outputsBucket in pdm.settings.json)."); return 1; }
    if (!new CredentialProfileStoreChain().TryGetAWSCredentials("pdm-admin", out AWSCredentials credentials))
    {
        Console.WriteLine("No pdm-admin profile on this PC.");
        return 1;
    }
    using var s3 = new AmazonS3Client(credentials, RegionEndpoint.GetBySystemName(s.Region));
    Console.WriteLine($"Outputs: {s.OutputsBucket}");
    return await job(new Outputs(s3, s.OutputsBucket));
}

// Admin load with Grant's SSO login (profile pdm-admin). Run "aws sso login --profile pdm-admin" first.
// Files this admin login has checked out on this PC (a round's) are checked in by the load.
static Task<int> Load(Settings s, bool dryRun, string? note) =>
    Admin(s, async (index, vault, engine) =>
    {
        await new Loader(s, index, vault, engine, AdminName, Console.WriteLine).RunAsync(dryRun, note);
        return 0;
    });

// Dry run of the release step: reads the index with the pdm-admin SSO login, copies the set to a scratch folder,
// exports and checks there, and writes a pass/fail list. Nothing is written to the vault.
static async Task<int> ReleaseDry(Settings s, string[] args)
{
    if (!args.Contains("--dry")) { Console.WriteLine("The release is a dry run first (--dry); then pdm release-file <its work folder> files the PDFs it passed."); return 2; }
    // pdm release <folder> [<folder> ...] <code>: several folders make one set (a shared drawing used by both is in once).
    var positional = args.Skip(1).TakeWhile(a => !a.StartsWith("--")).ToList();
    if (positional.Count < 2) { Console.WriteLine("Give the folder(s), then the code: pdm release <folder> [<folder> ...] <code> --dry"); return 2; }
    var code = positional[^1].Trim();
    if (!Release.CodeOk(code)) { Console.WriteLine($"\"{code}\" isn't a revision code (0A, 0B, 1, 1A, 2 ...)."); return 2; }
    var folderKeys = positional[..^1].Select(f => Paths.KeyOf(s.LocalRoot, Path.GetFullPath(f)).TrimEnd('/')).ToList();
    var folderKey = string.Join(" + ", folderKeys);
    if (!new CredentialProfileStoreChain().TryGetAWSCredentials("pdm-admin", out AWSCredentials credentials))
    { Console.WriteLine("No pdm-admin profile on this PC."); return 1; }
    using var db = new AmazonDynamoDBClient(credentials, RegionEndpoint.GetBySystemName(s.Region));
    var all = (await new Pdm.Index(db, s).AllAsync()).Where(r => !r.Removed).ToList(); // removed files are never released
    var release = new Release(s, all, Console.WriteLine);
    var asAt = Array.IndexOf(args, "--as");
    if (asAt >= 0 && asAt + 1 < args.Length) release.SwAs = args[asAt + 1];
    var i = Array.IndexOf(args, "--shared-to");
    if (i > 0 && i + 1 < args.Length) release.SharedTo = args[i + 1] == "own" ? "own" : "scene";
    if (Environment.GetEnvironmentVariable("PDM_SWCMD") is { Length: > 0 } sw) release.SwCmd = sw;
    // Grant's exceptions: --accept-checkout, --accept-rev, --accept-partno, --accept-shaft, --accept-white "NAME=reason", each as often as needed.
    for (var k = 1; k + 1 < args.Length; k++)
    {
        var to = args[k] switch
        {
            "--accept-checkout" => release.AcceptCheckout, "--accept-rev" => release.AcceptRev,
            "--accept-partno" => release.AcceptPartNo, "--accept-shaft" => release.AcceptShaft, "--accept-white" => release.AcceptWhite, _ => null
        };
        if (to == null) continue;
        var eq = args[k + 1].IndexOf('=');
        if (eq <= 0 || eq == args[k + 1].Length - 1) { Console.WriteLine($"{args[k]} takes \"NAME=reason\""); return 2; }
        to[Path.GetFileNameWithoutExtension(args[k + 1][..eq].Trim())] = args[k + 1][(eq + 1)..].Trim();
    }

    // --only a,b,c (or a list file, one per line): a top-up run of just those drawings of the set, by file name.
    var only = Arg(args, "--only");
    // --reissue "reason": a top-up of drawings whose PDFs are already filed, to re-file as new versions (needs --only).
    if (Arg(args, "--reissue") is { } reissue)
    {
        if (only == null || reissue.Trim() == "" || reissue.StartsWith("--")) { Console.WriteLine("--reissue \"reason\" goes with --only, naming the drawings to re-issue."); return 2; }
        release.Reissue = reissue.Trim();
    }
    var items = folderKeys.SelectMany(f => release.Plan(f, code, args.Contains("--with-shared")))
        .GroupBy(x => x.Drawing.FileId).Select(g => g.First()).OrderBy(x => x.Drawing.Path, StringComparer.OrdinalIgnoreCase).ToList();
    if (items.Count == 0) { Console.WriteLine($"No drawings in the vault under {folderKey}."); return 1; }
    if (only != null)
    {
        static string Name(string p) => Path.GetFileNameWithoutExtension(p.Trim().Replace('/', '\\'));
        var names = (File.Exists(only) ? File.ReadAllLines(only) : only.Split(',')).Select(Name).Where(n => n != "")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = names.Where(n => !items.Any(x => Name(x.Drawing.Path).Equals(n, StringComparison.OrdinalIgnoreCase))).ToList();
        if (missing.Count > 0) { Console.WriteLine($"Not drawings of this set: {string.Join(", ", missing)}"); return 2; }
        Console.WriteLine($"Top-up: {names.Count} of the set's {items.Count} drawings.");
        items = items.Where(x => names.Contains(Name(x.Drawing.Path))).ToList();
    }
    var work = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PDM-release",
        $"{DateTime.Now:yyyyMMdd-HHmmss}_{code}_{string.Join("+", folderKeys.Select(f => f.Split('/')[^1]))}{(release.Reissue != null ? "_reissue" : only != null ? "_top-up" : "")}");
    Console.WriteLine($"{items.Count} drawings; {items.Count(x => x.Pass)} pass the checks before export. Work folder: {work}");
    if (!args.Contains("--no-export")) await release.ExportAndCheckAsync(items, code, work, Path.Combine(work, "copy"));
    Console.WriteLine();
    Console.WriteLine(release.Report(items, folderKey, code, dry: true, work));
    return items.All(x => x.Pass) ? 0 : 1;
}

static List<string> Split(string line)
{
    var words = new List<string>();
    var current = new System.Text.StringBuilder();
    bool quoted = false, any = false;
    foreach (var c in line)
    {
        if (c == '"') { quoted = !quoted; any = true; }
        else if (char.IsWhiteSpace(c) && !quoted) { if (any) words.Add(current.ToString()); current.Clear(); any = false; }
        else { current.Append(c); any = true; }
    }
    if (any) words.Add(current.ToString());
    return words;
}

static string ReadHidden(string prompt)
{
    Console.Write(prompt);
    var chars = new List<char>();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter) break;
        if (key.Key == ConsoleKey.Backspace) { if (chars.Count > 0) chars.RemoveAt(chars.Count - 1); }
        else if (!char.IsControl(key.KeyChar)) chars.Add(key.KeyChar);
    }
    Console.WriteLine();
    return new string(chars.ToArray());
}

// Who admin jobs run as: Grant's SSO login. Locks they take for a moment (move, remove) show this name.
static partial class Program
{
    const string AdminEmail = AdminCliLogin;
    public const string AdminCliLogin = "pdm-admin"; // the login the admin CLI's check-outs are under
    const string AdminName = "Grant Elliott";
}
