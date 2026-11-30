// SwGrout: the no-grout 10 mm change on LS-08X-06 and LS-08X-11 (Grant via Admin, 22 Nov 2026): floor plates 10 lower,
// roof plates 10 higher, screen unchanged. Read-only commands open P:\ files or copies under C:\PDM-work\. Commands
// that save write only to copies under C:\PDM-work\grout\ (the rehearsal) or, with --checked-out, to a P:\ file that is
// checked out here (writable); a read-only vault file is refused. Never M:\, Dropbox or .pdm.
//   read-only: mates <asm> [config] | dims <file> [config] | xforms <asm> <config> <out.txt> | eq <file> | floor <asm> [config]
//   saving:    setdims <file> <config|*> <dim>=<mm> ... | gv <part> <config> <global>=<value> ...
//              plane <asm> <plane> <offset mm> | feet <part> <sketch> <dim>=<mm> ... | setcomp <asm> <config> <comp> <cfg>
//              delcomp <asm> <file name> | matedist <asm> <mate> <add mm> | addcfg <part> <base config> <new config>
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwGrout.exe SwGrout.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwGrout
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static ISldWorks sw;
    static string Mm(double v) { return (v * 1000).ToString("0.###", Inv); }
    static string S(Func<string> f) { try { return f() ?? ""; } catch { return ""; } }

    static List<string> ErrNames(ModelDoc2 doc)
    {
        object f, c, w; doc.Extension.GetWhatsWrong(out f, out c, out w);
        var ef = f as object[]; var wf = w as bool[]; var r = new List<string>();
        if (ef != null) for (int i = 0; i < ef.Length; i++) if (!(wf != null && i < wf.Length && wf[i])) r.Add(S(() => ((Feature)ef[i]).Name));
        return r;
    }

    static HashSet<string> Pre = new HashSet<string>();

    static int Errors(ModelDoc2 doc, bool list)
    {
        object f, c, w; doc.Extension.GetWhatsWrong(out f, out c, out w);
        var ef = f as object[]; var wf = w as bool[]; int n = 0;
        if (ef != null)
            for (int i = 0; i < ef.Length; i++)
            {
                bool warn = wf != null && i < wf.Length && wf[i];
                string nm = S(() => ((Feature)ef[i]).Name);
                if (!warn && Pre.Contains(nm)) { if (list) Console.WriteLine("  pre-existing	" + nm); continue; }
                if (!warn) n++;
                if (list && i < 60) Console.WriteLine("  " + (warn ? "warning" : "error") + "\t" + S(() => ((Feature)ef[i]).Name));
            }
        return n;
    }

    static Feature FeatureNamed(ModelDoc2 doc, string name)
    {
        for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature()) if (f.Name == name) return f;
        throw new Exception("no feature " + name);
    }

    static double PlaneYv(Feature f) { return ((double[])((MathTransform)((RefPlane)f.GetSpecificFeature2()).Transform).ArrayData)[10]; }
    static string PlaneY(Feature f) { return Mm(PlaneYv(f)); }

    static string What(object r)
    {
        if (r == null) return "?";
        var face = r as Face2; if (face != null) return "face of " + S(() => ((Feature)face.GetFeature()).Name);
        var edge = r as Edge;
        if (edge != null)
        {
            var fs = edge.GetTwoAdjacentFaces2() as object[];
            return "edge of " + (fs == null ? "?" : string.Join(" / ", fs.Where(x => x != null).Select(x => S(() => ((Feature)((Face2)x).GetFeature()).Name))));
        }
        var vx = r as Vertex; if (vx != null) return "vertex";
        var sp = r as SketchPoint; if (sp != null) return "point of " + S(() => ((Feature)sp.GetSketch()).Name);
        var ss = r as SketchSegment; if (ss != null) return "line of " + S(() => ((Feature)ss.GetSketch()).Name);
        var ft = r as Feature; if (ft != null) return ft.GetTypeName2() + " " + ft.Name;
        var rp = r as RefPlane; if (rp != null) return "plane " + S(() => ((Feature)rp).Name);
        return r.GetType().Name;
    }

    // Work copies that saving commands may write (27 Nov: the weekend run's copies, APEX-A125). Never P:\, M:\ or .pdm.
    static bool WorkCopy(string f)
    {
        return f.StartsWith(@"C:\PDM-work\grout\", StringComparison.OrdinalIgnoreCase) || f.StartsWith(@"C:\PDM-work\weekend-2026-11-28\", StringComparison.OrdinalIgnoreCase);
    }

    static int Main(string[] a)
    {
        if (a.Length < 2) { Console.Error.WriteLine("Usage: SwGrout mates <asm> [config] | xforms <asm> <config> <out> | setdims <part> <config> <dim>=<mm> ..."); return 2; }
        // --checked-out (the live change, only after Grant's go): a command that saves may also write a P:\ vault file, but
        // only one that is checked out here (the PDM makes it writable; a read-only vault file is refused, as SwCmd does).
        // Read-only commands may open P:\ files. Never M:\ / Dropbox, never .pdm.
        bool checkedOut = a.Contains("--checked-out");
        a = a.Where(x => x != "--checked-out").ToArray();
        // --pre-errors-ok (A235, 29 Nov): rebuild errors already there after a full rebuild at open are listed and not counted
        bool preOk = a.Contains("--pre-errors-ok"); a = a.Where(x => x != "--pre-errors-ok").ToArray();
        string cmd = a[0], file = Path.GetFullPath(a[1]);
        bool write = cmd == "setdims" || cmd == "addfixed" || cmd == "todist" || cmd == "matesup" || cmd == "skpt" || cmd == "setmat" || cmd == "movelist" || cmd == "compsup" || cmd == "gvall" || cmd == "eqadd" || cmd == "setcomplist" || cmd == "updext" || (cmd == "movecomp" && !(a.Length > 5 && a[5] == "dry")) || (cmd == "wzdlen" && a.Length > 3) || cmd == "plane" || cmd == "addcfg" || cmd == "setcomp" || (cmd == "eq" && a.Length > 2) || cmd == "gv" || cmd == "feet" || cmd == "delcomp" || cmd == "matedist" || cmd == "rename" || cmd == "props" || cmd == "kitseed" || cmd == "repoint" || cmd == "resave" || cmd == "breaklink" || (cmd == "remate" && !(a.Length > 5 && a[5] == "dry")) || cmd == "kitcfg" || cmd == "kit2a" || (cmd == "movemates" && !a.Skip(5).Contains("dry")) || cmd == "brace" || cmd == "replcomp" || (cmd == "fixrel" && !(a.Length > 4 && a[4] == "dry")) || cmd == "delinst" || cmd == "renprops" || cmd == "renumber" || cmd == "setprops" || (cmd == "placekits" && !(a.Length > 8 && a[8] == "dry")) || (cmd == "kitholes" && !a.Skip(5).Contains("dry"));
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0)
        { Console.Error.WriteLine("REFUSED: never the Dropbox files or .pdm: " + file); return 2; }
        bool inVault = file.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase) || file.StartsWith(@"C:\PDM\", StringComparison.OrdinalIgnoreCase);
        if (cmd == "import") { if (!file.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: STEP only from C:\\PDM-work"); return 2; } }
        else if (write)
        {
            if (inVault)
            {
                if (!checkedOut) { Console.Error.WriteLine("REFUSED: a vault file is written only with --checked-out: " + file); return 2; }
                if (!File.Exists(file)) { Console.Error.WriteLine("REFUSED: no such vault file: " + file); return 2; }
                if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0) { Console.Error.WriteLine("REFUSED: the vault file is read-only, so it is not checked out: " + file); return 2; }
            }
            else if (!WorkCopy(file)) { Console.Error.WriteLine("REFUSED: writes only to C:\\PDM-work\\grout or C:\\PDM-work\\weekend-2026-11-28 copies, or checked-out P:\\ files"); return 2; }
        }
        else if (!inVault && !file.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: only P:\\ or copies under C:\\PDM-work"); return 2; }
        if (cmd == "xforms" && !Path.GetFullPath(a[3]).StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: output only under C:\\PDM-work"); return 2; }
        sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        if (cmd == "repoint")
        {
            // repoint <asm> <old path> <new path> [oldCfg=newCfg ...] [--checked-out] (anchors step, 22 Nov): every component
            // of <old path> in <asm> becomes <new path>, each keeping its instance and getting its configuration renamed by the
            // map. Read first (instance -> configuration), then SOLIDWORKS's ReplaceReferencedDocument on the closed file,
            // then the configurations set per instance number, rebuilt and saved. Same write rule as the other commands.
            string oldP = Path.GetFullPath(a[2]), newP = Path.GetFullPath(a[3]);
            var map = a.Skip(4).Select(m => m.Split(new[] { '=' }, 2)).ToDictionary(q => q[0], q => q[1]);
            int e1 = 0, w1 = 0;
            var rd = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocASSEMBLY, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly), "", ref e1, ref w1);
            if (rd == null) { Console.WriteLine("FAILED\topen " + e1); return 3; }
            var cfgOf = new Dictionary<string, string>();
            foreach (Component2 c in ((object[])((AssemblyDoc)rd).GetComponents(true) ?? new object[0]))
                if (string.Equals(c.GetPathName(), oldP, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileName(c.GetPathName()), Path.GetFileName(oldP), StringComparison.OrdinalIgnoreCase))
                    cfgOf[c.Name2.Substring(c.Name2.LastIndexOf('-') + 1)] = c.ReferencedConfiguration;
            sw.CloseDoc(rd.GetTitle());
            Console.WriteLine("BEFORE\t" + cfgOf.Count + " instances: " + string.Join(", ", cfgOf.GroupBy(kv => kv.Value).Select(g => g.Count() + " x " + g.Key)));
            if (cfgOf.Count == 0) { Console.WriteLine("FAILED\tno components of " + oldP); return 3; }
            bool rr = sw.ReplaceReferencedDocument(file, oldP, newP);
            Console.WriteLine("REPLACE REFERENCE\t" + rr);
            if (!rr) return 3;
            int e2 = 0, w2 = 0;
            var wd = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocASSEMBLY, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_OverrideDefaultLoadLightweight), "", ref e2, ref w2);
            if (wd == null) { Console.WriteLine("FAILED\topen after replace " + e2); return 3; }
            int prc = 0;
            try
            {
                var wa = (AssemblyDoc)wd; wa.ResolveAllLightWeightComponents(false);
                int set = 0, seen = 0;
                foreach (Component2 c in ((object[])wa.GetComponents(true) ?? new object[0]))
                {
                    if (!string.Equals(c.GetPathName(), newP, StringComparison.OrdinalIgnoreCase)) continue;
                    seen++;
                    string num = c.Name2.Substring(c.Name2.LastIndexOf('-') + 1), oc, nc2;
                    if (!cfgOf.TryGetValue(num, out oc)) { Console.WriteLine("PROBLEM\tno earlier configuration for " + c.Name2); prc = 1; continue; }
                    if (!map.TryGetValue(oc, out nc2)) nc2 = oc;
                    c.ReferencedConfiguration = nc2;
                    if (c.ReferencedConfiguration == nc2) set++; else { Console.WriteLine("PROBLEM\t" + c.Name2 + " did not take " + nc2); prc = 1; }
                }
                wd.ForceRebuild3(false);
                int er = Errors(wd, true);
                var now = ((object[])wa.GetComponents(true) ?? new object[0]).Cast<Component2>().Where(c => string.Equals(c.GetPathName(), newP, StringComparison.OrdinalIgnoreCase)).GroupBy(c => c.ReferencedConfiguration).Select(g => g.Count() + " x " + g.Key);
                int left = ((object[])wa.GetComponents(true) ?? new object[0]).Cast<Component2>().Count(c => string.Equals(Path.GetFileName(c.GetPathName()), Path.GetFileName(oldP), StringComparison.OrdinalIgnoreCase));
                Console.WriteLine("AFTER\t" + seen + " instances of " + Path.GetFileName(newP) + ": " + string.Join(", ", now) + "\tconfigurations set " + set + "\told file left " + left + "\terrors " + er);
                if (seen != cfgOf.Count || left > 0 || er > 0) prc = 1;
                if (prc == 0) { int se = 0, swn = 0; bool ok = wd.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref swn); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + se); if (!ok) prc = 1; }
                else Console.WriteLine("NOT SAVED");
            }
            finally { sw.CloseDoc(wd.GetTitle()); }
            return prc;
        }
        if (cmd == "import")
        {
            // import <file.step> <out.SLDPRT>: STEP into a part (one part, bodies kept), saved only under C:\PDM-work\grout\
            string outp = Path.GetFullPath(a[2]);
            if (!outp.StartsWith(@"C:\PDM-work\grout\", StringComparison.OrdinalIgnoreCase) || File.Exists(outp)) { Console.Error.WriteLine("REFUSED: output only new, under C:\\PDM-work\\grout"); return 2; }
            var imp = (ImportStepData)sw.GetImportFileData(file);
            if (imp != null) imp.MapConfigurationData = true;
            int ie = 0;
            var idoc = sw.LoadFile4(file, "r", imp, ref ie) as ModelDoc2;
            if (idoc == null) { Console.WriteLine("FAILED\timport error " + ie); return 3; }
            Console.WriteLine("IMPORTED\t" + idoc.GetTitle() + "\ttype " + idoc.GetType() + "\terror " + ie);
            int irc = 0;
            try
            {
                if (idoc.GetType() != (int)swDocumentTypes_e.swDocPART) { Console.WriteLine("PROBLEM\tthe STEP came in as an assembly, not one part"); irc = 1; }
                else
                {
                    var bodies = (object[])((PartDoc)idoc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0];
                    var box = (double[])((PartDoc)idoc).GetPartBox(true);
                    Console.WriteLine("BODIES\t" + bodies.Length + "\tBOX\t" + Mm(box[0]) + ".." + Mm(box[3]) + ", " + Mm(box[1]) + ".." + Mm(box[4]) + ", " + Mm(box[2]) + ".." + Mm(box[5]));
                    int se = 0, swn = 0;
                    bool ok = idoc.Extension.SaveAs3(outp, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref se, ref swn);
                    Console.WriteLine(ok ? "SAVED\t" + outp : "SAVE FAILED\t" + se);
                    if (!ok) irc = 1;
                }
            }
            finally { sw.CloseDoc(idoc.GetTitle()); }
            return irc;
        }
        int type = file.EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase) ? (int)swDocumentTypes_e.swDocASSEMBLY : (int)swDocumentTypes_e.swDocPART;
        int e = 0, w = 0;
        var t0 = DateTime.Now;
        string cfgArg = a.Length > 2 && cmd != "plane" && cmd != "feet" && cmd != "delcomp" && cmd != "matedist" && cmd != "props" && cmd != "kitseed" && cmd != "remate" && cmd != "placekits" && cmd != "movemates" && cmd != "fixrel" && cmd != "delinst" && cmd != "renprops" && cmd != "renumber" && cmd != "nearpt" && cmd != "geomcfg" && cmd != "addfixed" && cmd != "todist" && cmd != "matesup" && cmd != "skpt" && cmd != "setmat" && cmd != "movelist" && cmd != "gvall" && cmd != "eqadd" && cmd != "setcomplist" && cmd != "updext" && cmd != "movecomp" && cmd != "wzdlen" && cmd != "snap" && cmd != "snapsel" && cmd != "snapsec" && cmd != "brace" && cmd != "replcomp" && cmd != "kitholes" ? a[2] : "";
        // --preload <file> (D, 28 Nov): open that file (read-only) first and keep it open, e.g. the skeleton an Insert Part refers to
        int pli = Array.IndexOf(a, "--preload");
        if (pli >= 0 && pli + 1 < a.Length)
        {
            int pe0 = 0, pw0 = 0;
            string pf = Path.GetFullPath(a[pli + 1]);
            var pdoc = sw.OpenDoc6(pf, pf.EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase) ? (int)swDocumentTypes_e.swDocASSEMBLY : (int)swDocumentTypes_e.swDocPART, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly), "", ref pe0, ref pw0);
            Console.WriteLine("PRELOADED	" + pf + "	" + (pdoc != null));
            a = a.Where((x, i) => i != pli && i != pli + 1).ToArray();
        }
        var doc = sw.OpenDoc6(file, type, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_OverrideDefaultLoadLightweight)
            | (write ? 0 : (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly), (cfgArg == "*" ? "" : cfgArg), ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\tcould not open " + file + " (" + e + ")"); return 3; }
        if (!string.Equals(doc.GetPathName(), file, StringComparison.OrdinalIgnoreCase)) { sw.CloseDoc(doc.GetTitle()); Console.WriteLine("FAILED\tSOLIDWORKS gave " + doc.GetPathName()); return 3; }
        Console.WriteLine("OPENED\t" + file + "\t" + ((Configuration)doc.GetActiveConfiguration()).Name + "\terrors " + e + " warnings " + w);
        if (preOk) { doc.ForceRebuild3(false); Pre = new HashSet<string>(ErrNames(doc)); Console.WriteLine("PRE-EXISTING	" + Pre.Count + " errors after a full rebuild: " + string.Join(", ", Pre)); }
        int rc = 0;
        try
        {
            if (cmd == "mates")
            {
                if (cfgArg != "") doc.ShowConfiguration2(cfgArg);
                if (type == (int)swDocumentTypes_e.swDocASSEMBLY) ((AssemblyDoc)doc).ResolveAllLightWeightComponents(false);
                doc.ForceRebuild3(false);
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                {
                    if (f.GetTypeName2() != "MateGroup") continue;
                    for (var m = (Feature)f.GetFirstSubFeature(); m != null; m = (Feature)m.GetNextSubFeature())
                    {
                        var mate = m.GetSpecificFeature2() as Mate2;
                        if (mate == null) continue;
                        var ents = new List<string>();
                        for (int k = 0; k < mate.GetMateEntityCount(); k++)
                        {
                            var me = mate.MateEntity(k);
                            // 28 Nov (B redo): the entity's point and direction in the assembly's axes (mm), to see which mates fix Y
                            string geo = S(() => { var ep = (double[])me.EntityParams; return " @(" + string.Join(" ", ep.Take(3).Select(v => Math.Round(v * 1000, 1).ToString(Inv))) + " / " + string.Join(" ", ep.Skip(3).Take(3).Select(v => Math.Round(v, 3).ToString(Inv))) + ")"; });
                            ents.Add(S(() => me.ReferenceComponent.Name2) + " : " + S(() => What(me.Reference)) + geo);
                        }
                        bool warn; int code = m.GetErrorCode2(out warn);
                        string extra = "";
                        if (mate.Type == (int)swMateType_e.swMateSLOT)
                            extra = "\tslot constraint " + S(() => ((SlotMateFeatureData)m.GetDefinition()).Constraint.ToString() + " (0 free, 1 centre, 2 distance, 3 percent)");
                        Console.WriteLine("MATE\t" + m.Name + "\t" + (swMateType_e)mate.Type + extra + (m.IsSuppressed() ? "\tSUPPRESSED" : "") + (code != 0 ? "\tERROR " + code : "") + "\t" + string.Join("\t| ", ents));
                    }
                }
            }
            else if (cmd == "dims")
            {
                // dims <file> [config]: every feature (with sub-features) in order: type, suppression, parents, its dimensions
                if (cfgArg != "") doc.ShowConfiguration2(cfgArg);
                doc.ForceRebuild3(false);
                Action<Feature, string> show = null;
                show = (f, ind) =>
                {
                    var dims = new List<string>();
                    for (var dd = f.GetFirstDisplayDimension() as DisplayDimension; dd != null; dd = f.GetNextDisplayDimension(dd) as DisplayDimension)
                    {
                        var d = dd.GetDimension2(0);
                        dims.Add(d.FullName + "=" + Mm(((double[])d.GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null))[0]) + (d.DrivenState == (int)swDimensionDrivenState_e.swDimensionDriven ? "(driven)" : ""));
                    }
                    var par = ((object[])f.GetParents() ?? new object[0]).Cast<Feature>().Select(p => p.Name);
                    string t = f.GetTypeName2();
                    if (t == "MateGroup" || t == "Reference" || t.EndsWith("Folder") || t == "HistoryFolder") return;
                    Console.WriteLine("FEAT\t" + ind + f.Name + "\t" + t + (f.IsSuppressed() ? "\tSUPPRESSED" : "") + "\tparents: " + string.Join(", ", par) + (dims.Count > 0 ? "\t" + string.Join("  ", dims) : ""));
                    if (t != "ProfileFeature")
                        for (var s = (Feature)f.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature()) show(s, ind + "  ");
                };
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature()) show(f, "");
                if (type == (int)swDocumentTypes_e.swDocPART)
                {
                    var mu = (MathUtility)sw.GetMathUtility();
                    for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                    {
                        var sk = f.GetSpecificFeature2() as Sketch;
                        if (sk == null || f.IsSuppressed()) continue;
                        var toModel = (MathTransform)sk.ModelToSketchTransform.Inverse();
                        foreach (SketchSegment sg in (object[])sk.GetSketchSegments() ?? new object[0])
                        {
                            var ln = sg as SketchLine; if (ln == null || sg.ConstructionGeometry) continue;
                            var p0 = (SketchPoint)ln.GetStartPoint2(); var p1 = (SketchPoint)ln.GetEndPoint2();
                            var a0 = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { p0.X, p0.Y, p0.Z })).MultiplyTransform(toModel)).ArrayData;
                            var a1 = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { p1.X, p1.Y, p1.Z })).MultiplyTransform(toModel)).ArrayData;
                            Console.WriteLine("LINE\t" + f.Name + "\t(" + string.Join(", ", a0.Select(Mm)) + ") -> (" + string.Join(", ", a1.Select(Mm)) + ")");
                        }
                    }
                    var box = (double[])((PartDoc)doc).GetPartBox(true);
                    Console.WriteLine("BOX\t" + Mm(box[0]) + ".." + Mm(box[3]) + ", " + Mm(box[1]) + ".." + Mm(box[4]) + ", " + Mm(box[2]) + ".." + Mm(box[5]));
                }
            }
            else if (cmd == "faces")
            {
                // faces <part> [config]: every solid body's faces by surface type, and the features (thread check, 24 Nov)
                foreach (Body2 b in (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0])
                {
                    var kinds = new Dictionary<string, int>();
                    foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                    {
                        var su = (Surface)f.GetSurface();
                        string k = su.IsPlane() ? "plane" : su.IsCylinder() ? "cylinder" : su.IsCone() ? "cone" : su.IsTorus() ? "torus" : su.IsSphere() ? "sphere" : su.IsSwept() ? "swept" : su.IsRevolved() ? "revolved" : su.IsBlending() ? "blend" : su.IsOffset() ? "offset" : su.IsParametric() ? "bspline" : "other(" + su.Identity() + ")";
                        kinds[k] = kinds.ContainsKey(k) ? kinds[k] + 1 : 1;
                    }
                    var bb = (double[])b.GetBodyBox();
                    Console.WriteLine("BODY\t" + b.Name + "\tfaces " + string.Join(", ", kinds.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " " + kv.Value)) + "\tbox " + Mm(bb[0]) + ".." + Mm(bb[3]) + ", " + Mm(bb[1]) + ".." + Mm(bb[4]) + ", " + Mm(bb[2]) + ".." + Mm(bb[5]));
                }
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                {
                    string tn = f.GetTypeName2();
                    if (tn.EndsWith("Folder") || tn == "MaterialFolder" || tn == "HistoryFolder" || tn == "SensorFolder" || tn == "DocsFolder" || tn == "DetailCabinet" || tn == "SelectionSetFolder" || tn == "EqnFolder" || tn == "CommentsFolder" || tn == "FavoriteFolder") continue;
                    Console.WriteLine("FEAT\t" + f.Name + "\t" + tn + (f.IsSuppressed() ? "\tSUPPRESSED" : ""));
                    for (var s = (Feature)f.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature())
                        Console.WriteLine("FEAT\t  " + s.Name + "\t" + s.GetTypeName2() + (s.IsSuppressed() ? "\tSUPPRESSED" : ""));
                }
            }
            else if (cmd == "holes")
            {
                // holes <part> [config] <diameter mm>: the axis points of every cylindrical face of that diameter (part axes)
                double dia = double.Parse(a[a.Length - 1], Inv) / 1000.0;
                var seen = new List<string>();
                foreach (Body2 b in (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0])
                    foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                    {
                        var su = (Surface)f.GetSurface(); if (!su.IsCylinder()) continue;
                        var cp = (double[])su.CylinderParams; if (Math.Abs(cp[6] * 2 - dia) > 1e-6) continue;
                        var bx = (double[])f.GetBox();
                        string s = "axis (" + string.Join(", ", cp.Skip(3).Take(3).Select(v => Math.Round(v, 3).ToString(Inv))) + ")\tface box centre (" + Mm((bx[0] + bx[3]) / 2) + ", " + Mm((bx[1] + bx[4]) / 2) + ", " + Mm((bx[2] + bx[5]) / 2) + ")";
                        if (!seen.Contains(s)) { seen.Add(s); Console.WriteLine("HOLE\t" + s); }
                    }
                Console.WriteLine("HOLES\t" + seen.Count);
            }
            else if (cmd == "floor")
            {
                // floor <asm> [config] (read-only, Admin 24 Nov, before the B/C square-edge exports): every horizontal plate body
                // in the assembly (any part, so weldment feet count too), with its underside and top in the top assembly's Y
                // (up), its size, what sits directly above it (the nearest body over its footprint and the gap) and anything
                // directly under it (grout). Fasteners, anchor kits and LED tiles (SKUS / PANELS folders) are left out.
                // "Plate": the body's Y extent is at most 30 mm and both X and Z extents are at least 80 mm.
                var asm = (AssemblyDoc)doc;
                asm.ResolveAllLightWeightComponents(false);
                doc.ForceRebuild3(false);
                var mu = (MathUtility)sw.GetMathUtility();
                var boxes = new List<Tuple<string, double[]>>();   // name, [x0 y0 z0 x1 y1 z1] in the top assembly (m)
                int grout = 0, kits = 0;
                foreach (Component2 k in (object[])asm.GetComponents(false) ?? new object[0])
                {
                    if (k.GetSuppression2() == (int)swComponentSuppressionState_e.swComponentSuppressed) continue;
                    string p = k.GetPathName() ?? "", fn = Path.GetFileName(p).ToUpperInvariant();
                    if (!fn.EndsWith(".SLDPRT")) continue;
                    if (fn.Contains("GROUT")) grout++;
                    if (fn.StartsWith("FAST-") || fn.StartsWith("MDL-ANCHOR")) { kits++; continue; }
                    if (p.IndexOf(@"\SKUS\", StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf(@"\PANELS\", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    var T = k.Transform2 as MathTransform; if (T == null) continue;
                    var Ti = (MathTransform)T.Inverse();
                    object info;
                    foreach (Body2 b in (object[])k.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0])
                    {
                        var bx = new double[6];
                        for (int ax = 0; ax < 3; ax++)
                            for (int sgn = -1; sgn <= 1; sgn += 2)
                            {
                                var dw = new double[3]; dw[ax] = sgn;
                                var dp = (double[])((MathVector)((MathVector)mu.CreateVector(dw)).MultiplyTransform(Ti)).ArrayData;
                                double px, py, pz;
                                b.GetExtremePoint(dp[0], dp[1], dp[2], out px, out py, out pz);
                                var q = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { px, py, pz })).MultiplyTransform(T)).ArrayData;
                                bx[sgn < 0 ? ax : ax + 3] = q[ax];
                            }
                        boxes.Add(Tuple.Create(k.Name2 + "  [" + S(() => b.Name) + "]  " + Path.GetFileName(p) + " <" + k.ReferencedConfiguration + ">", bx));
                    }
                }
                Func<double[], double[], bool> over = (u, v) => u[0] < v[3] - 1e-4 && v[0] < u[3] - 1e-4 && u[2] < v[5] - 1e-4 && v[2] < u[5] - 1e-4;
                var plates = boxes.Where(t => t.Item2[4] - t.Item2[1] <= 0.030 + 1e-6 && t.Item2[3] - t.Item2[0] >= 0.080 && t.Item2[5] - t.Item2[2] >= 0.080)
                    .OrderBy(t => t.Item2[1]).ThenBy(t => t.Item2[0]).ThenBy(t => t.Item2[2]).ToList();
                Console.WriteLine("BODIES\t" + boxes.Count + "\thorizontal plates " + plates.Count + "\tfastener/kit parts left out " + kits + "\tgrout parts " + grout);
                foreach (var pl in plates)
                {
                    var u = pl.Item2;
                    // nearest body above the footprint (its underside at or above the plate top, less 0.5 mm) and any body under it
                    var above = boxes.Where(t => !ReferenceEquals(t, pl) && over(u, t.Item2) && t.Item2[1] >= u[4] - 0.0005).OrderBy(t => t.Item2[1]).FirstOrDefault();
                    var under = boxes.Where(t => !ReferenceEquals(t, pl) && over(u, t.Item2) && t.Item2[4] <= u[1] + 0.0005 && t.Item2[4] >= u[1] - 0.5).OrderByDescending(t => t.Item2[4]).FirstOrDefault();
                    Console.WriteLine("PLATE\tunderside " + Mm(u[1]) + "\ttop " + Mm(u[4]) + "\tt " + Mm(u[4] - u[1]) + "\t" + Mm(u[3] - u[0]) + " x " + Mm(u[5] - u[2])
                        + "\tcentre X " + Mm((u[0] + u[3]) / 2) + " Z " + Mm((u[2] + u[5]) / 2)
                        + "\tabove " + (above == null ? "nothing" : "gap " + Mm(above.Item2[1] - u[4]) + " " + above.Item1)
                        + "\tunder " + (under == null ? "nothing" : "gap " + Mm(u[1] - under.Item2[4]) + " " + under.Item1)
                        + "\t" + pl.Item1);
                }
                foreach (var g in plates.GroupBy(t => Math.Round(t.Item2[1] * 1000, 2)).OrderBy(g => g.Key))
                    Console.WriteLine("LEVEL\tunderside " + g.Key.ToString("0.##", Inv) + "\t" + g.Count() + " plates\t" + string.Join(", ", g.Select(t => Mm(t.Item2[4] - t.Item2[1]) + " thick").Distinct()));
                Console.WriteLine("LOWEST BODY\t" + Mm(boxes.Min(t => t.Item2[1])) + "\t" + boxes.OrderBy(t => t.Item2[1]).First().Item1);
            }
            else if (cmd == "xforms")
            {
                var asm = (AssemblyDoc)doc;
                asm.ResolveAllLightWeightComponents(false);
                doc.ForceRebuild3(false);
                var lines = new List<string>();
                foreach (Component2 k in (object[])asm.GetComponents(false) ?? new object[0])
                {
                    if (k.GetSuppression2() == (int)swComponentSuppressionState_e.swComponentSuppressed) continue;
                    var t = k.Transform2; string pos = "-";
                    if (t != null) { var d = (double[])t.ArrayData; pos = string.Join(" ", d.Take(9).Select(v => Math.Round(v, 5).ToString("0.#####", Inv))) + " | " + Mm(d[9]) + " " + Mm(d[10]) + " " + Mm(d[11]); }
                    lines.Add("COMP\t" + k.Name2 + "\t" + Path.GetFileName(k.GetPathName()) + "\t<" + k.ReferencedConfiguration + ">\t" + pos);
                }
                lines.Sort(StringComparer.Ordinal);
                File.WriteAllLines(Path.GetFullPath(a[3]), lines);
                Console.WriteLine("POSITIONS\t" + lines.Count + " active components");
                Console.WriteLine("WHATSWRONG\t" + Errors(doc, true) + " errors");
            }
            else if (cmd == "setdims")
            {
                // config "*" = every configuration (a part with one length), otherwise that configuration only
                bool all = cfgArg == "*";
                if (all) cfgArg = ((Configuration)doc.GetActiveConfiguration()).Name;
                doc.ShowConfiguration2(cfgArg);
                if (((Configuration)doc.GetActiveConfiguration()).Name != cfgArg) throw new Exception("no configuration " + cfgArg);
                int scope = all ? (int)swInConfigurationOpts_e.swAllConfiguration : (int)swInConfigurationOpts_e.swThisConfiguration;
                foreach (var kv in a.Skip(3))
                {
                    var p = kv.Split('=');
                    var dim = (Dimension)doc.Parameter(p[0]);
                    if (dim == null) throw new Exception("no dimension " + p[0]);
                    double old = ((double[])dim.GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null))[0];
                    int r = dim.SetSystemValue3(double.Parse(p[1], Inv) / 1000.0, scope, null);
                    doc.ForceRebuild3(false);
                    double now = ((double[])dim.GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null))[0];
                    Console.WriteLine("SET\t" + cfgArg + "\t" + p[0] + "\t" + Mm(old) + " -> " + Mm(now) + "\t(result " + r + ")");
                    if (Math.Abs(now * 1000 - double.Parse(p[1], Inv)) > 1e-6) { Console.WriteLine("PROBLEM\tvalue not taken"); rc = 1; }
                }
                // the other configurations must not change: check their values of the same dimensions and their errors
                foreach (string c in (string[])doc.GetConfigurationNames())
                {
                    doc.ShowConfiguration2(c); doc.ForceRebuild3(false);
                    int er = Errors(doc, false);
                    var vals = a.Skip(3).Select(kv => kv.Split('=')[0]).Select(n => Mm(((double[])((Dimension)doc.Parameter(n)).GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null))[0]));
                    Console.WriteLine("CONFIG\t" + c + "\t" + string.Join(" ", vals) + "\terrors " + er);
                    if (er > 0) rc = 1;
                }
                doc.ShowConfiguration2(cfgArg);
                if (rc == 0)
                {
                    bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w);
                    Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e);
                    if (!ok) rc = 1;
                }
                else Console.WriteLine("NOT SAVED\tproblems above");
            }
            else if (cmd == "eq")
            {
                // eq <file>: equations and design table, read-only
                var em = doc.GetEquationMgr();
                Console.WriteLine("EQUATIONS\t" + em.GetCount() + "\tlinked file " + S(() => em.LinkToFile ? em.FilePath : "-"));
                for (int i = 0; i < em.GetCount(); i++) Console.WriteLine("  EQ\t" + em.Equation[i] + "\t= " + em.Value[i].ToString(Inv) + (em.GlobalVariable[i] ? "\tglobal" : ""));
                var dt = doc.GetDesignTable() as DesignTable;
                Console.WriteLine("DESIGN TABLE\t" + (dt == null ? "none" : "yes"));
                if (dt != null)
                {
                    bool att = dt.Attach();
                    if (!att) att = dt.EditTable2(false) != null;
                    int rows = dt.GetRowCount(), cols = dt.GetColumnCount();
                    Console.WriteLine("  opened " + att + "\tsize " + rows + " rows x " + cols + " columns\tstart row " + dt.GetStartRowNumber() + " col " + dt.GetStartColumnNumber());
                    for (int r = 0; r <= Math.Min(rows, 70); r++)
                        Console.WriteLine("  ROW " + r + "\t" + string.Join("\t", Enumerable.Range(0, cols + 1).Select(c => r == 0 ? S(() => dt.GetHeaderText(c)) : S(() => dt.GetEntryText(r, c)))));
                    // eq <file> <config> <column>=<value> ...: set cells (rehearsal copies only), update, rebuild, show the lengths
                    if (a.Length > 3 && file.StartsWith(@"C:\PDM-work\grout\", StringComparison.OrdinalIgnoreCase))
                    {
                        int title = 0;
                        int row = Enumerable.Range(0, rows + 1).FirstOrDefault(r => S(() => dt.GetEntryText(r, 0)) == a[2]);
                        if (row <= title) throw new Exception("no row " + a[2]);
                        foreach (var kv in a.Skip(3))
                        {
                            var p = kv.Split('=');
                            int col = Enumerable.Range(0, cols + 1).FirstOrDefault(c => S(() => dt.GetHeaderText(c)) == p[0]);
                            if (col == 0) throw new Exception("no column " + p[0]);
                            string old = dt.GetEntryText(row, col);
                            dt.SetEntryText(row, col, p[1]);
                            Console.WriteLine("CELL\t" + a[2] + "\t" + p[0] + "\t" + old + " -> " + dt.GetEntryText(row, col));
                        }
                        bool up = dt.UpdateTable((int)swDesignTableUpdateOptions_e.swUpdateDesignTableAll, true);
                        Console.WriteLine("UPDATE\t" + up);
                        dt.Detach();
                        foreach (string c in (string[])doc.GetConfigurationNames())
                        {
                            doc.ShowConfiguration2(c); doc.ForceRebuild3(false);
                            Console.WriteLine("CONFIG\t" + c + "\tlength " + Mm(((double[])((Dimension)doc.Parameter("D1@MEMBER_SKETCH")).GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null))[0])
                                + "\tplate start " + Mm(((double[])((Dimension)doc.Parameter("D1@PLATE_POSITION_SKETCH")).GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null))[0]) + "\terrors " + Errors(doc, false));
                        }
                        bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w);
                        Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e);
                    }
                    else dt.Detach();
                }
            }
            else if (cmd == "setcomplist")
            {
                // setcomplist <asm> <list.tsv> (D, 28 Nov): "<asm config><TAB><top-level component><TAB><new referenced config>" per
                // line; one open, every change made and read back, rebuild per configuration, save once only with 0 problems
                // and 0 errors. Top-level components are found by name among the root's children (not GetComponentByName).
                var asm = (AssemblyDoc)doc;
                var jobs = File.ReadAllLines(a[2]).Where(l => l.Trim() != "" && !l.StartsWith("#")).Select(l => l.Split('	')).ToList();
                int bad = 0, done = 0;
                foreach (var g in jobs.GroupBy(j => j[0]))
                {
                    doc.ShowConfiguration2(g.Key);
                    if (((Configuration)doc.GetActiveConfiguration()).Name != g.Key) { Console.WriteLine("PROBLEM	no configuration " + g.Key); bad++; continue; }
                    var top = new Dictionary<string, Component2>();
                    foreach (Component2 c0 in (object[])((Component2)((Configuration)doc.GetActiveConfiguration()).GetRootComponent3(true)).GetChildren() ?? new object[0]) top[c0.Name2] = c0;
                    foreach (var j in g)
                    {
                        Component2 k; if (!top.TryGetValue(j[1], out k)) { Console.WriteLine("PROBLEM	" + g.Key + "	no component " + j[1]); bad++; continue; }
                        string old = k.ReferencedConfiguration;
                        k.ReferencedConfiguration = j[2];
                        if (k.ReferencedConfiguration != j[2]) { Console.WriteLine("PROBLEM	" + g.Key + "	" + j[1] + " stayed " + k.ReferencedConfiguration); bad++; continue; }
                        done++;
                        Console.WriteLine("COMPONENT	" + g.Key + "	" + j[1] + "	" + old + " -> " + j[2]);
                    }
                    doc.ForceRebuild3(false);
                    int e1 = Errors(doc, true);
                    if (e1 > 0) { Console.WriteLine("PROBLEM	" + g.Key + "	" + e1 + " rebuild errors"); bad++; }
                }
                Console.WriteLine("COUNT	" + done + " changed	" + bad + " problems");
                if (bad > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "updext")
            {
                // updext <part> [unlock] (D, 28 Nov): bring an Insert Part (Stock) copy of a skeleton up to date: the document's
                // UpdateExternalFileReferences, then (with "unlock", only if still old) UnlockAllExternalReferences; rebuild,
                // print the sketch-line lengths before and after, save only with 0 errors
                object r1 = null, r2 = null;
                r1 = "skipped";
                doc.ForceRebuild3(false);
                Console.WriteLine("UPDATE	UpdateExternalFileReferences -> " + r1);
                if (a.Length > 2 && a[2] == "unlock")
                {
                    try { doc.UnlockAllExternalReferences(); r2 = "called"; } catch (Exception ex) { r2 = "error " + ex.Message; }
                    doc.ForceRebuild3(false);
                    Console.WriteLine("UPDATE	UnlockAllExternalReferences -> " + r2);
                }
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	errors " + errs);
                if (errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "extrefs")
            {
                // extrefs <file> (read-only, D 28 Nov): every feature's external file references (model, status, config) and the
                // document's own external reference state
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                {
                    object models, feats, data, status, ents, comps, extra; int cfgOpt; string cfgName;
                    f.ListExternalFileReferences2(out models, out feats, out data, out status, out ents, out comps, out extra, out cfgOpt, out cfgName);
                    if (models == null) continue;
                    var ms = models as string[] ?? new string[0];
                    var sto = status as Array;
                    for (int i = 0; i < ms.Length; i++)
                        Console.WriteLine("EXTREF	" + f.Name + "	" + f.GetTypeName2() + "	" + ms[i] + "	status " + (sto != null && i < sto.Length ? Convert.ToString(sto.GetValue(i)) + " (0 in context, 1 locked, 2 broken?)" : "?") + "	config " + cfgName + "	" + (f.IsSuppressed() ? "SUPPRESSED" : ""));
                }
                object mods; object refs; int[] sts = null; object stobj;
                Console.WriteLine("DOC EXTREF COUNT	" + doc.GetExternalReferenceName());
            }
            else if (cmd == "sklines")
            {
                // sklines <part> <sketch> (read-only, D 28 Nov): every line and point of a sketch, in the sketch's own 2D coordinates (mm)
                var sk = FeatureNamed(doc, a[2]);
                if (sk == null) throw new Exception("no sketch " + a[2]);
                var ske = (Sketch)sk.GetSpecificFeature2();
                foreach (SketchSegment sg in (object[])ske.GetSketchSegments() ?? new object[0])
                {
                    var ln = sg as SketchLine; if (ln == null) continue;
                    var p0 = (SketchPoint)ln.GetStartPoint2(); var p1 = (SketchPoint)ln.GetEndPoint2();
                    Console.WriteLine("SEG	" + (sg.ConstructionGeometry ? "constr" : "line") + "	(" + Math.Round(p0.X * 1000, 3).ToString(Inv) + ", " + Math.Round(p0.Y * 1000, 3).ToString(Inv) + ") -> (" + Math.Round(p1.X * 1000, 3).ToString(Inv) + ", " + Math.Round(p1.Y * 1000, 3).ToString(Inv) + ")");
                }
            }
            else if (cmd == "eqadd")
            {
                // eqadd <file> "<equation>" ... (D, 28 Nov): add equations for all configurations, e.g. "D7@Tie_Beam_Centerline"="End_Plate_Thickness";
                // refuses one whose left side already has an equation; rebuild, save only with 0 errors
                var em = doc.GetEquationMgr();
                foreach (var eqs in a.Skip(2))
                {
                    string lhs = eqs.Split('=')[0].Replace(" ", "");
                    for (int i = 0; i < em.GetCount(); i++) if (em.Equation[i].Replace(" ", "").StartsWith(lhs + "=")) throw new Exception("already has an equation: " + em.Equation[i]);
                    int r = em.Add3(em.GetCount(), eqs, true, (int)swInConfigurationOpts_e.swAllConfiguration, null); if (r < 0) r = em.Add2(em.GetCount(), eqs, true);
                    em.EvaluateAll();
                    Console.WriteLine("EQ ADDED	" + eqs + "	(result " + r + ")" + (r >= 0 ? "	= " + em.Value[r] : ""));
                    if (r < 0) rc = 1;
                }
                doc.ForceRebuild3(false);
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	errors " + errs);
                if (rc != 0 || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "gvall")
            {
                // gvall <file> <global>=<value> ... (D, 28 Nov): set global variables for ALL configurations (gv's this-configuration
                // set returns -1 on parts like 08XXX-PLP-20 and the HB-SKEL skeletons), rebuild, save only with 0 errors.
                var em = doc.GetEquationMgr();
                foreach (var kv in a.Skip(2))
                {
                    var p = kv.Split('=');
                    int idx = Enumerable.Range(0, em.GetCount()).FirstOrDefault(i => em.Equation[i].Replace(" ", "").StartsWith("\"" + p[0] + "\"="));
                    if (!em.Equation[idx].Replace(" ", "").StartsWith("\"" + p[0] + "\"=")) throw new Exception("no global " + p[0]);
                    string old = em.Equation[idx];
                    int r = em.SetEquationAndConfigurationOption(idx, "\"" + p[0] + "\"= " + p[1], (int)swInConfigurationOpts_e.swAllConfiguration, null);
                    if (r < 0) { em.Equation[idx] = "\"" + p[0] + "\"= " + p[1]; r = 99; }
                    em.EvaluateAll();
                    doc.ForceRebuild3(false);
                    Console.WriteLine("GLOBAL	(all)	" + old + " -> " + em.Equation[idx] + "	= " + em.Value[idx] + "	(result " + r + ")");
                    if (Math.Abs(em.Value[idx] - double.Parse(p[1], Inv)) > 1e-9) rc = 1;
                }
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	errors " + errs);
                if (rc != 0 || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "gv")
            {
                // gv <part> <config> <global>=<value> ...: set global variables in that configuration only (rehearsal copies only),
                // then list every configuration's member length and plate start, so other configurations can be seen unchanged
                doc.ShowConfiguration2(cfgArg);
                if (((Configuration)doc.GetActiveConfiguration()).Name != cfgArg) throw new Exception("no configuration " + cfgArg);
                var em = doc.GetEquationMgr();
                foreach (var kv in a.Skip(3))
                {
                    var p = kv.Split('=');
                    int idx = Enumerable.Range(0, em.GetCount()).FirstOrDefault(i => em.Equation[i].Replace(" ", "").StartsWith("\"" + p[0] + "\"="));
                    if (!em.Equation[idx].Replace(" ", "").StartsWith("\"" + p[0] + "\"=")) throw new Exception("no global " + p[0]);
                    string old = em.Equation[idx];
                    int r = em.SetEquationAndConfigurationOption(idx, "\"" + p[0] + "\"= " + p[1], (int)swInConfigurationOpts_e.swThisConfiguration, null);
                    em.EvaluateAll();
                    doc.ForceRebuild3(false);
                    Console.WriteLine("GLOBAL\t" + cfgArg + "\t" + old + " -> " + em.Equation[idx] + "\t(result " + r + ")");
                }
                foreach (string c in (string[])doc.GetConfigurationNames())
                {
                    doc.ShowConfiguration2(c); doc.ForceRebuild3(false);
                    Console.WriteLine("CONFIG\t" + c + "\tlength " + Mm(((double[])((Dimension)doc.Parameter("D1@MEMBER_SKETCH")).GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null))[0])
                        + "\tplate start " + Mm(((double[])((Dimension)doc.Parameter("D1@PLATE_POSITION_SKETCH")).GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null))[0]) + "\terrors " + Errors(doc, false));
                }
                doc.ShowConfiguration2(cfgArg);
                bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w);
                Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e);
            }
            else if (cmd == "feet")
            {
                // feet <part> <sketch> <top dim>=<mm> <other dim>=<mm>: the 08x06-SFW-01 layout (22 Nov): the feet sit on the
                // origin (one foot coincident to it, the others horizontal to that foot). Hold the TOP instead: drop the
                // foot-to-origin relation, add a vertical dimension origin -> the top of that foot's leg (its present value),
                // then set the leg dimensions, so only the feet move. Rehearsal copies only.
                var feat = FeatureNamed(doc, a[2]);
                var sk = (Sketch)feat.GetSpecificFeature2();
                doc.ClearSelection2(true);
                feat.Select2(false, -1);
                doc.EditSketch();
                var rm = sk.RelationManager;
                SketchPoint origin = null, foot = null; double fx = 0, fy = 0;
                foreach (SketchRelation r in (object[])rm.GetRelations((int)swSketchRelationFilterType_e.swExternal) ?? new object[0])
                {
                    if (r.GetRelationType() != (int)swConstraintType_e.swConstraintType_COINCIDENT) continue;
                    var defs = (object[])r.GetDefinitionEntities2() ?? new object[0];
                    var ents = (object[])r.GetEntities() ?? new object[0];
                    origin = defs.OfType<SketchPoint>().FirstOrDefault(p => S(() => ((Feature)p.GetSketch()).Name) != a[2]);
                    foot = ents.OfType<SketchPoint>().FirstOrDefault(p => S(() => ((Feature)p.GetSketch()).Name) == a[2]) ?? defs.OfType<SketchPoint>().FirstOrDefault(p => S(() => ((Feature)p.GetSketch()).Name) == a[2]);
                    if (origin != null && foot != null) { fx = foot.X; fy = foot.Y; Console.WriteLine("DELETE RELATION\tfoot (" + Mm(foot.X) + ", " + Mm(foot.Y) + ") coincident to the origin\t" + rm.DeleteRelation(r)); break; }
                }
                if (origin == null || foot == null) throw new Exception("no foot-to-origin relation found");
                // the relation's objects are gone after the delete: look the points up again by position
                SketchPoint top = null;
                foot = ((object[])sk.GetSketchPoints2()).Cast<SketchPoint>().First(q => Math.Abs(q.X - fx) < 1e-6 && Math.Abs(q.Y - fy) < 1e-6);
                foreach (SketchSegment sg in (object[])sk.GetSketchSegments() ?? new object[0])
                {
                    var ln = sg as SketchLine; if (ln == null) continue;
                    var p0 = (SketchPoint)ln.GetStartPoint2(); var p1 = (SketchPoint)ln.GetEndPoint2();
                    if (Math.Abs(p0.X - foot.X) < 1e-6 && Math.Abs(p0.Y - foot.Y) < 1e-6 && Math.Abs(p1.X - foot.X) < 1e-6) top = p1;
                    if (Math.Abs(p1.X - foot.X) < 1e-6 && Math.Abs(p1.Y - foot.Y) < 1e-6 && Math.Abs(p0.X - foot.X) < 1e-6) top = p0;
                }
                if (top == null) throw new Exception("no vertical leg at the foot");
                var sd = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                doc.ClearSelection2(true);
                bool s1 = doc.Extension.SelectByID2("Point1@Origin", "EXTSKETCHPOINT", 0, 0, 0, false, 0, null, 0), s2 = top.Select4(true, sd);
                // no "Modify" box when the dimension is added (it waits for a click: the 22 Nov hang); put back after
                bool inputOn = sw.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
                sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);
                DisplayDimension dd;
                try { dd = doc.AddVerticalDimension2(top.X + 0.1, top.Y / 2, 0) as DisplayDimension; }
                finally { sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, inputOn); }
                Console.WriteLine("HOLD TOP\tvertical dimension origin -> (" + Mm(top.X) + ", " + Mm(top.Y) + ")\tselected " + s1 + "/" + s2 + "\t" + (dd == null ? "FAILED" : dd.GetDimension2(0).FullName + " = " + Mm(dd.GetDimension2(0).SystemValue) + " driven state " + dd.GetDimension2(0).DrivenState));
                if (dd == null) { doc.InsertSketch2(false); throw new Exception("could not add the holding dimension"); }
                // keep the leg on the origin's vertical too (the deleted relation also held X)
                doc.ClearSelection2(true);
                doc.Extension.SelectByID2("Point1@Origin", "EXTSKETCHPOINT", 0, 0, 0, false, 0, null, 0); top.Select4(true, sd);
                doc.SketchAddConstraints("sgVERTICALPOINTS2D");
                doc.ClearSelection2(true);
                foreach (var kv in a.Skip(3))
                {
                    var p = kv.Split('=');
                    var dim = (Dimension)doc.Parameter(p[0]);
                    double old = dim.SystemValue;
                    dim.SetSystemValue3(double.Parse(p[1], Inv) / 1000.0, (int)swInConfigurationOpts_e.swAllConfiguration, null);
                    Console.WriteLine("SET\t" + p[0] + "\t" + Mm(old) + " -> " + Mm(dim.SystemValue));
                }
                doc.ClearSelection2(true);
                doc.InsertSketch2(true);
                doc.ForceRebuild3(false);
                foreach (SketchSegment sg in (object[])sk.GetSketchSegments() ?? new object[0])
                {
                    var ln = sg as SketchLine; if (ln == null) continue;
                    var p0 = (SketchPoint)ln.GetStartPoint2(); var p1 = (SketchPoint)ln.GetEndPoint2();
                    Console.WriteLine("LINE\t(" + Mm(p0.X) + ", " + Mm(p0.Y) + ") -> (" + Mm(p1.X) + ", " + Mm(p1.Y) + ")");
                }
                Console.WriteLine("SKETCH\t" + Enum.GetName(typeof(swConstrainedStatus_e), sk.GetConstrainedStatus()));
                int er = 0;
                foreach (string c in (string[])doc.GetConfigurationNames()) { doc.ShowConfiguration2(c); doc.ForceRebuild3(false); int x = Errors(doc, true); er += x; Console.WriteLine("CONFIG\t" + c + "\terrors " + x); }
                if (er == 0) { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); }
                else { Console.WriteLine("NOT SAVED\terrors"); rc = 1; }
            }
            else if (cmd == "delcomp")
            {
                // delcomp <asm> <file name>: delete every top-level component of <asm> that uses that file (rehearsal copies only)
                var asm = (AssemblyDoc)doc;
                asm.ResolveAllLightWeightComponents(false);
                // A235 (29 Nov): errors already there after a full rebuild (e.g. 08A06-SFA-2T Coincident10) don't block the save; new ones do
                doc.ForceRebuild3(false);
                var errBefore = ErrNames(doc);
                if (errBefore.Count > 0) Console.WriteLine("PRE-EXISTING\terrors after a full rebuild, before the delete: " + string.Join(", ", errBefore));
                var top = (Component2)((Configuration)doc.GetActiveConfiguration()).GetRootComponent3(true);
                var kill =((object[])top.GetChildren() ?? new object[0]).Cast<Component2>()
                    .Where(c => string.Equals(Path.GetFileName(c.GetPathName()), a[2], StringComparison.OrdinalIgnoreCase)).ToList();
                var sd = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                doc.ClearSelection2(true);
                int sel = kill.Count(c => c.Select4(true, sd, false));
                bool del = sel > 0 && doc.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
                doc.ForceRebuild3(false);
                int left = ((object[])top.GetChildren() ?? new object[0]).Cast<Component2>().Count(c => string.Equals(Path.GetFileName(c.GetPathName()), a[2], StringComparison.OrdinalIgnoreCase));
                int er = Errors(doc, true);
                var errNew = ErrNames(doc).Where(x => !errBefore.Contains(x)).ToList();
                Console.WriteLine("DELETED\t" + a[2] + "\t" + sel + " selected of " + kill.Count + "\tdelete " + del + "\tleft " + left + "\terrors " + er + "\tnew errors " + errNew.Count + (errNew.Count > 0 ? " (" + string.Join(", ", errNew) + ")" : ""));
                if (left == 0 && errNew.Count == 0) { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); }
                else { Console.WriteLine("NOT SAVED"); rc = 1; }
            }
            else if (cmd == "matedist")
            {
                // matedist <asm> <mate> <add mm>: add to a distance mate's value (rehearsal copies only)
                Feature m = null; for (var g = (Feature)doc.FirstFeature(); g != null && m == null; g = (Feature)g.GetNextFeature()) if (g.GetTypeName2() == "MateGroup") m = g;
                Feature mf = null;
                for (var s = (Feature)m.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature()) if (s.Name == a[2]) mf = s;
                if (mf == null) throw new Exception("no mate " + a[2]);
                var md = (DistanceMateFeatureData)mf.GetDefinition();
                double old = md.Distance;
                md.Distance = old + double.Parse(a[3], Inv) / 1000.0;
                bool ok = mf.ModifyDefinition(md, doc, null);
                doc.ForceRebuild3(false);
                int er = Errors(doc, true);
                Console.WriteLine("MATEDIST\t" + a[2] + "\t" + Mm(old) + " -> " + Mm(((DistanceMateFeatureData)mf.GetDefinition()).Distance) + "\t" + ok + "\terrors " + er);
                if (ok && er == 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); }
                else { rc = 1; Console.WriteLine("NOT SAVED"); }
            }
            else if (cmd == "rename")
            {
                // rename <part> <old config> <new config> <file that uses it> ...: the users are opened first (so SOLIDWORKS
                // updates their references when the configuration is renamed), then the part; all are saved. Each user
                // must pass the same write rule as the part.
                var users = new List<ModelDoc2>();
                foreach (var u in a.Skip(4))
                {
                    string up = Path.GetFullPath(u);
                    bool uv = up.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase);
                    if (uv ? (!checkedOut || (File.GetAttributes(up) & FileAttributes.ReadOnly) != 0) : !WorkCopy(up))
                        throw new Exception("not writable here: " + up);
                    int ut = up.EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase) ? (int)swDocumentTypes_e.swDocASSEMBLY : up.EndsWith(".SLDDRW", StringComparison.OrdinalIgnoreCase) ? (int)swDocumentTypes_e.swDocDRAWING : (int)swDocumentTypes_e.swDocPART;
                    int ue = 0, uw = 0;
                    var ud = sw.OpenDoc6(up, ut, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref ue, ref uw);
                    if (ud == null || !string.Equals(ud.GetPathName(), up, StringComparison.OrdinalIgnoreCase)) throw new Exception("could not open " + up);
                    users.Add(ud);
                    Console.WriteLine("USER OPEN\t" + up);
                }
                try
                {
                    var cfg = (Configuration)doc.GetConfigurationByName(cfgArg);
                    if (cfg == null) throw new Exception("no configuration " + cfgArg);
                    cfg.Name = a[3];
                    Console.WriteLine("RENAMED\t" + cfgArg + " -> " + cfg.Name);
                    if (cfg.Name != a[3]) throw new Exception("rename not taken");
                    bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w);
                    Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e);
                    foreach (var ud in users)
                    {
                        ud.ForceRebuild3(false);
                        int ue = 0, uw = 0;
                        bool uok = ud.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref ue, ref uw);
                        Console.WriteLine((uok ? "SAVED\t" : "SAVE FAILED\t") + ud.GetPathName() + "\terrors " + Errors(ud, true));
                        if (!uok) rc = 1;
                    }
                }
                finally { foreach (var ud in users) sw.CloseDoc(ud.GetTitle()); }
            }
            else if (cmd == "props")
            {
                // props <part> <reference part> <old>=<new>: material and custom properties (file and each configuration of
                // the same name) copied from the reference part, with <old> replaced by <new> in the values. A property whose
                // reference value does not contain <old> keeps this part's own value if it has one.
                var sub = a[3].Split('=');
                int re = 0, rw = 0;
                var refDoc = sw.OpenDoc6(Path.GetFullPath(a[2]), (int)swDocumentTypes_e.swDocPART, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly), "", ref re, ref rw);
                if (refDoc == null) throw new Exception("could not open " + a[2]);
                try
                {
                    string db;
                    string mat = ((PartDoc)refDoc).GetMaterialPropertyName2("", out db);
                    foreach (string c in (string[])doc.GetConfigurationNames())
                    {
                        ((PartDoc)doc).SetMaterialPropertyName2(c, db, mat);
                        Console.WriteLine("MATERIAL\t" + c + "\t" + ((PartDoc)doc).GetMaterialPropertyName2(c, out db) + " (" + db + ")");
                    }
                    var scopes = new List<string> { "" };
                    scopes.AddRange(((string[])refDoc.GetConfigurationNames()).Where(c => ((string[])doc.GetConfigurationNames()).Contains(c)));
                    foreach (var sc in scopes)
                    {
                        var src = refDoc.Extension.CustomPropertyManager[sc];
                        var dst = doc.Extension.CustomPropertyManager[sc];
                        foreach (string n in (string[])src.GetNames() ?? new string[0])
                        {
                            string val, res; bool wasRes, linked;
                            src.Get6(n, false, out val, out res, out wasRes, out linked);
                            int ty = src.GetType2(n);
                            string mine = null;
                            if (((string[])dst.GetNames() ?? new string[0]).Contains(n)) { string r2; bool w2, l2; dst.Get6(n, false, out mine, out r2, out w2, out l2); }
                            string v = val.Contains(sub[0]) ? val.Replace(sub[0], sub[1]) : (val.Contains("@" + Path.GetFileName(a[2])) ? val.Replace(Path.GetFileName(a[2]), Path.GetFileName(file)) : (mine ?? val));
                            int ar = dst.Add3(n, ty, v, (int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
                            Console.WriteLine("PROP\t" + (sc == "" ? "(file)" : sc) + "\t" + n + "\t= " + v + "\t(" + ar + ")");
                        }
                    }
                }
                finally { sw.CloseDoc(refDoc.GetTitle()); }
                bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w);
                Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e);
            }
            else if (cmd == "kitseed")
            {
                // kitseed <kit> <seed> <new part> <config for new> <config for old> <new name for that> <new name for that>
                // (anchors step, Grant 22 Nov, option A): a second seed of <new part> with copies of the seed's mates, added to
                // the seed's sketch pattern; the old seed is suppressed in <config for new>, the new one in <config for old>;
                // then both configurations are renamed. Checks: the new seed sits exactly where the old one does, and in each
                // configuration the 4 anchor positions are the same as before, now of the right file.
                var asm = (AssemblyDoc)doc;
                string cNew = a[4], cOld = a[5], newPart = Path.GetFullPath(a[3]);
                Func<string, List<string>> anchors = cfgName =>
                {
                    doc.ShowConfiguration2(cfgName); doc.ForceRebuild3(false);
                    return ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>()
                        .Where(c => c.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed && Path.GetFileName(c.GetPathName()).StartsWith("FAST-HST3", StringComparison.OrdinalIgnoreCase))
                        .Select(c => { var d = (double[])c.Transform2.ArrayData; return Path.GetFileName(c.GetPathName()) + " " + string.Join(" ", Enumerable.Range(0, 12).Select(i => Math.Round(d[i] * (i >= 9 ? 1000 : 1), 3).ToString("0.###", Inv))); })
                        .OrderBy(x => x.Substring(x.IndexOf(' '))).ToList();
                };
                var before = new Dictionary<string, List<string>> { { cNew, anchors(cNew) }, { cOld, anchors(cOld) } };
                foreach (var kv in before) foreach (var l in kv.Value) Console.WriteLine("BEFORE\t" + kv.Key + "\t" + l);
                doc.ShowConfiguration2(cNew); doc.ForceRebuild3(false);
                var seed = (Component2)asm.GetComponentByName(a[2]);
                if (seed == null) throw new Exception("no component " + a[2]);
                var seedXf = (MathTransform)seed.Transform2;
                var seedT = (double[])seedXf.ArrayData;
                string seedFile = Path.GetFileName(seed.GetPathName());
                int pe = 0, pw = 0;
                var partOpen = sw.OpenDoc6(newPart, (int)swDocumentTypes_e.swDocPART, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref pe, ref pw);   // AddComponent needs it in memory
                sw.ActivateDoc3(doc.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref pe);
                var mu = (MathUtility)sw.GetMathUtility();
                var inv = (MathTransform)seedXf.Inverse();
                string asmName = Path.GetFileNameWithoutExtension(file);
                var sd = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                Feature mg = null; for (var g = (Feature)doc.FirstFeature(); g != null && mg == null; g = (Feature)g.GetNextFeature()) if (g.GetTypeName2() == "MateGroup") mg = g;
                var toCopy = new List<Feature>();
                for (var s = (Feature)mg.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature())
                {
                    var mt = s.GetSpecificFeature2() as Mate2; if (mt == null || s.IsSuppressed()) continue;
                    bool has = false; for (int k = 0; k < mt.GetMateEntityCount(); k++) if (S(() => mt.MateEntity(k).ReferenceComponent.Name2) == seed.Name2) has = true;
                    if (has) toCopy.Add(s);
                }
                // the sketch the seed's origin is mated to, and its points at this configuration's anchor positions. A sketch
                // pattern for the new part could not be made through the API (22 Nov), so each new anchor gets the seed's 3 mates
                // on its own sketch point: the positions still follow the sketch in each configuration.
                SketchPoint seedPoint = null;
                foreach (var s in toCopy)
                {
                    var mt = (Mate2)s.GetSpecificFeature2();
                    for (int k = 0; k < 2; k++)
                    {
                        var r = mt.MateEntity(k).Reference as SketchPoint;
                        if (r != null && S(() => mt.MateEntity(k).ReferenceComponent.Name2) != seed.Name2) seedPoint = r;
                    }
                }
                if (seedPoint == null) throw new Exception("the seed origin is not mated to a sketch point");
                var posSk = (Sketch)seedPoint.GetSketch();
                var toModel = (MathTransform)posSk.ModelToSketchTransform.Inverse();
                var anchorPos = ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>()
                    .Where(c => c.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed && Path.GetFileName(c.GetPathName()).StartsWith("FAST-HST3", StringComparison.OrdinalIgnoreCase))
                    .Select(c => ((double[])c.Transform2.ArrayData).Skip(9).Take(3).ToArray()).ToList();
                var targets = new List<SketchPoint>();
                foreach (SketchPoint sp in (object[])posSk.GetSketchPoints2() ?? new object[0])
                {
                    var mp = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { sp.X, sp.Y, sp.Z })).MultiplyTransform(toModel)).ArrayData;
                    if (anchorPos.Any(q => Math.Abs(q[0] - mp[0]) < 1e-6 && Math.Abs(q[1] - mp[1]) < 1e-6 && Math.Abs(q[2] - mp[2]) < 1e-6)
                        && !targets.Any(t => Math.Abs(t.X - sp.X) < 1e-9 && Math.Abs(t.Y - sp.Y) < 1e-9)) targets.Add(sp);
                }
                Console.WriteLine("TARGETS\t" + targets.Count + " sketch points at the " + anchorPos.Count + " anchor positions");
                if (targets.Count != anchorPos.Count) throw new Exception("sketch points and anchors do not match");
                var newComps = new List<Component2>();
                foreach (var tp in targets)
                {
                    var tm = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { tp.X, tp.Y, tp.Z })).MultiplyTransform(toModel)).ArrayData;
                    var nc = asm.AddComponent5(newPart, (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig, "", false, "", tm[0], tm[1], tm[2]);
                    if (nc == null) throw new Exception("could not add " + newPart);
                    var newPartDoc = (ModelDoc2)nc.GetModelDoc2();
                    int made = 0;
                    foreach (var s in toCopy)
                    {
                        var mt = (Mate2)s.GetSpecificFeature2();
                        int k = S(() => mt.MateEntity(0).ReferenceComponent.Name2) == seed.Name2 ? 0 : 1;
                        var mine = mt.MateEntity(k); var other = mt.MateEntity(1 - k);
                        doc.ClearSelection2(true);
                        var oref = other.Reference;
                        bool o1 = oref is SketchPoint ? tp.Select4(true, sd) : oref is Feature ? ((Feature)oref).Select2(true, 0) : ((Entity)oref).Select4(true, sd);
                        bool o2;
                        if (mine.Reference is SketchPoint || mine.ReferenceType2 == (int)swSelectType_e.swSelEXTSKETCHPOINTS)
                            o2 = doc.Extension.SelectByID2("Point1@Origin@" + nc.Name2 + "@" + asmName, "EXTSKETCHPOINT", 0, 0, 0, true, 0, null, 0);
                        else
                        {
                            var ep = (double[])mine.EntityParams;   // plane: point xyz, normal xyz (assembly)
                            var p = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { ep[0], ep[1], ep[2] })).MultiplyTransform(inv)).ArrayData;
                            var nv = (double[])((MathVector)((MathVector)mu.CreateVector(new[] { ep[3], ep[4], ep[5] })).MultiplyTransform(inv)).ArrayData;
                            Face2 match = null;
                            foreach (Body2 b in (object[])((PartDoc)newPartDoc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0])
                                foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                                {
                                    var su = (Surface)f.GetSurface(); if (!su.IsPlane()) continue;
                                    var pp = (double[])su.PlaneParams;
                                    double dot = pp[0] * nv[0] + pp[1] * nv[1] + pp[2] * nv[2];
                                    double off = (p[0] - pp[3]) * pp[0] + (p[1] - pp[4]) * pp[1] + (p[2] - pp[5]) * pp[2];
                                    if (Math.Abs(Math.Abs(dot) - 1) < 1e-6 && Math.Abs(off) < 1e-6) { match = f; break; }
                                }
                            if (match == null) throw new Exception("no matching face on the new part for mate " + s.Name);
                            var ent = (Entity)nc.GetCorrespondingEntity(match);
                            o2 = ent != null && ent.Select4(true, sd);
                        }
                        int er;
                        var nm = asm.AddMate5(mt.Type, mt.Alignment, false, 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er);
                        if (nm != null) made++;
                        else Console.WriteLine("MATE FAILED\t" + nc.Name2 + "\t" + s.Name + "\t" + er + "\tselected " + o1 + "/" + o2);
                    }
                    doc.ClearSelection2(true);
                    doc.ForceRebuild3(false);
                    var nT = (double[])nc.Transform2.ArrayData;
                    double drot = Enumerable.Range(0, 9).Max(i => Math.Abs(nT[i] - seedT[i]));
                    double dpos = Enumerable.Range(0, 3).Max(i => Math.Abs(nT[9 + i] - tm[i])) * 1000;
                    Console.WriteLine("ADDED\t" + nc.Name2 + "\tmates " + made + "/" + toCopy.Count + "\trotation vs seed " + drot.ToString("0.######", Inv) + "\tposition vs its sketch point " + dpos.ToString("0.###", Inv) + " mm");
                    if (made != toCopy.Count || drot > 1e-6 || dpos > 1e-3) throw new Exception("a new anchor is not where it should be; nothing saved");
                    newComps.Add(nc);
                }
                // suppress per configuration: the old seed and its sketch pattern (the pattern's own instances do not follow
                // a suppressed seed, 22 Nov), in the configuration that now uses the new part
                doc.ShowConfiguration2(cNew); doc.ForceRebuild3(false);
                Console.WriteLine("SUPPRESS\t" + cNew + "\t" + seed.Name2 + "\t" + ((Component2)asm.GetComponentByName(seed.Name2)).SetSuppression2((int)swComponentSuppressionState_e.swComponentSuppressed));
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                    if (f.GetTypeName2() == "LocalSketchPattern" && ((object[])f.GetParents() ?? new object[0]).Cast<Feature>().Any(q => q.Name == seed.Name2))
                        Console.WriteLine("SUPPRESS\t" + cNew + "\t" + f.Name + "\t" + f.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swThisConfiguration, null));
                doc.ForceRebuild3(false);
                doc.ShowConfiguration2(cOld); doc.ForceRebuild3(false);
                foreach (var nc in newComps) Console.WriteLine("SUPPRESS\t" + cOld + "\t" + nc.Name2 + "\t" + ((Component2)asm.GetComponentByName(nc.Name2)).SetSuppression2((int)swComponentSuppressionState_e.swComponentSuppressed));
                // check, then rename
                var after = new Dictionary<string, List<string>> { { cNew, anchors(cNew) }, { cOld, anchors(cOld) } };
                bool good = true;
                foreach (var kv in after)
                {
                    foreach (var l in kv.Value) Console.WriteLine("AFTER\t" + kv.Key + "\t" + l);
                    var bpos = before[kv.Key].Select(x => x.Substring(x.IndexOf(' '))).ToList();
                    var apos = kv.Value.Select(x => x.Substring(x.IndexOf(' '))).ToList();
                    string want = kv.Key == cNew ? Path.GetFileName(newPart) : seedFile;
                    int right = kv.Value.Count(x => x.StartsWith(want, StringComparison.OrdinalIgnoreCase));
                    bool same = bpos.Count == apos.Count && bpos.Zip(apos, (x, y) => x == y).All(z => z);
                    Console.WriteLine("CHECK\t" + kv.Key + "\t" + kv.Value.Count + " anchors, " + right + " of " + want + "\tpositions same " + same + "\terrors " + Errors(doc, true));
                    if (!same || right != kv.Value.Count || kv.Value.Count != before[kv.Key].Count) good = false;
                }
                if (!good) throw new Exception("check failed; nothing saved");
                ((Configuration)doc.GetConfigurationByName(cNew)).Name = a[6];
                ((Configuration)doc.GetConfigurationByName(cOld)).Name = a[7];
                Console.WriteLine("CONFIGS\t" + string.Join(", ", (string[])doc.GetConfigurationNames()));
                int er2 = 0; foreach (string c in (string[])doc.GetConfigurationNames()) { doc.ShowConfiguration2(c); doc.ForceRebuild3(false); er2 += Errors(doc, true); }
                if (er2 > 0) throw new Exception("rebuild errors; nothing saved");
                bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w);
                Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e);
                if (!sv) rc = 1;
            }
            else if (cmd == "resave")
            {
                // resave <asm>: open, resolve, rebuild and save with SOLIDWORKS (after a Document Manager reference change,
                // so assemblies above it see the change), only if there are no rebuild errors
                if (type == (int)swDocumentTypes_e.swDocASSEMBLY) ((AssemblyDoc)doc).ResolveAllLightWeightComponents(false);
                doc.ForceRebuild3(false);
                int er = Errors(doc, true);
                Console.WriteLine("REBUILT\terrors " + er);
                if (er == 0) { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!ok) rc = 1; }
                else { Console.WriteLine("NOT SAVED"); rc = 1; }
            }
            else if (cmd == "breaklink")
            {
                // breaklink <part>: break the link of every 3D Interconnect (imported) feature to its source file, save
                int n = 0;
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                    if (f.Is3DInterconnectFeature) { int b = f.BreakLink(true, true); Console.WriteLine("BREAK LINK\t" + f.Name + "\tresult " + b); n++; }
                doc.ForceRebuild3(false);
                int er = Errors(doc, true);
                Console.WriteLine("LINKS BROKEN\t" + n + "\terrors " + er);
                if (er == 0) { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!ok) rc = 1; }
                else { rc = 1; Console.WriteLine("NOT SAVED"); }
            }
            else if (cmd == "remate")
            {
                // remate <asm> <kit component> <old anchor file> <new anchor file> [dry] (anchors step, 22 Nov): every mate of
                // <asm> that holds an <old anchor file> instance inside <kit component> is moved to the <new anchor file>
                // instance at the same place in that kit, on the face with the same geometry (part axes). "dry" only lists.
                bool dry = a.Length > 5 && a[5] == "dry";
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var mu = (MathUtility)sw.GetMathUtility();
                var all = ((object[])asm.GetComponents(false) ?? new object[0]).Cast<Component2>().ToList();
                var newInKit = all.Where(c => c.Name2.StartsWith(a[2] + "/", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(c.GetPathName()).Equals(a[4], StringComparison.OrdinalIgnoreCase)
                    && c.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed).ToList();
                Console.WriteLine("NEW ANCHORS IN KIT\t" + newInKit.Count);
                Feature mg = null; for (var g = (Feature)doc.FirstFeature(); g != null && mg == null; g = (Feature)g.GetNextFeature()) if (g.GetTypeName2() == "MateGroup") mg = g;
                int fixedN = 0, failed = 0;
                var plan = new List<object[]>();
                for (var s = (Feature)mg.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature())
                {
                    var mt = s.GetSpecificFeature2() as Mate2; if (mt == null) continue;
                    int k = -1;
                    for (int i = 0; i < mt.GetMateEntityCount(); i++)
                    {
                        string cn = S(() => mt.MateEntity(i).ReferenceComponent.Name2);
                        if (cn.StartsWith(a[2] + "/", StringComparison.OrdinalIgnoreCase) && cn.Substring(a[2].Length + 1).StartsWith(Path.GetFileNameWithoutExtension(a[3]), StringComparison.OrdinalIgnoreCase)) k = i;
                    }
                    if (k < 0) continue;
                    var me = mt.MateEntity(k);
                    var oldComp = me.ReferenceComponent;
                    var ep = me.EntityParams as double[];
                    Console.WriteLine("MATE\t" + s.Name + "\t" + (swMateType_e)mt.Type + "\ton " + S(() => oldComp.Name2) + "\tentity type " + me.ReferenceType2 + "\tparams " + (ep == null ? "none" : string.Join(" ", ep.Select(v => Math.Round(v * 1000, 3).ToString(Inv)))));
                    if (ep == null) { failed++; continue; }
                    var oT = (double[])oldComp.Transform2.ArrayData;
                    var target = newInKit.FirstOrDefault(c => { var t = (double[])c.Transform2.ArrayData; return Enumerable.Range(0, 12).All(i => Math.Abs(t[i] - oT[i]) < 1e-6); });
                    if (target == null) { Console.WriteLine("  PROBLEM\tno new anchor at the same place"); failed++; continue; }
                    var inv = (MathTransform)((MathTransform)oldComp.Transform2).Inverse();   // the mate's stored geometry is in the old anchor's place; both parts share one frame
                    var p = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { ep[0], ep[1], ep[2] })).MultiplyTransform(inv)).ArrayData;
                    var nv = (double[])((MathVector)((MathVector)mu.CreateVector(new[] { ep[3], ep[4], ep[5] })).MultiplyTransform(inv)).ArrayData;
                    double rad = ep.Length > 6 ? ep[6] : 0;
                    Face2 match = null;
                    foreach (Body2 b in (object[])((PartDoc)target.GetModelDoc2()).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0])
                        foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                        {
                            var su = (Surface)f.GetSurface();
                            if (su.IsPlane() && me.ReferenceType2 == (int)swSelectType_e.swSelFACES && rad == 0)
                            {
                                var pp = (double[])su.PlaneParams;
                                double dot = pp[0] * nv[0] + pp[1] * nv[1] + pp[2] * nv[2];
                                double off = (p[0] - pp[3]) * pp[0] + (p[1] - pp[4]) * pp[1] + (p[2] - pp[5]) * pp[2];
                                if (Math.Abs(Math.Abs(dot) - 1) < 1e-6 && Math.Abs(off) < 1e-6) { match = f; break; }
                            }
                            if (su.IsCylinder() && rad > 0)
                            {
                                var cp = (double[])su.CylinderParams;
                                double dot = cp[3] * nv[0] + cp[4] * nv[1] + cp[5] * nv[2];
                                double[] d = { p[0] - cp[0], p[1] - cp[1], p[2] - cp[2] };
                                double along = d[0] * cp[3] + d[1] * cp[4] + d[2] * cp[5];
                                double dist = Math.Sqrt(Math.Max(0, d[0] * d[0] + d[1] * d[1] + d[2] * d[2] - along * along));
                                if (Math.Abs(Math.Abs(dot) - 1) < 1e-6 && dist < 1e-6 && Math.Abs(cp[6] - rad) < 1e-6) { match = f; break; }
                            }
                        }
                    if (match == null) { Console.WriteLine("  PROBLEM\tno face with the same geometry on " + target.Name2); failed++; continue; }
                    var ent = target.GetCorrespondingEntity(match);
                    Console.WriteLine("  TARGET\t" + target.Name2 + "\t" + (match.GetSurface() as Surface).IsCylinder());
                    if (dry) continue;
                    plan.Add(new object[] { s, mt.MateEntity(1 - k).Reference, mt.Type, mt.Alignment, ent });
                }
                // changing a mate's entities through its definition faulted (22 Nov): each mate is replaced by a new one of the
                // same type and alignment between the same plate entity and the new anchor's face
                var sdx = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                foreach (var pl in plan)
                {
                    var s = (Feature)pl[0]; string oldName = s.Name;
                    doc.ClearSelection2(true);
                    bool del = s.Select2(false, 0) && doc.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
                    doc.ClearSelection2(true);
                    var oref = pl[1];
                    bool o1 = oref is Feature ? ((Feature)oref).Select2(true, 0) : ((Entity)oref).Select4(true, sdx);
                    bool o2 = ((Entity)pl[4]).Select4(true, sdx);
                    int er0;
                    var nm = ((AssemblyDoc)doc).AddMate5((int)pl[2], (int)pl[3], false, 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er0);
                    doc.ClearSelection2(true);
                    Console.WriteLine("  REPLACED\t" + oldName + "\tdeleted " + del + "\tselected " + o1 + "/" + o2 + "\t" + (nm == null ? "FAILED " + er0 : "new " + ((Feature)nm).Name));
                    if (del && nm != null) fixedN++; else failed++;
                }
                doc.ForceRebuild3(false);
                int er = Errors(doc, true);
                Console.WriteLine("REMATE\tre-attached " + fixedN + "\tfailed " + failed + "\terrors " + er);
                if (!dry && fixedN > 0 && failed == 0 && er == 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                else if (!dry) { Console.WriteLine("NOT SAVED"); rc = 1; }
            }
            else if (cmd == "replcomp")
            {
                // replcomp <asm> <component> <new file> <config> (C18, 25 Nov): Replace Components on one instance (mates
                // re-attached by SOLIDWORKS), rebuild, and save only <asm> (a part the rebuild marks modified but which is
                // not checked out is left alone, as delinst does). Saved only with 0 errors and the new part where the old was.
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var c = ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>().FirstOrDefault(x => x.Name2 == a[2]);
                if (c == null) throw new Exception("no top-level component " + a[2]);
                var tr0 = (double[])c.Transform2.ArrayData;
                string inst = a[2].Substring(a[2].LastIndexOf('-') + 1);
                doc.ClearSelection2(true);
                bool sel = c.Select4(false, null, false);
                bool ok = sel && asm.ReplaceComponents2(Path.GetFullPath(a[3]), a[4], false, (int)swReplaceComponentsConfiguration_e.swReplaceComponentsConfiguration_MatchName, true);
                doc.ClearSelection2(true);
                doc.ForceRebuild3(false);
                var nc = ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>().FirstOrDefault(x => string.Equals(x.GetPathName(), Path.GetFullPath(a[3]), StringComparison.OrdinalIgnoreCase) && x.Name2.EndsWith("-" + inst));
                if (nc != null && nc.ReferencedConfiguration != a[4]) { nc.ReferencedConfiguration = a[4]; doc.ForceRebuild3(false); }
                var t1 = nc == null ? null : (double[])nc.Transform2.ArrayData;
                double dev = t1 == null ? 999 : Enumerable.Range(0, 12).Max(i => Math.Abs(t1[i] - tr0[i]) * (i >= 9 ? 1000 : 1));
                int er = Errors(doc, true);
                Console.WriteLine("REPLCOMP\t" + a[2] + " -> " + (nc == null ? "?" : nc.Name2 + " <" + nc.ReferencedConfiguration + ">") + "\treplaced " + ok + "\tmoved " + dev.ToString("0.###", Inv) + "\terrors " + er);
                if (ok && nc != null && dev < 0.01 && er == 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                else { Console.WriteLine("NOT SAVED"); rc = 1; }
            }
            else if (cmd == "brace")
            {
                // brace <sta> <old sleeve comp> <spigot comp> <kit comp> <kit config> <new sleeve asm file> <x> <y> <z> (C18, 25 Nov):
                // the plain sleeve <old> is replaced by the braced sleeve assembly, placed with identity rotation and its
                // origin at (x, y, z) mm in <sta>'s axes, and mated as the plain sleeves are: its post's ROOF_PLATE face on
                // ROOF_PLATE_PLANE, the post's Right and Front Planes on the spigot's. The bolt kit goes to <kit config> and its
                // slot mate (on the old sleeve) is made again on the post's M20 Clearance Slot1, same constraint. The kit's
                // other mates are left as they are (move them off <old> first if they are on it). Saved only when every mate
                // is made, the new sleeve did not move from where it was placed (0.1 mm), and the rebuild has 0 errors.
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var mu = (MathUtility)sw.GetMathUtility();
                string staName = Path.GetFileNameWithoutExtension(file);
                Func<string, Component2> C = n => ((object[])asm.GetComponents(false) ?? new object[0]).Cast<Component2>().FirstOrDefault(c => c.Name2 == n);
                var oldS = C(a[2]); var spig = C(a[3]); var kit = C(a[4]);
                if (oldS == null || spig == null || kit == null) throw new Exception("missing " + (oldS == null ? a[2] : spig == null ? a[3] : a[4]));
                double[] org = { double.Parse(a[7], Inv) / 1000, double.Parse(a[8], Inv) / 1000, double.Parse(a[9], Inv) / 1000 };
                // the kit's slot mate on the old sleeve: keep the kit-side entity and the constraint
                Feature mg = null; for (var g = (Feature)doc.FirstFeature(); g != null && mg == null; g = (Feature)g.GetNextFeature()) if (g.GetTypeName2() == "MateGroup") mg = g;
                object kitSlotEnt = null; int slotC = 1, slotAlign = 0; bool kitSlotFirst = false; int oldMates = 0;
                string kitSlotComp = null; double kitSlotR = 0;
                for (var m = (Feature)mg.GetFirstSubFeature(); m != null; m = (Feature)m.GetNextSubFeature())
                {
                    var mt = m.GetSpecificFeature2() as Mate2; if (mt == null) continue;
                    var names = Enumerable.Range(0, mt.GetMateEntityCount()).Select(i => S(() => mt.MateEntity(i).ReferenceComponent.Name2)).ToList();
                    if (!names.Contains(a[2])) continue;
                    oldMates++;
                    int ki = names.FindIndex(n => n.StartsWith(a[4] + "/") || n == a[4]);
                    Console.WriteLine("OLD MATE\t" + m.Name + "\t" + (swMateType_e)mt.Type + "\t" + string.Join(" | ", names));
                    if (mt.Type == (int)swMateType_e.swMateSLOT && ki >= 0)
                    {
                        kitSlotEnt = mt.MateEntity(ki).Reference; slotC = ((SlotMateFeatureData)m.GetDefinition()).Constraint; slotAlign = mt.Alignment; kitSlotFirst = ki == 0;
                        kitSlotComp = names[ki];
                        var kf = kitSlotEnt as Face2; var ks = kf == null ? null : (Surface)kf.GetSurface();
                        if (ks != null && ks.IsCylinder()) kitSlotR = ((double[])ks.CylinderParams)[6];
                    }
                }
                if (kitSlotEnt == null) throw new Exception("no slot mate between " + a[2] + " and " + a[4]);
                doc.ClearSelection2(true);
                bool del = oldS.Select4(false, null, false) && doc.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
                doc.ClearSelection2(true);
                Console.WriteLine("DELETED\t" + a[2] + "\t" + del + "\t(with its " + oldMates + " mates)");
                if (!del) throw new Exception("could not delete " + a[2]);
                // the new assembly must be open (in memory) to be added; the top made active again after
                int oe = 0, ow = 0;
                var nd = sw.OpenDoc6(Path.GetFullPath(a[6]), (int)swDocumentTypes_e.swDocASSEMBLY, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref oe, ref ow);
                if (nd == null) throw new Exception("could not open " + a[6] + " (" + oe + ")");
                sw.ActivateDoc3(doc.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref oe);
                var nc = asm.AddComponent5(Path.GetFullPath(a[6]), (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig, "", false, "", org[0], org[1], org[2]);
                if (nc == null) throw new Exception("could not add " + a[6]);
                var arr = new double[] { 1, 0, 0, 0, 1, 0, 0, 0, 1, org[0], org[1], org[2], 1, 0, 0, 0 };
                nc.Transform2 = (MathTransform)mu.CreateTransform(arr);
                doc.ForceRebuild3(false);
                var post = ((object[])nc.GetChildren() ?? new object[0]).Cast<Component2>().FirstOrDefault(c => Path.GetFileName(c.GetPathName()).IndexOf("HBW-04", StringComparison.OrdinalIgnoreCase) >= 0);
                if (post == null) throw new Exception("no post (HBW-04) in " + nc.Name2);
                Console.WriteLine("ADDED\t" + nc.Name2 + "\tpost " + post.Name2);
                var sd = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                int made = 0, er;
                // a. the post's planar face (of a feature named like ROOF_PLATE) that lies in ROOF_PLATE_PLANE (plane origin and
                // normal from the plane's transform; face geometry in part axes, placed by the post's transform)
                var rpp = FeatureNamed(doc, "ROOF_PLATE_PLANE");
                var rx = (double[])((MathTransform)((RefPlane)rpp.GetSpecificFeature2()).Transform).ArrayData;
                double[] po = { rx[9], rx[10], rx[11] }, pn0 = { rx[6], rx[7], rx[8] };
                Face2 roof = null; object info;
                var PT = (MathTransform)post.Transform2;
                foreach (Body2 b in (object[])post.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0])
                    foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                    {
                        string fn = S(() => ((Feature)f.GetFeature()).Name);
                        var su = (Surface)f.GetSurface(); if (!su.IsPlane()) continue;
                        var pp = (double[])su.PlaneParams;
                        var wn = (double[])((MathVector)((MathVector)mu.CreateVector(new[] { pp[0], pp[1], pp[2] })).MultiplyTransform(PT)).ArrayData;
                        var wp = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { pp[3], pp[4], pp[5] })).MultiplyTransform(PT)).ArrayData;
                        double dot = wn[0] * pn0[0] + wn[1] * pn0[1] + wn[2] * pn0[2];
                        double dist = (wp[0] - po[0]) * pn0[0] + (wp[1] - po[1]) * pn0[1] + (wp[2] - po[2]) * pn0[2];
                        if (Math.Abs(Math.Abs(dot) - 1) < 1e-6 && Math.Abs(dist) < 1e-5)
                        {
                            Console.WriteLine("  IN ROOF_PLATE_PLANE\tface of " + fn);
                            if (fn.IndexOf("ROOF_PLATE", StringComparison.OrdinalIgnoreCase) >= 0 || roof == null) roof = f;
                        }
                    }
                double rppY = po[1];
                Console.WriteLine("ROOF PLATE FACE\t" + (roof != null) + "\tROOF_PLATE_PLANE y " + Mm(rppY));
                if (roof != null)
                {
                    doc.ClearSelection2(true); ((Entity)roof).Select4(false, sd); rpp.Select2(true, 0);
                    var m1 = asm.AddMate5((int)swMateType_e.swMateCOINCIDENT, (int)swMateAlign_e.swMateAlignCLOSEST, false, 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er);
                    Console.WriteLine("  MATE\troof plate on ROOF_PLATE_PLANE\t" + (m1 != null ? ((Feature)m1).Name : "FAILED " + er)); if (m1 != null) made++;
                }
                // b, c. the post's Right and Front Planes on the spigot's
                foreach (var pn in new[] { "Right Plane", "Front Plane" })
                {
                    var f1 = post.FeatureByName(pn) as Feature; var f2 = spig.FeatureByName(pn) as Feature;
                    doc.ClearSelection2(true);
                    bool s1 = f1 != null && f1.Select2(false, 0), s2 = f2 != null && f2.Select2(true, 0);
                    var m2 = asm.AddMate5((int)swMateType_e.swMateCOINCIDENT, (int)swMateAlign_e.swMateAlignCLOSEST, false, 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er);
                    Console.WriteLine("  MATE\t" + pn + " on the spigot's\tselected " + s1 + "/" + s2 + "\t" + (m2 != null ? ((Feature)m2).Name : "FAILED " + er)); if (m2 != null) made++;
                }
                doc.ClearSelection2(true);
                // d. the kit: configuration, then the slot mate on the post's slot face nearest the kit
                if (kit.ReferencedConfiguration != a[5]) kit.ReferencedConfiguration = a[5];
                doc.ForceRebuild3(false);
                var kt = (double[])kit.Transform2.ArrayData;
                Face2 slotF = null; double best = double.MaxValue;
                foreach (Body2 b in (object[])post.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0])
                    foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                    {
                        // (a component face does not give its feature name here): an M20 slot end is a cylinder of radius
                        // 9..13 mm with its axis along the bolt (the top's z)
                        var fsu = (Surface)f.GetSurface(); if (!fsu.IsCylinder()) continue;
                        var fcp = (double[])fsu.CylinderParams;
                        var fax = (double[])((MathVector)((MathVector)mu.CreateVector(new[] { fcp[3], fcp[4], fcp[5] })).MultiplyTransform((MathTransform)post.Transform2)).ArrayData;
                        if (fcp[6] < 0.009 || fcp[6] > 0.013 || Math.Abs(Math.Abs(fax[2]) - 1) > 1e-6) continue;
                        var bx = (double[])f.GetBox();
                        var c0 = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { (bx[0] + bx[3]) / 2, (bx[1] + bx[4]) / 2, (bx[2] + bx[5]) / 2 })).MultiplyTransform((MathTransform)post.Transform2)).ArrayData;
                        double d = Math.Abs(c0[2] - kt[11]) + Math.Abs(c0[0] - kt[9]);
                        if (d < best) { best = d; slotF = f; }
                    }
                Console.WriteLine("KIT\t" + kit.Name2 + " <" + kit.ReferencedConfiguration + ">\tslot face found " + (slotF != null));
                if (slotF != null)
                {
                    var hexC = C(kitSlotComp); Face2 hexF = null;
                    if (hexC != null)
                        foreach (Body2 b in (object[])hexC.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0])
                            foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                            {
                                var hs = (Surface)f.GetSurface();
                                if (hexF == null && hs.IsCylinder() && Math.Abs(((double[])hs.CylinderParams)[6] - kitSlotR) < 1e-7) hexF = f;
                            }
                    Console.WriteLine("  KIT FACE\t" + kitSlotComp + "\tradius " + Mm(kitSlotR) + "\tfound " + (hexF != null));
                    if (hexF != null) kitSlotEnt = hexF;
                    doc.ClearSelection2(true);
                    var first = kitSlotFirst ? kitSlotEnt : slotF; var second = kitSlotFirst ? (object)slotF : kitSlotEnt;
                    ((Entity)first).Select4(false, sd); ((Entity)second).Select4(true, sd);
                    var m3 = asm.AddMate5((int)swMateType_e.swMateSLOT, slotAlign, false, 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er) as Feature;
                    if (m3 != null)
                    {
                        var d3 = (SlotMateFeatureData)m3.GetDefinition(); d3.Constraint = slotC; m3.ModifyDefinition(d3, doc, null);
                        Console.WriteLine("  MATE\tkit slot on the post\t" + m3.Name + "\tconstraint " + ((SlotMateFeatureData)m3.GetDefinition()).Constraint);
                        if (((SlotMateFeatureData)m3.GetDefinition()).Constraint == slotC) made++;
                    }
                    else Console.WriteLine("  MATE\tkit slot\tFAILED " + er);
                }
                doc.ClearSelection2(true);
                doc.ForceRebuild3(false);
                // e. layout sketches of <sta> that tied a point to the old sleeve's origin: that point, if it sits on the
                // post's origin (same place in the sketch), is tied to the post's origin instead
                int danglingLeft = 0;
                SketchPoint postOrigin = null;
                for (var of = (Feature)post.FirstFeature(); of != null && postOrigin == null; of = (Feature)of.GetNextFeature())
                    if (of.GetTypeName2() == "OriginProfileFeature")
                        postOrigin = ((object[])((Sketch)of.GetSpecificFeature2()).GetSketchPoints2() ?? new object[0]).Cast<SketchPoint>().FirstOrDefault();
                if (postOrigin == null)
                {
                    // from the post's own document: its origin point, mapped into the top
                    var pd = post.GetModelDoc2() as ModelDoc2;
                    for (var of = pd == null ? null : (Feature)pd.FirstFeature(); of != null && postOrigin == null; of = (Feature)of.GetNextFeature())
                        if (of.GetTypeName2() == "OriginProfileFeature")
                        {
                            var p0 = ((object[])((Sketch)of.GetSpecificFeature2()).GetSketchPoints2() ?? new object[0]).Cast<SketchPoint>().FirstOrDefault();
                            if (p0 != null) postOrigin = post.GetCorrespondingEntity(p0) as SketchPoint;
                        }
                }
                Console.WriteLine("POST ORIGIN\t" + (postOrigin != null));
                var pt0 = (double[])post.Transform2.ArrayData;
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                {
                    if (f.GetTypeName2() != "ProfileFeature") continue;
                    var skf = (Sketch)f.GetSpecificFeature2();
                    var rels = (object[])skf.RelationManager.GetRelations((int)swSketchRelationFilterType_e.swDangling) ?? new object[0];
                    if (rels.Length == 0) continue;
                    var oSk = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { pt0[9], pt0[10], pt0[11] })).MultiplyTransform((MathTransform)skf.ModelToSketchTransform)).ArrayData;
                    doc.ClearSelection2(true); f.Select2(false, -1); doc.EditSketch();
                    var own = ((object[])skf.GetSketchPoints2() ?? new object[0]).Cast<SketchPoint>().ToList();
                    var ids = new List<int[]>();
                    foreach (SketchRelation r in (object[])skf.RelationManager.GetRelations((int)swSketchRelationFilterType_e.swDangling) ?? new object[0])
                        foreach (var o in (object[])r.GetEntities() ?? new object[0])
                        {
                            var sp = o as SketchPoint; if (sp == null) continue;
                            var id = (int[])sp.GetID();
                            if (!own.Any(q => ((int[])q.GetID()).SequenceEqual(id)) || ids.Any(x => x.SequenceEqual(id))) continue;
                            bool on = Math.Abs(sp.X - oSk[0]) < 1e-7 && Math.Abs(sp.Y - oSk[1]) < 1e-7;
                            Console.WriteLine("  SKETCH\t" + f.Name + "\tdangling point (" + Mm(sp.X) + ", " + Mm(sp.Y) + ")\ton the post origin " + on);
                            if (on) ids.Add(id);
                        }
                    var sdx2 = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                    foreach (var id in ids)
                    {
                        var sp0 = ((object[])skf.GetSketchPoints2()).Cast<SketchPoint>().First(q => ((int[])q.GetID()).SequenceEqual(id));
                        doc.ClearSelection2(true); if (sp0.Select4(false, sdx2) || sp0.Select4(false, sdx2)) doc.SketchConstraintsDelAll();
                        doc.ClearSelection2(true);
                        var sp1 = ((object[])skf.GetSketchPoints2()).Cast<SketchPoint>().FirstOrDefault(q => ((int[])q.GetID()).SequenceEqual(id));
                        bool a1 = sp1 != null && sp1.Select4(false, sdx2), a2 = postOrigin != null && postOrigin.Select4(true, sdx2);
                        if (!a2)
                        {
                            // by name: the post's origin point, nested "Point1@Origin@<sleeve>@<sta>/<post>@<sleeve file>"
                            string nm = "Point1@Origin@" + nc.Name2 + "@" + staName + "/" + post.Name2.Substring(post.Name2.LastIndexOf('/') + 1) + "@" + Path.GetFileNameWithoutExtension(nc.GetPathName());
                            a2 = doc.Extension.SelectByID2(nm, "EXTSKETCHPOINT", 0, 0, 0, true, 0, null, 0);
                            Console.WriteLine("    ORIGIN BY NAME\t" + nm + "\t" + a2);
                        }
                        if (a1 && a2) { doc.SketchAddConstraints("sgCOINCIDENT"); Console.WriteLine("    RE-TIED\tto the post origin"); }
                        else
                        {
                            // the post's Right and Front Planes stand across this horizontal sketch: on both = on the post's axis
                            foreach (var pn in new[] { "Right Plane", "Front Plane" })
                            {
                                doc.ClearSelection2(true);
                                var spx = ((object[])skf.GetSketchPoints2()).Cast<SketchPoint>().FirstOrDefault(q => ((int[])q.GetID()).SequenceEqual(id));
                                var pf = post.FeatureByName(pn) as Feature;
                                bool b1 = spx != null && spx.Select4(false, sdx2), b2 = pf != null && pf.Select2(true, 0);
                                if (b1 && b2) doc.SketchAddConstraints("sgCOINCIDENT");
                                Console.WriteLine("    RE-TIED\ton the post's " + pn + "\tselected " + b1 + "/" + b2);
                            }
                        }
                        doc.ClearSelection2(true);
                    }
                    danglingLeft += ((object[])skf.RelationManager.GetRelations((int)swSketchRelationFilterType_e.swDangling) ?? new object[0]).Length;
                    string stat = S(() => ((swConstrainedStatus_e)skf.GetConstrainedStatus()).ToString());
                    Console.WriteLine("    SKETCH STATUS\t" + f.Name + "\t" + stat);
                    if (stat != "swFullyConstrained") danglingLeft++;
                    doc.InsertSketch2(true);
                }
                doc.ForceRebuild3(false);
                Console.WriteLine("SKETCHES\tdangling relations left " + danglingLeft);
                var d2 = (double[])nc.Transform2.ArrayData;
                double dev = Enumerable.Range(0, 12).Max(i => Math.Abs(d2[i] - arr[i]) * (i >= 9 ? 1000 : 1));
                var k2 = (double[])kit.Transform2.ArrayData;
                int er2 = Errors(doc, true);
                Console.WriteLine("BRACE\t" + nc.Name2 + "\tat (" + Mm(d2[9]) + ", " + Mm(d2[10]) + ", " + Mm(d2[11]) + ")\tmoved by the mates " + dev.ToString("0.###", Inv) + "\tmates " + made + "/4\tkit at (" + Mm(k2[9]) + ", " + Mm(k2[10]) + ", " + Mm(k2[11]) + ")\terrors " + er2);
                if (made == 4 && dev < 0.1 && er2 == 0 && danglingLeft == 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                else { Console.WriteLine("NOT SAVED"); rc = 1; }
            }
            else if (cmd == "nearpt")
            {
                // nearpt <asm> <part file name> <x> <y> <z> <reach mm> (read-only, 25 Nov): for every instance of <part file>,
                // the point (x, y, z) in that part's axes, placed in the assembly; then every other solid body whose bounding
                // box (extreme points) comes within <reach> of that point. Says whether anything sits in or by a hole.
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var mu = (MathUtility)sw.GetMathUtility();
                double[] pt = { double.Parse(a[3], Inv) / 1000, double.Parse(a[4], Inv) / 1000, double.Parse(a[5], Inv) / 1000 };
                double reach = double.Parse(a[6], Inv) / 1000;
                var comps = ((object[])asm.GetComponents(false) ?? new object[0]).Cast<Component2>().Where(k => k.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed && (k.GetPathName() ?? "").EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase)).ToList();
                var boxes = new List<Tuple<Component2, double[]>>();
                foreach (var k in comps)
                {
                    var T = k.Transform2 as MathTransform; if (T == null) continue; var Ti = (MathTransform)T.Inverse();
                    object info;
                    foreach (Body2 b in (object[])k.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0])
                    {
                        var bx = new double[6];
                        for (int ax = 0; ax < 3; ax++) for (int sg = -1; sg <= 1; sg += 2)
                        {
                            var dw = new double[3]; dw[ax] = sg;
                            var dp = (double[])((MathVector)((MathVector)mu.CreateVector(dw)).MultiplyTransform(Ti)).ArrayData;
                            double px, py, pz; b.GetExtremePoint(dp[0], dp[1], dp[2], out px, out py, out pz);
                            var q = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { px, py, pz })).MultiplyTransform(T)).ArrayData;
                            bx[sg < 0 ? ax : 3 + ax] = q[ax];
                        }
                        boxes.Add(Tuple.Create(k, bx));
                    }
                }
                foreach (var k in comps.Where(k => Path.GetFileName(k.GetPathName()).Equals(a[2], StringComparison.OrdinalIgnoreCase)))
                {
                    var w0 = (double[])((MathPoint)((MathPoint)mu.CreatePoint(pt)).MultiplyTransform((MathTransform)k.Transform2)).ArrayData;
                    var near = boxes.Where(t => t.Item1 != k && Enumerable.Range(0, 3).All(i => w0[i] >= t.Item2[i] - reach && w0[i] <= t.Item2[3 + i] + reach)).ToList();
                    Console.WriteLine("POINT\t" + k.Name2 + "\tat (" + Mm(w0[0]) + ", " + Mm(w0[1]) + ", " + Mm(w0[2]) + ")\tother bodies within " + a[6] + " mm (box test): " + near.Count);
                    foreach (var t in near) Console.WriteLine("  NEAR\t" + t.Item1.Name2 + "\t" + Path.GetFileName(t.Item1.GetPathName()) + "\tbox " + string.Join(" ", t.Item2.Select(v => Mm(v))));
                }
            }
            else if (cmd == "snap")
            {
                // snap <file> <config> <out folder> (read-only, 26 Nov): picture files of the model in the isometric, front and
                // right views (SOLIDWORKS's own image export of the open window); the file is never saved.
                string outDir = Path.GetFullPath(a[3]);
                if (!outDir.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) throw new Exception("pictures only under C:\\PDM-work");
                Directory.CreateDirectory(outDir);
                doc.ShowConfiguration2(a[2]); doc.ForceRebuild3(false);
                foreach (var v in new[] { "*Isometric", "*Front", "*Right" })
                {
                    doc.ShowNamedView2(v, -1); doc.ViewZoomtofit2();
                    string png = Path.Combine(outDir, Path.GetFileNameWithoutExtension(file) + " " + v.TrimStart('*') + ".png");
                    int se = 0, sw2 = 0;
                    bool ok = doc.Extension.SaveAs3(png, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)(swSaveAsOptions_e.swSaveAsOptions_Silent | swSaveAsOptions_e.swSaveAsOptions_Copy), null, null, ref se, ref sw2);
                    Console.WriteLine("PICTURE\t" + png + "\t" + ok + "\t" + (File.Exists(png) ? new FileInfo(png).Length + " bytes" : "missing"));
                }
            }
            else if (cmd == "snapsel")
            {
                // snapsel <asm> <config> <out folder> <comp1,comp2,...> <label> (read-only, 26 Nov): hides every top-level
                // component except the named ones (in memory only; the file is opened read-only and never saved), then
                // saves picture files in the isometric, top, front and right views.
                string outDir = Path.GetFullPath(a[3]);
                if (!outDir.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) throw new Exception("pictures only under C:\\PDM-work");
                Directory.CreateDirectory(outDir);
                var keep = new HashSet<string>(a[4].Split(','), StringComparer.OrdinalIgnoreCase);
                var asm = (AssemblyDoc)doc;
                int shown = 0;
                foreach (Component2 c in (object[])asm.GetComponents(true))
                {
                    bool k = keep.Contains(c.Name2);
                    if (k) shown++;
                    c.Visible = (int)(k ? swComponentVisibilityState_e.swComponentVisible : swComponentVisibilityState_e.swComponentHidden);
                }
                Console.WriteLine("SHOWN\t" + shown + " of " + keep.Count);
                foreach (var v in new[] { "*Isometric", "*Top", "*Front", "*Right" })
                {
                    doc.ShowNamedView2(v, -1);
                    doc.ClearSelection2(true);
                    foreach (Component2 c in (object[])asm.GetComponents(true)) if (keep.Contains(c.Name2)) c.Select4(true, null, false);
                    doc.ViewZoomToSelection(); doc.ClearSelection2(true);
                    string png = Path.Combine(outDir, a[5] + " " + v.TrimStart('*') + ".png");
                    int se = 0, sw2 = 0;
                    bool ok = doc.Extension.SaveAs3(png, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)(swSaveAsOptions_e.swSaveAsOptions_Silent | swSaveAsOptions_e.swSaveAsOptions_Copy), null, null, ref se, ref sw2);
                    Console.WriteLine("PICTURE\t" + png + "\t" + ok + "\t" + (File.Exists(png) ? new FileInfo(png).Length + " bytes" : "missing"));
                }
            }
            else if (cmd == "snapsec")
            {
                // snapsec <asm> <config> <out folder> <comp1,comp2,...> <spec> [<spec> ...] (read-only, 26 Nov): shows only the
                // named top-level components, then for each spec "plane|offset mm|view|rev|picture name" makes a graphics-only
                // section on the assembly's Front, Top or Right plane at that offset (rev 1 keeps the other side), sets the
                // view and saves a picture. Nothing is saved to the model; the section is removed before the next spec.
                string outDir = Path.GetFullPath(a[3]);
                if (!outDir.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) throw new Exception("pictures only under C:\\PDM-work");
                Directory.CreateDirectory(outDir);
                var keep = new HashSet<string>(a[4].Split(','), StringComparer.OrdinalIgnoreCase);
                var asm = (AssemblyDoc)doc;
                foreach (Component2 c in (object[])asm.GetComponents(true))
                    c.Visible = (int)(keep.Contains(c.Name2) ? swComponentVisibilityState_e.swComponentVisible : swComponentVisibilityState_e.swComponentHidden);
                var planes = new List<Feature>();
                for (var f = (Feature)doc.FirstFeature(); f != null && planes.Count < 3; f = (Feature)f.GetNextFeature())
                    if (f.GetTypeName2() == "RefPlane") planes.Add(f);
                Console.WriteLine("PLANES\t" + string.Join(", ", planes.ConvertAll(p => p.Name)));
                var mvm = doc.ModelViewManager;
                for (int s = 5; s < a.Length; s++)
                {
                    var sp = a[s].Split('|');
                    int pi = sp[0] == "Front" ? 0 : sp[0] == "Top" ? 1 : 2;
                    mvm.RemoveSectionView();
                    var d = mvm.CreateSectionViewData();
                    d.FirstPlane = planes[pi];
                    d.FirstOffset = double.Parse(sp[1], System.Globalization.CultureInfo.InvariantCulture) / 1000.0;
                    d.FirstReverseDirection = sp[3] == "1";
                    d.ShowSectionCap = true; d.KeepCapColor = false; d.GraphicsOnlySection = true;
                    bool made = mvm.CreateSectionView(d);
                    doc.ShowNamedView2("*" + sp[2], -1);
                    doc.ClearSelection2(true);
                    foreach (Component2 c in (object[])asm.GetComponents(true)) if (keep.Contains(c.Name2)) c.Select4(true, null, false);
                    doc.ViewZoomToSelection(); doc.ClearSelection2(true);
                    string png = Path.Combine(outDir, sp[4] + ".png");
                    int se = 0, sw2 = 0;
                    bool ok = doc.Extension.SaveAs3(png, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)(swSaveAsOptions_e.swSaveAsOptions_Silent | swSaveAsOptions_e.swSaveAsOptions_Copy), null, null, ref se, ref sw2);
                    Console.WriteLine("PICTURE\tsection " + made + "\t" + png + "\t" + ok);
                }
                mvm.RemoveSectionView();
            }
            else if (cmd == "geomcfg")
            {
                // geomcfg <part|asm> (read-only, 25 Nov): per configuration, mass, volume and the exact bounding box (extreme
                // points of every solid body along +-x, +-y, +-z in the file's axes; assemblies: every part body, placed).
                var mu = (MathUtility)sw.GetMathUtility();
                foreach (string c in (string[])doc.GetConfigurationNames())
                {
                    doc.ShowConfiguration2(c); doc.ForceRebuild3(false);
                    var bodies = new List<Tuple<Body2, MathTransform>>();
                    if (type == (int)swDocumentTypes_e.swDocPART)
                        foreach (Body2 b in (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0]) bodies.Add(Tuple.Create(b, (MathTransform)null));
                    else
                    {
                        var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false);
                        foreach (Component2 k in (object[])asm.GetComponents(false) ?? new object[0])
                        {
                            if (k.GetSuppression2() == (int)swComponentSuppressionState_e.swComponentSuppressed || !(k.GetPathName() ?? "").EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase)) continue;
                            object info;
                            foreach (Body2 b in (object[])k.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0]) bodies.Add(Tuple.Create(b, (MathTransform)k.Transform2));
                        }
                    }
                    var bx = new[] { double.MaxValue, double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, double.MinValue };
                    foreach (var bt in bodies)
                        for (int ax = 0; ax < 3; ax++)
                            for (int sg = -1; sg <= 1; sg += 2)
                            {
                                var dw = new double[3]; dw[ax] = sg;
                                var dp = bt.Item2 == null ? dw : (double[])((MathVector)((MathVector)mu.CreateVector(dw)).MultiplyTransform((MathTransform)bt.Item2.Inverse())).ArrayData;
                                double px, py, pz; bt.Item1.GetExtremePoint(dp[0], dp[1], dp[2], out px, out py, out pz);
                                var q = bt.Item2 == null ? new[] { px, py, pz } : (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { px, py, pz })).MultiplyTransform(bt.Item2)).ArrayData;
                                if (sg < 0) bx[ax] = Math.Min(bx[ax], q[ax]); else bx[3 + ax] = Math.Max(bx[3 + ax], q[ax]);
                            }
                    var mp = doc.Extension.CreateMassProperty();
                    string mass = mp == null ? "?" : mp.Mass.ToString("0.000000", Inv), vol = mp == null ? "?" : (mp.Volume * 1e9).ToString("0.000", Inv);
                    Console.WriteLine("CFG\t" + c + "\tbodies " + bodies.Count + "\tmass kg " + mass + "\tvolume mm3 " + vol + "\tbox " + (bodies.Count == 0 ? "-" : string.Join(" ", bx.Select(v => Mm(v)))) + "\terrors " + Errors(doc, false));
                }
            }
            else if (cmd == "setprops")
            {
                // setprops <file> <config|-> <name>=<value> ... (25 Nov): add or set text custom properties on one configuration
                // ("-" = the file level), then save. Prints each value and what it resolves to.
                string sc = a[2] == "-" ? "" : a[2];
                if (sc != "" && !((string[])doc.GetConfigurationNames()).Contains(sc)) throw new Exception("no configuration " + sc);
                var pm = doc.Extension.CustomPropertyManager[sc];
                foreach (var kv in a.Skip(3))
                {
                    int eq = kv.IndexOf('='); string n = kv.Substring(0, eq), v = kv.Substring(eq + 1).Replace("{q}", "\"");   // {q} = a double quote
                    int r1 = pm.Add3(n, (int)swCustomInfoType_e.swCustomInfoText, v, (int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
                    string val, res; bool wr, lk; pm.Get6(n, false, out val, out res, out wr, out lk);
                    Console.WriteLine("PROP\t" + (sc == "" ? "(file)" : sc) + "\t" + n + "\t" + val + "\t= " + res + "\t(result " + r1 + ")");
                    if (val != v) rc = 1;
                }
                if (rc == 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                else Console.WriteLine("NOT SAVED");
            }
            else if (cmd == "mirrorcheck")
            {
                // mirrorcheck <part|asm> [config] (C18, 25 Nov, read-only): is the model symmetric about its own x = 0 plane?
                // Fingerprint in the file's axes: every vertex, and every cylindrical face (box centre, radius, axis without
                // sign), to 0.01 mm; the set mirrored in x must equal the set. Assemblies: every component's bodies, placed.
                if (cfgArg != "") doc.ShowConfiguration2(cfgArg);
                var mu = (MathUtility)sw.GetMathUtility();
                var bodies = new List<Tuple<Body2, MathTransform>>();
                if (type == (int)swDocumentTypes_e.swDocPART)
                    foreach (Body2 b in (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0]) bodies.Add(Tuple.Create(b, (MathTransform)null));
                else
                {
                    var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                    foreach (Component2 c in (object[])asm.GetComponents(false) ?? new object[0])
                    {
                        if (c.GetSuppression2() == (int)swComponentSuppressionState_e.swComponentSuppressed || !(c.GetPathName() ?? "").EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase)) continue;
                        object info;
                        foreach (Body2 b in (object[])c.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0]) bodies.Add(Tuple.Create(b, (MathTransform)c.Transform2));
                    }
                }
                Func<double[], MathTransform, double[]> P = (q, T) => T == null ? q : (double[])((MathPoint)((MathPoint)mu.CreatePoint(q)).MultiplyTransform(T)).ArrayData;
                Func<double[], MathTransform, double[]> V = (q, T) => T == null ? q : (double[])((MathVector)((MathVector)mu.CreateVector(q)).MultiplyTransform(T)).ArrayData;
                Func<double, string> R = v => Math.Round(v * 1000, 2).ToString("0.00", Inv);
                var fp = new List<string>(); var fpm = new List<string>();
                double xmin = double.MaxValue, xmax = double.MinValue;
                foreach (var bt in bodies)
                {
                    foreach (Vertex vx in (object[])bt.Item1.GetVertices() ?? new object[0])
                    {
                        var p = P((double[])vx.GetPoint(), bt.Item2);
                        xmin = Math.Min(xmin, p[0]); xmax = Math.Max(xmax, p[0]);
                        fp.Add("v " + R(p[0]) + " " + R(p[1]) + " " + R(p[2])); fpm.Add("v " + R(-p[0]) + " " + R(p[1]) + " " + R(p[2]));
                    }
                    foreach (Face2 f in (object[])bt.Item1.GetFaces() ?? new object[0])
                    {
                        var su = (Surface)f.GetSurface(); if (!su.IsCylinder()) continue;
                        var cp = (double[])su.CylinderParams; var bx = (double[])f.GetBox();
                        var c = P(new[] { (bx[0] + bx[3]) / 2, (bx[1] + bx[4]) / 2, (bx[2] + bx[5]) / 2 }, bt.Item2);
                        var ax = V(new[] { cp[3], cp[4], cp[5] }, bt.Item2).Select(q => Math.Abs(Math.Round(q, 3)).ToString("0.000", Inv)).ToArray();
                        fp.Add("h " + R(c[0]) + " " + R(c[1]) + " " + R(c[2]) + " r" + R(cp[6]) + " " + string.Join(",", ax));
                        fpm.Add("h " + R(-c[0]) + " " + R(c[1]) + " " + R(c[2]) + " r" + R(cp[6]) + " " + string.Join(",", ax));
                    }
                }
                Func<IEnumerable<string>, Dictionary<string, int>> count = s => s.GroupBy(x => x.Replace("-0.00", "0.00")).ToDictionary(g => g.Key, g => g.Count());
                var A1 = count(fp); var B1 = count(fpm);
                var miss = A1.Keys.Union(B1.Keys).Where(k => (A1.ContainsKey(k) ? A1[k] : 0) != (B1.ContainsKey(k) ? B1[k] : 0)).ToList();
                Console.WriteLine("MIRROR\t" + Path.GetFileName(file) + " <" + ((Configuration)doc.GetActiveConfiguration()).Name + ">\tbodies " + bodies.Count + "\tvertices " + fp.Count(x => x[0] == 'v') + "\tcylinder faces " + fp.Count(x => x[0] == 'h')
                    + "\tx " + Mm(xmin) + ".." + Mm(xmax) + "\t" + (miss.Count == 0 ? "SYMMETRIC about x = 0" : "NOT SYMMETRIC: " + miss.Count + " fingerprints without a mirror twin"));
                foreach (var k in miss.Take(12)) Console.WriteLine("  ODD\t" + k + "\t" + (A1.ContainsKey(k) ? A1[k] : 0) + " vs mirrored " + (B1.ContainsKey(k) ? B1[k] : 0));
                if (miss.Count > 0) rc = 1;
            }
            else if (cmd == "renumber")
            {
                // renumber <top asm> <map.txt> (APEX-A93, 25 Nov): one SOLIDWORKS session. The top is opened and fully resolved
                // (every level loaded). Each "old path<TAB>new path" line of map.txt, in order (parts before the assemblies that
                // hold them): the in-memory document is saved as the new file (not a copy), so every open parent now refers
                // to the new file; then PartNo and the file-link expressions are re-written as renprops does. Finally every
                // open assembly that referred to an old file is saved. New files only as listed; nothing is overwritten.
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var map = File.ReadAllLines(Path.GetFullPath(a[2])).Where(l => l.Contains("\t")).Select(l => l.Split('\t')).Select(p => new[] { Path.GetFullPath(p[0]), Path.GetFullPath(p[1]) }).ToList();
                foreach (var m in map) if (File.Exists(m[1])) throw new Exception("already exists: " + m[1]);
                // the assemblies (any level) that use one of the old files, found before anything is renamed
                var users = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Component2 c in (object[])asm.GetComponents(false) ?? new object[0])
                    if (map.Any(m => string.Equals(c.GetPathName(), m[0], StringComparison.OrdinalIgnoreCase)))
                    {
                        var par = c.GetParent() as Component2;
                        users.Add(par == null ? file : par.GetPathName());
                    }
                Console.WriteLine("PARENTS\t" + string.Join(", ", users.Select(Path.GetFileName)));
                foreach (var m in map)
                {
                    var md = sw.GetOpenDocumentByName(m[0]) as ModelDoc2;
                    if (md == null) throw new Exception("not loaded: " + m[0]);
                    int se = 0, sw2 = 0;
                    bool ok = md.Extension.SaveAs3(m[1], (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref se, ref sw2);
                    Console.WriteLine("SAVED AS\t" + Path.GetFileName(m[0]) + " -> " + m[1] + "\t" + ok + "\terrors " + se + " warnings " + sw2 + "\tnow " + md.GetPathName());
                    if (!ok || !File.Exists(m[1]) || !string.Equals(md.GetPathName(), m[1], StringComparison.OrdinalIgnoreCase)) { rc = 1; break; }
                    string oldN = Path.GetFileNameWithoutExtension(m[0]), newN = Path.GetFileNameWithoutExtension(m[1]); int changed = 0;
                    var scopes = new List<string> { "" }; scopes.AddRange((string[])md.GetConfigurationNames());
                    foreach (var sc in scopes)
                    {
                        var pm = md.Extension.CustomPropertyManager[sc];
                        foreach (string n in (string[])pm.GetNames() ?? new string[0])
                        {
                            string val, res; bool wasRes, linked;
                            pm.Get6(n, false, out val, out res, out wasRes, out linked);
                            string nv = null;
                            if (string.Equals(n, "PartNo", StringComparison.OrdinalIgnoreCase) && val == oldN) nv = newN;
                            else if (val.IndexOf("@" + oldN + ".", StringComparison.OrdinalIgnoreCase) >= 0)
                                nv = System.Text.RegularExpressions.Regex.Replace(val, "@" + System.Text.RegularExpressions.Regex.Escape(oldN) + "\\.", "@" + newN + ".", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                            if (nv != null) { pm.Set2(n, nv); changed++; }
                            string v2, r2; bool w3, l3; pm.Get6(n, false, out v2, out r2, out w3, out l3);
                            if (nv != null || v2.IndexOf(oldN, StringComparison.OrdinalIgnoreCase) >= 0 || v2.IndexOf(newN, StringComparison.OrdinalIgnoreCase) >= 0)
                                Console.WriteLine("  PROP\t" + (sc == "" ? "(file)" : sc) + "\t" + n + "\t" + v2 + "\t= " + r2 + (nv != null ? "\t(was " + val + ")" : "") + (v2.IndexOf(oldN, StringComparison.OrdinalIgnoreCase) >= 0 ? "\tSTILL OLD" : ""));
                            if (v2.IndexOf(oldN, StringComparison.OrdinalIgnoreCase) >= 0 && (string.Equals(n, "PartNo", StringComparison.OrdinalIgnoreCase) || v2.Contains("@"))) rc = 1;
                        }
                    }
                    if (changed > 0) { bool sv = md.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref sw2); Console.WriteLine("  SAVED\t" + newN + "\t" + changed + " properties\t" + sv); if (!sv) rc = 1; }
                }
                if (rc == 0)
                {
                    // the parents, deepest first so each saves with its children's new names (the top last)
                    var users2 = users.Select(u => map.Where(m => string.Equals(m[0], u, StringComparison.OrdinalIgnoreCase)).Select(m => m[1]).FirstOrDefault() ?? u).ToList();
                    foreach (var u in users2.Where(u => !string.Equals(u, file, StringComparison.OrdinalIgnoreCase)).Concat(users2.Where(u => string.Equals(u, file, StringComparison.OrdinalIgnoreCase))))
                    {
                        var ud = sw.GetOpenDocumentByName(u) as ModelDoc2;
                        if (ud == null) { Console.WriteLine("PARENT NOT LOADED\t" + u); rc = 1; continue; }
                        int se = 0, sw2 = 0;
                        bool sv = ud.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref sw2);
                        Console.WriteLine("PARENT SAVED\t" + u + "\t" + sv + "\terrors " + se + " warnings " + sw2);
                        if (!sv) rc = 1;
                    }
                    doc.ForceRebuild3(false);
                    Console.WriteLine("WHATSWRONG\t" + Errors(doc, true) + " errors");
                }
                Console.WriteLine("RENUMBER\t" + (rc == 0 ? "OK" : "PROBLEM"));
            }
            else if (cmd == "renprops")
            {
                // renprops <file> <old name> <new name> (APEX-A93 renumber, 25 Nov): in the file's own and every configuration's
                // custom properties, PartNo = <old> becomes <new>, and every link expression naming the file ("...@<old>.SLDPRT",
                // "...@<old>.SLDASM") is re-written to <new>. Other properties are listed if they mention <old>, not changed.
                string oldN = a[2], newN = a[3]; int changed = 0, mention = 0;
                var scopes = new List<string> { "" }; scopes.AddRange((string[])doc.GetConfigurationNames());
                foreach (var sc in scopes)
                {
                    var pm = doc.Extension.CustomPropertyManager[sc];
                    foreach (string n in (string[])pm.GetNames() ?? new string[0])
                    {
                        string val, res; bool wasRes, linked;
                        pm.Get6(n, false, out val, out res, out wasRes, out linked);
                        string nv = null;
                        if (string.Equals(n, "PartNo", StringComparison.OrdinalIgnoreCase) && val == oldN) nv = newN;
                        else if (val.IndexOf("@" + oldN + ".", StringComparison.OrdinalIgnoreCase) >= 0)
                            nv = System.Text.RegularExpressions.Regex.Replace(val, "@" + System.Text.RegularExpressions.Regex.Escape(oldN) + "\\.", "@" + newN + ".", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        if (nv != null)
                        {
                            int sr = pm.Set2(n, nv);
                            string v2, r2; bool w2, l2; pm.Get6(n, false, out v2, out r2, out w2, out l2);
                            Console.WriteLine("SET\t" + (sc == "" ? "(file)" : sc) + "\t" + n + "\t" + val + " -> " + v2 + "\tresolves to " + r2 + "\t(result " + sr + ")");
                            if (v2 == nv) changed++; else rc = 1;
                        }
                        else if (val.IndexOf(oldN, StringComparison.OrdinalIgnoreCase) >= 0 || res.IndexOf(oldN, StringComparison.OrdinalIgnoreCase) >= 0)
                        { Console.WriteLine("MENTIONS\t" + (sc == "" ? "(file)" : sc) + "\t" + n + "\t" + val + "\t(not changed)"); mention++; }
                    }
                }
                Console.WriteLine("RENPROPS\tchanged " + changed + "\tother mentions " + mention);
                if (rc == 0 && changed > 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                else if (changed == 0) Console.WriteLine("NOTHING TO CHANGE");
                else Console.WriteLine("NOT SAVED");
            }
            else if (cmd == "delinst")
            {
                // delinst <asm> <component> (LS-08B-11 C16, 25 Nov): delete one top-level instance, rebuild, and save only <asm>
                // (Save3 without "save referenced": a part that a rebuild marks modified, but is not checked out, is left alone).
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var c = ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>().FirstOrDefault(x => x.Name2 == a[2]);
                if (c == null) throw new Exception("no top-level component " + a[2]);
                int before = ((object[])asm.GetComponents(true)).Length;
                doc.ClearSelection2(true);
                bool sel = c.Select4(false, null, false);
                bool del = sel && doc.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
                doc.ClearSelection2(true);
                doc.ForceRebuild3(false);
                int after = ((object[])asm.GetComponents(true)).Length;
                int er = Errors(doc, true);
                Console.WriteLine("DELINST\t" + a[2] + "\tdeleted " + del + "\ttop-level components " + before + " -> " + after + "\terrors " + er);
                if (del && after == before - 1 && er == 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file + "\twarnings " + w : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                else { Console.WriteLine("NOT SAVED"); rc = 1; }
            }
            else if (cmd == "fixrel")
            {
                // fixrel <asm> <sketch> <component> [dry] (LS-08B-11 C16, 25 Nov): every dangling relation of <sketch> (a sketch
                // in <asm> itself) is removed from its sketch point, and that point is made coincident with the origin of
                // <component> instead, but only when the point already sits on that origin (so nothing moves).
                bool dry = a.Length > 4 && a[4] == "dry";
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var comp = ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>().FirstOrDefault(c => c.Name2 == a[3]);
                if (comp == null) throw new Exception("no top-level component " + a[3]);
                var feat = FeatureNamed(doc, a[2]); var sk = (Sketch)feat.GetSpecificFeature2();
                var ct = (double[])comp.Transform2.ArrayData;
                var skXf = (MathTransform)sk.ModelToSketchTransform;
                var mu = (MathUtility)sw.GetMathUtility();
                var oSk = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { ct[9], ct[10], ct[11] })).MultiplyTransform(skXf)).ArrayData;
                doc.ClearSelection2(true); feat.Select2(false, -1); doc.EditSketch();
                var rm = sk.RelationManager;
                var dang = (object[])rm.GetRelations((int)swSketchRelationFilterType_e.swDangling) ?? new object[0];
                Console.WriteLine("DANGLING\t" + dang.Length + "\t" + a[3] + " origin in sketch axes (" + Mm(oSk[0]) + ", " + Mm(oSk[1]) + ", " + Mm(oSk[2]) + ")");
                foreach (SketchPoint q in (object[])sk.GetSketchPoints2() ?? new object[0])
                    Console.WriteLine("  SKETCH POINT\tid " + string.Join(",", (int[])q.GetID()) + "\t(" + Mm(q.X) + ", " + Mm(q.Y) + ")");
                foreach (SketchRelation r in (object[])rm.GetRelations((int)swSketchRelationFilterType_e.swAll) ?? new object[0])
                    Console.WriteLine("  RELATION\t" + (swConstraintType_e)r.GetRelationType() + "\tpoints " + string.Join(" ", ((object[])r.GetEntities() ?? new object[0]).OfType<SketchPoint>().Select(q => string.Join(",", (int[])q.GetID()))));
                var pts = new List<SketchPoint>();
                foreach (SketchRelation r in dang)
                    foreach (var o in (object[])r.GetEntities() ?? new object[0])
                    {
                        // a relation to a model point lists that point's image in the sketch too: keep only the sketch's own points
                        var sp = o as SketchPoint; if (sp == null) continue;
                        var sid = (int[])sp.GetID();
                        if (!((object[])sk.GetSketchPoints2() ?? new object[0]).Cast<SketchPoint>().Any(q => ((int[])q.GetID()).SequenceEqual(sid))) continue;
                        if (pts.Any(q => ((int[])q.GetID()).SequenceEqual(sid))) continue;
                        bool on = Math.Abs(sp.X - oSk[0]) < 1e-7 && Math.Abs(sp.Y - oSk[1]) < 1e-7;
                        Console.WriteLine("  POINT\t(" + Mm(sp.X) + ", " + Mm(sp.Y) + ")\t" + (swConstraintType_e)r.GetRelationType() + "\ton the new origin " + on);
                        if (!on) { rc = 1; continue; }
                        pts.Add(sp);
                    }
                int made = 0;
                if (!dry && rc == 0)
                {
                    var sdx = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                    foreach (var sp0 in pts)
                    {
                        var id0 = (int[])sp0.GetID();
                        doc.ClearSelection2(true);
                        bool s0 = sp0.Select4(false, sdx) || sp0.Select4(false, sdx);
                        if (!s0)
                            foreach (var cand in id0.Select(i => "Point" + i).Distinct())
                            {
                                doc.ClearSelection2(true);
                                if (!doc.Extension.SelectByID2(cand + "@" + a[2], "SKETCHPOINT", 0, 0, 0, false, 0, null, 0)) continue;
                                var got = ((SelectionMgr)doc.SelectionManager).GetSelectedObject6(1, -1) as SketchPoint;
                                if (got != null && ((int[])got.GetID()).SequenceEqual(id0)) { s0 = true; break; }
                            }
                        Console.WriteLine("  CLEAR\tselected " + s0);
                        if (s0) doc.SketchConstraintsDelAll();
                        doc.ClearSelection2(true);
                        // the same point again by its ID (the object can go stale once its relations are removed; another
                        // point may sit at the same place)
                        var sp = ((object[])sk.GetSketchPoints2() ?? new object[0]).Cast<SketchPoint>().FirstOrDefault(q => ((int[])q.GetID()).SequenceEqual(id0));
                        bool s1 = sp != null && sp.Select4(false, sdx);
                        string how = "object";
                        if (!s1)
                        {
                            // by name: "PointN@<sketch>", N one of the point's IDs
                            foreach (var cand in id0.Select(i => "Point" + i).Distinct())
                            {
                                doc.ClearSelection2(true);
                                if (!doc.Extension.SelectByID2(cand + "@" + a[2], "SKETCHPOINT", 0, 0, 0, false, 0, null, 0)) continue;
                                var got = ((SelectionMgr)doc.SelectionManager).GetSelectedObject6(1, -1) as SketchPoint;
                                if (got != null && ((int[])got.GetID()).SequenceEqual(id0)) { s1 = true; how = cand; break; }
                            }
                        }
                        Console.WriteLine("  POINT AGAIN\tfound " + (sp != null) + "\tselected by " + (s1 ? how : "-") + "\tid " + string.Join(",", id0));
                        bool s2 = doc.Extension.SelectByID2("Point1@Origin@" + comp.Name2 + "@" + Path.GetFileNameWithoutExtension(file), "EXTSKETCHPOINT", 0, 0, 0, true, 0, null, 0);
                        doc.SketchAddConstraints("sgCOINCIDENT");
                        doc.ClearSelection2(true);
                        Console.WriteLine("  RELATED\tselected " + s1 + "/" + s2);
                        if (s1 && s2) made++;
                    }
                }
                var left = ((object[])rm.GetRelations((int)swSketchRelationFilterType_e.swDangling) ?? new object[0]).Length;
                string status = S(() => ((swConstrainedStatus_e)sk.GetConstrainedStatus()).ToString());
                doc.InsertSketch2(true);
                doc.ForceRebuild3(false);
                int er = Errors(doc, true);
                Console.WriteLine("FIXREL\tre-related " + made + "\tdangling left " + left + "\tsketch " + status + "\terrors " + er);
                if (!dry)
                {
                    if (rc == 0 && made == pts.Count && made > 0 && left == 0 && er == 0 && status == "swFullyConstrained") { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                    else { Console.WriteLine("NOT SAVED"); rc = 1; }
                }
            }
            else if (cmd == "movemates")
            {
                // movemates <asm> <from comp> <to comp> <other comp prefix> [dry] (LS-08B-11 C16, 25 Nov): <from> and <to> are two
                // instances of the same part at the same place. Every mate of <asm> between <from> and a component whose name
                // starts with <other comp prefix> (e.g. a bolt kit "MDL-ROOF-SLEEVE-BOLT-08XXX-12/") is replaced by the same mate
                // (type, alignment, flip, slot constraint) on the face of <to> with the same geometry, so <from> can be deleted
                // without leaving that component under-defined. "dry" only lists.
                // options after the prefix (25 Nov, C18): "dry"; "anyplace" (<to> may sit elsewhere: the entity is matched in the
                // part's own axes, so use it only where the moved entity is on a plane or line <to> shares); "types=a,b" (only
                // those mate types, e.g. types=coincident,parallel). A prefix ending in * matches any name that starts with it.
                bool dry = a.Skip(5).Contains("dry"), anyplace = a.Skip(5).Contains("anyplace");
                var typesOpt = a.Skip(5).FirstOrDefault(x => x.StartsWith("types="));
                var types = typesOpt == null ? null : typesOpt.Substring(6).Split(',').Select(t => t.Trim().ToLowerInvariant()).ToList();
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var mu = (MathUtility)sw.GetMathUtility();
                var all = ((object[])asm.GetComponents(false) ?? new object[0]).Cast<Component2>().ToList();
                var from = all.FirstOrDefault(c => c.Name2 == a[2]); var to = all.FirstOrDefault(c => c.Name2 == a[3]);
                if (from == null || to == null) throw new Exception("no component " + (from == null ? a[2] : a[3]));
                if (from.GetPathName() != to.GetPathName()) throw new Exception("not the same part");
                var fT = (double[])from.Transform2.ArrayData; var tT = (double[])to.Transform2.ArrayData;
                if (!anyplace && !Enumerable.Range(0, 12).All(i => Math.Abs(fT[i] - tT[i]) < 1e-9)) throw new Exception("not at the same place");
                Feature mg = null; for (var g = (Feature)doc.FirstFeature(); g != null && mg == null; g = (Feature)g.GetNextFeature()) if (g.GetTypeName2() == "MateGroup") mg = g;
                var plan = new List<object[]>(); int failed = 0;
                for (var s = (Feature)mg.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature())
                {
                    var mt = s.GetSpecificFeature2() as Mate2; if (mt == null || mt.GetMateEntityCount() != 2) continue;
                    int k = -1, o = -1;
                    for (int i = 0; i < 2; i++)
                    {
                        string cn = S(() => mt.MateEntity(i).ReferenceComponent.Name2);
                        // <other comp prefix> may list several, comma-separated
                        if (cn == a[2]) k = i; else if (a[4].Split(',').Any(px => px.EndsWith("*") ? cn.StartsWith(px.TrimEnd('*'), StringComparison.OrdinalIgnoreCase) : (cn == px || cn.StartsWith(px.EndsWith("/") ? px : px + "/", StringComparison.OrdinalIgnoreCase)))) o = i;
                    }
                    if (k < 0 || o < 0) continue;
                    if (types != null && !types.Any(t => ((swMateType_e)mt.Type).ToString().ToLowerInvariant() == "swmate" + t)) continue;
                    var me = mt.MateEntity(k);
                    var ep = me.EntityParams as double[];
                    int constraint = -1;
                    if (mt.Type == (int)swMateType_e.swMateSLOT) constraint = ((SlotMateFeatureData)s.GetDefinition()).Constraint;
                    Console.WriteLine("MATE\t" + s.Name + "\t" + (swMateType_e)mt.Type + "\talign " + mt.Alignment + "\tflipped " + mt.Flipped + (constraint >= 0 ? "\tslot constraint " + constraint : "") + "\t" + a[2] + " : " + What(me.Reference) + "\t| " + S(() => mt.MateEntity(o).ReferenceComponent.Name2) + " : " + What(mt.MateEntity(o).Reference));
                    var refSeg = me.Reference as SketchSegment;
                    if (refSeg != null)
                    {
                        // a sketch line of <from>: the segment of the same name in the same-named sketch of <to>
                        string segName = refSeg.GetName(), skName = ((Feature)refSeg.GetSketch()).Name;
                        var tsk = to.FeatureByName(skName) as Feature;
                        SketchSegment tseg = tsk == null ? null : ((object[])((Sketch)tsk.GetSpecificFeature2()).GetSketchSegments() ?? new object[0]).Cast<SketchSegment>().FirstOrDefault(x => x.GetName() == segName);
                        Console.WriteLine("  TARGET\t" + a[3] + " : " + segName + "@" + skName + "\t" + (tseg != null));
                        if (tseg == null) { failed++; continue; }
                        plan.Add(new object[] { s, mt.MateEntity(o).Reference, mt.Type, mt.Alignment, tseg, mt.Flipped, constraint, k });
                        continue;
                    }
                    var refFeat = me.Reference as Feature;
                    if (refFeat != null)
                    {
                        // a reference plane (or axis, point) of <from>: the feature of the same name in <to>
                        var tf = to.FeatureByName(refFeat.Name) as Feature;
                        Console.WriteLine("  TARGET\t" + a[3] + " : feature " + refFeat.Name + "\t" + (tf != null));
                        if (tf == null) { failed++; continue; }
                        plan.Add(new object[] { s, mt.MateEntity(o).Reference, mt.Type, mt.Alignment, tf, mt.Flipped, constraint, k });
                        continue;
                    }
                    if (ep == null || me.ReferenceType2 != (int)swSelectType_e.swSelFACES) { Console.WriteLine("  PROBLEM\tnot a face or a feature"); failed++; continue; }
                    var inv = (MathTransform)((MathTransform)from.Transform2).Inverse();
                    var p = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { ep[0], ep[1], ep[2] })).MultiplyTransform(inv)).ArrayData;
                    var nv = (double[])((MathVector)((MathVector)mu.CreateVector(new[] { ep[3], ep[4], ep[5] })).MultiplyTransform(inv)).ArrayData;
                    double rad = ep.Length > 6 ? ep[6] : 0;
                    var matches = new List<Face2>();
                    foreach (Body2 b in (object[])((PartDoc)to.GetModelDoc2()).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0])
                        foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                        {
                            var su = (Surface)f.GetSurface();
                            if (su.IsPlane() && rad == 0)
                            {
                                var pp = (double[])su.PlaneParams;
                                double dot = pp[0] * nv[0] + pp[1] * nv[1] + pp[2] * nv[2];
                                double off = (p[0] - pp[3]) * pp[0] + (p[1] - pp[4]) * pp[1] + (p[2] - pp[5]) * pp[2];
                                if (Math.Abs(Math.Abs(dot) - 1) < 1e-6 && Math.Abs(off) < 1e-6) matches.Add(f);   // several faces can share a plane: the area picks one below
                            }
                            if (su.IsCylinder() && rad > 0)
                            {
                                var cp = (double[])su.CylinderParams;
                                double dot = cp[3] * nv[0] + cp[4] * nv[1] + cp[5] * nv[2];
                                double[] d = { p[0] - cp[0], p[1] - cp[1], p[2] - cp[2] };
                                double along = d[0] * cp[3] + d[1] * cp[4] + d[2] * cp[5];
                                double dist = Math.Sqrt(Math.Max(0, d[0] * d[0] + d[1] * d[1] + d[2] * d[2] - along * along));
                                if (Math.Abs(Math.Abs(dot) - 1) < 1e-6 && dist < 1e-6 && Math.Abs(cp[6] - rad) < 1e-6) matches.Add(f);
                            }
                        }
                    // the face of <from> the mate uses, by the same test in <from>'s own part (same file, so the same face index)
                    var fromFace = me.Reference as Face2;
                    Face2 match = null;
                    if (fromFace != null)
                    {
                        // same part, so the very same face has the same area and (in part axes) the same box
                        double farea = fromFace.GetArea();
                        var fb = (double[])fromFace.GetBox();
                        var c1 = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { fb[0], fb[1], fb[2] })).MultiplyTransform(inv)).ArrayData;
                        var c2 = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { fb[3], fb[4], fb[5] })).MultiplyTransform(inv)).ArrayData;
                        var lo = Enumerable.Range(0, 3).Select(i => Math.Min(c1[i], c2[i])).ToArray(); var hi = Enumerable.Range(0, 3).Select(i => Math.Max(c1[i], c2[i])).ToArray();
                        var same = matches.Where(f => Math.Abs(f.GetArea() - farea) < 1e-9).ToList();
                        // (a component face's box may come in part axes already, so both are tried)
                        match = same.FirstOrDefault(f => { var b = (double[])f.GetBox(); return Enumerable.Range(0, 3).All(i => Math.Abs(b[i] - lo[i]) < 1e-6 && Math.Abs(b[3 + i] - hi[i]) < 1e-6); })
                             ?? same.FirstOrDefault(f => { var b = (double[])f.GetBox(); return Enumerable.Range(0, 6).All(i => Math.Abs(b[i] - fb[i]) < 1e-6); });
                        Console.WriteLine("  FACE\tsame plane " + matches.Count + ", same area " + same.Count + ", same box " + (match != null));
                    }
                    if (match == null && matches.Count == 1) match = matches[0];
                    if (match == null) { Console.WriteLine("  PROBLEM\t" + matches.Count + " faces with the same geometry on " + a[3]); failed++; continue; }
                    var ent = to.GetCorrespondingEntity(match);
                    Console.WriteLine("  TARGET\t" + a[3] + " : face of " + S(() => ((Feature)match.GetFeature()).Name) + "\t(" + matches.Count + " candidates)");
                    plan.Add(new object[] { s, mt.MateEntity(o).Reference, mt.Type, mt.Alignment, ent, mt.Flipped, constraint, k });
                }
                Console.WriteLine("MATES TO MOVE\t" + plan.Count + "\tproblems " + failed);
                if (!dry && failed == 0)
                {
                    var sdx = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                    int moved = 0;
                    foreach (var pl in plan)
                    {
                        var s = (Feature)pl[0]; string oldName = s.Name;
                        doc.ClearSelection2(true);
                        bool del = s.Select2(false, 0) && doc.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
                        doc.ClearSelection2(true);
                        Feature nf = null; int er0 = 0;
                        if ((int)pl[2] == (int)swMateType_e.swMateSLOT)
                        {
                            // AddMate5 makes a free slot mate (the old mate's order: slot face first when it was first); the
                            // slot constraint is then set through the definition
                            var first = (int)pl[7] == 0 ? pl[4] : pl[1]; var second = (int)pl[7] == 0 ? pl[1] : pl[4];
                            bool o1 = first is Feature ? ((Feature)first).Select2(true, 0) : ((Entity)first).Select4(true, sdx);
                            bool o2 = second is Feature ? ((Feature)second).Select2(true, 0) : ((Entity)second).Select4(true, sdx);
                            nf = asm.AddMate5((int)pl[2], (int)pl[3], (bool)pl[5], 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er0) as Feature;
                            if (nf != null)
                            {
                                var sd2 = (SlotMateFeatureData)nf.GetDefinition();
                                sd2.Constraint = (int)pl[6];
                                bool okc = nf.ModifyDefinition(sd2, doc, null);
                                Console.WriteLine("  SLOT CONSTRAINT\t" + pl[6] + "\tset " + okc + "\tnow " + ((SlotMateFeatureData)nf.GetDefinition()).Constraint);
                                if (((SlotMateFeatureData)nf.GetDefinition()).Constraint != (int)pl[6]) { failed++; }
                            }
                            else Console.WriteLine("  SLOT\tselected " + o1 + "/" + o2);
                        }
                        else
                        {
                            // the old mate's order (the moved entity first when it was first)
                            var first = (int)pl[7] == 0 ? pl[4] : pl[1]; var second = (int)pl[7] == 0 ? pl[1] : pl[4];
                            Func<object, bool> sel = x => x is Feature ? ((Feature)x).Select2(true, 0) : x is SketchSegment ? ((SketchSegment)x).Select4(true, sdx) : ((Entity)x).Select4(true, sdx);
                            bool o1 = sel(first);
                            bool o2 = sel(second);
                            if (!o1 || !o2) Console.WriteLine("  SELECT\t" + o1 + "/" + o2);
                            nf = asm.AddMate5((int)pl[2], (int)pl[3], (bool)pl[5], 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er0) as Feature;
                        }
                        doc.ClearSelection2(true);
                        Console.WriteLine("  REPLACED\t" + oldName + "\tdeleted " + del + "\t" + (nf == null ? "FAILED " + er0 : "new " + nf.Name));
                        if (del && nf != null) moved++; else failed++;
                    }
                    doc.ForceRebuild3(false);
                    int er = Errors(doc, true);
                    Console.WriteLine("MOVEMATES\tmoved " + moved + "\tfailed " + failed + "\terrors " + er);
                    if (moved > 0 && failed == 0 && er == 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                    else { Console.WriteLine("NOT SAVED"); rc = 1; }
                }
            }
            else if (cmd == "kitholes")
            {
                // kitholes <asm> <kit prefix> <old cfg>=<new cfg>:<x mm>:<z mm>[,...] <hole dia mm> [dry] (roof plates A168, 28 Nov):
                // every concentric mate between a kit (top-level component whose name starts with <kit prefix>) sketch point and
                // a hole face of another component is replaced: the kit goes to its new configuration and each of its points
                // is mated concentric to the hole of <dia> on the same component whose axis passes through the point's new place.
                // Saves only if every mate was replaced, the rebuild has 0 errors and each kit point sits on its hole (0.001 mm).
                bool dry = a.Skip(5).Contains("dry");
                var map = a[3].Split(',').Select(x => x.Split('=')).ToDictionary(x => x[0], x => x[1].Split(':')[0]);
                var offs = a[3].Split(',').Select(x => x.Split('=')[1].Split(':')).ToDictionary(x => x[0], x => x.Skip(1).Select(v => double.Parse(v, Inv) / 1000.0).ToArray());
                double dia = double.Parse(a[4], Inv) / 1000.0;
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var mu = (MathUtility)sw.GetMathUtility();
                Feature mg = null; for (var g = (Feature)doc.FirstFeature(); g != null && mg == null; g = (Feature)g.GetNextFeature()) if (g.GetTypeName2() == "MateGroup") mg = g;
                // kit -> list of (mate feature, kit point, other component, alignment, flipped, kit index)
                var plan = new Dictionary<string, List<object[]>>();
                var kits = new Dictionary<string, Component2>();
                for (var s = (Feature)mg.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature())
                {
                    var mt = s.GetSpecificFeature2() as Mate2; if (mt == null || mt.Type != (int)swMateType_e.swMateCONCENTRIC || mt.GetMateEntityCount() != 2) continue;
                    int k = -1;
                    for (int i = 0; i < 2; i++) { var rc0 = S(() => mt.MateEntity(i).ReferenceComponent.Name2); if (rc0.StartsWith(a[2]) && rc0.IndexOf('/') < 0 && mt.MateEntity(i).Reference is SketchPoint) k = i; }
                    if (k < 0)
                    {
                        // the other way of holding a kit (LS-08A-06's patterned seed): a face of an anchor inside the kit concentric
                        // with the plate's hole; the kit itself is placed by its centre point, so only this mate is replaced
                        for (int i = 0; i < 2; i++)
                        {
                            var rc1 = S(() => mt.MateEntity(i).ReferenceComponent.Name2);
                            if (!rc1.StartsWith(a[2]) || rc1.IndexOf('/') < 0) continue;
                            var top = rc1.Substring(0, rc1.IndexOf('/'));
                            var kc1 = ((object[])((AssemblyDoc)doc).GetComponents(true) ?? new object[0]).Cast<Component2>().FirstOrDefault(c => c.Name2 == top);
                            if (kc1 == null || (!map.ContainsKey(kc1.ReferencedConfiguration) && !map.ContainsValue(kc1.ReferencedConfiguration))) continue;
                            var ep1 = mt.MateEntity(i).EntityParams as double[];
                            double r1 = ep1 != null && ep1.Length > 6 ? ep1[6] : 0;
                            var oc1 = mt.MateEntity(1 - i).ReferenceComponent;
                            if (!plan.ContainsKey(top)) { plan[top] = new List<object[]>(); kits[top] = kc1; }
                            plan[top].Add(new object[] { s, rc1.Substring(rc1.IndexOf('/') + 1), oc1, mt.Alignment, mt.Flipped, i, "face", r1 });
                            Console.WriteLine("MATE\t" + s.Name + "\t" + rc1 + " face r " + Mm(r1) + "\t| " + S(() => oc1.Name2) + " : " + What(mt.MateEntity(1 - i).Reference) + (s.IsSuppressed() ? "\tSUPPRESSED" : ""));
                            break;
                        }
                        continue;
                    }
                    var kc = mt.MateEntity(k).ReferenceComponent; var oc = mt.MateEntity(1 - k).ReferenceComponent;
                    if (!map.ContainsKey(kc.ReferencedConfiguration) && !map.ContainsValue(kc.ReferencedConfiguration)) continue;
                    if (!plan.ContainsKey(kc.Name2)) { plan[kc.Name2] = new List<object[]>(); kits[kc.Name2] = kc; }
                    plan[kc.Name2].Add(new object[] { s, mt.MateEntity(k).Reference, oc, mt.Alignment, mt.Flipped, k });
                    Console.WriteLine("MATE\t" + s.Name + "\t" + kc.Name2 + " <" + kc.ReferencedConfiguration + "> point\t| " + S(() => oc.Name2) + " : " + What(mt.MateEntity(1 - k).Reference) + (s.IsSuppressed() ? "\tSUPPRESSED" : ""));
                }
                Console.WriteLine("KITS\t" + plan.Count + "\tmates " + plan.Values.Sum(v => v.Count));
                if (!dry)
                {
                    int made = 0, failed = 0;
                    var sdx = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                    foreach (var kv in plan)
                    {
                        var kc = kits[kv.Key];
                        foreach (var pl in kv.Value) { doc.ClearSelection2(true); ((Feature)pl[0]).Select2(false, 0); doc.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed); }
                        doc.ClearSelection2(true);
                        string oldCfg = kc.ReferencedConfiguration, newCfg;
                        if (map.TryGetValue(oldCfg, out newCfg)) kc.ReferencedConfiguration = newCfg; else newCfg = oldCfg;
                        doc.ForceRebuild3(false);
                        Console.WriteLine("KIT\t" + kv.Key + "\t" + oldCfg + " -> " + kc.ReferencedConfiguration);
                        foreach (var pl in kv.Value)
                        {
                            if (pl.Length > 6 && (string)pl[6] == "face")
                            {
                                // the anchor inside the kit (same name), its cylinder of the old radius, coaxial with a plate hole of <dia>
                                var ocf = (Component2)pl[2]; var oinvf = (MathTransform)((MathTransform)ocf.Transform2).Inverse();
                                var sub = ((object[])kc.GetChildren() ?? new object[0]).Cast<Component2>().FirstOrDefault(c => c.Name2.EndsWith("/" + (string)pl[1]) || c.Name2 == (string)pl[1]);
                                if (sub == null) { Console.WriteLine("  PROBLEM\tno " + pl[1] + " in " + kv.Key); failed++; continue; }
                                double rr = (double)pl[7];
                                object bi1, bi2;
                                var subFaces = ((object[])sub.GetBodies3((int)swBodyType_e.swSolidBody, out bi1) ?? new object[0]).Cast<Body2>().SelectMany(b => ((object[])b.GetFaces() ?? new object[0]).Cast<Face2>())
                                    .Where(f => { var su = (Surface)f.GetSurface(); return su.IsCylinder() && Math.Abs(((double[])su.CylinderParams)[6] - rr) < 1e-6; }).ToList();
                                var holes = ((object[])ocf.GetBodies3((int)swBodyType_e.swSolidBody, out bi2) ?? new object[0]).Cast<Body2>().SelectMany(b => ((object[])b.GetFaces() ?? new object[0]).Cast<Face2>())
                                    .Where(f => { var su = (Surface)f.GetSurface(); return su.IsCylinder() && Math.Abs(((double[])su.CylinderParams)[6] * 2 - dia) < 1e-6; }).ToList();
                                Face2 fa = null, fh = null;
                                foreach (var f in subFaces)
                                {
                                    var cp = (double[])((Surface)f.GetSurface()).CylinderParams;
                                    // anchor axis point: part axes -> assembly -> plate part axes
                                    var pw = (MathPoint)((MathPoint)mu.CreatePoint(new[] { cp[0], cp[1], cp[2] })).MultiplyTransform((MathTransform)sub.Transform2);
                                    var pp = (double[])((MathPoint)pw.MultiplyTransform(oinvf)).ArrayData;
                                    foreach (var h in holes)
                                    {
                                        var hp = (double[])((Surface)h.GetSurface()).CylinderParams;
                                        double[] d = { pp[0] - hp[0], pp[1] - hp[1], pp[2] - hp[2] };
                                        double al = d[0] * hp[3] + d[1] * hp[4] + d[2] * hp[5];
                                        if (Math.Sqrt(Math.Max(0, d[0] * d[0] + d[1] * d[1] + d[2] * d[2] - al * al)) < 1e-5) { fa = f; fh = h; break; }
                                    }
                                    if (fa != null) break;
                                }
                                if (fa == null) { Console.WriteLine("  PROBLEM\tno Ø" + a[4] + " hole on " + ocf.Name2 + " coaxial with " + kv.Key + "/" + pl[1] + " (r " + Mm(rr) + ", " + subFaces.Count + " faces, " + holes.Count + " holes)"); failed++; continue; }
                                doc.ClearSelection2(true);
                                object f1 = (int)pl[5] == 0 ? fa : fh, f2 = (int)pl[5] == 0 ? fh : fa;
                                bool q1 = ((Entity)f1).Select4(true, sdx), q2 = ((Entity)f2).Select4(true, sdx);
                                int erf; var nff = asm.AddMate5((int)swMateType_e.swMateCONCENTRIC, (int)pl[3], (bool)pl[4], 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out erf) as Feature;
                                doc.ClearSelection2(true);
                                Console.WriteLine("  MATED\t" + kv.Key + "/" + pl[1] + " face\t| " + ocf.Name2 + " hole\t" + (nff == null ? "FAILED " + erf + " (selected " + q1 + "/" + q2 + ")" : nff.Name));
                                if (nff != null) made++; else failed++;
                                continue;
                            }
                            var pt = (SketchPoint)pl[1]; var oc = (Component2)pl[2];
                            var skt = (Sketch)pt.GetSketch();
                            // the point's place in the kit before (its sketch values may still be the old ones), then the
                            // point of the same quadrant in the kit's new configuration, read from the kit document itself
                            var po = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { pt.X, pt.Y, pt.Z })).MultiplyTransform((MathTransform)skt.ModelToSketchTransform.Inverse())).ArrayData;
                            // the new configuration's anchor offsets come with the map (<old>=<new>:<x mm>:<z mm>); the point keeps its quadrant
                            var off = offs[newCfg];
                            double[] pn = { Math.Sign(Math.Round(po[0], 6)) * off[0], po[1], Math.Sign(Math.Round(po[2], 6)) * off[1] };
                            if (pn[0] == 0 || pn[2] == 0) { Console.WriteLine("  PROBLEM\tpoint not in a quadrant: " + string.Join(" ", po.Select(Mm))); failed++; continue; }
                            var pa = (double[])((MathPoint)((MathPoint)mu.CreatePoint(pn)).MultiplyTransform((MathTransform)kc.Transform2)).ArrayData;
                            var pa2 = pa;
                            var ot = (MathTransform)oc.Transform2; var oinv = (MathTransform)ot.Inverse();
                            Face2 hit = null; double[] used = null;
                            // the component's own (assembly-context, selectable) bodies; their geometry may come in part or in
                            // assembly axes, so the point is tried both ways
                            object binfo;
                            var cbodies = (object[])oc.GetBodies3((int)swBodyType_e.swSolidBody, out binfo) ?? new object[0];
                            // the kit may not sit on its plate any more (its hole mates are gone and the plate may have moved, A169):
                            // shift the point by the plate's hole-pattern centre minus the kit's origin, across the hole axis
                            // (both in the plate's part axes, where these bodies' geometry comes)
                            var cyls = cbodies.Cast<Body2>().SelectMany(b => ((object[])b.GetFaces() ?? new object[0]).Cast<Face2>())
                                .Select(f => (Surface)f.GetSurface()).Where(su => su.IsCylinder()).Select(su => (double[])su.CylinderParams)
                                .Where(cp => Math.Abs(cp[6] * 2 - dia) < 1e-6).ToList();
                            var ppl = (double[])((MathPoint)((MathPoint)mu.CreatePoint(pa)).MultiplyTransform(oinv)).ArrayData;
                            if (cyls.Count > 0)
                            {
                                var kt = (double[])((MathTransform)kc.Transform2).ArrayData;
                                var ko = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { kt[9], kt[10], kt[11] })).MultiplyTransform(oinv)).ArrayData;
                                double[] cen = { cyls.Average(c => c[0]), cyls.Average(c => c[1]), cyls.Average(c => c[2]) }, ax = { cyls[0][3], cyls[0][4], cyls[0][5] };
                                double[] dl = { cen[0] - ko[0], cen[1] - ko[1], cen[2] - ko[2] };
                                double dn = dl[0] * ax[0] + dl[1] * ax[1] + dl[2] * ax[2];
                                for (int i = 0; i < 3; i++) dl[i] -= dn * ax[i];
                                if (Math.Abs(dl[0]) + Math.Abs(dl[1]) + Math.Abs(dl[2]) > 1e-6) Console.WriteLine("  SHIFT\t" + kv.Key + " is off its plate's hole pattern by " + string.Join(" ", dl.Select(Mm)) + " (plate axes): the point is taken from the plate");
                                for (int i = 0; i < 3; i++) ppl[i] += dl[i];
                            }
                            foreach (var cand in new[] { ppl })
                            {
                                var pl0 = cand;
                                foreach (Body2 b in cbodies)
                                    foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                                    {
                                        var su = (Surface)f.GetSurface(); if (!su.IsCylinder()) continue;
                                        var cp = (double[])su.CylinderParams; if (Math.Abs(cp[6] * 2 - dia) > 1e-6) continue;
                                        double[] d = { pl0[0] - cp[0], pl0[1] - cp[1], pl0[2] - cp[2] };
                                        double al = d[0] * cp[3] + d[1] * cp[4] + d[2] * cp[5];
                                        if (Math.Sqrt(Math.Max(0, d[0] * d[0] + d[1] * d[1] + d[2] * d[2] - al * al)) < 1e-6) { hit = f; break; }
                                    }
                                if (hit != null) { used = cand; break; }
                            }
                            if (hit == null) { Console.WriteLine("  PROBLEM\tno Ø" + a[4] + " hole on " + oc.Name2 + " through the point at " + string.Join(" ", pa.Select(Mm))); failed++; continue; }
                            var ent = hit;
                            doc.ClearSelection2(true);
                            var first = (int)pl[5] == 0 ? (object)pt : ent; var second = (int)pl[5] == 0 ? ent : (object)pt;
                            Func<object, bool> pick = x => x is SketchPoint ? ((SketchPoint)x).Select4(true, sdx) : ((Entity)x).Select4(true, sdx);
                            bool o1 = pick(first), o2 = pick(second);
                            int er0; var nf = asm.AddMate5((int)swMateType_e.swMateCONCENTRIC, (int)pl[3], (bool)pl[4], 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er0) as Feature;
                            doc.ClearSelection2(true);
                            Console.WriteLine("  MATED\t" + kv.Key + " point at " + string.Join(" ", used.Select(Mm)) + "\t| " + oc.Name2 + " hole\t" + (nf == null ? "FAILED " + er0 + " (selected " + o1 + "/" + o2 + ")" : nf.Name));
                            if (nf != null) made++; else failed++;
                        }
                    }
                    doc.ForceRebuild3(false);
                    int er = Errors(doc, true);
                    Console.WriteLine("KITHOLES\tmates made " + made + "\tfailed " + failed + "\terrors " + er);
                    if (made > 0 && failed == 0 && er == 0) { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!sv) rc = 1; }
                    else { Console.WriteLine("NOT SAVED"); rc = 1; }
                }
            }
            else if (cmd == "kit2a")
            {
                // kit2a <kit> <config> <seed comp> <z mm> (A250 clean-up, Admin 30 Nov): in <config> only, the two-anchor kit gets its
                // anchors on the kit's centreline at (0, 0, -z) and (0, 0, +z), the kit origin on the plate centre like every other
                // configuration. The seed's own three mates (corner point + two parallels) are suppressed in <config>; the sketch
                // pattern instances are suppressed in <config>; a second instance of the seed's file is added (suppressed in every
                // other configuration). Each of the two anchors is held by three plane mates: its part plane along kit X coincident
                // with Right Plane, along kit Y coincident with Top Plane, along kit Z at <z> from Front Plane. Every configuration's
                // anchor positions are listed before and after; saves only if no configuration has an error and no other
                // configuration's positions changed.
                var asm = (AssemblyDoc)doc; var cm2 = doc.ConfigurationManager; var mu = (MathUtility)sw.GetMathUtility();
                string cfg = a[2], seedName = a[3]; double z = double.Parse(a[4], Inv) / 1000.0;
                string asmName = Path.GetFileNameWithoutExtension(file);
                var cfgs = ((string[])doc.GetConfigurationNames()).ToList();
                Func<Dictionary<string, string>> snap = () =>
                {
                    var d = new Dictionary<string, string>();
                    foreach (var c in cfgs)
                    {
                        doc.ShowConfiguration2(c); doc.ForceRebuild3(false);
                        d[c] = string.Join("  ", ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>()
                            .Where(k => k.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed)
                            .Select(k => { var t = (double[])k.Transform2.ArrayData; return k.Name2 + " (" + Mm(t[9]) + ", " + Mm(t[10]) + ", " + Mm(t[11]) + " | " + string.Join(" ", t.Take(9).Select(v => Math.Round(v, 4).ToString(Inv))) + ")"; })
                            .OrderBy(x => x)) + "  errors " + Errors(doc, false);
                    }
                    return d;
                };
                var before = snap();
                foreach (var c in cfgs) Console.WriteLine("BEFORE\t" + c + "\t" + before[c]);
                doc.ShowConfiguration2(cfg); doc.ForceRebuild3(false);
                var seed = (Component2)asm.GetComponentByName(seedName);
                if (seed == null) throw new Exception("no component " + seedName);
                string seedFile = seed.GetPathName(), seedRef = seed.ReferencedConfiguration;
                var R = (double[])seed.Transform2.ArrayData;
                // the seed's own mates, suppressed in this configuration only
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                {
                    if (f.GetTypeName2() != "MateGroup") continue;
                    for (var m = (Feature)f.GetFirstSubFeature(); m != null; m = (Feature)m.GetNextSubFeature())
                    {
                        var mate = m.GetSpecificFeature2() as Mate2; if (mate == null || m.IsSuppressed()) continue;
                        bool mine = false;
                        for (int k = 0; k < mate.GetMateEntityCount(); k++) if (S(() => mate.MateEntity(k).ReferenceComponent.Name2) == seedName) mine = true;
                        if (!mine || mate.Type != (int)swMateType_e.swMateCOINCIDENT) continue;
                        Console.WriteLine("SUPPRESS MATE\t" + m.Name + "\t" + m.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swThisConfiguration, null));
                    }
                }
                // pattern instances off in this configuration
                foreach (Component2 k in ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>())
                    if (k.Name2 != seedName && k.GetPathName() == seedFile && k.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed)
                        Console.WriteLine("SUPPRESS COMP\t" + k.Name2 + "\t" + k.SetSuppression2((int)swComponentSuppressionState_e.swComponentSuppressed));
                // the second anchor, same file and configuration as the seed, same rotation, at +z
                var nc = asm.AddComponent5(seedFile, (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig, "", false, seedRef, 0, 0, z);
                if (nc == null) throw new Exception("could not add " + seedFile);
                var T2 = (double[])R.Clone(); T2[9] = 0; T2[10] = 0; T2[11] = z;
                nc.Transform2 = (MathTransform)mu.CreateTransform(T2);
                var T1 = (double[])R.Clone(); T1[9] = 0; T1[10] = 0; T1[11] = -z;
                seed.Transform2 = (MathTransform)mu.CreateTransform(T1);
                Console.WriteLine("ADDED\t" + nc.Name2 + "\t" + seedRef);
                // each anchor: its origin point on Top Plane and Right Plane, at <z> from Front Plane; the new anchor's Top and Front
                // part planes parallel to the seed's (the anchor is turned about its own axis in the kit, so not square to it)
                var newMates = new List<Feature>();
                Func<string, string, string, string, int, double, Feature> mate2 = (n1, t1, n2, t2, mt, d) =>
                {
                    doc.ClearSelection2(true);
                    bool s1 = doc.Extension.SelectByID2(n1, t1, 0, 0, 0, false, 1, null, 0), s2 = doc.Extension.SelectByID2(n2, t2, 0, 0, 0, true, 1, null, 0);
                    if (!s1 || !s2) throw new Exception("could not select " + n1 + " / " + n2 + " (" + s1 + "/" + s2 + ")");
                    int er; var mf = asm.AddMate5(mt, (int)swMateAlign_e.swMateAlignCLOSEST, false, d, d, d, 0, 0, 0, 0, 0, false, false, 0, out er) as Feature;
                    if (mf == null) throw new Exception("mate failed " + n1 + " / " + n2 + " error " + er);
                    doc.ForceRebuild3(false); newMates.Add(mf); return mf;
                };
                foreach (var comp in new[] { seed, nc })
                {
                    double zc = comp == seed ? -z : z;
                    string org = "Point1@Origin@" + comp.Name2 + "@" + asmName;
                    if (comp == nc)
                    {
                        mate2("Top Plane@" + nc.Name2 + "@" + asmName, "PLANE", "Top Plane@" + seed.Name2 + "@" + asmName, "PLANE", (int)swMateType_e.swMatePARALLEL, 0);
                        mate2("Front Plane@" + nc.Name2 + "@" + asmName, "PLANE", "Front Plane@" + seed.Name2 + "@" + asmName, "PLANE", (int)swMateType_e.swMatePARALLEL, 0);
                    }
                    mate2(org, "EXTSKETCHPOINT", "Top Plane", "PLANE", (int)swMateType_e.swMateCOINCIDENT, 0);
                    mate2(org, "EXTSKETCHPOINT", "Right Plane", "PLANE", (int)swMateType_e.swMateCOINCIDENT, 0);
                    var mf = mate2(org, "EXTSKETCHPOINT", "Front Plane", "PLANE", (int)swMateType_e.swMateDISTANCE, z);
                    var tt = (double[])comp.Transform2.ArrayData;
                    if (Math.Abs(tt[11] - zc) > 1e-6)
                    {   // the distance went the wrong way: flip it
                        var dm = (DistanceMateFeatureData)mf.GetDefinition(); dm.FlipDimension = !dm.FlipDimension; mf.ModifyDefinition(dm, doc, null);
                        doc.ForceRebuild3(false); tt = (double[])comp.Transform2.ArrayData;
                    }
                    Console.WriteLine("PLACED	" + comp.Name2 + "	at (" + Mm(tt[9]) + ", " + Mm(tt[10]) + ", " + Mm(tt[11]) + ")	rotation " + string.Join(" ", tt.Take(9).Select(v => Math.Round(v, 5).ToString(Inv))) + "	seed was " + string.Join(" ", R.Take(9).Select(v => Math.Round(v, 5).ToString(Inv))));
                }
                // the new mates and the new component exist only in this configuration
                var others = cfgs.Where(c => c != cfg).ToArray();
                foreach (var mf in newMates) mf.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swSpecifyConfiguration, others);
                foreach (var c in others) { doc.ShowConfiguration2(c); ((Component2)asm.GetComponentByName(nc.Name2)).SetSuppression2((int)swComponentSuppressionState_e.swComponentSuppressed); }
                var after = snap();
                int bad = 0;
                foreach (var c in cfgs)
                {
                    bool same = before[c] == after[c];
                    Console.WriteLine("AFTER\t" + c + "\t" + (c == cfg ? "" : same ? "UNCHANGED\t" : "CHANGED\t") + after[c]);
                    if (c != cfg && !same) bad++;
                    if (!after[c].EndsWith("errors 0")) bad++;
                }
                doc.ShowConfiguration2(cfg); doc.ForceRebuild3(false);
                if (bad == 0) { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!ok) rc = 1; }
                else { Console.WriteLine("NOT SAVED\t" + bad + " problems"); rc = 1; }
            }
            else if (cmd == "kitcfg")
            {
                // kitcfg <kit> <base config> <new config> <dim>=<mm> ... : a copy of <base config> (same components and
                // suppression), then the dimensions set in the new configuration only; lists the anchor positions of both
                var cm = doc.ConfigurationManager;
                doc.ShowConfiguration2(cfgArg);
                if (((Configuration)doc.GetActiveConfiguration()).Name != cfgArg) throw new Exception("no configuration " + cfgArg);
                var nc = cm.AddConfiguration2(a[3], "", "", 0, "", "", true);
                if (nc == null) throw new Exception("could not add " + a[3]);
                doc.ShowConfiguration2(a[3]);
                foreach (var kv in a.Skip(4))
                {
                    var p = kv.Split('=');
                    var dim = (Dimension)doc.Parameter(p[0]);
                    if (dim == null) throw new Exception("no dimension " + p[0]);
                    dim.SetSystemValue3(double.Parse(p[1], Inv) / 1000.0, (int)swInConfigurationOpts_e.swThisConfiguration, null);
                }
                doc.ForceRebuild3(false);
                var asm = (AssemblyDoc)doc;
                int er = 0;
                foreach (string c in (string[])doc.GetConfigurationNames())
                {
                    doc.ShowConfiguration2(c); doc.ForceRebuild3(false); er += Errors(doc, true);
                    var pos = ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>()
                        .Where(k => k.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed)
                        .Select(k => { var d = (double[])k.Transform2.ArrayData; return Path.GetFileNameWithoutExtension(k.GetPathName()) + " (" + Mm(d[9]) + ", " + Mm(d[10]) + ", " + Mm(d[11]) + ")"; });
                    Console.WriteLine("CONFIG\t" + c + "\t" + string.Join("  ", pos));
                }
                if (er == 0) { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!ok) rc = 1; }
                else { Console.WriteLine("NOT SAVED\terrors"); rc = 1; }
            }
            else if (cmd == "placekits")
            {
                // placekits <asm> <kit> <kit config> <plate file> <plate config|*> <concrete up|down> <hole dia mm> [dry]
                // (LS-08A-11 anchors, Grant 22 Nov): one kit on every <plate file> component (in that configuration) that has
                // no kit yet: kit Top Plane coincident with the plate face on the nut side (away from the concrete), and two
                // diagonal points of the kit's Anchor_Position_Sketch concentric with the matching holes. Mated only to the
                // kit's own sketch and plane, never to anchor instances. Checks every kit lands exactly on its 4 holes.
                bool dry = a.Length > 8 && a[8] == "dry";
                var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
                var mu = (MathUtility)sw.GetMathUtility();
                string kitPath = Path.GetFullPath(a[2]), kitCfg = a[3], plateFile = a[4], plateCfg = a[5];
                double[] away = a[6] == "down" ? new[] { 0.0, 1.0, 0.0 } : new[] { 0.0, -1.0, 0.0 };   // concrete below: nut side faces up
                double holeR = double.Parse(a[7], Inv) / 2000.0;
                int ke = 0, kw = 0;
                var kitDoc = sw.OpenDoc6(kitPath, (int)swDocumentTypes_e.swDocASSEMBLY, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, kitCfg, ref ke, ref kw);
                if (kitDoc == null) throw new Exception("could not open the kit " + kitPath);
                kitDoc.ShowConfiguration2(kitCfg); kitDoc.ForceRebuild3(false);
                // the kit's anchor points (kit axes) in that configuration, from its position sketch
                Feature skf = null; for (var f = (Feature)kitDoc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature()) if (f.Name == "Anchor_Position_Sketch") skf = f;
                var ksk = (Sketch)skf.GetSpecificFeature2();
                var kToModel = (MathTransform)ksk.ModelToSketchTransform.Inverse();
                var anchorsInKit = ((object[])((AssemblyDoc)kitDoc).GetComponents(true) ?? new object[0]).Cast<Component2>()
                    .Where(k => k.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed && Path.GetFileName(k.GetPathName()).StartsWith("FAST-HST3", StringComparison.OrdinalIgnoreCase))
                    .Select(k => ((double[])k.Transform2.ArrayData).Skip(9).Take(3).ToArray()).ToList();
                var kpts = new List<SketchPoint>(); var kxyz = new List<double[]>();
                foreach (SketchPoint sp in (object[])ksk.GetSketchPoints2() ?? new object[0])
                {
                    var mp = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { sp.X, sp.Y, sp.Z })).MultiplyTransform(kToModel)).ArrayData;
                    if (anchorsInKit.Any(q => Math.Abs(q[0] - mp[0]) < 1e-7 && Math.Abs(q[1] - mp[1]) < 1e-7 && Math.Abs(q[2] - mp[2]) < 1e-7) && !kxyz.Any(q => Math.Abs(q[0] - mp[0]) < 1e-7 && Math.Abs(q[2] - mp[2]) < 1e-7)) { kpts.Add(sp); kxyz.Add(mp); }
                }
                // the sketch points' selection names in the kit ("PointN@Anchor_Position_Sketch"), found by trying the IDs
                var kNames = new List<string>();
                foreach (var sp in kpts)
                {
                    string found = null;
                    var ids = (int[])sp.GetID();
                    foreach (var cand in ids.Select(i => "Point" + i).Distinct())
                    {
                        kitDoc.ClearSelection2(true);
                        if (!kitDoc.Extension.SelectByID2(cand + "@Anchor_Position_Sketch", "SKETCHPOINT", 0, 0, 0, false, 0, null, 0)) continue;
                        var got = ((SelectionMgr)kitDoc.SelectionManager).GetSelectedObject6(1, -1) as SketchPoint;
                        if (got != null && Math.Abs(got.X - sp.X) < 1e-9 && Math.Abs(got.Y - sp.Y) < 1e-9) { found = cand; break; }
                    }
                    kitDoc.ClearSelection2(true);
                    if (found == null) throw new Exception("no selection name for a kit sketch point (IDs " + string.Join(",", ids) + ")");
                    kNames.Add(found);
                }
                Console.WriteLine("KIT POINTS\t" + string.Join(", ", kNames));
                Console.WriteLine("KIT\t" + kitCfg + "\tanchor points " + string.Join("  ", kxyz.Select(q => "(" + Mm(q[0]) + ", " + Mm(q[1]) + ", " + Mm(q[2]) + ")")));
                if (kxyz.Count != 4 || anchorsInKit.Count != 4) throw new Exception("the kit configuration does not show 4 anchors on 4 sketch points");
                sw.ActivateDoc3(doc.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref ke);
                string staName = Path.GetFileNameWithoutExtension(file);
                var all = ((object[])asm.GetComponents(false) ?? new object[0]).Cast<Component2>().ToList();
                var kitsHere = all.Where(c => Path.GetFileName(c.GetPathName()).Equals(Path.GetFileName(kitPath), StringComparison.OrdinalIgnoreCase)).ToList();
                var plates = all.Where(c => c.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed
                    && Path.GetFileName(c.GetPathName()).Equals(plateFile, StringComparison.OrdinalIgnoreCase)
                    && (plateCfg == "*" || c.ReferencedConfiguration == plateCfg)).ToList();
                Console.WriteLine("PLATES\t" + plates.Count + " x " + plateFile + " <" + plateCfg + ">\tkits already in the assembly " + kitsHere.Count);
                var sd = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
                int placed = 0, failed = 0, skipped = 0;
                foreach (var pl in plates)
                {
                    var T = (MathTransform)pl.Transform2;
                    object info;
                    var bodies = (object[])pl.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0];
                    var holes = new List<Tuple<Face2, double[]>>();   // face, centre (asm)
                    var faces = new List<Face2>();
                    foreach (Body2 b in bodies) foreach (Face2 f in (object[])b.GetFaces() ?? new object[0]) faces.Add(f);
                    Func<double[], double[]> P = q => (double[])((MathPoint)((MathPoint)mu.CreatePoint(q)).MultiplyTransform(T)).ArrayData;
                    Func<double[], double[]> V = q => (double[])((MathVector)((MathVector)mu.CreateVector(q)).MultiplyTransform(T)).ArrayData;
                    foreach (var f in faces)
                    {
                        var su = (Surface)f.GetSurface(); if (!su.IsCylinder()) continue;
                        var cp = (double[])su.CylinderParams; if (Math.Abs(cp[6] - holeR) > 1e-6) continue;
                        var ax = V(new[] { cp[3], cp[4], cp[5] });
                        if (Math.Abs(Math.Abs(ax[0] * away[0] + ax[1] * away[1] + ax[2] * away[2]) - 1) > 1e-6) continue;
                        var bx = (double[])f.GetBox();
                        holes.Add(Tuple.Create(f, P(new[] { (bx[0] + bx[3]) / 2, (bx[1] + bx[4]) / 2, (bx[2] + bx[5]) / 2 })));
                    }
                    // the nut-side face: planar, outward normal = away, the holes pass through it
                    Face2 nutFace = null; double[] nutPt = null;
                    foreach (var f in faces)
                    {
                        var su = (Surface)f.GetSurface(); if (!su.IsPlane()) continue;
                        var pp = (double[])su.PlaneParams;
                        var n = V(new[] { pp[0], pp[1], pp[2] }); double sg = f.FaceInSurfaceSense() ? -1 : 1;
                        n = n.Select(v => v * sg).ToArray();
                        if (Math.Abs(n[0] * away[0] + n[1] * away[1] + n[2] * away[2] - 1) > 1e-6) continue;
                        var p0 = P(new[] { pp[3], pp[4], pp[5] });
                        if (holes.Count == 0) continue;
                        double dmax = holes.Max(h => Math.Abs((h.Item2[0] - p0[0]) * away[0] + (h.Item2[1] - p0[1]) * away[1] + (h.Item2[2] - p0[2]) * away[2]));
                        int touching = 0;
                        foreach (Edge ed in (object[])f.GetEdges() ?? new object[0]) foreach (var h in holes) if (((object[])h.Item1.GetEdges() ?? new object[0]).Contains(ed)) touching++;
                        if (dmax < 0.011 && touching >= 4) { nutFace = f; nutPt = p0; }
                    }
                    string pname = pl.Name2;
                    if (holes.Count != 4 || nutFace == null) { Console.WriteLine("PROBLEM\t" + pname + "\tholes " + holes.Count + "\tnut face " + (nutFace != null)); failed++; continue; }
                    // centre of the hole pattern on the nut face
                    var c0 = new double[3]; foreach (var h in holes) for (int i = 0; i < 3; i++) c0[i] += h.Item2[i] / 4;
                    double off = (c0[0] - nutPt[0]) * away[0] + (c0[1] - nutPt[1]) * away[1] + (c0[2] - nutPt[2]) * away[2];
                    for (int i = 0; i < 3; i++) c0[i] -= off * away[i];
                    // a kit already on this plate?
                    if (kitsHere.Any(k => { var d = (double[])k.Transform2.ArrayData; return Math.Abs(d[9] - c0[0]) < 1e-4 && Math.Abs(d[10] - c0[1]) < 1e-4 && Math.Abs(d[11] - c0[2]) < 1e-4; }))
                    { Console.WriteLine("SKIP\t" + pname + "\ta kit is already there"); skipped++; continue; }
                    // kit axes: Y = away; X one of the horizontal directions so that the 4 kit points land on the 4 holes
                    double[] Y = away; double[] X = null, Z = null;
                    foreach (var xc in new[] { new[] { 1.0, 0, 0 }, new[] { 0, 0, 1.0 }, new[] { -1.0, 0, 0 }, new[] { 0, 0, -1.0 } })
                    {
                        var zc = new[] { xc[1] * Y[2] - xc[2] * Y[1], xc[2] * Y[0] - xc[0] * Y[2], xc[0] * Y[1] - xc[1] * Y[0] };
                        bool all4 = kxyz.All(k => holes.Any(h => Enumerable.Range(0, 3).All(i => Math.Abs(c0[i] + k[0] * xc[i] + k[1] * Y[i] + k[2] * zc[i] - (h.Item2[i] - ((h.Item2[0] - c0[0]) * away[0] + (h.Item2[1] - c0[1]) * away[1] + (h.Item2[2] - c0[2]) * away[2]) * away[i])) < 2e-4)));
                        if (all4) { X = xc; Z = zc; break; }
                    }
                    if (X == null) { Console.WriteLine("PROBLEM\t" + pname + "\tthe kit's 4 anchor points do not fit these 4 holes in any orientation"); failed++; continue; }
                    if (dry) { Console.WriteLine("WOULD PLACE\t" + pname + "\tat (" + Mm(c0[0]) + ", " + Mm(c0[1]) + ", " + Mm(c0[2]) + ")"); placed++; continue; }
                    var kc = asm.AddComponent5(kitPath, (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig, "", false, kitCfg, c0[0], c0[1], c0[2]);
                    if (kc == null) { Console.WriteLine("PROBLEM\t" + pname + "\tcould not add the kit"); failed++; continue; }
                    var arr = new double[] { X[0], X[1], X[2], Y[0], Y[1], Y[2], Z[0], Z[1], Z[2], c0[0], c0[1], c0[2], 1, 0, 0, 0 };
                    kc.Transform2 = (MathTransform)mu.CreateTransform(arr);
                    if (kc.ReferencedConfiguration != kitCfg) kc.ReferencedConfiguration = kitCfg;
                    // mates: plane to nut face, and two diagonal sketch points concentric with their holes
                    int made = 0;
                    doc.ClearSelection2(true);
                    bool s1 = doc.Extension.SelectByID2("Top Plane@" + kc.Name2 + "@" + staName, "PLANE", 0, 0, 0, false, 0, null, 0);
                    bool s2 = ((Entity)nutFace).Select4(true, sd);
                    int er;
                    var m1 = asm.AddMate5((int)swMateType_e.swMateCOINCIDENT, (int)swMateAlign_e.swMateAlignCLOSEST, false, 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er);
                    if (m1 != null) made++; else Console.WriteLine("  MATE FAILED\tplane\t" + er + "\t" + s1 + "/" + s2);
                    var diag = new[] { 0, Enumerable.Range(1, 3).OrderByDescending(j => Math.Pow(kxyz[j][0] - kxyz[0][0], 2) + Math.Pow(kxyz[j][2] - kxyz[0][2], 2)).First() };
                    foreach (int j in diag)
                    {
                        var kw3 = Enumerable.Range(0, 3).Select(i => c0[i] + kxyz[j][0] * X[i] + kxyz[j][1] * Y[i] + kxyz[j][2] * Z[i]).ToArray();
                        var hole = holes.OrderBy(h => Enumerable.Range(0, 3).Sum(i => Math.Pow(h.Item2[i] - kw3[i] - ((h.Item2[0] - kw3[0]) * away[0] + (h.Item2[1] - kw3[1]) * away[1] + (h.Item2[2] - kw3[2]) * away[2]) * away[i], 2))).First();
                        object ent = null;
                        doc.ClearSelection2(true);
                        bool t1 = doc.Extension.SelectByID2(kNames[j] + "@Anchor_Position_Sketch@" + kc.Name2 + "@" + staName, "EXTSKETCHPOINT", 0, 0, 0, false, 0, null, 0);
                        bool t2 = ((Entity)hole.Item1).Select4(true, sd);
                        var m2 = asm.AddMate5((int)swMateType_e.swMateCONCENTRIC, (int)swMateAlign_e.swMateAlignCLOSEST, false, 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er);
                        if (m2 != null) made++; else Console.WriteLine("  MATE FAILED\tpoint " + j + "\t" + er + "\t" + t1 + "/" + t2 + "\t" + kNames[j]);
                    }
                    doc.ClearSelection2(true);
                    doc.ForceRebuild3(false);
                    var d2 = (double[])kc.Transform2.ArrayData;
                    double dev = Enumerable.Range(0, 12).Max(i => Math.Abs(d2[i] - arr[i]) * (i >= 9 ? 1000 : 1));
                    // 0807 (24 Nov): the solver may settle on the half turn about the anchor axis (X and Z reversed, Y and the
                    // origin the same). With a pattern that is the same after that turn, every anchor is where it was planned.
                    bool halfTurn = dev >= 0.01
                        && Enumerable.Range(0, 3).All(i => Math.Abs(d2[i] + arr[i]) < 1e-6 && Math.Abs(d2[3 + i] - arr[3 + i]) < 1e-6 && Math.Abs(d2[6 + i] + arr[6 + i]) < 1e-6 && Math.Abs(d2[9 + i] - arr[9 + i]) * 1000 < 0.01)
                        && kxyz.All(k => kxyz.Any(q => Math.Abs(q[0] + k[0]) < 1e-7 && Math.Abs(q[2] + k[2]) < 1e-7));
                    if (halfTurn) dev = 0;
                    // the kit's anchors on the plate's holes
                    int onHole = 0;
                    foreach (var k in kxyz) { var kw2 = Enumerable.Range(0, 3).Select(i => d2[9 + i] + k[0] * d2[i] + k[1] * d2[3 + i] + k[2] * d2[6 + i]).ToArray(); if (holes.Any(h => Enumerable.Range(0, 3).All(i => Math.Abs(h.Item2[i] - kw2[i] - ((h.Item2[0] - kw2[0]) * away[0] + (h.Item2[1] - kw2[1]) * away[1] + (h.Item2[2] - kw2[2]) * away[2]) * away[i]) < 2e-4))) onHole++; }
                    Console.WriteLine("PLACED\t" + kc.Name2 + " <" + kc.ReferencedConfiguration + ">\ton " + pname + "\tmates " + made + "/3\tmoved by the mates " + dev.ToString("0.###", Inv) + "\tanchors on holes " + onHole + "/4\tat (" + Mm(d2[9]) + ", " + Mm(d2[10]) + ", " + Mm(d2[11]) + ")"
                        + (halfTurn ? "\thalf turn about the anchor axis (same anchor positions)" : "")
                        + (dev >= 0.01 ? "\tplanned axes " + string.Join(" ", arr.Take(9).Select(v => v.ToString("0.###", Inv))) + "\tafter the mates " + string.Join(" ", d2.Take(9).Select(v => v.ToString("0.###", Inv))) : ""));
                    if (made == 3 && dev < 0.01 && onHole == 4) placed++; else failed++;
                }
                sw.CloseDoc(kitDoc.GetTitle());
                doc.ForceRebuild3(false);
                int er2 = Errors(doc, true);
                Console.WriteLine("PLACEKITS\tplaced " + placed + "\tskipped " + skipped + "\tfailed " + failed + "\terrors " + er2);
                if (!dry && placed > 0 && failed == 0 && er2 == 0) { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!ok) rc = 1; }
                else if (!dry) { Console.WriteLine("NOT SAVED"); rc = 1; }
            }
            else if (cmd == "plane")
            {
                // plane <asm> <plane> <offset mm>: make the plane a distance <offset> from its reference (upwards, +Y of the
                // file), check where it ends up, save (rehearsal copies only: setdims's root check covers "plane" too)
                var f = FeatureNamed(doc, a[2]);
                var def = (RefPlaneFeatureData)f.GetDefinition();
                def.AccessSelections(doc, null);
                Console.WriteLine("PLANE\t" + a[2] + "\tconstraint " + def.Constraint[0] + "\tdistance " + Mm(def.AngleOrDistance[0]) + "\treversed " + def.ReversedReferenceDirection[0] + "\tat Y " + PlaneY(f));
                double want = double.Parse(a[3], Inv) / 1000.0;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (attempt == 1) { def = (RefPlaneFeatureData)f.GetDefinition(); def.AccessSelections(doc, null); def.ReversedReferenceDirection[0] = !def.ReversedReferenceDirection[0]; }
                    def.Constraint[0] = (int)swRefPlaneReferenceConstraints_e.swRefPlaneReferenceConstraint_Distance;
                    def.AngleOrDistance[0] = Math.Abs(want);   // 28 Nov (D): a plane below its reference is asked as a negative offset; the flip sets the side
                    bool ok = f.ModifyDefinition(def, doc, null);
                    doc.ForceRebuild3(false);
                    double y = PlaneYv(f);
                    Console.WriteLine("PLANE\t" + a[2] + "\tModifyDefinition " + ok + "\tnow at Y " + Mm(y));
                    if (Math.Abs(y - want) < 1e-6) break;
                    if (attempt == 1) { Console.WriteLine("PROBLEM\tplane not at +" + a[3]); rc = 1; }
                }
                Console.WriteLine("WHATSWRONG\t" + Errors(doc, true) + " errors");
                if (rc == 0) { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); if (!ok) rc = 1; }
            }
            else if (cmd == "addcfg")
            {
                // addcfg <part> <base config> <new config>: a derived configuration of the base (it keeps everything of
                // the base until a value is set in it); shows the parent chain
                var cm = doc.ConfigurationManager;
                var baseCfg = (Configuration)doc.GetConfigurationByName(cfgArg);
                if (baseCfg == null) throw new Exception("no configuration " + cfgArg);
                var par = baseCfg.GetParent() as Configuration;
                Console.WriteLine("BASE\t" + cfgArg + "\tparent " + (par == null ? "-" : par.Name) + "\tderived " + baseCfg.IsDerived());
                doc.ShowConfiguration2(cfgArg);
                var nc = cm.AddConfiguration2(a[3], "grout +10 (rehearsal)", "", (int)swConfigurationOptions2_e.swConfigOption_DontActivate, cfgArg, "", false);
                Console.WriteLine("ADDED\t" + (nc == null ? "FAILED" : nc.Name + "\tparent " + ((Configuration)nc.GetParent()).Name));
                if (nc == null) rc = 1;
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); }
            }
            else if (cmd == "wzdlen")
            {
                // wzdlen <part> <hole wizard feature> [<new slot length mm>] (weekend run 28 Nov, APEX-A95): reads a Hole Wizard
                // feature's type, diameter and Length (a slot's length); with a value, sets Length in every configuration, rebuilds,
                // checks every configuration and saves only with 0 rebuild errors.
                var f = FeatureNamed(doc, a[2]);
                if (f == null) throw new Exception("no feature " + a[2]);
                var wd = (WizardHoleFeatureData2)f.GetDefinition();
                Console.WriteLine("WIZARD\t" + a[2] + "\ttype " + wd.Type + "\tthru dia " + Mm(wd.ThruHoleDiameter) + "\tdia " + Mm(wd.Diameter) + "\tlength " + Mm(wd.Length));
                if (a.Length > 3)
                {
                    double v = double.Parse(a[3], Inv) / 1000.0;
                    wd.AccessSelections(doc, null);
                    wd.Length = v;
                    bool ok = f.ModifyDefinition(wd, doc, null);
                    doc.ForceRebuild3(false);
                    var wd2 = (WizardHoleFeatureData2)f.GetDefinition();
                    Console.WriteLine("SET\t" + a[2] + "\tlength " + Mm(wd2.Length) + "\tmodify " + ok);
                    int bad = 0;
                    foreach (string c in (string[])doc.GetConfigurationNames()) { doc.ShowConfiguration2(c); doc.ForceRebuild3(false); int er = Errors(doc, false); if (er != 0) bad++; Console.WriteLine("CONFIG\t" + c + "\terrors " + er); }
                    if (!ok || Math.Abs(wd2.Length - v) > 1e-7 || bad > 0) { rc = 1; Console.WriteLine("NOT SAVED\tproblems above"); }
                    else { bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + e); }
                }
            }
            else if (cmd == "addfixed")
            {
                // addfixed <asm> <part> <part config> <r11 .. r33> <x y z mm>, or addfixed <asm> <list.tsv> (weekend run 28 Nov):
                // parts added and placed by the given transform (rows = the part's axes in the assembly, SOLIDWORKS's own
                // layout), each fixed, no mates. The list has one line per component: part path, configuration, 9 numbers,
                // 3 numbers (tab-separated). Saves once, only if every component landed where asked (0.001 mm) in its config.
                // List directives: "#show<TAB><config>" makes that configuration active first (the parts go in there);
                // "#suppress-in<TAB><config>[,<config>]" suppresses every added part in those configurations afterwards.
                var jobs = new List<string[]>();
                string showCfg = null; var supIn = new List<string>();
                if (a[2].EndsWith(".tsv", StringComparison.OrdinalIgnoreCase))
                    foreach (var ln in File.ReadAllLines(a[2]))
                    {
                        var f = ln.Split('	');
                        if (ln.StartsWith("#show	")) showCfg = f[1].Trim();
                        else if (ln.StartsWith("#suppress-in	")) supIn.AddRange(f[1].Split(',').Select(x => x.Trim()).Where(x => x != ""));
                        else if (f.Length >= 4 && !ln.StartsWith("#")) jobs.Add(new[] { f[0], f[1], f[2], f[3] });
                    }
                else jobs.Add(new[] { a[2], a[3], a[4], a[5] });
                if (showCfg != null) { doc.ShowConfiguration2(showCfg); if (((Configuration)doc.GetActiveConfiguration()).Name != showCfg) throw new Exception("no configuration " + showCfg); }
                string activeCfg = ((Configuration)doc.GetActiveConfiguration()).Name;
                Console.WriteLine("ACTIVE	" + activeCfg);
                var added = new List<string>();
                var asm = (AssemblyDoc)doc;
                var mu = (MathUtility)sw.GetMathUtility();
                int bad = 0, n = 0;
                var opened = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var j in jobs)
                {
                    var rot = j[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, Inv)).ToArray();
                    var at = j[3].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, Inv) / 1000.0).ToArray();
                    if (rot.Length != 9 || at.Length != 3) throw new Exception("need 9 rotation numbers and 3 coordinates: " + string.Join(" | ", j));
                    string part = Path.GetFullPath(j[0]);
                    if (!File.Exists(part)) throw new Exception("no part " + part);
                    int pe = 0, pw = 0;
                    if (opened.Add(part + "|" + j[1]))
                    {
                        int pty = part.EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase) ? (int)swDocumentTypes_e.swDocASSEMBLY : (int)swDocumentTypes_e.swDocPART;   // A240: kits too
                        var pd = sw.OpenDoc6(part, pty, (int)swOpenDocOptions_e.swOpenDocOptions_Silent | (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly, j[1], ref pe, ref pw);
                        if (pd == null) throw new Exception("could not open " + part + " (" + pe + ")");
                        sw.ActivateDoc3(doc.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref pe);
                    }
                    var nc = asm.AddComponent5(part, (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig, "", false, j[1], at[0], at[1], at[2]);
                    if (nc == null) throw new Exception("could not add " + part);
                    // 28 Nov, P:\ 08A11-STA-01: with the part already loaded by the assembly in another configuration, the new
                    // component took that one (washer -6, nut M24); set the asked configuration explicitly.
                    if (nc.ReferencedConfiguration != j[1]) nc.ReferencedConfiguration = j[1];
                    nc.Transform2 = (MathTransform)mu.CreateTransform(rot.Concat(at).Concat(new double[] { 1, 0, 0, 0 }).ToArray());
                    doc.ClearSelection2(true);
                    nc.Select4(false, null, false);
                    asm.FixComponent();
                    doc.ClearSelection2(true);
                    var tt = (double[])((MathTransform)nc.Transform2).ArrayData;
                    double dev = 0; for (int k = 0; k < 9; k++) dev = Math.Max(dev, Math.Abs(tt[k] - rot[k])); for (int k = 0; k < 3; k++) dev = Math.Max(dev, Math.Abs(tt[9 + k] - at[k]) * 1000);
                    bool okc = nc.ReferencedConfiguration == j[1] && dev < 0.001 && nc.IsFixed();
                    added.Add(nc.Name2);
                    if (!okc) bad++;
                    n++;
                    Console.WriteLine((okc ? "ADDED	" : "PROBLEM	") + nc.Name2 + "	" + nc.ReferencedConfiguration + "	fixed " + nc.IsFixed() + "	at " +
                        string.Join(" ", tt.Take(9).Select(v => Math.Round(v, 5).ToString(Inv))) + " | " + string.Join(" ", tt.Skip(9).Take(3).Select(v => Math.Round(v * 1000, 3).ToString(Inv))));
                }
                foreach (var sc in supIn)
                {
                    doc.ShowConfiguration2(sc);
                    if (((Configuration)doc.GetActiveConfiguration()).Name != sc) throw new Exception("no configuration " + sc);
                    int sup = 0;
                    foreach (var nm in added) { var k = (Component2)asm.GetComponentByName(nm); if (k != null && k.SetSuppression2((int)swComponentSuppressionState_e.swComponentSuppressed) == (int)swSuppressionError_e.swSuppressionChangeOk) sup++; }
                    Console.WriteLine("SUPPRESSED	" + sc + "	" + sup + " of " + added.Count);
                    if (sup != added.Count) bad++;
                }
                if (supIn.Count > 0) doc.ShowConfiguration2(activeCfg);
                doc.ForceRebuild3(false);
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	" + n + " added	" + bad + " problems	errors " + errs);
                if (bad > 0 || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "endcaps")
            {
                // endcaps <part> (read-only, APEX-A136, 28 Nov): every End Cap feature with, per configuration, whether it is on
                // and its thickness (from the feature's dimensions, read for every configuration without switching), plus the
                // active configuration's thickness from the feature data as a cross-check.
                var names = (string[])doc.GetConfigurationNames();
                int n = 0;
                for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                {
                    var subs = new List<Feature> { f };
                    for (var sf = (Feature)f.GetFirstSubFeature(); sf != null; sf = (Feature)sf.GetNextSubFeature()) subs.Add(sf);
                    foreach (var g in subs)
                    {
                        if (g.GetTypeName2() != "EndCap") continue;
                        n++;
                        string act = S(() => Mm(((EndCapFeatureData)g.GetDefinition()).Thickness));
                        var sup = g.IsSuppressed2((int)swInConfigurationOpts_e.swSpecifyConfiguration, names) as bool[];
                        var dims = new List<Dimension>();
                        for (var dd = g.GetFirstDisplayDimension() as DisplayDimension; dd != null; dd = g.GetNextDisplayDimension(dd) as DisplayDimension) dims.Add(dd.GetDimension2(0));
                        for (int i = 0; i < names.Length; i++)
                        {
                            var vals = dims.Select(d => d.FullName.Split('@')[0] + "=" + S(() => Mm(((double[])d.GetSystemValue3((int)swInConfigurationOpts_e.swSpecifyConfiguration, new[] { names[i] }))[0])));
                            Console.WriteLine("ENDCAP	" + Path.GetFileName(file) + "	" + names[i] + "	" + g.Name + "	" + (sup != null && i < sup.Length && sup[i] ? "off" : "on") + "	" + string.Join(" ", vals) + "	active-config thickness " + act);
                        }
                    }
                }
                Console.WriteLine("COUNT	" + n + " end cap features	" + names.Length + " configurations");
            }
            else if (cmd == "matesup")
            {
                // matesup <asm> <mate=on|off> [<mate=on|off> ...] (B redo, 28 Nov): suppress or unsuppress mates by name, rebuild,
                // save only with 0 errors.
                foreach (var arg in a.Skip(2))
                {
                    var kv = arg.Split('='); if (kv.Length != 2) throw new Exception("need mate=on|off: " + arg);
                    Feature mf = null;
                    for (var f = (Feature)doc.FirstFeature(); f != null && mf == null; f = (Feature)f.GetNextFeature())
                        if (f.GetTypeName2() == "MateGroup")
                            for (var m = (Feature)f.GetFirstSubFeature(); m != null; m = (Feature)m.GetNextSubFeature()) if (m.Name == kv[0]) { mf = m; break; }
                    if (mf == null) throw new Exception("no mate " + kv[0]);
                    // mate=on@<config> (A237, 29 Nov): only in that configuration
                    string onlyCfg = kv[1].Contains("@") ? kv[1].Substring(kv[1].IndexOf('@') + 1) : null;
                    if (onlyCfg != null) { kv[1] = kv[1].Substring(0, kv[1].IndexOf('@')); doc.ShowConfiguration2(onlyCfg); if (((Configuration)doc.GetActiveConfiguration()).Name != onlyCfg) throw new Exception("no configuration " + onlyCfg); }
                    bool ok = mf.SetSuppression2(kv[1] == "off" ? (int)swFeatureSuppressionAction_e.swSuppressFeature : (int)swFeatureSuppressionAction_e.swUnSuppressFeature, onlyCfg != null ? (int)swInConfigurationOpts_e.swSpecifyConfiguration : (int)swInConfigurationOpts_e.swAllConfiguration, onlyCfg != null ? new[] { onlyCfg } : null);
                    Console.WriteLine("MATE	" + kv[0] + "	" + (kv[1] == "off" ? "suppressed" : "on") + "	" + ok + "	now suppressed " + mf.IsSuppressed());
                }
                doc.ForceRebuild3(false);
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	errors " + errs);
                if (errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "skpt")
            {
                // skpt <part> <sketch> "<x y mm>" "<new x y mm>" [...pairs] (A136, 28 Nov): move undimensioned sketch points (circle
                // centres) found at the old sketch coordinates (0.01 mm) to the new ones, keeping the same sketch entities (so
                // faces keep their ids). Rebuilds; saves only if every point moved and there are 0 errors.
                var sk = FeatureNamed(doc, a[2]);
                if (sk == null) throw new Exception("no sketch " + a[2]);
                var ske = (Sketch)sk.GetSpecificFeature2();
                doc.ClearSelection2(true);
                sk.Select2(false, 0);
                doc.EditSketch();
                int moved = 0, want = 0;
                for (int i = 3; i + 1 < a.Length; i += 2)
                {
                    want++;
                    var o = a[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, Inv) / 1000).ToArray();
                    var n = a[i + 1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, Inv) / 1000).ToArray();
                    SketchPoint hit = null;
                    foreach (SketchPoint pt in (object[])ske.GetSketchPoints2() ?? new object[0])
                        if (Math.Abs(pt.X - o[0]) < 1e-5 && Math.Abs(pt.Y - o[1]) < 1e-5) { hit = pt; break; }
                    if (hit == null) { Console.WriteLine("PROBLEM	no point at " + a[i]); continue; }
                    bool ok = hit.SetCoords(n[0], n[1], 0);
                    Console.WriteLine("POINT	" + a[i] + " -> " + a[i + 1] + "	" + ok + "	now " + Math.Round(hit.X * 1000, 3).ToString(Inv) + " " + Math.Round(hit.Y * 1000, 3).ToString(Inv));
                    if (ok && Math.Abs(hit.X - n[0]) < 1e-6 && Math.Abs(hit.Y - n[1]) < 1e-6) moved++;
                }
                doc.SketchManager.InsertSketch(true);
                doc.ForceRebuild3(false);
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	" + moved + " of " + want + " moved	errors " + errs);
                if (moved != want || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "setmat")
            {
                // setmat <part> <database> <material> (A136, 28 Nov): the part's material in every configuration ("" config).
                ((PartDoc)doc).SetMaterialPropertyName2("", a[2], a[3]);
                doc.ForceRebuild3(false);
                foreach (var cn in (string[])doc.GetConfigurationNames())
                {
                    string db; string mn = ((PartDoc)doc).GetMaterialPropertyName2(cn, out db);
                    Console.WriteLine("MATERIAL	" + cn + "	" + mn + "	(" + db + ")");
                    if (mn != a[3]) rc = 1;
                }
                int errs = Errors(doc, true);
                if (rc != 0 || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "movelist")
            {
                // movelist <asm> <list.tsv> (A136, 28 Nov): fixed top-level components moved by (dx dy dz mm, the assembly's axes),
                // one "name<TAB>dx dy dz" per line, in every configuration where the component is present and fixed. Saves only
                // if every move landed exactly (0.001 mm) and the rebuild has 0 errors.
                var asm = (AssemblyDoc)doc;
                var mu = (MathUtility)sw.GetMathUtility();
                var jobs = File.ReadAllLines(a[2]).Where(l => l.Trim() != "" && !l.StartsWith("#")).Select(l => l.Split('	')).ToList();
                var cfgNames = (string[])doc.GetConfigurationNames();
                string first = ((Configuration)doc.GetActiveConfiguration()).Name;
                int bad = 0, done = 0;
                foreach (var cn in cfgNames)
                {
                    doc.ShowConfiguration2(cn);
                    int here = 0;
                    // top-level components only, by name: GetComponentByName can return a same-named component inside a
                    // sub-assembly (28 Nov: FAST-HEX-8.8-HDG-1 is also inside every roof-sleeve kit)
                    var topLevel = new Dictionary<string, Component2>();
                    foreach (Component2 c0 in (object[])((Component2)((Configuration)doc.GetActiveConfiguration()).GetRootComponent3(true)).GetChildren() ?? new object[0]) topLevel[c0.Name2] = c0;
                    foreach (var j in jobs)
                    {
                        Component2 k; topLevel.TryGetValue(j[0], out k);
                        if (k == null || k.GetSuppression2() == (int)swComponentSuppressionState_e.swComponentSuppressed) continue;
                        // a component with no mates that was left floating (28 Nov: some of E's fasteners were not fixed by
                        // addfixed) is moved and then fixed; one with mates is refused
                        if (!k.IsFixed()) { Console.WriteLine("PROBLEM	" + cn + "	" + j[0] + " is not fixed"); bad++; continue; }
                        var dv = j[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, Inv) / 1000).ToArray();
                        var t = (double[])((MathTransform)k.Transform2).ArrayData;
                        var nt = (double[])t.Clone(); nt[9] += dv[0]; nt[10] += dv[1]; nt[11] += dv[2];
                        k.Transform2 = (MathTransform)mu.CreateTransform(nt);
                        var t2 = (double[])((MathTransform)k.Transform2).ArrayData;
                        double dev = 0; for (int i = 0; i < 3; i++) dev = Math.Max(dev, Math.Abs(t2[9 + i] - nt[9 + i]) * 1000);
                        if (dev > 0.001) { bad++; Console.WriteLine("PROBLEM	" + cn + "	" + j[0] + " off " + dev); } else { here++; done++; }
                    }
                    doc.ForceRebuild3(false);
                    Console.WriteLine("CFG	" + cn + "	" + here + " moved");
                }
                doc.ShowConfiguration2(first);
                doc.ForceRebuild3(false);
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	" + done + " moves	" + bad + " problems	errors " + errs);
                if (bad > 0 || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "compsup")
            {
                // compsup <asm> <config> <component> on|off (A33, 28 Nov): suppress (off) or resolve (on) one top-level component in
                // that configuration only. Only that configuration is ever shown (showing another one rebuilds it, and in
                // 08A07-SFA-1X V2 that half-turned two under-constrained floor plates); check the others with Document Manager.
                // Saves only if the component ends in the asked state and the rebuild has 0 errors.
                var asm = (AssemblyDoc)doc;
                doc.ShowConfiguration2(cfgArg);
                if (((Configuration)doc.GetActiveConfiguration()).Name != cfgArg) throw new Exception("no configuration " + cfgArg);
                var comp = (Component2)asm.GetComponentByName(a[3]);
                if (comp == null) throw new Exception("no component " + a[3]);
                int b0 = comp.GetSuppression2();
                var mu0 = (MathUtility)sw.GetMathUtility();
                var snap = ((object[])asm.GetComponents(true) ?? new object[0]).Cast<Component2>()
                    .Where(k => k.Name2 != a[3] && k.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed)
                    .ToDictionary(k => k.Name2, k => (double[])((MathTransform)k.Transform2).ArrayData);
                int r2 = comp.SetSuppression2(a[4] == "off" ? (int)swComponentSuppressionState_e.swComponentSuppressed : (int)swComponentSuppressionState_e.swComponentFullyResolved);
                doc.EditRebuild3();   // not a forced rebuild: that re-solved and half-turned two loose floor plates (A33, 28 Nov)
                // a component the re-solve moved (28 Nov: two loose floor plates half-turned) is put back where it was
                // "turned-ok" (6th argument): the moves are reported but accepted (A33: two square-symmetric floor plates half-turn,
                // with their world geometry unchanged, checked from STEP)
                bool turnedOk = a.Length > 5 && a[5] == "turned-ok";
                for (int pass = turnedOk ? 1 : 0; pass < 2; pass++)
                {
                    int back = 0, still = 0;
                    foreach (var kv in snap)
                    {
                        var k = (Component2)asm.GetComponentByName(kv.Key); if (k == null) continue;
                        var t = (double[])((MathTransform)k.Transform2).ArrayData;
                        double dev = 0; for (int i = 0; i < 12; i++) dev = Math.Max(dev, Math.Abs(t[i] - kv.Value[i]) * (i >= 9 ? 1000 : 1));
                        if (dev < 1e-4) continue;
                        if (pass == 0) { k.Transform2 = (MathTransform)mu0.CreateTransform(kv.Value); back++; Console.WriteLine("PUT BACK	" + kv.Key + "	(moved " + Math.Round(dev, 4) + ")"); }
                        else if (turnedOk) Console.WriteLine("MOVED (accepted)	" + kv.Key + "	" + string.Join(" ", t.Take(9).Select(v => Math.Round(v, 3).ToString(Inv))) + " | " + string.Join(" ", t.Skip(9).Take(3).Select(v => Math.Round(v * 1000, 3).ToString(Inv))));
                        else { still++; Console.WriteLine("PROBLEM	" + kv.Key + " still moved after putting back (" + Math.Round(dev, 4) + ")"); }
                    }
                    if (pass == 0 && back > 0) doc.EditRebuild3();
                    if (pass == 1 && still > 0) rc = 1;
                    if (pass == 0 && back == 0) break;
                }
                int b1 = ((Component2)asm.GetComponentByName(a[3])).GetSuppression2();
                int errs = Errors(doc, true);
                Console.WriteLine("COMPONENT	" + cfgArg + "	" + a[3] + "	" + b0 + " -> " + b1 + " (0 suppressed, 2 resolved)	result " + r2 + "	errors " + errs);
                bool good = a[4] == "off" ? b1 == 0 : b1 != 0;
                if (!good || errs > 0 || rc != 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "todist")
            {
                // todist <asm> <mate> <mm> <component> "<x y z mm>" (weekend B redo, 28 Nov, Desk A30): a coincident mate between
                // two parallel faces is suppressed and replaced by a distance mate of <mm> between the same two faces, with the
                // flip that leaves <component> at the asked origin (its place before the change, in this assembly's axes).
                // Saves only if the component lands there (0.001 mm), its rotation is unchanged and the rebuild has 0 errors.
                var asm = (AssemblyDoc)doc;
                asm.ResolveAllLightWeightComponents(false);
                double dist = double.Parse(a[3], Inv) / 1000.0;
                var want = a[5].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, Inv) / 1000.0).ToArray();
                Feature mf = null;
                for (var f = (Feature)doc.FirstFeature(); f != null && mf == null; f = (Feature)f.GetNextFeature())
                    if (f.GetTypeName2() == "MateGroup")
                        for (var m = (Feature)f.GetFirstSubFeature(); m != null; m = (Feature)m.GetNextSubFeature()) if (m.Name == a[2]) { mf = m; break; }
                if (mf == null) throw new Exception("no mate " + a[2]);
                var mate = (Mate2)mf.GetSpecificFeature2();
                if (mate.Type != (int)swMateType_e.swMateCOINCIDENT || mate.GetMateEntityCount() != 2) throw new Exception(a[2] + " is not a two-entity coincident mate");
                var e0 = (Entity)mate.MateEntity(0).Reference; var e1 = (Entity)mate.MateEntity(1).Reference;
                var comp = (Component2)asm.GetComponentByName(a[4]);
                if (comp == null) throw new Exception("no component " + a[4]);
                var r0 = (double[])((MathTransform)comp.Transform2).ArrayData;
                doc.ClearSelection2(true);
                mf.Select2(false, 0);
                doc.EditSuppress2();
                doc.ClearSelection2(true);
                var mu = (MathUtility)sw.GetMathUtility();
                bool done = false;
                var nt = (double[])r0.Clone(); nt[9] = want[0]; nt[10] = want[1]; nt[11] = want[2];
                comp.Transform2 = (MathTransform)mu.CreateTransform(nt);
                doc.ClearSelection2(true);
                var sd = (SelectData)((SelectionMgr)doc.SelectionManager).CreateSelectData();
                e0.Select4(false, sd); e1.Select4(true, sd);
                int err;
                var nm = asm.AddMate5((int)swMateType_e.swMateDISTANCE, (int)swMateAlign_e.swMateAlignALIGNED, false, dist, dist, dist, 0, 0, 0, 0, 0, false, false, 0, out err);
                doc.ClearSelection2(true);
                if (nm == null) throw new Exception("distance mate not made (" + err + ")");
                var nmate = (Mate2)((Feature)nm).GetSpecificFeature2();
                for (int tryNo = 0; tryNo < 2 && !done; tryNo++)
                {
                    if (tryNo == 1) { nmate.Flipped = !nmate.Flipped; }
                    doc.ForceRebuild3(false);
                    var t = (double[])((MathTransform)comp.Transform2).ArrayData;
                    double dev = 0; for (int i = 0; i < 3; i++) dev = Math.Max(dev, Math.Abs(t[9 + i] - want[i]) * 1000); for (int i = 0; i < 9; i++) dev = Math.Max(dev, Math.Abs(t[i] - r0[i]));
                    Console.WriteLine("TRY	flipped " + nmate.Flipped + "	mate " + ((Feature)nm).Name + "	" + a[4] + " at " + string.Join(" ", t.Skip(9).Take(3).Select(v => Math.Round(v * 1000, 3).ToString(Inv))) + "	off " + Math.Round(dev, 4).ToString(Inv));
                    if (dev < 0.001) { done = true; Console.WriteLine("DISTANCE	" + ((Feature)nm).Name + "	" + a[3] + " mm	replaces " + a[2] + " (suppressed)"); }
                    else if (tryNo == 0) { comp.Transform2 = (MathTransform)mu.CreateTransform(nt); }
                }
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	" + (done ? "1 replaced" : "0 replaced") + "	errors " + errs);
                if (!done || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "movecomp")
            {
                // movecomp <asm> <cfg[,cfg...]> <top-level component> "<dx dy dz mm>" [dry] (weekend B redo, 28 Nov, Desk A30):
                // a fixed component moved by (dx,dy,dz) in the parent's axes in the listed configurations only. Prints the
                // component's position in every configuration before and after; saves only if the listed ones moved by
                // exactly that, every other configuration is unchanged, the component is fixed, and the rebuild has 0 errors.
                var asm = (AssemblyDoc)doc;
                var cfgs = a[2].Split(',').Select(x => x.Trim()).Where(x => x != "").ToList();
                var dv = a[4].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, Inv) / 1000.0).ToArray();
                if (dv.Length != 3) throw new Exception("need dx dy dz");
                bool dry = a.Length > 5 && a[5] == "dry";
                var all = ((string[])doc.GetConfigurationNames()).ToList();
                foreach (var c in cfgs) if (!all.Contains(c)) throw new Exception("no configuration " + c);
                Func<string, double[]> pos = c =>
                {
                    doc.ShowConfiguration2(c);
                    var k = (Component2)asm.GetComponentByName(a[3]);
                    if (k == null) return null;
                    return (double[])((MathTransform)k.Transform2).ArrayData;
                };
                var before = all.ToDictionary(c => c, c => pos(c));
                if (before.Values.All(v => v == null)) throw new Exception("no component " + a[3]);
                var mu = (MathUtility)sw.GetMathUtility();
                foreach (var c in cfgs)
                {
                    doc.ShowConfiguration2(c);
                    var k = (Component2)asm.GetComponentByName(a[3]);
                    if (k == null) throw new Exception("no component " + a[3] + " in " + c);
                    Console.WriteLine("FIXED	" + c + "	" + k.IsFixed());
                    if (dry) continue;
                    var t = (double[])((MathTransform)k.Transform2).ArrayData;
                    var nt = (double[])t.Clone(); nt[9] += dv[0]; nt[10] += dv[1]; nt[11] += dv[2];
                    k.Transform2 = (MathTransform)mu.CreateTransform(nt);
                    doc.ForceRebuild3(false);
                }
                var after = all.ToDictionary(c => c, c => pos(c));
                int bad = 0;
                foreach (var c in all)
                {
                    var b = before[c]; var f = after[c];
                    if (b == null || f == null) { Console.WriteLine("CFG	" + c + "	(component not in this configuration)"); continue; }
                    double[] want = { b[9], b[10], b[11] };
                    if (cfgs.Contains(c) && !dry) { want[0] += dv[0]; want[1] += dv[1]; want[2] += dv[2]; }
                    double dev = 0; for (int i = 0; i < 3; i++) dev = Math.Max(dev, Math.Abs(f[9 + i] - want[i]) * 1000);
                    for (int i = 0; i < 9; i++) dev = Math.Max(dev, Math.Abs(f[i] - b[i]));
                    if (dev > 0.001) bad++;
                    Console.WriteLine((dev > 0.001 ? "PROBLEM	" : "CFG	") + c + "	" + (cfgs.Contains(c) ? "listed" : "other") + "	at " +
                        string.Join(" ", f.Skip(9).Take(3).Select(v => Math.Round(v * 1000, 3).ToString(Inv))) + "	was " + string.Join(" ", b.Skip(9).Take(3).Select(v => Math.Round(v * 1000, 3).ToString(Inv))));
                }
                doc.ShowConfiguration2(cfgs[0]);
                doc.ForceRebuild3(false);
                int errs = Errors(doc, true);
                Console.WriteLine("COUNT	" + cfgs.Count + " configurations	" + bad + " problems	errors " + errs);
                if (dry) Console.WriteLine("DRY	nothing saved");
                else if (bad > 0 || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED	problems above"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED	" + file : "SAVE FAILED	" + e); }
            }
            else if (cmd == "setcomp")
            {
                // setcomp <asm> <asm config> <component name> <new referenced config>
                doc.ShowConfiguration2(cfgArg);
                if (((Configuration)doc.GetActiveConfiguration()).Name != cfgArg) throw new Exception("no configuration " + cfgArg);
                var comp = (Component2)((AssemblyDoc)doc).GetComponentByName(a[3]);
                if (comp == null) throw new Exception("no component " + a[3]);
                string old = comp.ReferencedConfiguration;
                comp.ReferencedConfiguration = a[4];
                doc.ForceRebuild3(false);
                Console.WriteLine("COMPONENT\t" + a[3] + "\t" + old + " -> " + comp.ReferencedConfiguration + "\terrors " + Errors(doc, true));
                if (comp.ReferencedConfiguration != a[4]) { rc = 1; Console.WriteLine("PROBLEM\tnot changed"); }
                else { bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w); Console.WriteLine(ok ? "SAVED\t" + file : "SAVE FAILED\t" + e); }
            }
            else throw new Exception("unknown command " + cmd);
        }
        catch (Exception ex) { Console.WriteLine("FAILED\t" + ex.Message); Console.Error.WriteLine(ex.StackTrace); rc = 3; }
        finally { sw.CloseDoc(doc.GetTitle()); }
        Console.WriteLine("DONE\texit " + rc + "\t" + (int)(DateTime.Now - t0).TotalSeconds + " s");
        return rc;
    }
}
