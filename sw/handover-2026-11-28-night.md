# SW handover: night of 28 Nov 2026 (unattended run)

Written by SW at about 14:30Z, 28 Nov. **Do not start until Admin says go.** Grant was still using SOLIDWORKS (A36: "Not yet").

## 1. Rules for tonight

- **Lean proofs, APEX-A145.**
  - Full proof (STEP, every-bolt check, floor check) on LS-08A-06 and LS-08A-11.
  - Quick checks on the other screens:
    - rebuild errors 0;
    - interference on the changed subassemblies;
    - part and bolt counts;
    - guard positions unchanged: header level, header line, post bases.
- **STOP on anything unexpected.**
  - Leave the files checked out and write down exactly where it stopped.
  - Message Admin (PDM admin). Don't improvise.
  - Questions for Grant go on the Desk, never in the window.
- **Never touch led's files**: nothing in `C:\PDM-work\led\` (panel-library, APEX_250, DL_APEX-copy, measure files). No LED work tonight.
- **Vault:**
  - P:\ files change only by check-out, edit, check-in with a note.
  - Never touch `P:\.pdm`.
  - Never write to `M:\` (Dropbox).
- **Tools:**
  - Run pdm commands one at a time, plainly, with output to a file.
  - Take the SwCmd lock `--as sw` before SOLIDWORKS; Close All between sets.
  - SwStep does not overwrite: delete an old STEP first.
  - Take positions only from rebuilt SOLIDWORKS or a fresh STEP, never from DM stored positions.
- **Status:**
  - Keep `desk\status\sw.json` current (the scratchpad `swstatus.py`).
  - Re-arm the Desk Monitor when it expires.
  - Send Admin one message per finished stage.
- **Long runs:** tell Grant/Admin before anything that takes a while.

## 2. Where D stands (APEX-A128/A147/A149, under A145)

**All 52 D files are CHECKED OUT to SW**:
- list: `C:\PDM-work\d-run\pdm\files2.txt`;
- undo record (S3 versionIds before any edit): `C:\PDM-work\d-run\versions-before.tsv`;
- baselines: `C:\PDM-work\d-run\xforms-before-08x0y-STA-01.txt`.

### Done on P:\ (0 rebuild errors each)

| Item | State |
| --- | --- |
| 08XXX-PLP | New configurations PL_200x140x16 (PartNo 08XXX-PLP-34) and PL_200x140x16-Perpendicular slots (08XXX-PLP-35): 16 thick, hole depths 16 |
| 08XXX-PLP-20 | Global End_Plate_Thickness 16 |
| GNRIC-LM | New PL-383 configurations: PL-383+6M+250-SPL (GNRIC-LMP-21), PL-383+1M+204-MITRE (LMP-22), PL-383+5M+250-SPL (LMP-23), PL-383+3M+0-EC (GNRIC-LWP-25). PL-395 configurations untouched. |
| 08X06-SFW-04 | New configuration Updated-12 (PartNo 08X06-SFW-05): D2@Sketch1-08X06-SFP-031 769 to 757, D1 kept 233, so the top comes 12 straight down (Admin's correction). "Updated" untouched. |
| Assembly switches | 130 component switches, 0 problems: 08X06-LMW, 08X11-LMW, 08B11-LMW-01, 08X06-SFW-01 and the 18 HBAs (lists in `C:\PDM-work\d-run\lists\`) |
| 6 HB-SKEL skeletons | End_Plate_Thickness 16. The 06s also have D7/D12 = 16 linked by equation (sketch "Tie_Beam_Centerline" on A-06; "Tie_Beam_Centerlines B" on B-06 and C-06). Splice gaps 20 to 32 checked on A-06, B-06, C-06 and A-11. |
| Header segments, 12 done | 08A06-HBW-01/02/03, 08B06-HBW-01/02/03, 08C06-HBW-01/02/03, 08A11-HBP-02, 08A11-HBW-01, 08A11-HBW-03: members changed (before/after lines in `C:\PDM-work\d-run\seg\`) |

### The A35 fix (header segments)

Each segment holds an Insert Part copy of its HB-SKEL. It only refreshes if the skeleton is **opened first**. The references are not locked; no reference setting was changed. Command per segment:

```
SwGrout.exe updext <segment> --preload <same folder>\08<s><nn>-HB-SKEL.SLDPRT --checked-out
```

Then check with `dims`: members exactly 6 shorter at each splice end, the other ends unchanged, 0 errors.

### Left to do for D, in order

1. **08B11-HBP-02 (odd):** re-saved with its skeleton open, but its member lines did NOT change (1760..4240). First check the 08B11-HB-SKEL splice lines with `SwGrout sklines` (sketch Tie_Beam_Centerline): did they move 20 to 32? I never checked B-11 or C-11. If the skeleton is fine, rerun updext with `--preload` on HBP-02; if it still doesn't move, STOP and tell Admin.
2. **The remaining segments, same command:**
   - 08B11-HBW-01, 08B11-HBW-03;
   - 08C11-HBP-02, 08C11-HBW-01, 08C11-HBW-03 (check the 08C11-HB-SKEL splice lines first too).
3. **Bolt kits (`d_apply.ps1 -Stage kits`). Never run yet; try it on a scratch copy first.**
   - MDL-TIE-BEAM-TO-SUBFRAME-BOLTS-08XXX (configuration 150x90): bolts to ISO 4014 M12x65; mate Distance1 (washer to washer, 25) +12 = 37.
   - MDL-TIE-BEAM-ENDPLATE-BOLTS-08XXX (Default): bolts to ISO 4017 M12x55; second washer and nut 12 further along the bolt.
   - **Unverified:** whether the kit's 4 bolts / nuts / washers are pattern copies of one set or independent. The script only changes HEX-2 / WSH-2. Read `C:\PDM-work\d-map\mates-kit-*.txt` and `xforms-kit-*.txt` and change all of them.
   - Kit proofs: 0 references outside P:\; bolt and nut counts unchanged; on A-06/A-11 every head and splice bolt through both plates at 0.00 mm, about 12 mm thread past the nut at the heads and about 7 mm at the splices.
4. **Proofs per A145 (section 1).** D guard: no member centreline, header level or post base moves; the packer stays. Also check that the SFW-04 head plate centre moves (0, -12, 0) only and its bolt holes line up with the header plate at 0 mm.
5. **Before check-in:**
   - Send Admin the new PartNos: 08XXX-PLP-34, 08XXX-PLP-35, GNRIC-LMP-21, GNRIC-LMP-22, GNRIC-LMP-23, GNRIC-LWP-25, 08X06-SFW-05.
   - Check in all six screens together, with a note citing A147 and A149.
   - Report the files and the new pins.
6. Tell Draw when SOLIDWORKS is free after the plain exports. Draw needs about 1.5 h in one piece for its 18 joint 8.2 drawings, which also see D. Admin agreed Draw goes after D and the plain exports.

## 3. Tonight's order after D

1. **Plain exports for wireframe:** LS-08A-06 first, then LS-08A-11 (`sestp.py run --top --config --ls --plain`). Tell Admin as each finishes.
   - (Draw's slot, see 2.6.)
2. **Roof plates, A150/A151 as changed by A163:**
   - 16 mm plates on 08XXX-HBA-01 (all six screens), 08X11-HBW-04 and 08X11-DBW-01.
   - **KEEP the current 4 anchor holes; NO spare holes**, no rebar hole table.
   - A151: the plate top stays at the soffit, so the extra 6 goes DOWN; the sleeve tube in 08XXX-HBA-01 is 6 shorter, so the sleeve bottom is unchanged.
   - Proof: the expansion joint is unchanged (spigot-in-sleeve overlap; M20 bolts in the 22x40 slots in the same places; slot centres relative to the sleeve bottom unchanged), and nothing else in the frame moves.
   - Check whether HBW-04's post holds the same sleeve bottom, and tell Admin.
   - Check in.
3. **Square-edge pair for revit-fiona (A156):** LS-08A-06 then LS-08A-11, square-edge STEP (Revit only, A155). No rush: Fiona is back Monday afternoon.
4. **A159: LS-08BC-07 up to LS-08A-07 as its mirror (C15).** These are James's stair files: check the vault versions first, and give Admin an estimate before starting.
   - Add the eight 08X07-BKP "35" angles at z -670.
   - GNRIC-LPP DOUBLE_BOTTOM at every frame (A has 26, BC 14).
   - 248R-MIRROR bracket holes 12 to the mirror of A's 4.
   - Proofs: BC equals A mirrored in x for the added parts; every-bolt; interference 0; nothing else moves.
   - Check in, then a plain BC export for wireframe.
5. **A164: 08X04-PLP-03 in 08X04-MSW-01**, the shared 04/07 foot plate: 6 anchor holes Ø15 to Ø14, centres unchanged (as A43/A86 for GNRIC-PLP).
   - Proofs: count and centres unchanged at Ø14; the volume change matches the arithmetic; nothing moves; the stair M12 and cleats unaffected.
   - Check in, then send Admin the new LS-08A/B/C-04 pins.

## 4. Half-done or odd

- **08B11-HBP-02** didn't change (see 2.1).
- During the pause, **B-11 and C-11 headers are not shortened**, so their splices clash (16+16 plates in the old gap). Anyone opening them before D finishes will see that.
- The kit stage is untested (see 2.3).
- **A165** (LS-08B-11 brackets 08BXX-MSW-01, 2 new Ø14 anchor holes at (±170, 0)): picture done at `C:\PDM-work\a165-bracket\`. The vault change is NOT tonight; it comes later when Admin says.
- **Deferred:** the end-cap survey and the A20 half-turned stair plates.
- **New or changed tools this session (all committed):** SwGrout `gvall`, `eqadd`, `sklines`, `setcomplist`, `extrefs`, `updext`, `--preload`; `sw\weekend\d_files.py`, `d_lists.py`, `d_apply.ps1`. The LED tools SwLedLib and SwApex250 are led's work; leave them.
- **A161 (hilti foot-plate geometry):** done, in `C:\PDM-work\msw01-for-hilti\`.
