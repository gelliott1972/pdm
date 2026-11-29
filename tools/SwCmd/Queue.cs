// The SOLIDWORKS gate's queue (APEX-A181, docs\briefs\sw-gate.md, 29 Nov). Files in desk\sw\ beside lock.json:
//   queue.json        {updatedAt, items:[{id, session, purpose, minutes, urgent, requestedAt}]}, in run order. Written
//                     only here, under queue.lock (a file opened with no sharing), as temp file then rename.
//   letthrough.json   {id, by, at} from the Desk: that item goes next (front, urgent). Applied on every SwCmd call.
//   pause.json        {requestedAt, by} from the Desk (Grant), or {requestedAt, by:"swcmd", for, reason} written here
//                     when an urgent item is at the front while someone else holds a round: the holder yields at its
//                     next safe point (exit 4, close-all, unlock); its unlock puts it back right behind the urgent item;
//                     the urgent session's unlock clears that pause.json.
// Commands: queue add --as <s> --purpose <t> --minutes <n> [--urgent] | queue list | queue remove --as <s> <id>
//           step --as <s> <text>   (the holder's lock.json "step")
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

static partial class SwCmd
{
    static string QueueFile { get { return Path.Combine(DeskSw, "queue.json"); } }
    static string QueueLockFile { get { return Path.Combine(DeskSw, "queue.lock"); } }
    static string LetThroughFile { get { return Path.Combine(DeskSw, "letthrough.json"); } }
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer();

    class QItem { public string id, session, purpose, requestedAt; public int minutes; public bool urgent; }
    class QFile { public string updatedAt; public List<QItem> items = new List<QItem>(); }
    class PauseInfo { public string by, forSession, reason; public bool Exists; }

