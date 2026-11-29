# A persistent identity for parts and instances: scoping

Admin, 29 Nov 2026, from Grant's note on Desk apex-admin-128: "it's starting to seem like we need a GUID for each part that we work on, like Tekla does". This is paper only: no SOLIDWORKS or vault work, and nothing is built before tonight's run is finished.

## The problem

stepkit, wireframe and Revit all match parts by name: file + configuration + instance number, or the STEP path. Two things keep breaking that:
- **Renames**, such as 08A11-HBW-05 -> 08X11-HBW-05.
- **Instance renumbering** (-1, -6) when components are replaced or re-added.

Matching on position (revit-fiona's file + configuration + transform) works for steel, but not for coaxial fasteners or regular patterns.

## Two levels

### (a) Part identity: one per file + configuration

**How:** a custom property `APEX_UID`, a GUID, on each configuration that is a real part, plus one at file level.

- **Who writes it:** Document Manager can write custom properties without SOLIDWORKS. Phase 0 test 2 proved our key reads and writes them. So a small Dev tool can stamp every file under P:\ that has no UID. It runs on checked-out files, then they're checked in as a "stamp" set.
- **At check-in:** the PDM app could stamp new files automatically. But changing a file during check-in changes its md5 and surprises the person checking in. Better: the app **refuses or warns** on a file with a missing or duplicate UID, and the stamp tool fixes it.
- **Reading it:** Document Manager (DmProbe already reads properties), the exporter (next to PartNo in positions.txt), and stepkit / Revit (as APEX_UID next to APEX_PartNo).

| Event | Does APEX_UID survive? |
| --- | --- |
| Rename or move the file (PDM move, SOLIDWORKS Rename) | Yes: the property is inside the file |
| Pack and Go, or a copy to the sandbox | Yes, which is what we want for exports |
| **Save As or a copied file to make a new part** (common when James starts from an existing part) | **Copied too, so two files share one UID.** That's the main risk. |
| Copying a configuration inside a file | Copied too: a duplicate within the file |
| New file from a template | None, until it's stamped |

**Guard:** the vault index keeps a UID -> file + configuration table. On check-in, a UID already owned by another file or configuration means a copy. The copy gets a new UID, and the original keeps its own. The PDM's own index decides which is the original (the older vault entry).

### (b) Instance identity: one per component in an assembly

**SOLIDWORKS already has one:** `IComponent2.GetID`. It's persistent across sessions and doesn't change when the component is renamed. But it's only unique **within its own parent assembly**: two subassemblies can both have a component with ID 1.

- **Full instance key:** the chain of IDs from the top, e.g. `4/12/3`, plus the top assembly's own UID from (a). The exporter already walks every component for positions.txt, so writing the ID chain there is a small change to SwSestp's `xforms`.
- **The STEP doesn't carry it.** SOLIDWORKS doesn't write component IDs into STEP. We don't need it there: stepkit already maps each instance path to its STEP occurrence exactly, so a side map (STEP occurrence -> ID chain) does the job.
- **Persistent reference IDs** (`GetPersistReference3`) also exist, but they're opaque byte strings for any object (faces etc.), and forum reports say they can change after file moves or a version upgrade. Not recommended for this.

| Event | Does the ID chain survive? |
| --- | --- |
| Component or file renamed | Yes (documented) |
| Pack and Go / copy | Expected yes (the assembly file is copied as-is). **To test.** |
| Replace Components (e.g. a configuration swap or a different file) | **Unknown: to test.** If the ID changes, it reads as remove + add. |
| Delete and re-insert | New ID (correct: it's a new instance) |
| Pattern or mirror instances when the pattern changes | **Unknown: to test.** Likely regenerated. |
| A component moved into a different subassembly | New chain (correct: it's a different place in the tree) |

### What Revit needs (revit-fiona, 29 Nov)

1. **The key is per instance**, not per part file: one file is used many times. So the instance ID chain in (b) is the main key, and the part UID in (a) is a supporting key.
2. **Multi-body parts:** one body is one Revit part, so the key is the instance ID chain + a body number.
3. **On every row** of positions.txt and the delta.
4. Revit carries it as one more text parameter, `APEX_Guid`, beside APEX_Occ. It's filled once by matching, and added under the A126 routine with a re-import.

**The body number.** SOLIDWORKS bodies have names (e.g. "Structural Member1[1]", or cut-list names in weldments) and persistent reference IDs (`GetPersistReference3` on IBody2, reported to come back empty or change after moves). Neither is designed as a stable ID. The plan: use the body's name plus its order within the part, written by the exporter, and **test** whether it survives a rebuild, a feature edit (e.g. a length change) and a configuration switch. If it doesn't, the fallback is the body's place in the part's own geometry (its centroid in part axes, rounded), which Revit can match again.

**So the full key is:** instance ID chain (from the top assembly) + body number, plus the part UID and PartNo for information, on every row.

## Survival test (one SOLIDWORKS slot of about 45-60 min, on a Pack and Go copy, never the vault)

Grant: survival test first (Desk apex-admin-132).

| Test | Check, per instance and per body |
| --- | --- |
| Rename a component's file | ID chain unchanged; body numbers unchanged |
| Pack and Go to a new folder | Both unchanged |
| Replace Components (the same file, another configuration; and another file) | Does the ID survive? |
| Change a pattern count, mirror | Which instances keep their IDs |
| Move a component into another subassembly | New chain (expected) |
| Feature edit on a multi-body part (a length change), rebuild | Body names, order and count unchanged? |
| Configuration switch on a multi-body part | Body numbering stays matched? |
| Delete and re-insert | New ID (expected) |

The result decides between the ID chain + body name, or the ID chain + a centroid-based body key.

## Effort

| Piece | Who | Time |
| --- | --- | --- |
| (a) Stamp tool (Document Manager, missing and duplicate check) | Dev | about half a day to 1 day |
| (a) Index UID table and the check-in warning | App | about half a day |
| (a) A first stamp of the whole vault | SW (check out, stamp, check in), through the gate | about 1 h; no SOLIDWORKS needed |
| (a)+(b) UID and ID chain in positions.txt, stepkit and Revit columns | Dev, stepkit helper, revit-fiona | about half a day each |
| (b) Survival tests: rename, Pack and Go, Replace Components, patterns | Dev, in one SOLIDWORKS slot | about 30-45 min |
| **Total** | | **about 2.5-3.5 days**, spread over sessions |

## Risks

- **Duplicates from copying** (above). The check-in guard is essential, not optional.
- **James's work:** stamping changes every file once (new versions with no geometry change). Do it while James isn't editing, and say so in the handover. Files he has checked out get stamped later.
- **Toolbox and fastener parts** (FAST-, _Fasteners): shared library parts. Stamp them like the others; the instance IDs tell the copies apart.
- **Instance IDs only help the screens we export.** Drawings and BOMs don't need them.
- **Two keys during the change-over:** until every file is stamped, the tools match on the UID where there is one, and on file + configuration where there isn't.

## Recommendation

Do (a) and (b) together, after tonight's run and A174:
1. The Replace Components and pattern survival test first (30-45 min of SOLIDWORKS), because it decides how much (b) helps.
2. Then the stamp tool and the check-in guard.
3. Then one stamp of the vault, when James isn't editing.
