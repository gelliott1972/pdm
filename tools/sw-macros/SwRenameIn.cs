// SwRenameIn (29 Nov 2026, A235 rehearsal step 0): rename parts the way SOLIDWORKS does it by hand. Open <top> fully resolved,
// then for each <old>=<new> pair Save As (not copy) the part, which is open as a reference, to <new>; the open assemblies
// that use it now point at <new>. Then save every assembly that changed (Save3 with save-referenced) and report, per open
// assembly, how many components still use an old file. Old files are left on disk (remove them after a reference check).
// Only under C:\PDM-work\ (P:\ files need check-out and pdm move; not done by this tool).
// A245: with --checked-out also P:\ files: every open assembly that uses an old part directly must be writable (checked out)
// before the Save As, and then only those assemblies are saved, one by one (no save-referenced). Several tops: "a;b;c".
// Usage: SwRenameIn <top.SLDASM>[;<top2>...] <config> <old part>=<new part> [...] [--checked-out]
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwRenameIn.exe SwRenameIn.cs

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwRenameIn
{
    static int Main(string[] a)
    {
        bool co = a.Contains("--checked-out"); a = a.Where(x => x != "--checked-out").ToArray();
        if (a.Length < 3) { Console.Error.WriteLine("Usage: SwRenameIn <top.SLDASM>[;<top2>...] <config> <old part>=<new part> [...] [--checked-out]"); return 2; }
        var tops = a[0].Split(';').Select(Path.GetFullPath).ToList(); string top = tops[0];
        var pairs = a.Skip(2).Select(p => p.Split('=')).Select(p => Tuple.Create(Path.GetFullPath(p[0]), Path.GetFullPath(p[1]))).ToList();
        foreach (var f in tops.Concat(pairs.SelectMany(p => new[] { p.Item1, p.Item2 })))
        {
            bool okp = f.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase) || (co && f.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase) && f.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) < 0);
            if (!okp) { Console.Error.WriteLine("REFUSED: only copies under C:\\PDM-work\\, or P:\\ with --checked-out: " + f); return 2; }
        }
        if (co) foreach (var p in pairs) if ((File.GetAttributes(p.Item1) & FileAttributes.ReadOnly) != 0) { Console.Error.WriteLine("REFUSED: not checked out " + p.Item1); return 2; }
        foreach (var p in pairs) if (File.Exists(p.Item2)) { Console.Error.WriteLine("REFUSED: exists already " + p.Item2); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        ModelDoc2 doc = null;
        foreach (var t in tops)
        {
            var d = sw.OpenDoc6(t, (int)swDocumentTypes_e.swDocASSEMBLY, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, a[1], ref e, ref w);
            if (d == null) { Console.WriteLine("FAILED\topen " + t + " " + e); sw.CloseAllDocuments(true); return 3; }
            ((AssemblyDoc)d).ResolveAllLightWeightComponents(false); if (doc == null) doc = d;
        }
        int rc = 0;
        try
        {
            var oldU = pairs.Select(p => p.Item1.ToUpperInvariant()).ToList();
            var users = new List<ModelDoc2>();
            foreach (ModelDoc2 od in (object[])sw.GetDocuments() ?? new object[0])
            {
                if (od.GetType() != (int)swDocumentTypes_e.swDocASSEMBLY) continue;
                var kids = (object[])((AssemblyDoc)od).GetComponents(true) ?? new object[0];
                if (kids.Cast<Component2>().Any(c => oldU.Contains((c.GetPathName() ?? "").ToUpperInvariant()))) users.Add(od);
            }
            Console.WriteLine("USERS\t" + users.Count + " open assemblies use an old part directly");
            foreach (var u in users) Console.WriteLine("  USER\t" + u.GetPathName());
            if (co)
            {
                var ro = users.Where(u => (File.GetAttributes(u.GetPathName()) & FileAttributes.ReadOnly) != 0).ToList();
                foreach (var u in ro) Console.WriteLine("  NOT CHECKED OUT\t" + u.GetPathName());
                if (ro.Count > 0) { Console.WriteLine("NOT SAVED\tnothing changed"); return 1; }
            }
            foreach (var p in pairs)
            {
                var pd = (ModelDoc2)sw.GetOpenDocumentByName(p.Item1);
                if (pd == null) { Console.WriteLine("FAILED\tnot open under the top: " + p.Item1); rc = 1; continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(p.Item2));
                int se = 0, sn = 0;
                bool ok = pd.Extension.SaveAs3(p.Item2, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref se, ref sn);
                Console.WriteLine("SAVEAS\t" + Path.GetFileName(p.Item1) + " -> " + p.Item2 + "\t" + ok + (ok ? "" : " error " + se));
                if (!ok) rc = 1;
            }
            // save the assemblies that changed, top included
            if (!co)
            {
                int se2 = 0, sn2 = 0;
                bool s = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent | (int)swSaveAsOptions_e.swSaveAsOptions_SaveReferenced, ref se2, ref sn2);
                Console.WriteLine("SAVE\ttop and referenced\t" + s + (s ? "" : " error " + se2));
                if (!s) rc = 1;
            }
            else if (rc == 0)
                foreach (var u in users)
                {
                    int se2 = 0, sn2 = 0; bool s = u.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se2, ref sn2);
                    Console.WriteLine("SAVE\t" + u.GetPathName() + "\t" + s + (s ? "" : " error " + se2)); if (!s) rc = 1;
                }
            // components still on an old file
            var olds = pairs.Select(p => p.Item1.ToUpperInvariant()).ToList();
            int left = 0, now = 0;
            var allc = new List<Component2>();
            foreach (var t in tops) { var td = (ModelDoc2)sw.GetOpenDocumentByName(t); if (td != null) allc.AddRange(((object[])((AssemblyDoc)td).GetComponents(false) ?? new object[0]).Cast<Component2>()); }
            foreach (Component2 c in allc)
            {
                var pn = (c.GetPathName() ?? "").ToUpperInvariant();
                if (olds.Contains(pn)) { left++; if (left <= 5) Console.WriteLine("  STILL OLD\t" + c.Name2); }
                if (pairs.Any(p => p.Item2.ToUpperInvariant() == pn)) now++;
            }
            Console.WriteLine("COMPONENTS\ton the new files " + now + "\tstill on an old file " + left);
            if (left > 0) rc = 1;
        }
        catch (Exception ex) { Console.WriteLine("FAILED\t" + ex.Message); rc = 3; }
        finally { sw.CloseAllDocuments(true); }
        return rc;
    }
}