    static string NowIso() { return DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"); }

    // Read-modify-write of queue.json by one SwCmd at a time (two `queue add` at once both land).
    static T WithQueue<T>(Func<QFile, Tuple<bool, T>> change)
    {
        Directory.CreateDirectory(DeskSw);
        FileStream gate = null;
        for (int i = 0; i < 100 && gate == null; i++)
        {
            try { gate = new FileStream(QueueLockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { System.Threading.Thread.Sleep(50); }
        }
        if (gate == null) throw new IOException("queue.lock is held by another SwCmd for over 5 s");
        using (gate)
        {
            var q = ReadQueue();
            var r = change(q);
            if (r.Item1) WriteQueue(q);
            return r.Item2;
        }
    }

    static QFile ReadQueue()
    {
        if (!File.Exists(QueueFile)) return new QFile();
        try
        {
            var q = Js.Deserialize<QFile>(File.ReadAllText(QueueFile));
            if (q == null) q = new QFile();
            if (q.items == null) q.items = new List<QItem>();
            q.items.RemoveAll(x => x == null || string.IsNullOrEmpty(x.id));
            return q;
        }
        catch (Exception ex) { throw new IOException(QueueFile + " can't be read (" + ex.Message + "); nothing changed"); }
    }

    static void WriteQueue(QFile q)
    {
        q.updatedAt = NowIso();
        string tmp = QueueFile + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
        File.WriteAllText(tmp, Js.Serialize(q));
        if (File.Exists(QueueFile)) File.Replace(tmp, QueueFile, null); else File.Move(tmp, QueueFile);
    }

    static PauseInfo ReadPause()
    {
        var p = new PauseInfo { Exists = File.Exists(PauseFile) };
        if (!p.Exists) return p;
        try
        {
            var d = Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(PauseFile)) ?? new Dictionary<string, object>();
            Func<string, string> s = k => d.ContainsKey(k) && d[k] != null ? d[k].ToString() : null;
            p.by = s("by"); p.forSession = s("for"); p.reason = s("reason");
            if (p.forSession != null) p.forSession = p.forSession.Trim().ToLowerInvariant();
            if (p.forSession == "") p.forSession = null;
        }
        catch { }   // unreadable: a plain pause for Grant
        return p;
    }

    static string PauseText(PauseInfo p)
    {
        return p.forSession == null ? "Grant has asked for SOLIDWORKS" : "let through for " + p.forSession + (p.reason != null ? " (" + p.reason + ")" : "");
    }

    // May this role use SOLIDWORKS while pause.json is there? Grant always; the session it was let through for.
    static bool PassesPause(PauseInfo p, string role) { return !p.Exists || role == "grant" || (p.forSession != null && p.forSession == role); }

    // Every call: a waiting letthrough.json moves its item to the front, marked urgent; then an urgent item at the front
    // while someone else holds a round asks that holder to yield (pause.json {for}).
    static void ApplyGate()
    {
        try
        {
            WithQueue<int>(q =>
            {
                bool changed = false;
                if (File.Exists(LetThroughFile))
                {
                    string id = null, by = null;
                    try
                    {
                        var d = Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(LetThroughFile)) ?? new Dictionary<string, object>();
                        id = d.ContainsKey("id") && d["id"] != null ? d["id"].ToString() : null;
                        by = d.ContainsKey("by") && d["by"] != null ? d["by"].ToString() : "grant";
                    }
                    catch { }
                    var it = q.items.FirstOrDefault(x => x.id == id);
                    if (it != null)
                    {
                        q.items.Remove(it); it.urgent = true; q.items.Insert(0, it); changed = true;
                        Console.Error.WriteLine("Let through (" + by + "): " + it.id + " " + it.session + " goes next.");
                    }
                    else Console.Error.WriteLine("letthrough.json asked for " + (id ?? "(no id)") + ", which isn't in the queue; cleared.");
                    try { File.Delete(LetThroughFile); } catch { }
                }
                var head = q.items.FirstOrDefault();
                if (head != null && head.urgent)
                {
                    var l = ReadLock();
                    if (l != null && !l.Unreadable && l.Kind == "round" && l.Holder != head.session && l.Holder != "grant" && !File.Exists(PauseFile))
                    {
                        string tmp = PauseFile + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
                        File.WriteAllText(tmp, "{\"requestedAt\":" + J(NowIso()) + ",\"by\":\"swcmd\",\"for\":" + J(head.session) + ",\"reason\":" + J("let through: " + head.purpose) + "}");
                        try { File.Move(tmp, PauseFile); Console.Error.WriteLine("Asked " + l.Holder + " to yield at its next safe point, for " + head.session + "."); }
                        catch (IOException) { try { File.Delete(tmp); } catch { } }   // a pause appeared meanwhile: leave it
                    }
                }
                return Tuple.Create(changed, 0);
            });
        }
        catch (IOException ex) { Console.Error.WriteLine("Queue: " + ex.Message); }
    }

    // When the lock is free: may this role take it? Grant always; else the queue's head, or anyone if it's empty.
    static string QueueRefusal(string role)
    {
        if (role == "grant") return null;
        var q = ReadQueue();
        if (q.items.Count == 0) return null;
        var head = q.items[0];
        if (head.session == role) return null;
        int mine = q.items.FindIndex(x => x.session == role);
        return "the queue's turn is " + head.session + " (" + head.id + ", " + head.purpose + ")"
            + (mine >= 0 ? "; you are number " + (mine + 1) : "; you aren't queued: queue add --as " + role + " --purpose ... --minutes N");
    }

    // Taking the lock: the caller's first queue item leaves the queue; its id goes into the lock.
    static string TakeQueueItem(string role)
    {
        return WithQueue<string>(q =>
        {
            var it = q.items.FirstOrDefault(x => x.session == role);
            if (it == null) return Tuple.Create(false, (string)null);
            q.items.Remove(it);
            return Tuple.Create(true, it.id);
        });
    }

    // A round yielding to a let-through goes back right behind the item it yielded for (or at the front if that one
    // already took the lock).
    static void Requeue(LockInfo l, string forSession)
    {
        WithQueue<int>(q =>
        {
            int minutes = 30;
            DateTime until;
            if (l.Until != null && DateTime.TryParse(l.Until, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out until))
                minutes = Math.Max(5, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes));
            var it = new QItem { id = NewId(), session = l.Holder, purpose = (l.Purpose ?? "") + " (yielded" + (l.Step != null ? ", at: " + l.Step : "") + ")", minutes = minutes, urgent = false, requestedAt = NowIso() };
            int at = q.items.FindIndex(x => x.session == forSession);
            q.items.Insert(at >= 0 ? at + 1 : 0, it);
            Console.WriteLine("Back in the queue as " + it.id + ", number " + (q.items.IndexOf(it) + 1) + (forSession != null ? " (behind " + forSession + ")." : " (first, for when Grant resumes)."));
            return Tuple.Create(true, 0);
        });
    }

