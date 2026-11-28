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

## Open

- revit-fiona: what Revit can take (a placed part STEP or a small assembly STEP) and what its lookup keys on. Asked 29 Nov.
- wireframe: whether plain exports can be delta (assumed not).
