// SwRenameIn (29 Nov 2026, A235 rehearsal step 0): rename parts the way SOLIDWORKS does it by hand. Open <top> fully resolved,
// then for each <old>=<new> pair Save As (not copy) the part, which is open as a reference, to <new>; the open assemblies
// that use it now point at <new>. Then save every assembly that changed (Save3 with save-referenced) and report, per open
// assembly, how many components still use an old file. Old files are left on disk (remove them after a reference check).
// Only under C:\PDM-work\ (P:\ files need check-out and pdm move; not done by this tool).
// Usage: SwRenameIn <top.SLDASM> <config> <old part>=<new part> [...]
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwRenameIn.exe SwRenameIn.cs

using System;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwRenameIn
{
    static int Main(string[] a)
    {
        if (a.Length < 3) { Console.Error.WriteLine("Usage: SwRenameIn <top.SLDASM> <config> <old part>=<new part> [...]"); return 2; }
        string top = Path.GetFullPath(a[0]);
        var pairs = a.Skip(2).Select(p => p.Split('=')).Select(p => Tuple.Create(Path.GetFullPath(p[0]), Path.GetFullPath(p[1]))).ToList();
        foreach (var f in new[] { top }.Concat(pairs.SelectMany(p => new[] { p.Item1, p.Item2 })))
            if (!f.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: only copies under C:\\PDM-work\\: " + f); return 2; }
        foreach (var p in pairs) if (File.Exists(p.Item2)) { Console.Error.WriteLine("REFUSED: exists already " + p.Item2); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(top, (int)swDocumentTypes_e.swDocASSEMBLY, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, a[1], ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        int rc = 0;
        try
        {
            ((AssemblyDoc)doc).ResolveAllLightWeightComponents(false);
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
            int se2 = 0, sn2 = 0;
            bool s = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent | (int)swSaveAsOptions_e.swSaveAsOptions_SaveReferenced, ref se2, ref sn2);
            Console.WriteLine("SAVE\ttop and referenced\t" + s + (s ? "" : " error " + se2));
            if (!s) rc = 1;
            // components still on an old file
            var olds = pairs.Select(p => p.Item1.ToUpperInvariant()).ToList();
            int left = 0, now = 0;
            foreach (Component2 c in ((object[])((AssemblyDoc)doc).GetComponents(false) ?? new object[0]))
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
