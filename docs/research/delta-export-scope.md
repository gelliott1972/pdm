# Changes-only (delta) export: scoping (APEX-A173)

Admin, 29 Nov 2026. This is scoping only: nothing is built, and there's no SOLIDWORKS or vault work until Grant says go.

## Where the time goes today

From the A-11 square-edge run of 28 Nov 07:48Z (`C:\PDM-work\sestp\runs\LS-08A-11 2026-11-28T0748Z\log.txt`), 45 min in total:

| Step | Time | Delta would save? |
|---|---|---|
| Pack and Go of the screen | 2.5 min | No (needed to open the model) |
| Positions before | 3 min | No (it's the check) |
| Square / drop in (3 of 13 tube parts re-squared) | 15 min | Already delta: squared parts are cached per part file, keyed by the md5 of the part and its references |
| Export: open, 2 STEPs, checks | 24 min | **Yes**, if Revit takes changed parts only |

The 75 min on A-06 is the whole of GNRIC-LM being squared again, with every configuration, because D changed that file. The cache already skips unchanged parts, so the cost comes from **one shared part with many configurations changing**, not from re-exporting unchanged parts.

## How it would work

1. **Find what changed** (no SOLIDWORKS): take the vault versions at the last export's pin and now. Walk the screen's reference tree (Document Manager, as sestp.py already does) and list the files whose version changed.
2. **Find what moved**: positions.txt (instance path, file, configuration, transform) at the old and new pins. A diff gives the ADDED, REMOVED, MOVED and REPLACED instances. It catches a part that moves because an assembly or skeleton changed, even when the part file itself didn't.
3. **Square only what's used**: for a changed part, square only the configurations this screen uses, in one SOLIDWORKS call, and key the cache on part + configuration set. GNRIC-LM on A-06 would go from ~75 min to roughly 10 min (open) plus 1 min per used configuration.
4. **Export only the changed parts**: one STEP for each changed part+configuration, or one small assembly STEP of the changed instances in top-assembly axes. The format is still to be agreed with revit-fiona.
5. **Package**: delta.csv (action, instance path, file, configuration, PartNo for info, old and new transform), the part STEPs, the full positions.txt at the new pin, and a README with both pins.
6. **Plain exports (for wireframe)**: delta needs wireframe to accept changed parts. Wireframe rebuilds its S2K from the whole STEP, so plain exports probably stay full (they're about 15 min each). **Assumption, to confirm with wireframe.**

## What could go wrong

| Risk | Why | Guard |
|---|---|---|
| Shared parts across screens | A change in `_Shared` or GNRIC- hits every screen that uses it | Work per screen from its own reference tree; a delta is always "this screen, pin A to pin B" |
| Configurations | A file changes but only one configuration's geometry did; md5 can't tell which | Treat every configuration the screen uses as changed. That's safe, just slower. |
| Positions | Mates or skeleton changes move parts whose files didn't change (A169 moved a whole unit through the skeleton) | The positions diff, not the file list, decides MOVED |
| In-context and external references | A part rebuilt from a skeleton may not be re-saved, so the vault shows no change | Use the positions diff, plus a full-export check after any skeleton change |
| Instance renumbering | Replacing a component can renumber -1/-2 | Fallback match on file + configuration + transform |
| PartNo authority | PartNo is a property and can change with no geometry change | Key on file + configuration, and carry PartNo as information only. A PartNo-only change is a metadata row, not geometry. |
| Drift | Deltas stack; one missed change spreads | Each delta names the export it builds on. After applying it, Revit checks its instance count and positions against the full positions.txt. Do a full export at each milestone (gate, release). |
| Suppressed components | Suppression changes per configuration | They show as REMOVED or ADDED in the positions diff |

## Estimate (our side, SW and Dev)

| Piece | Time |
|---|---|
| 1-2 Change and move detection, with a report, no SOLIDWORKS | about half a day |
| 3 Square only the used configurations (SwSestp change, cache key) | half to 1 day, plus one long test on GNRIC-LM |
| 4-5 Changed-part STEPs and the package | about 1 day |
| Proof: delta against a full export on one screen | about half a day |
| **Total** | **about 2.5 to 3 days**, not counting the Revit end |

Expected run time for a small change: about 10 to 25 min, instead of 45 to 100 min.

**Quick win:** piece 3 alone (squaring only the used configurations) removes most of the 75 min without changing what Revit receives.

## The Revit end (revit-fiona, 29 Nov; first view, its trial on copies may correct it)

- **Revit is already changes-only.** Since 28 Nov it reads the full STEP in memory (4 s), compares it with the model (6 s for 1218 parts) and touches only the changed parts. So a delta saves Revit almost no run time. What it saves is **our export time**, plus Fiona's planning time if the delta says what changed.
- **Format, version 1:** ONE small STEP in top-assembly axes (the same axes as today's _STR.STEP, square-edge as the run) holding every instance of each REPLACED or ADDED part, plus delta.csv for REMOVED and MOVED. It runs through Revit's existing, proven comparison. Per-part STEPs placed by a transform are possible (the family solid is replaced in place, keeping element ids and Fiona's dimensions), and can come later as version 2. They need mm, a stated matrix convention, and multi-body parts kept as separate solids.
- **Matching:** Revit keys on geometry and position, not names. Each Revit part carries APEX_Occ (the STEP tree path, with occurrence numbers #n and body ~n) and APEX_PartNo (info only). Our instance numbers (-1, -6) don't match its paths as text, so the key is **file + configuration + transform**, storing our instance path alongside from then on. A configuration change is a type swap in Revit; a file-version change is a family geometry edit.
- **Revit's additions:**
  1. delta.csv keeps the old and new transform on every row, and for REPLACED says what changed (file version, configuration, or both).
  2. A whole-model check list at the new pin: one line per instance (path, file, configuration, transform, and a geometry stamp per file + configuration). This proves the delta missed nothing. The full compare on 28 Nov found a change that wasn't in the brief (two DBW-01 plates, hole 11 -> 10).
  3. Say whether fasteners (meshes today) and the LED tiles are in the delta or declared unchanged, and repeat the LED face block (A49 axes) in the README.
- **When Revit still wants a full export:** the LED datum or the top assembly's axes change; the base pin isn't the one the Revit file was last proven against (no gaps in the chain); wide renumbering or a whole sub-assembly swapped; before any issue to WDI (a full compare costs Revit about a minute); or more than about a third of the part files changed.

## revit-fiona's trial on copies (29 Nov)

- **It works for REPLACED parts.** A delta built from two full exports (A-06, 14 sleeves) went through one script and gave sheets byte-identical to the full compare, and a whole-model compare afterwards showed 0 differences. A-11 classified the same as the full compare (12 replaced, 156 added, 276 removed).
- **Not yet proven through the delta route:** MOVED, REMOVED and ADDED.
- **Corrections to revit-fiona's first reply:**
  - Per-part STEPs would work: the family-to-part offset is constant per family. But multi-body parts need one offset per body, so the small top-assembly STEP stays version 1.
  - Matching by file + configuration + transform: steel 264 of 264 rows matched. **Fasteners don't match reliably** that way (bolt, washer and nut are coaxial, and Revit's fastener families are named by PartNo).
- **New requests:**
  1. PartNo on every row of positions.txt and delta.csv, to tell coaxial fasteners apart and find the family. Not as the key.
  2. positions.txt at the old pin as well as the new one, so the old transforms are real and REMOVED rows have a path. Our runs already keep positions.txt; the older pins may not have one.
  3. In the changed-parts STEP, one product per changed instance, named with the SOLIDWORKS instance path. Regular patterns (sleeves 600 apart) once gave a false position match.
  4. If cheap, the STEP occurrence number per instance. Ours (-10) aren't the STEP's (#8).
  5. For multi-body parts, which body changed.
- Still wanted: the whole-model check list with a geometry stamp, and a full export as an audit before each issue.

Requests 1, 2 and 5 look cheap. Requests 3 and 4 need SwSestp work (renaming products on export, and reading the STEP order), to be sized by SW.

## What this changes

- The Revit end needs no new work for version 1, beyond reading delta.csv and the check list.
- Our win is the export: the quick win (square only the used configurations), plus writing a small changed-parts STEP instead of the full one (24 min on A-11). A small STEP still needs the screen opened in SOLIDWORKS, so expect about 10 min, not seconds.
- A full export at milestones stays, as cheap insurance.

## Open

- wireframe: whether plain exports can be delta (assumed not).
- revit-fiona's trial on copies (23/27 Nov pairs): to confirm the above.
