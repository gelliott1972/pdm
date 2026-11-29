// SwIdTest: part and instance ID survival test (APEX-A184, docs\research\part-identity-scope.md "Survival test"; Dev 29 Nov).
// Sandbox only: works on files under C:\PDM-work\idtest\ (refuses anything else, so never P:\ or the vault).
//   SwIdTest dump <top.SLDASM> <out.tsv>       read-only: every instance's ID chain and every body
//   SwIdTest run <top.SLDASM> <outDir> [--plan <plan.txt>]
//       From the top, in order, each step with a dump before and after (raw dumps step-NN-*.tsv) and one line in
//       survival.tsv: rename a component's file; Pack and Go to a new folder (the rest runs on that copy); Replace
//       Components (same file, another configuration; another file); change a component pattern's count (the mirror's
//       instances are read too); move a component into another subassembly; a dimension edit and rebuild on a multi-body
//       part; a configuration switch on that part; delete and re-insert a component. A step that can't run says why.
//       What each step works on is picked from the model, or named in --plan (lines "key = value": rename, config-swap,
//       replace, pattern, move, move-into, multibody, dimension, delete).
// Per instance: the GetID chain from the top (id/id/id), name path, file, configuration, rounded transform. Per body (per
// part file and configuration): order, name, count, centroid in the component's axes (0.1 mm).
// Instances are matched before/after by file + configuration + transform where names change (a renamed file renames its
// components); the table says how many kept their ID chain, changed it, went or came, and whether each part's body list
// (names in order, count) and centroids stayed.
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwIdTest.exe SwIdTest.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwIdTest
{
    const string Root = @"C:\PDM-work\idtest\";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static ISldWorks sw;
    static Dictionary<string, string> plan = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static List<string> table = new List<string> { "step\tinstances before\tafter\tmatched\tsame ID chain\tID chain changed\tgone\tnew\tparts with bodies\tbody list same\tbody list changed\tcentroids changed\tnote" };

    class Inst { public string Chain, NamePath, File, Config, Xf; public bool Suppressed; }
    class Dump { public List<Inst> Insts = new List<Inst>(); public Dictionary<string, List<string>> Bodies = new Dictionary<string, List<string>>(); }

    static string R(double v, double unit) { return (Math.Round(v / unit) * unit).ToString(unit >= 1e-4 ? "0.####" : "0.######", Inv); }

    static ModelDoc2 Open(string file)
    {
        int e = 0, w = 0;
        int type = file.EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase) ? (int)swDocumentTypes_e.swDocASSEMBLY : (int)swDocumentTypes_e.swDocPART;
        var doc = sw.OpenDoc6(file, type, (int)swOpenDocOptions_e.swOpenDocOptions_Silent | (int)swOpenDocOptions_e.swOpenDocOptions_OverrideDefaultLoadLightweight, "", ref e, ref w);
        if (doc == null) throw new Exception("could not open " + file + ", error " + e);
        if (!string.Equals(doc.GetPathName(), file, StringComparison.OrdinalIgnoreCase)) throw new Exception("SOLIDWORKS gave " + doc.GetPathName() + " for " + file);
        ((AssemblyDoc)doc).ResolveAllLightWeightComponents(false);
        doc.ForceRebuild3(false);
        return doc;
    }

    static List<Component2> All(ModelDoc2 top)
    {
        var root = (Component2)((Configuration)top.GetActiveConfiguration()).GetRootComponent3(true);
        var r = new List<Component2>();
        Action<Component2> walk = null;
        walk = c => { foreach (Component2 k in (object[])c.GetChildren() ?? new object[0]) { r.Add(k); walk(k); } };
        walk(root);
        return r;
    }

    static string Chain(Component2 c)
    {
        var ids = new List<string>();
        for (var k = c; k != null; k = k.GetParent() as Component2) ids.Insert(0, k.GetID().ToString(Inv));
        return string.Join("/", ids);
    }

    static string NamePath(Component2 c)
    {
        var n = new List<string>();
        for (var k = c; k != null; k = k.GetParent() as Component2) n.Insert(0, k.Name2.Contains("/") ? k.Name2.Substring(k.Name2.LastIndexOf('/') + 1) : k.Name2);
        return string.Join("/", n);
    }

    static string Xf(Component2 c)
    {
        var t = c.Transform2; if (t == null) return "";
        var d = (double[])t.ArrayData;
        return string.Join(" ", d.Take(9).Select(v => R(v, 1e-4))) + " | " + string.Join(" ", d.Skip(9).Take(3).Select(v => R(v, 1e-4)));
    }

    static List<string> BodiesOf(Component2 c)
    {
        object info;
        var bs = (object[])c.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0];
        var r = new List<string>();
        int i = 0;
        foreach (Body2 b in bs)
        {
            i++;
            var mp = b.GetMassProperties(1) as double[];
            string cen = mp == null ? "?" : string.Join(" ", mp.Take(3).Select(v => R(v * 1000, 0.1)));
            r.Add(i + "\t" + b.Name + "\t" + cen);
        }
        return r;
    }

    static Dump Take(ModelDoc2 top, string outFile)
    {
        var d = new Dump();
        var lines = new List<string> { "INST\tchain\tname path\tfile\tconfiguration\tsuppressed\ttransform" };
        foreach (var c in All(top))
        {
            bool sup = c.GetSuppression2() == (int)swComponentSuppressionState_e.swComponentSuppressed;
            var i = new Inst { Chain = Chain(c), NamePath = NamePath(c), File = Path.GetFileName(c.GetPathName() ?? ""), Config = c.ReferencedConfiguration, Xf = Xf(c), Suppressed = sup };
            d.Insts.Add(i);
            lines.Add("INST\t" + i.Chain + "\t" + i.NamePath + "\t" + i.File + "\t" + i.Config + "\t" + (sup ? "yes" : "no") + "\t" + i.Xf);
            if (!sup && i.File.EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase))
            {
                string key = i.File.ToUpperInvariant() + "|" + i.Config;
                if (!d.Bodies.ContainsKey(key)) d.Bodies[key] = BodiesOf(c);
            }
        }
        foreach (var kv in d.Bodies.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            lines.Add("BODIES\t" + kv.Key + "\t" + kv.Value.Count);
            foreach (var b in kv.Value) lines.Add("BODY\t" + kv.Key + "\t" + b);
        }
        if (outFile != null) File.WriteAllLines(outFile, lines);
        Console.WriteLine("DUMP\t" + d.Insts.Count + " instances, " + d.Bodies.Count + " part configurations" + (outFile != null ? "\t" + outFile : ""));
        return d;
    }

    // Before/after: match by name path, else by file (renamed: renames maps old -> new) + configuration + transform.
    static void Compare(string step, Dump a, Dump b, Dictionary<string, string> renames, string note)
    {
        Func<string, string> nf = f => renames != null && renames.ContainsKey(f.ToUpperInvariant()) ? renames[f.ToUpperInvariant()] : f.ToUpperInvariant();
        var byName = b.Insts.GroupBy(x => x.NamePath).ToDictionary(g => g.Key, g => g.First());
        var byGeo = b.Insts.GroupBy(x => x.File.ToUpperInvariant() + "|" + x.Config + "|" + x.Xf).ToDictionary(g => g.Key, g => g.ToList());
        var used = new HashSet<Inst>();
        int matched = 0, same = 0, changed = 0;
        foreach (var x in a.Insts)
        {
            Inst y = null;
            if (byName.TryGetValue(x.NamePath, out y) && !used.Contains(y) && nf(x.File) == y.File.ToUpperInvariant()) { }
            else
            {
                y = null;
                List<Inst> c;
                if (byGeo.TryGetValue(nf(x.File) + "|" + x.Config + "|" + x.Xf, out c)) y = c.FirstOrDefault(z => !used.Contains(z));
                if (y == null && byName.TryGetValue(x.NamePath, out y) && used.Contains(y)) y = null;
            }
            if (y == null) continue;
            used.Add(y); matched++;
            if (y.Chain == x.Chain) same++; else changed++;
        }
        int gone = a.Insts.Count - matched, added = b.Insts.Count - used.Count;
        int parts = 0, bsame = 0, bchanged = 0, cchanged = 0;
        foreach (var kv in a.Bodies)
        {
            var parts2 = kv.Key.Split('|');
            string k2 = nf(parts2[0]) + "|" + parts2[1];
            List<string> nb;
            if (!b.Bodies.TryGetValue(k2, out nb)) continue;
            parts++;
            var namesA = kv.Value.Select(s => s.Split('\t')[1]).ToList(); var namesB = nb.Select(s => s.Split('\t')[1]).ToList();
            if (namesA.SequenceEqual(namesB)) bsame++; else bchanged++;
            if (!kv.Value.Select(s => s.Split('\t')[2]).SequenceEqual(nb.Select(s => s.Split('\t')[2]))) cchanged++;
        }
        string line = step + "\t" + a.Insts.Count + "\t" + b.Insts.Count + "\t" + matched + "\t" + same + "\t" + changed + "\t" + gone + "\t" + added + "\t" + parts + "\t" + bsame + "\t" + bchanged + "\t" + cchanged + "\t" + note;
        table.Add(line);
        Console.WriteLine("RESULT\t" + line);
    }

    static void NotRun(string step, string why) { table.Add(step + "\t\t\t\t\t\t\t\t\t\t\t\tNOT RUN: " + why); Console.WriteLine("NOT RUN\t" + step + "\t" + why); }

    static Component2 Pick(ModelDoc2 top, string key, Func<Component2, bool> ok)
    {
        var all = All(top).Where(c => c.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed).ToList();
        string want;
        if (plan.TryGetValue(key, out want)) return all.FirstOrDefault(c => string.Equals(NamePath(c), want, StringComparison.OrdinalIgnoreCase) || string.Equals(c.Name2, want, StringComparison.OrdinalIgnoreCase));
        return all.FirstOrDefault(ok);
    }

    static bool IsPart(Component2 c) { return (c.GetPathName() ?? "").EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase); }
    static string[] Configs(Component2 c) { var d = c.GetModelDoc2() as ModelDoc2; return d == null ? new string[0] : (string[])d.GetConfigurationNames() ?? new string[0]; }
    static int BodyCount(Component2 c) { object info; return ((object[])c.GetBodies3((int)swBodyType_e.swSolidBody, out info) ?? new object[0]).Length; }

    static bool SaveAll(ModelDoc2 top)
    {
        int e = 0, w = 0;
        return top.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent | (int)swSaveAsOptions_e.swSaveAsOptions_SaveReferenced, ref e, ref w);
    }

    static IEnumerable<Feature> Features(ModelDoc2 d)
    {
        for (var f = (Feature)d.FirstFeature(); f != null; f = (Feature)f.GetNextFeature()) yield return f;
    }

    static int Run(string topFile, string outDir)
    {
        Directory.CreateDirectory(outDir);
        int n = 0;
        Func<string, string> F = s => Path.Combine(outDir, "step-" + (++n).ToString("00") + "-" + s + ".tsv");
        var top = Open(topFile);
        var d0 = Take(top, F("baseline"));

        // 1. rename a component's file (RenameDocument, saved with its users)
        try
        {
            var c = Pick(top, "rename", k => IsPart(k));
            if (c == null) NotRun("1 rename file", "no part found");
            else
            {
                var pd = (ModelDoc2)c.GetModelDoc2();
                string oldName = Path.GetFileName(pd.GetPathName()), newBase = Path.GetFileNameWithoutExtension(oldName) + "-RENAMED";
                int r = pd.Extension.RenameDocument(newBase);
                bool saved = SaveAll(top);
                top.ForceRebuild3(false);
                var d1 = Take(top, F("rename"));
                Compare("1 rename file", d0, d1, new Dictionary<string, string> { { oldName.ToUpperInvariant(), (newBase + Path.GetExtension(oldName)).ToUpperInvariant() } },
                    oldName + " -> " + newBase + Path.GetExtension(oldName) + " (RenameDocument " + r + ", save " + (saved ? "ok" : "FAILED") + ")");
                d0 = d1;
            }
        }
        catch (Exception ex) { NotRun("1 rename file", ex.Message); }

        // 2. Pack and Go to a new folder; the rest runs on the copy
        try
        {
            string pgDir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(topFile)) ?? Root, "packandgo-" + DateTime.UtcNow.ToString("HHmmss"));
            if (!pgDir.StartsWith(Root, StringComparison.OrdinalIgnoreCase)) throw new Exception("Pack and Go target outside " + Root);
            var pg = top.Extension.GetPackAndGo();
            pg.IncludeDrawings = false; pg.IncludeSimulationResults = false; pg.IncludeSuppressed = true; pg.FlattenToSingleFolder = true;
            Directory.CreateDirectory(pgDir);
            if (!pg.SetSaveToName(true, pgDir)) throw new Exception("SetSaveToName refused " + pgDir);
            var st = top.Extension.SavePackAndGo(pg) as int[];
            string newTop = Path.Combine(pgDir, Path.GetFileName(topFile));
            sw.CloseAllDocuments(true);
            if (!File.Exists(newTop)) throw new Exception("the copied top isn't at " + newTop);
            top = Open(newTop);
            var d2 = Take(top, F("packandgo"));
            Compare("2 Pack and Go", d0, d2, null, "copied to " + pgDir + " (" + (st == null ? "?" : st.Count(x => x != 0) + " non-zero statuses") + ")");
            d0 = d2;
        }
        catch (Exception ex) { NotRun("2 Pack and Go", ex.Message); }

        // 3a. Replace Components: the same file, another configuration
        try
        {
            var c = Pick(top, "config-swap", k => IsPart(k) && Configs(k).Length > 1);
            if (c == null) NotRun("3a replace: other configuration", "no part with two configurations");
            else
            {
                string was = c.ReferencedConfiguration, to = Configs(c).First(x => x != was);
                c.ReferencedConfiguration = to;
                top.ForceRebuild3(false);
                var d = Take(top, F("config-swap"));
                Compare("3a replace: other configuration", d0, d, null, c.Name2 + ": " + was + " -> " + to + " (the swapped instance itself matches by name)");
                d0 = d;
            }
        }
        catch (Exception ex) { NotRun("3a replace: other configuration", ex.Message); }

        // 3b. Replace Components: another file (a copy of the part under a new name)
        try
        {
            var c = Pick(top, "replace", k => IsPart(k));
            if (c == null) NotRun("3b replace: other file", "no part found");
            else
            {
                var pd = (ModelDoc2)c.GetModelDoc2();
                string src = pd.GetPathName(), copy = Path.Combine(Path.GetDirectoryName(src), Path.GetFileNameWithoutExtension(src) + "-OTHER.SLDPRT");
                int e = 0, w = 0;
                bool ok = pd.Extension.SaveAs3(copy, 0, (int)swSaveAsOptions_e.swSaveAsOptions_Copy | (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref e, ref w);
                if (!ok) throw new Exception("could not make " + copy + " (error " + e + ")");
                string name = c.Name2;
                top.ClearSelection2(true);
                c.Select4(false, null, false);
                bool rep = ((AssemblyDoc)top).ReplaceComponents2(copy, c.ReferencedConfiguration, false, (int)swReplaceComponentsConfiguration_e.swReplaceComponentsConfiguration_MatchName, true);
                top.ForceRebuild3(false);
                var d = Take(top, F("replace-file"));
                Compare("3b replace: other file", d0, d, new Dictionary<string, string> { { Path.GetFileName(src).ToUpperInvariant(), Path.GetFileName(copy).ToUpperInvariant() } },
                    name + " -> " + Path.GetFileName(copy) + " (ReplaceComponents2 " + rep + "; every instance of the file counts as renamed)");
                d0 = d;
            }
        }
        catch (Exception ex) { NotRun("3b replace: other file", ex.Message); }

        // 4. a component pattern's count +1 (in the top, or in the subassembly that has one); the mirror's instances are in the dumps
        try
        {
            ModelDoc2 owner = null; Feature pf = null;
            var docs = new List<ModelDoc2> { top };
            docs.AddRange(All(top).Where(k => (k.GetPathName() ?? "").EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase)).Select(k => k.GetModelDoc2() as ModelDoc2).Where(x => x != null).Distinct());
            string want; plan.TryGetValue("pattern", out want);
            foreach (var d in docs)
            {
                pf = Features(d).FirstOrDefault(f => f.GetTypeName2() == "LocalLPattern" && (want == null || string.Equals(f.Name, want, StringComparison.OrdinalIgnoreCase)));
                if (pf != null) { owner = d; break; }
            }
            bool mirror = docs.Any(d => Features(d).Any(f => f.GetTypeName2() == "MirrorComponent"));
            if (pf == null) NotRun("4 pattern count +1", "no linear component pattern" + (mirror ? "" : " (and no mirror)"));
            else
            {
                if (owner != top) { int er = 0; sw.ActivateDoc3(owner.GetTitle(), false, 0, ref er); }
                var ld = (LocalLinearPatternFeatureData)pf.GetDefinition();
                ld.AccessSelections(owner, null);
                int was = ld.D1TotalInstances;
                ld.D1TotalInstances = was + 1;
                bool mod = pf.ModifyDefinition(ld, owner, null);
                if (owner != top) { int er = 0; sw.ActivateDoc3(top.GetTitle(), false, 0, ref er); }
                top.ForceRebuild3(false);
                var d = Take(top, F("pattern"));
                Compare("4 pattern count +1", d0, d, null, pf.Name + " in " + Path.GetFileName(owner.GetPathName()) + ": " + was + " -> " + (was + 1) + " (ModifyDefinition " + mod + ")" + (mirror ? "; a mirror is in the model (its instances are in the dumps)" : ""));
                d0 = d;
            }
        }
        catch (Exception ex) { NotRun("4 pattern count +1", ex.Message); }

        // 5. move a top-level part into a subassembly (a new chain is expected)
        try
        {
            var root = (Component2)((Configuration)top.GetActiveConfiguration()).GetRootComponent3(true);
            var kids = ((object[])root.GetChildren() ?? new object[0]).Cast<Component2>().Where(k => k.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed).ToList();
            var c = Pick(top, "move", k => kids.Contains(k) && IsPart(k));
            var into = Pick(top, "move-into", k => kids.Contains(k) && !IsPart(k));
            if (c == null || into == null) NotRun("5 move into a subassembly", "needs a part and a subassembly at the top level");
            else
            {
                bool ok = ((AssemblyDoc)top).ReorganizeComponents(new object[] { c }, into);
                top.ForceRebuild3(false);
                var d = Take(top, F("move"));
                Compare("5 move into a subassembly", d0, d, null, c.Name2 + " -> " + into.Name2 + " (ReorganizeComponents " + ok + "; matched by file + transform)");
                d0 = d;
            }
        }
        catch (Exception ex) { NotRun("5 move into a subassembly", ex.Message); }

        // 6 and 7. a multi-body part: a dimension edit and rebuild; then a configuration switch and back
        try
        {
            var c = Pick(top, "multibody", k => IsPart(k) && BodyCount(k) > 1);
            if (c == null) { NotRun("6 dimension edit + rebuild", "no multi-body part"); NotRun("7 configuration switch", "no multi-body part"); }
            else
            {
                var pd = (ModelDoc2)c.GetModelDoc2();
                string want; plan.TryGetValue("dimension", out want);
                Dimension dim = null;
                if (want != null) dim = pd.Parameter(want) as Dimension;
                if (dim == null)
                    foreach (var f in Features(pd))
                    {
                        for (var dd = f.GetFirstDisplayDimension() as DisplayDimension; dd != null && dim == null; dd = f.GetNextDisplayDimension(dd) as DisplayDimension)
                        {
                            var x = dd.GetDimension2(0);
                            if (x != null && x.GetType() == (int)swDimensionParamType_e.swDimensionParamTypeDoubleLinear && x.SystemValue > 0.02) dim = x;
                        }
                        if (dim != null) break;
                    }
                if (dim == null) NotRun("6 dimension edit + rebuild", "no linear dimension in " + c.Name2);
                else
                {
                    double was = dim.SystemValue;
                    int sr = dim.SetSystemValue3(was + 0.010, (int)swSetValueInConfiguration_e.swSetValue_InThisConfiguration, null);
                    pd.ForceRebuild3(false); top.ForceRebuild3(false);
                    var d = Take(top, F("dimension"));
                    Compare("6 dimension edit + rebuild", d0, d, null, c.Name2 + ": " + dim.FullName + " " + (was * 1000).ToString("0.###", Inv) + " -> " + ((was + 0.010) * 1000).ToString("0.###", Inv) + " mm (set " + sr + "); centroids are expected to move");
                    d0 = d;
                }
                var cfgs = (string[])pd.GetConfigurationNames() ?? new string[0];
                string cur = c.ReferencedConfiguration, other = cfgs.FirstOrDefault(x => x != cur);
                if (other == null) NotRun("7 configuration switch", c.Name2 + " has one configuration");
                else
                {
                    c.ReferencedConfiguration = other; top.ForceRebuild3(false);
                    Take(top, F("config-other"));
                    c.ReferencedConfiguration = cur; top.ForceRebuild3(false);
                    var d = Take(top, F("config-back"));
                    Compare("7 configuration switch and back", d0, d, null, c.Name2 + ": " + cur + " -> " + other + " -> " + cur + " (the 'other' dump shows the other configuration's bodies)");
                    d0 = d;
                }
            }
        }
        catch (Exception ex) { NotRun("6/7 multi-body part", ex.Message); }

        // 8. delete and re-insert at the same place (a new ID is expected)
        try
        {
            var root = (Component2)((Configuration)top.GetActiveConfiguration()).GetRootComponent3(true);
            var kids = ((object[])root.GetChildren() ?? new object[0]).Cast<Component2>().ToList();
            var c = Pick(top, "delete", k => kids.Contains(k) && IsPart(k));
            if (c == null) NotRun("8 delete + re-insert", "no top-level part");
            else
            {
                string file = c.GetPathName(), cfg = c.ReferencedConfiguration, name = c.Name2;
                var xf = c.Transform2;
                top.ClearSelection2(true);
                c.Select4(false, null, false);
                bool del = top.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
                var nc = ((AssemblyDoc)top).AddComponent5(file, (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig, "", false, cfg, 0, 0, 0) as Component2;
                if (nc != null && xf != null) nc.Transform2 = xf;
                top.ForceRebuild3(false);
                var d = Take(top, F("reinsert"));
                Compare("8 delete + re-insert", d0, d, null, name + " deleted (" + del + ") and inserted again as " + (nc == null ? "(failed)" : nc.Name2) + " at the same transform");
                d0 = d;
            }
        }
        catch (Exception ex) { NotRun("8 delete + re-insert", ex.Message); }

        NotRun("4b mirror", "not tested: no MirrorComponent model to test on (Admin 29 Nov; BC-07 is a separate mirrored model, not a feature)");
        File.WriteAllLines(Path.Combine(outDir, "survival.tsv"), table);
        Console.WriteLine("TABLE\t" + Path.Combine(outDir, "survival.tsv"));
        foreach (var l in table) Console.WriteLine("  " + l);
        sw.CloseAllDocuments(true);   // nothing more is saved; the sandbox copies stay for a look
        return 0;
    }

    static int Main(string[] a)
    {
        if (a.Length < 3) { Console.Error.WriteLine("Usage: SwIdTest dump <top.SLDASM> <out.tsv> | run <top.SLDASM> <outDir> [--plan <plan.txt>]"); return 2; }
        string cmd = a[0], top = Path.GetFullPath(a[1]), outp = Path.GetFullPath(a[2]);
        if (!top.StartsWith(Root, StringComparison.OrdinalIgnoreCase) || !outp.StartsWith(Root, StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: sandbox only (" + Root + ")"); return 2; }
        int pi = Array.IndexOf(a, "--plan");
        if (pi >= 0 && pi + 1 < a.Length)
            foreach (var l in File.ReadAllLines(a[pi + 1]))
            {
                int eq = l.IndexOf('='); if (eq <= 0 || l.TrimStart().StartsWith("#")) continue;
                plan[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
            }
        if (System.Diagnostics.Process.GetProcessesByName("SLDWORKS").Length > 0 && System.Environment.GetEnvironmentVariable("SWIDTEST_ATTACH") != "1")
        { Console.Error.WriteLine("REFUSED: SOLIDWORKS is running; close it first (or set SWIDTEST_ATTACH=1 when you hold the lock and nothing is open)."); return 2; }
        sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        sw.Visible = true;
        var t0 = DateTime.Now;
        int rc;
        try
        {
            if (cmd == "dump") { var d = Open(top); Take(d, outp); sw.CloseAllDocuments(true); rc = 0; }
            else if (cmd == "run") rc = Run(top, outp);
            else { Console.Error.WriteLine("unknown command " + cmd); rc = 2; }
        }
        catch (Exception ex) { Console.WriteLine("FAILED\t" + ex.Message); rc = 3; try { sw.CloseAllDocuments(true); } catch { } }
        Console.WriteLine("DONE\texit " + rc + "\t" + (int)(DateTime.Now - t0).TotalSeconds + " s");
        return rc;
    }
}