    static string NewId() { return "q" + DateTime.UtcNow.ToString("MMddHHmmss") + Guid.NewGuid().ToString("N").Substring(0, 4); }

    static int QueueCommand(List<string> pos, Dictionary<string, string> opts, string role)
    {
        string sub = pos.Count > 0 ? pos[0].ToLowerInvariant() : "";
        try
        {
            if (sub == "list" && pos.Count == 1) { PrintQueue(); return 0; }
            if (sub == "add" && pos.Count == 1)
            {
                if (role == "unknown") { Console.Error.WriteLine("queue add needs --as <session>"); return 2; }
                int minutes;
                if (!opts.ContainsKey("minutes") || !int.TryParse(opts["minutes"], out minutes) || minutes < 1 || minutes > 24 * 60) { Console.Error.WriteLine("queue add needs --minutes <1..1440>"); return 2; }
                string purpose = opts.ContainsKey("purpose") ? opts["purpose"].Trim() : "";
                if (purpose == "") { Console.Error.WriteLine("queue add needs --purpose <text>"); return 2; }
                bool urgent = opts.ContainsKey("urgent");
                string msg = WithQueue<string>(q =>
                {
                    var had = q.items.FirstOrDefault(x => x.session == role);
                    if (had != null) return Tuple.Create(false, "!" + role + " is already queued as " + had.id + " (number " + (q.items.IndexOf(had) + 1) + "); queue remove it first to change it");
                    var it = new QItem { id = NewId(), session = role, purpose = purpose, minutes = minutes, urgent = urgent, requestedAt = NowIso() };
                    int at = urgent ? q.items.FindLastIndex(x => x.urgent) + 1 : q.items.Count;   // urgent: in front, behind earlier urgent ones
                    q.items.Insert(at, it);
                    return Tuple.Create(true, "Queued " + it.id + " for " + role + ", number " + (at + 1) + " of " + q.items.Count + (urgent ? " (urgent)" : ""));
                });
                if (msg.StartsWith("!")) { Console.Error.WriteLine("REFUSED: " + msg.Substring(1)); return 2; }
                Console.WriteLine(msg);
                ApplyGate();   // an urgent one at the front asks a holder to yield now
                return 0;
            }
            if (sub == "remove" && pos.Count == 2)
            {
                string id = pos[1];
                string msg = WithQueue<string>(q =>
                {
                    var it = q.items.FirstOrDefault(x => x.id == id);
                    if (it == null) return Tuple.Create(false, "!no queue item " + id);
                    if (it.session != role && role != "grant") return Tuple.Create(false, "!" + id + " is " + it.session + "'s; only it (or grant) can remove it");
                    q.items.Remove(it);
                    return Tuple.Create(true, "Removed " + id + " (" + it.session + ", " + it.purpose + ")");
                });
                if (msg.StartsWith("!")) { Console.Error.WriteLine("REFUSED: " + msg.Substring(1)); return 2; }
                Console.WriteLine(msg);
                return 0;
            }
        }
        catch (IOException ex) { Console.Error.WriteLine("Queue: " + ex.Message); return 3; }
        return Usage();
    }

    static void PrintQueue()
    {
        var q = ReadQueue();
        Console.WriteLine("Queue: " + (q.items.Count == 0 ? "empty" : q.items.Count + " waiting"));
        for (int i = 0; i < q.items.Count; i++)
        {
            var it = q.items[i];
            Console.WriteLine("  " + (i + 1) + ". " + it.id + "  " + it.session + "  about " + it.minutes + " min" + (it.urgent ? "  [urgent]" : "") + "  " + it.purpose + "  (since " + it.requestedAt + ")");
        }
    }

    static int Step(string role, List<string> pos)
    {
        string text = string.Join(" ", pos).Trim();
        if (text == "") return Usage();
        var l = ReadLock();
        if (l == null || l.Unreadable || l.Holder != role || l.Kind != "round") { Console.Error.WriteLine("REFUSED: " + role + " doesn't hold a round (step is for the holder)."); return 5; }
        l.Step = text;
        ReplaceLock(LockJson(l));
        Console.WriteLine("Step: " + text);
        return 0;
    }
}
