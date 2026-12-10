# Dev status

Updated 11 Dec 2026.

## Where I am, 30 Nov

| Item | State |
| --- | --- |
| Exporter stream 1 test copies (A181 job 2): SwSestp2.exe, tools\sestp2\sestp2.py | Built and committed. 96f0ffd (30 Nov): --plain skips the per-body steel sweep; TIME lines per stage; plain_steel.py fills the steel side and END STEEL from the STEP with stepkit (byte-identical _LED.txt on copies of A-06 2118Z and B-04 2254Z) |
| A-06 plain speed test | Waits for Grant's go and a gate slot (lock held as sw). The command and the comparison are in my message to Admin of 30 Nov |
| Fasteners square in the Revit STEP (Grant 11 Dec, for Fiona) | Done: fastsquare.py (da77ef9, 099a56e, e02f7fb, pushed to e02f7fb by Admin). Frame mode is the default; it rewrites the STR STEP and positions.txt; sestp2 runs it. A-04 regenerated in scratch\fastsquare. B-04/C-04: run the command when they land (Admin has it) |
| C-04 squared stopped on 08C04-KBP-06 (one SHS body skipped) | Fixed, 9eba3a5: bodies re-read after every Delete Face. Built here; untested in SOLIDWORKS. The laptop must pull, rebuild SwSestp2.exe and re-run C-04 squared (Admin has the line) |
| sestp2 Python path on the laptop | Fixed, d1016ce (STEPKIT_PY env var, then %LOCALAPPDATA%). The plain packages' END STEEL is filled into an 'end steel' subfolder of A-04, B-04, C-04 and A-07 in Dropbox (scratch\fastsquare\fill_endsteel.py) |
| Open, not urgent (Admin 11 Dec): 8 B-04 parts come into Revit as surface meshes, not solids (08B04-KBP-01/-02/-04/-05, 08B04-BRW-01 TIE-145-ENDCAP x4), plain and squared | To look at: are those bodies closed solids in the STEP (sewing/healing, or the source geometry)? |
| sestp2 squared run stopped on A-04 / GNRIC-BRP (8 Dec, laptop) | Fixed, 68b7fc8: configurations passed without the positions file's outer < >. The laptop re-runs the squared A-04 (Admin) |
| PDM: admin CLI counts Grant's page check-outs as its own (1 Dec, GNRIC-PLP set read-only by a CLI get) | Done, 4a2db39, pushed; `pdm selftest` 8/8; App publishes when Grant OKs a version |
| flexcheck (A199) | Done, d30911e: fasteners turned only about their bolt axis = info; moves only B-11 -19/-20 |
| SwCmd gate (A181 job 1) | SwCmd-next.exe built and tested (gate-test.ps1, 61 checks); the swap to SwCmd.exe waits for Admin's word and Grant's OK |
| pdm.lock hold around Dev's P:\ writes | Not started; after the swap, on Admin's word |
| SwSestp2 square-edge test (A-06 --full-check, plain at an unchanged pin, A-11 END STEEL identical), real recycle test, A184 SwIdTest (idtest-run.ps1, 30-45 min) | Each waits for a SOLIDWORKS slot |

## Done 24-25 Nov: 0807 A and B/C imported into P:\ (brief `docs\briefs\import-0807.md`, APEX-A87)

Plans `scratch\import\LS-08A-07-r2-import-plan.xlsx`, `LS-08BC-07-r2-import-plan.xlsx` (probe of `C:\PDM-work\0807-sweep`
cut per top with `tools\importplan\cut_probe.py`; B/C planned `--with` A). Rehearsal in `scratch\import\rehearsal-0807`
(clean). Real run on P:\ (logs `scratch\import\import-0807-real`): pdm get first (0 downloaded), A then B/C, Importer,
SwFixRefs, SwResave --import, gate 0, SwCheck and rebuild of both tops clean; 20 new files, 70 PartNos (Provisional),
no existing file written; ledger +90 rows (b731a78). Next: App's load (not Dev's).

## Earlier: on call (17-18 Nov overnight)

SW and Draw run vault jobs; Dev fixes SwCmd or DmEdit if they ask. Nothing else queued. Session name is `dev` (fixed
names since 17 Nov: admin, dev, sw, app, draw).

| Done 13-15 Nov | Commit | Tested |
| --- | --- | --- |
| `place --save` leaves read-only (not checked-out) references unsaved, as swap-asm does (real run had stopped on GNRIC-LPP <DOUBLE_BOTTOM>) | 8167178 | SW's real run |
| `swap-asm` opens the weldment-only part if it isn't loaded (08B04-SFA-2T on P:\: "08B04-SFP-05 is not loaded"); faces by position if it can't | 094a030 | Look run on P:\ (--checked-out, unsaved) |
| `set-material <part> <material> [--db] (--config \| --all-configs) [--save] [--checked-out]`: old -> new material and mass per configuration; saved only if every configuration took it; read back from disk (for 08X04-BKP-01, SW) | 6b2e3b1, 22b7267 | Scratch copy of BKP-01 |
| `drawing-info`: per sheet, the items on layer DRAFT (`DRAFT` line; JSON `draftCount`, `draftTypes`) for App's release check (Grant's D3/D5) | 22b7267 | Draw draft 12, James drawing 0 |
| `set-cutlist-prop <part> <property> <new> [--body] [--item] [--where-value] (--config \| --all-configs) [--save] [--checked-out]`: every configuration read first, then set, then compared; only plain-text values; read back from disk | bef3dbb | Copy of GNRIC-LMW: RHS40x40x4 -> SHS40x40x4 in all 20 configurations |

Learned (set-cutlist-prop): a cut-list Description is one value for all configurations; SOLIDWORKS renames the cut-list
folder from it (`RHS40x40x4<1>` -> `SHS40x40x4<1>`); a stale cut list regroups on rebuild (one GNRIC-LMW configuration's
two end caps become one line, quantity 2); body names differ between configurations, so `--where-value` is the
reliable selector for Draw's 51 more labels (`draw\cutlist-survey.md`). SW (sw-ed) has the GNRIC-LMW command line;
not known here whether it has been run on P:\.

## Earlier: plates out of six 0804 weldments (brief `docs\briefs\plates-0804.md`, Grant 13 Nov)

Dev's part: SwCmd steps, tested on Dev's copy `scratch\import\plates-0804\toolcopy` (copy of P:\ 13 Nov); SW does the dry
run, real run and check-in. Round list and draft ledger rows: `scratch\import\plates-0804\make_round.py` ->
`round.csv` (12 new, 7 changed, 6 retired), `ledger-rows-draft.csv` (18 rows: per configuration old part -> weldment-only
part, and old part -> the new assembly).

| Step (SwCmd) | Test on the copy |
| --- | --- |
| `bodies` (read-only) | 08A04-HBW-02: 3 plates 180x140x10 (two 238931.42 mm3, one 240874.45: slots the other way), 2 RHS, 2 end caps 72x32x5 |
| `add-config` | 08X04-PLP from SHORT_AXIS, D2@Sketch1=180, Thru Hole Dia.@Sketch5=15, hole suppressed = 238931.42 mm3, the Type 1 plate exactly; from configuration unchanged. Two bugs found and fixed on the way (value went into the wrong configuration) |
| `save-as --copy`, `delete-feature` | HBW-02 -> HBW-04, plates deleted, 2 RHS + 2 end caps left in both configurations |
| `new-asm`, `place` | 08A04-HBW-02.SLDASM: HBW-04 fixed at origin; 3 plates fixed; Type 1 overlap 100 %; wrong-way slots refused; mass 30.8559 -> 30.8498 kg (test plate's 10 mm hole) |
| `swap-asm` (SFA) | First version failed in SW's dry run (new instance's parts stay lightweight in the SFA, IDs useless; faces went stale after each mate). Fixed: faces matched by position in the instance's children, found again before each mate; pattern directions put back, reversed if anything moves (C-2T). Look pass on SW's copy, nothing saved: A-2T 10/10, A-3T 5/5, B-3T 6/6, B-2T 9/9 (5 instances), C-2T 10/10, C-3T 5/5, 0 moved; for Grant: pattern warning in B-3T and C-3T |

Handed to SW (command lines for the six SFAs) and reported to Admin. Next: SW's dry run of swap-asm; 08B04-SFA-2T (5 instances) is the first multi-instance run. Open: P2 (two plate types) with Admin via SW.

## Earlier: idle 13 Nov morning

| Done since 8 Nov | Result |
| --- | --- |
| GNRIC-LM.SLDPRT PartNos (9 Nov) | 10 PartNos LMW-20..24(B) -> LWP-20..24(B); App confirms checked in |
| SwCmd export-pdf white recolour (10 Nov, 6a60bb0) | used for the 0A white re-issue (63 PDFs), SW checked it clean |

## Earlier: 0804 restructure and vault moves (brief `docs\briefs\restructure-0804.md`, S1-S5)

Round list: `scratch\import\restructure-0804\round.csv` (action, old_path, new_path, who, why; paths below the vault root).
App's `pdm checkout / move / load / remove / unlock` read it as it is.

| Action | Files |
| --- | --- |
| new | 3: `08x04-STA-01.SLDASM` (SW form-sub) |
| changed | 10: 3 tops (SW), 3 screens, `08B04-SFA-2T`, `08C04-SFA-2T`, `08B11-STA-01`, `08C11-STA-01` (Dev repoint + resave) |
| moved | 15: 9 walls and roofs to `LS-08X-04\Screen_Subassemblies` (the brief says 7; its list names 9), `08Z04-SFP-01`, 5 `08Z11` assemblies to `_Shared` |
| moved+changed | 6: the `08Z11` drawings (moved, model reference repointed) |
| retired | 2: `LS-08B-04_WITH_SCREEN`, `LS-08C-04_WITH_SCREEN` (App remove, after the load) |

Referencers found from the DM probe of P:\ after 0804; no other file uses a moved or retired file. No name clashes at the targets.

Run order (agreed with App): App checkout (--dry, then real) -> App move -> Dev `SwFixRefs P:\ --round round.csv --apply`
-> SW dissolve (B, C) + form-sub (`--checked-out --round round.csv`) -> Dev `SwResave-import --round round.csv P:\`
-> Dev gate `SwFixRefs P:\ --round round.csv` (every vault file: no old or retired path, nothing missing, nothing outside)
-> STA-01 properties, SwCheck / SwSuppDump / DmProbe -> App load, then remove -> sync on a second copy.

Tools (7 Nov, built; SOLIDWORKS runs still to test; SW holds SOLIDWORKS for its baseline):
- SwCmd `form-sub <asm> <new> --except <comp> [--round <round.csv>]` (MakeAssemblyFromSelectedComponents) and
  `dissolve <asm> <comp>`: components matched before/after by file, configuration, suppression and position; mates and
  pattern features left in the top reported; --save only when clean. `--round`: the only way a new file is made in the
  vault, and only a "new" row of that list (argument checks tested).
- SwFixRefs `--round`: repoint old -> new vault paths in the changed files; gate over every vault file. P:\ and
  C:\PDM\ count as the vault root in a rehearsal copy (untouched files there still store P:\ paths).
- SwResave `--round`: resaves changed and moved+changed files (parts, assemblies children first, drawings last); now
  handles drawings. `--dry` on P:\ lists the 10 + 6 (the 6 drawings fail "missing" until they're moved, as expected).
- Ledger rows: `scratch\import\restructure-0804\make_ledger_rows.py` -> `ledger-rows-draft.csv` (29 rows), appended
  only in the real run.

Admin approved the plan (7 Nov): 9 walls and roofs is right; the form-sub `--round` exception is OK; STA-01
properties as 0811 (D22, D25): at Default `PartNo` 08x04-STA-01, `PartNoStatus` Provisional, `Description`
`LS-08x-04 Structure`; no file-level properties and no Finish (A12 is for fabricated assemblies; the STA-01 is a
container). DmEdit batch actions from a probe of the new files: `restructure-0804\make_sta_props.py` (deletes anything
else the template put there).

Tool test (7 Nov, throwaway copy `scratch\import\roundtest`, moves done by hand, no restructure): gate before: 30 old
paths, 2 retired; `SwFixRefs --round --apply` repointed 30 in 16 files (9 s); `SwResave --round` saved 16 of 16 (the 6
drawings too, 397 s); gate after: 0 old paths, 2 retired (the tops, as expected without the restructure). SwCheck of the
B top: the BC walls, B roof and `08Z04-SFP-01` load from their new folders; 9 problems = the same part links as SW's
baseline. Known vault faults the gate shows, outside this round (unchanged before and after): `GNRIC-BRW-20.SLDDRW`
model `GNRIC-BRW-20.SLDPRT` not in the vault (James has the drawing out); `GNRIC-LPP-05.SLDDRW` and
`08XXX-PLP-33.SLDDRW` store Dropbox paths. The round's gate passes when only these three remain.

SW's restructure on its scratch copy (7 Nov), per shaft: A `form-sub --except "LS-08A-04<1>"`; B and C `dissolve
"LS-08x-04_WITH_SCREEN<1>"` then `form-sub --except "LS-08x-04<1>"`. SwCmd fixes on the way: SOLIDWORKS makes a virtual
`Assem1` (ignores the file name), so form-sub saves it to the new file; form-sub selects the top's pattern features (else
refused); mate folders left out; mate lists with entities, owner, geometry and state. A and C: every component identical,
mass identical (A 4263.99022, C 4870.2244), SwCheck nothing new, SwSuppDump identical. B: one mate lost at each step
(`Coincident70` in the dissolve, `Coincident42` in the form-sub), both face mates whose other face SOLIDWORKS can't give
back (stale: one isn't satisfied, 0.27 m off); positions held. Admin's call: B goes ahead with `--accept-gone` for those
two (SwCmd bdfdad1); Grant's look (Desk SW7) confirms later, and only B is redone if it matters.

**Real run done on P:\ (8 Nov, Grant's go A15)**, logs `scratch\import\restructure-0804\real`. Stage 1 identical to the
rehearsal (33 out, 21 moved, 30 repointed). Stage 2 stopped safely twice before it ran clean, each time with nothing
changed in the models and the guard restored (Admin's OK to resume each time): (1) a script bug only on P:\: "$V\APEX"
with V = "P:\" gave double backslashes, so the 3 tops were made read-only and form-sub refused (fixed: paths from $Vb,
98e9992); (2) SwCmd's --checked-out save check (vault-only, never reached in the rehearsal) refused A's top because
read-only modified documents were open; A's STA-01 had already been saved (moved to `real\stopped-2`, kept). Fix
7e35089: those documents don't count while SOLIDWORKS discards them, and the check runs before any save. Before the
third start I read every --checked-out / P:\-only path in SwCmd, SwResave, DmEdit, SwCheck, SwSuppDump and the script.
Then: A, B, C as rehearsed (B drops only Coincident70, Coincident42); no unplanned writes; resave wrote exactly its 16;
gate only the 3 known faults; STA-01 properties identical to the rehearsal; SwSuppDump identical line for line to the
rehearsal; SwCheck 1 problem per top (the ReadOnly flag; stored P:\ links are inside the root here); masses identical;
load 19 uploaded (3 new + 16 changed), 33 checked in; both _WITH_SCREEN removed; 29 ledger rows appended. After: a dry
load finds 0 new or changed, no ShaftBC folders, no lock files, everything read-only except the 2 PDFs (as before).

**Full rehearsal done (8 Nov)**, on `scratch\import\rehearsal-restructure\vault` (copy of P:\) with App's test pdm.exe
(vault pdm-apex-test, reset to today's real vault) and a second copy as an engineer's PC. Script
`scratch\import\restructure-0804\restructure-run.ps1 -Stage 1..5`; logs in `scratch\import\rehearsal-restructure\logs`.

| Stage | Result |
| --- | --- |
| 1 | gate before as expected; checkout 33; move 21 of 21; repoint 30 in 16 files, 0 problems |
| 2 | A, B, C as SW's trial: components 164+2137, 165+1757 (1922), 164+2184 (2348) unchanged; B drops only Coincident70 and Coincident42 (accepted); no other mate lost or changed; only the 3 tops and 3 STA-01s written |
| 3 | resave all saved; gate: only the 3 known faults; STA-01 properties 9 changes read back; masses identical to SW's (A 4263.99022, B 4761.54117, C 4870.2244); SwSuppDump = baseline except the planned new folders (walls/roofs, 08Z04-SFP-01); SwCheck = baseline part links |
| 4 | load dry: 3 new + 16 changed, 33 checked in; load 19 uploaded; remove both _WITH_SCREEN |
| 5 | engineer get: 19 downloaded, 21 moved, 2 removed; second get nothing; both copies identical (486 files by hash) |

Found and fixed in the rehearsal: form-sub hung on a Save As box. Saving the new STA-01 makes SOLIDWORKS save every
referenced file it holds as modified; the read-only ones (not checked out) each asked Save As (~90). SW's trial didn't
see it because nothing in its copy was read-only (it silently resaved ~150 files there). Fix (SwCmd daf174b):
form-sub/dissolve turn on "Don't prompt to save read-only referenced documents (discard changes)" for the command and
DialogWatch cancels any Save As (a problem, so nothing saved). The script also makes every writable file except the 3
tops read-only during stage 2 (the round's check-outs; else SOLIDWORKS would resave e.g. `08Z04-SFP-01`), restores them
after, and stops if any other file's write time changes. Real run: that means toggling read-only on Grant's checked-out
files on P:\ during stage 2 (asked App).

Seen, not a problem: SwCheck opens each top with a ReadOnly load warning (one more "problem" than SW's after file). The
top itself opens writable; the flag comes from read-only references SOLIDWORKS holds as modified (`FAST-HEX-8.8-HDG`,
`GNRIC-LM`), which in SW's copy had been resaved. The load's dry run has one CHECK note on `08X06-SFW-04` (0806, not in
this round, untouched).

## Earlier: 0804 import, step 3 (brief `docs\briefs\import-0804.md`)

Admin asked: is the importer ready for a full-rename 0804 import from the register? Properties sheet not drafted (item 5 not agreed). No writes to P:\ or M:\.

**7 Nov, after Grant saved A's SF01 (read-only re-probe `LS-08A-04-r10`, plus fresh probes of B, C, `P:\APEX`, `P:\_Shared`).** SF01 now uses `08A04-HBP-01` ×4, `-HBP-02` ×2, `-HBW-01` ×1 (Default<As Machined>, not suppressed, not virtual); no reference to the old SFP numbers is left. The A plan now has all three as "import". **`08B04-BRP-01` is free:** not in any register sheet, the ledger, the vault, the three work copies, the pre-prep probes, the M:\ probe or make_plan (the only 08B04 numbers anywhere are BKP-01..03). **D26 does not match the saved file:** Document Manager reads `LS-08B-04_WITH_SCREEN` (direct children) as `TIE_80x40x8` TIE-460-BOLTED ×3 (= vault GNRIC-BRA-10), TIE-710-BOLTED ×2, TIE-960-BOLTED ×3, and no TIE-460-WELDED; the same on M:\ and in the pre-prep probe. Asked Admin/SW to confirm which instances are meant. Settled: the 4 are in `LS-08B-04_SF02-UPPER` (9 TIE-460-WELDED there); D26 agreed: 4 → new `08B04-BRP-01`, 5 → GNRIC-BRP-13 (D18). Waiting on SW's save.

**B ties (7 Nov, re-probe `LS-08B-04-r11`):** SF02-UPPER has 08B04-BRP-01 ×4 (TIE-145-ENDCAP), 08B04-BRP-02 ×1 (TIE-474-WELDED_WITH_END_CAPS; number checked free), TIE-460-WELDED ×4 left for GNRIC-BRP-13; new files have no PartNo or external references. BRP-01's As Welded child is named `TIE-152-ENDCAP<As Machined><As Machined><As Welded>` (cosmetic, told SW). Third tie TIE-184-1XEC: advised the 0806 D24 / 0811 D30 route (a copy of the vault's GNRIC-BRP in the work copy; ledger → reuse; importer repoints to P:\), not a direct P:\ reference. Catch: the vault has TIE-184-1XEC as GNRIC-BRW-16 since 6 Nov, the ledger says GNRIC-BRP-16, so make_plan will flag it "decide" until settled (Admin/Grant).

**7 Nov, Grant's R1–R10 and D31 in make_plan:** R2 (five shared parts → 08X04-HBW-02/-04/-05/-07, -BRP-01), R4 (MEMBER_SHS_40x40x4 → GNRIC-LMW, STOCK-LMW-nn → GNRIC-LMW-nn), R5 (TIE_40x40x4 → 08X04-BRP-02), R7 (B/C WITH_SCREEN keep names, no PartNo), R8 (the "no PartNo on As Welded" rule is off for 0804; no As Welded PartNo was deleted in prep), D31 (08B04-BRP-01/-02 → 08B04-BRW-01/-02, renamed by the importer). Proposal for Admin: the two As Welded PartNos in renumbered files take the parent's new number (MEMBER EC-500+12M+500-EC was STOCK-LMP-10 → GNRIC-LMW-14; TIE_40x40x4 Default<As Welded> → 08X04-BRP-02). R3 waits for SW's LCMM 40x40 split (configuration names). Six earlier plans identical. Trial plans A/B/C-plan14 against a fresh vault probe (scratchpad vault3).

**SwCmd (7 Nov):** `tools\SwCmd\SwCmd.cs` (commit 9c79553): attaches to the running SOLIDWORKS (the running-object lookup fails from this shell, MK_E_UNAVAILABLE; the COM create call reaches the running process and the tool says which). Commands: status, close-all, open/check-open, rebuild, save, save-as, replace, set-config, delete, delete-config, move, save-virtual, cut-list, tree. Exit codes 0/1/2/3. Refusals tested (13 cases). **Tested 7 Nov on scratch copies** (`scratch\import\swcmd-test\C`, C's pre-prep pack) in Grant's slot, commits df7a57d, c207e36: status (started SOLIDWORKS through the API), check-open (C top, 3208 components, 67 s), tree, save-virtual (fixed: resolve lightweight first), save, replace, set-config, delete, delete-config, cut-list (fixed: active configuration), save-as --copy, rebuild, open --config, close-all: pass. move: SOLIDWORKS refused a multi-instance subassembly; R1's single-instance case untested. Find: replacing one tie also replaced its mirrored/patterned partner, so every change now prints a tree diff and flags extra changes (exit 1). R5: TIE_40x40x4 has no end caps (one body in both configurations). Phase 2 command line agreed with App (close-all, open [--config], status).

**0804 D10 written (7 Nov):** Grant's Desk answers A7-A12 in props_pack (7f8f49e); A10/A11 in make_plan (c163c9f, 950330f). Fresh probes identical to the sheet's; DmEdit batch on C:\PDM-work\LS-08x-04-r1: A 215 changes / 48 files, B 98 / 29, C 80 / 27, all read back; before/after probe compare: only the listed values (plus prop_count), configurations, components, references, files unchanged. Change lists scratch\import\LS-08X-04-r1-props-actions. Next: SwKg (SW), re-probe, plans, dry run.

**0804 after SwKg (7 Nov evening):** SW's SwKg saved 223 files (`sw\0804-swkg-r1.txt`). Re-probed into `scratch\inventory\LS-08x-04-r1` (older probes renamed `-r1prekg`; the probe folder name sets the screen name, so it must end in -rN). Against the post-D10 probes: files, configurations, properties (incl. every Weight formula), references identical; components differ only in stored paths (SOLIDWORKS saved them pointing inside each pack instead of M:\ or C:\PDM-work\LS-08x-04), same files found. Plans: files.csv and partnos.csv byte-identical to before; the workbook differs only in "Original location". **Dry runs (nothing changed):** first run stopped on two things my tools didn't know yet: R8 (As Welded child has its parent's number; the importer called it a duplicate PartNo, 28 in A, 6 in B) and R3/SW1 (A's and C's numbers inside `08X04-LMW-40X40`; "name and PartNo disagree", 13 in A). Fixed: the importer accepts one PartNo on a configuration and its As Welded children (parent read from the file with the Document Manager) as a note; make_plan marks the R3/SW1 rows "decision ..." (DEC `name_differs_decided`), which the importer already takes as a note. Six earlier plans identical. Second run: **A 1 problem**: `08X04-LMW.SLDASM` still has a `LS-08X-X_TIE_BEAM_INTERFACE_PLATE` component (left out), suppressed in all 20 configurations, so its path would stay in the vault (R9 extended: SW to delete it in A's work copy). **B 28, C 44 problems, all "reused file not in the vault"**: every one is a file A (B: 28; C: 30) or B (C: 14) imports, so they clear in run order A, B, C. Notes: A 41, B 6, C 0.

**0804 A dry run passed (7 Nov, after SW removed the plate, 15:14).** Re-probe A (old one `-r1preplate`): only `08X04-LMW.SLDASM` changed (20 plate component rows gone; its stored paths now inside the pack); every other assembly's components identical. The unreferenced plate file in the pack now matches the ledger (`08XXX-PLP`, reuse, nothing copied). B, C plans identical. Dry run A: passed, 77 import, 15 reuse, 130 PartNos (all Provisional), 41 notes (28 R8, 13 R3/SW1). B 28 and C 44 problems, all reused files A/B import. B's and C's copies of 08X04-LMW keep the plate: not imported (they reuse A's). Waiting for Admin's go via the Desk; not applied.

**0804 rehearsal (7 Nov, Admin's call; scratch copy of P:\, P:\ not touched):** `scratch\import\rehearsal-0804` (vault = robocopy of P:\APEX + _Shared, 320 files; ledger copy; logs; scripts in the session scratchpad rehearse-0804.ps1, rehearse-checks.ps1). Baseline SwCheck/SwSuppDump of the three -r1 tops: all loaded, nothing missing. Per shaft, in order: dry run, Importer --apply (all checks passed), SwFixRefs --apply (63 / 63 / 33 repointed, 0 problems), SwResave-import (45 / 38 / 21 assemblies, all saved), gate (0 outside). One stop: App's SwCmd status started a hidden SOLIDWORKS between SwResave's per-file starts (SwResave refused at file 24); ended it (0 docs), resumed A from the resave; SwCmd fixed (ab0dc56: status never starts SOLIDWORKS; nothing starts it while another role holds the lock). After: SwCheck of the three +STRUCTURE tops: errors none, nothing NOT LOADED or outside; the 1 "problem" each is the ReadOnly load warning (read-only vault files, accepted in 0811). Suppression vs -r1 tops by component tree (new names mapped): A 2301 = 2301 identical; B 1953 -> 1923, C 2377 -> 2349, the only difference the 30 / 28 suppressed TIE_BEAM_INTERFACE_PLATE (08XXX-PLP) instances that B's and C's own 08X04-LMW copies had (they now use A's, plate removed). SwSuppDump: 0 configurations with anything active not loaded or missing, before or after. DmProbe of the copy: 479 APEX files all open; no PartNo on two files; 08X04-LMW-40X40 has 21..29 + 08A04-LMW-02/-03 + 08C04-LMW-05/-09; 08X04-LMW-11..20 only on 08X04-LMW; one file with a number on several configurations is the vault's 08X06-SFW-04 (same on P:\). The 320 vault files are byte-identical to P:\ after the rehearsal (the import changes no existing file); copy now 485 files (+165).

**0804 A, B, C imported into P:\ (7 Nov, 08:57-09:25Z, Grant's A14 "Go now" via Admin).** Before: P:\ identical to the rehearsal copy (320 hashes); check-outs (App): only James's GNRIC-BRW-20.SLDDRW and 08X06-DBP.SLDDRW, not used by 0804. SwCmd round lock held throughout; Desk status written at every step. Per shaft: dry run passed, Importer --apply (all checks passed), SwFixRefs --apply (63 / 63 / 33), SwResave-import (45 / 38 / 21, all saved, 0 save warnings), gate 0: same as the rehearsal. After: P:\ 485 files (+165), the 320 existing unchanged; DmProbe of P:\APEX and _Shared identical row for row to the rehearsal's (files, configurations, properties, references, components; root normalised); SwCheck of the three tops: errors none, only the ReadOnly warning, nothing NOT LOADED or outside, component trees identical to the rehearsal's (2301 / 1923 / 2349); SwSuppDump: nothing missing in any configuration. Ledger: +369 rows, identical to the rehearsal's ledger. Logs `scratch\import\import-0804-real`, importer reports `scratch\import\LS-08x-04-r1-import-report.md`, probe `scratch\inventory\vault-P-0711-after0804`. Next: App's load (after Grant's AWS login).

**0804 after the re-packs (7 Nov afternoon):** FAST-HEX old/new mass, volume, surface identical for all 39 old sizes (only the unused 'Default' changed). Re-packs probed and planned (A 77 import / 14 reuse, B 54 / 41, C 34 / 58; SW's FAST-HEX copy reused as itself, ab1a42a). SwCheck of the three tops: B, C clean; A had 7 parts (skeleton, KBEAM_S1..S6) linked to James's LS-08X-04_equations.txt. New: DialogWatch (SwCmd/SwCheck cancel the missing-.txt dialog), SwCmd unlink-equations, close-all --exit ends a hung SOLIDWORKS (ff1fe10). SW unlinked the 7 and re-packed A; probe and plan identical. D10 sheet `scratch\import\LS-08X-04-r1-properties.xlsx` (props_pack.py, ed49b53) with Admin; Desk A7-A10 for Grant. A10 (B/C SF04 per configuration) prepared, off (e74ea2e). Next: answers -> sheet -> DmEdit on packs -> SwKg (SW) -> dry run.

**0804 fastener round (7 Nov 12:42):** on Grant's checked-out FAST-NUT/WSH/HEX-8.8-HDG (P:\_Shared\_Fasteners), DmEdit batch --checked-out: NUT M16, WSH 16, HEX `ISO 4017 - M12 x 200 x 60-N` PartNos, and that configuration's Description (copied as M12x130 BOLT) set to M12x200 BOLT. Before/after probe compare CLEAN. FAST-HST3 also writable on disk, not touched.

**0804 -r1 (7 Nov):** SW's three packs (A 92, B 96, C 93 files) probed to `scratch\inventory\LS-08x-04-r1`, vault `vault-P-0711b`. Plans: A (`scratch\import\LS-08A-04-r1-import-plan.xlsx`) 78 import / 13 reuse / 1 leave out, 130 PartNos all Provisional; B with A, C with A and B (trial, scratchpad until A exports): B 54 / 41, C 34 / 58. Nothing imported twice, no PartNo on two files. Blockers: D21 bolt (A 'decide'), D9 seven vault fastener PartNos (one is a 'PreviewCfg' nut, a model slip), Weight formulas of 08X04-LMW and -40X40 still read the old LCMM files. Skeletons B/C named from decided numbers (be6c7b9). Release tools export-pdf, drawing-info --json, close tested on scratch.

**SwCmd pack-and-go (7 Nov, 8b61982):** tested on scratch (C's pre-prep top: 97/97 files in 19 s, references inside the pack). SOLIDWORKS refuses custom save-to names, so the pack keeps the path below the drive (`<target>\PDM-work\LS-08x-04Év3\...`, as the 0811 -r1 packs). Work copies re-probed after SW's round (r15): every live reference inside the work copy; only unused files (old LS-08A-04_SF02, B's SF01, grout kits) point outside. SW cleared to pack A, B, C.

**Release brief (`docs\briefs
elease-0A.md`), started alongside:** SwCmd `export-pdf` and `drawing-info` built (ba8dc53), refusals tested; the SOLIDWORKS test (scratch copies in `scratch\import\swcmd-test\drw`) waits until SOLIDWORKS is free of 0804 work.

**Vault changed again 7 Nov 10:01–10:11** (drawing revisions A → 0A, 5 new drawings, model re-saves; 08X06-SFW-04 gained Weight/Material/Finish). `GNRIC-BRW-20.SLDDRW` references a `GNRIC-BRW-20.SLDPRT` that isn't in the vault.

**B after the 10:44 save (re-probe `LS-08B-04-r12`):** SF02-UPPER: 08B04-BRP-01 ×4, -02 ×1, GNRIC-BRP copy ×4 in TIE-184-1XEC (replaced the 4 TIE-710-WELDED), TIE_80x40x8 460-WELDED ×4, 210 ×6, 385 ×2, 104-EDNCAP ×4 suppressed. The copy (`311v3\SC08\_Shared\GNRIC-BRP.SLDPRT`) hashes equal to P:\. Nothing references P:\. Grout kits gone from the top. Trial plan: the copy is reuse through the ledger but "decide" on TIE-184-1XEC only (vault GNRIC-BRW-16, ledger GNRIC-BRP-16; D31, with Grant). D18 still to do for B: 54 TIE_80x40x8 instances across the top (BRP 46, BRA 8), all configurations in the vault.

**C SF01 (7 Nov, re-probe `LS-08C-04-r11`):** 08C04-HBP-01 ×4, -HBP-02 ×2, -HBW-01 ×1 used (numbers checked free everywhere first); trial plan imports them under their own names, SF01 → 08C04-SFA-1X. Their in-context links to SF01 are broken (DM flag 1; every live reference reads 2). Scratch test `scratch\import\test-brokenlink-0711`: ReplaceReference (the importer's call) repoints a broken link; it stays broken but points into the vault. So no prep needed (unlike D12, the target is imported); clearing or relinking is Grant's modelling choice.

**7 Nov, Grant's answers:** D3, D10, D14, D21, D22 agreed (make_plan notes updated; the six earlier plans identical). Numbering is Grant's call through Admin, not James's: `scratch\import\0804-proposals-for-grant.xlsx` sheet "Proposals for Grant" (D2a/b, D16, D17, D19, D24, D25, each with a recommendation; all numbers checked free). New finds: B's `SF02-UPPERv2` holds one LED plate only (not a double); `LS-08B/C-04_WITH_SCREEN` have no number (register: "number is the place tag"); the vault now has As Welded PartNos (against D8's precedent). D10 Finish rule: counts from trial plans A/B/C-plan10 (read-only, today's vault) in the report to Admin.

**How I checked.** Read the register's 0804 rows; then a trial plan (`make_plan.py`, read-only, output in my scratchpad only) on SW's whole-folder probe of M:\ (`scratch\inventory\LS-08X-04-M-0411`), cut down to what the three v4 tops reach. The whole-folder probe holds old Pack and Go copies with the same names, so its counts are rough; the real plan comes from the `-r1` Pack and Go.

**Ready: the same tool and route as 0806.** Register numbers, place-tag folders (08Z04 → `ShaftBC`, 08X04 → `_Shared`), virtual-component flags, ledger reuse, the vault check and the Vault changes sheet all work for 0804. The trial ran without errors.

**Fixed (commit below):** the register lookup ignored ASM/PRT. 0804's K-beams have an assembly and a part with the same name (`LS-08A-04_KBEAM_S1.SLDASM` and `.SLDPRT`, 18 pairs), so each part would have been given its assembly's number. The plan now matches by name and type. Also, configuration numbers are found under the new family file the register names (`08X04-LMW`), so the split LCMM file is checked against the register. Regression: the six earlier plans (0806 A r4, B r1, C r1; 0811 A, B, C r1) come out identical.

**For Grant (through Admin): not code, decisions or prep.**

| # | What the trial found | Needs |
| --- | --- | --- |
| 1 | 11 files already carry PartNos that differ from the register: e.g. `LS-08A-04_BEAM_SF02_TOP_80x40x8_WELDED` 08A04-HBW-02 (register 08A04-SFP-02), `..._SF02_TIE_CORNER_RIGHTANGLE` also 08A04-HBW-02 (register 08X04-SFP-01), `LS-08X-04_SF02_LOWER_BRACE` 08A04-BRP-01 (register 08X04-SFP-03), `LS-08A-04_SF04` per-configuration 08A04-SFA-41..49 (register one number 08A04-SFA-4X), the interface plate 08X04-PLP-30..33 (register -PLP-04). Two files share 08A04-HBW-02. | Register or file numbers? (Plan currently prefers the file and flags the difference.) |
| 2 | Register clashes: `LS-08B-04_SF02-UPPER` and `-UPPERv2` both 08B04-SFA-2T (register says renumber); `LCMM_40x40x4_0804` 08X04-LMW-01 = LCMM config `-010` 08X04-LMW-01. | Which file is used, new numbers |
| 3 | Not in the register: the 18 K-beam parts inside the by-others K-beam assemblies (`LS-08x-04_KBEAM_S1..S6.SLDPRT`; 17 have no number, A's S1 carries 08A04-KBA-01, the same as `KBEAM_ASSY_SHAFTAv2`), the part `LS-08X-04_KBEAM_BRACKET.SLDPRT` (the register numbers the assembly), plus 9 others (3 KBEAM wall-mount expansion joints, 2 EA expansion brackets, KBEAM wall plate EA expansion joint, KBEAM packers + bolts, floor plate EA bolt to stairs, `LS-08A-04_SF02`). Some may not be used by v4 (SW's probe will say). | Numbers, or how by-others parts load |
| 4 | Tops: `LS-08x-04_WITH_STRUCTUREv4` → register says place tag (08A04 etc.). 0806/0811 instead kept the screen+structure top as `<screen>+STRUCTURE` (D31) and built a new `08x0x-STA-01`. | Which for 0804 |
| 5 | B's SF01 also has virtual components (`LOWER_BRACE^LS-08B-04_SF01` etc.); the register lists A's and C's only and has no `LS-08B-04_SF01` row. Virtual components saved out should be named as their register row (or by their number) so the plan finds them. | B's numbers; SW naming |
| 6 | 5 Weight formulas read another file's mass (as 0811 D26). | SW fixes in prep, as 0811 |
| 7 | The tops use `LCMM_40x80x8` and `LCMM_40x40x4` (not the register's `LCMM_40x80x8_SC08` / `LCMM_40x40x4_0804`) from `LS-08X-04\FRAME\_Shared` and `SC08\_Shared`, and neither file is in the M:\ probe. | SW's probe to confirm |
| 8 | Per-screen settings used for 0811 (numbers Provisional D33, no file-level PartNo D32, no As Welded PartNo D10, fastener grade/finish) aren't set for 0804; not carried over without a decision. | Decide per 0804 |
| 9 | Fastener configurations 0804 uses that the vault's `FAST-HEX/NUT/WSH-8.8-HDG` have no PartNo for (8, e.g. M12x80, M20x180, M16 nut, M16 washer): vault changes by check-out. | Listed in the plan's Vault changes sheet; done by check-out |

**Admin's calls (4 Nov, `docs\imports\LS-08X-04-decisions.md` D1–D10), now in `make_plan.py`:** D1 the file's PartNo wins, each difference flagged (the default already); D4 tops `LS-08x-04+STRUCTURE` (no PartNo) plus `08x04-STA-01` at Default, Provisional; D8 as 0811: every number Provisional, no file-level PartNo, no PartNo on As Welded (now for every steel file imported, `"*"`), fasteners 8.8 HDG as the vault. Regression: the six earlier plans still identical. Trial: A's top becomes `LS-08A-04+STRUCTURE`; 444 of 528 PartNo rows Provisional; 16 files carry a file-level PartNo (James's numbers) that D8 says go in prep, as 0811's delprop list, and the plan then writes them at configuration level. D2/D3/D7 wait for SW's list.

**D12 (SW, 6 Nov):** a part link to a file that isn't imported stops the import, even when it is marked broken. make_plan plans the linked file ("needs number"); the importer's dry run stops ("uses X, which the plan leaves out" / "isn't in the Pack and Go"). Two parts link to `LS-08A-04_SF02.SLDASM`: `SF02_TIE_CORNER_RIGHTANGLE` and `TIE_SF02_CORNER_80x40x8_WELDED`. The fix is in SOLIDWORKS (redefine or delete the plane); I check afterwards with the Document Manager, read-only. The other part links go from part to part, and they explain why `KBEAM_BRACKET.SLDPRT`, the two EA expansion brackets and `FLOOR_PLATE_EA_BOLT_TO_STAIRS` come along (D3). SW asked whether a part link to a reused vault file is repointed (`SF02_TOP_40x40_STUB` and `REAR_WALL_BRACED_SUBFRAME` link to `PLATE_LED_CABINET` = `GNRIC-LPP`): yes, the same code path as components, but untried until now (in earlier imports both ends were reused). Tested on scratch copies (`scratch\import\test-partlink-0611`): DmEdit replace-ref (the importer's ReplaceReference) repointed both links to a copy of GNRIC-LPP, and they resolve. SwCheck after import confirms that SOLIDWORKS rebuilds the feature.

**D5 (SW, 6 Nov):** "^" isn't allowed in a file name, so the virtual parts are being saved by their register numbers. make_plan now gives a file already named by its number (no PartNo inside, no register row) that number (commit ceb1093; the six earlier plans unchanged). But A's first one, `08A04-SFP-01.SLDPRT` (LOWER_BRACE), carries the file-level PartNo `08A04-HBP-02` (James's) and the Description "SHS 40x40x4 HORIZ PART x21". Under D1 the plan would rename it to `08A04-HBP-02`; D8 deletes the file-level PartNo. Asked Admin: (a) name each part by the PartNo it carries (my suggestion), or (b) keep the register numbers and delete the carried PartNo in prep. SW asked to check the body (HORIZ vs LOWER_BRACE) and to hold C. **Admin's answer: (a)**: each saved-out part is named by the PartNo it carries (register number only where it carries none). The file-level PartNo is deleted in prep (D8), and the plan writes it at configuration level, Provisional. No code change needed. To do once all six are saved: the list for James from a read-only probe (register name, register number, number carried, new file name), because the plan can't link a saved-out file back to its register row. `LS-08A-04_SF01.SLDASM` still lists the virtual LOWER_BRACE; I re-check once it's saved.

**A after SW's prep (6 Nov evening): re-probe and trial plan.** Read-only probes of the three work copies and a fresh one of P:\ (APEX, _Shared), all in my scratchpad. Trial plan on A with `--carried scratch\inventory\LS-08A-04-0411` (new option, below).
- (1) The three saved-out parts: `08A04-HBP-01`, `-HBP-02` and `-HBW-01` exist only as A's file names. No file in A, B, C or the vault carries those numbers. Other number clashes in A: `08A04-HBW-02` on BEAM_SF02_TOP and on SF02_TIE_CORNER_RIGHTANGLE (D2). `08A04-KBA-01` on `KBEAM_ASSY_SHAFTAv2.SLDASM` and on the part `LS-08A-04_KBEAM_S1.SLDPRT` (new: two files with the same number; the importer would stop). `STOCK-LMP-10` on both member files. `08X04-LMW-11..20` on both LCMM families.
- (2) Grout: `GROUT+ANCHOR_BOLTS.SLDASM` (holding the virtual `Assem1`) and `GROUT.SLDPRT` are still in A's folder, but no assembly uses them. They drop out at the `-r1` Pack and Go. No other Assem1.
- (3) Part links: none to a file outside A's work copy. The three new parts link in-context to `LS-08A-04_SF01.SLDASM`, which is imported, so the importer repoints them. They could be broken as D12 for tidiness, but it isn't needed. The old `LS-08A-04_SF02.SLDASM` is no longer used by anything (drops out at `-r1`).
- SF01 still lists its components as `08A04-SFP-01/05/06` (the names before SW's DmEdit rename), so the plan sees the three HB files as unused. As SW says, Grant opens and saves SF01 in SOLIDWORKS; then I re-probe.
- **New: `make_plan --carried <pre-prep probe>`.** D8 deleted James's file-level PartNos in prep, so a plan of the work copy fell back to the register numbers, against D1. With `--carried`, a file with no PartNo now that had one at file level in the earlier probe keeps it, at its single top-level configuration, Provisional. More than one top-level configuration is an issue, not a guess. The six earlier plans are identical.
- Still for prep or decisions (A): split families `LCMM_40x80x8_SC08` (→ 08X04-LMW, as 0806/0811), `LCMM_40x40x4_0804` (08A04/08C04/08X04-LMW), `MEMBER_SHS_40x40x4` (GNRIC-LMP + LMW, cf. 0806 decision 5), `TIE_80x40x8` (repoint to the vault's GNRIC-BRP/BRA, as 0811 D30). `TIE_40x40x4` → `GNRIC-BRP-01` with an As Welded PartNo (D8). `PLATE_FLOOR` has configuration FP-574x180, which isn't in the vault's GNRIC-PLP. `hex bolt gradeab_Custom ISO` would become FAST-HEX-8.8-HDG beside the vault's. `LS-08A-04.SLDASM` (the screen: Roof, Rear Wall, two Side Walls) is classed as steel and named 08A04, and the walls carry register SF numbers. D4's new `08A04-STA-01` isn't built yet. 11 parts need numbers (D3).
- **James list, A: `scratch\import\0804-james-list-A.xlsx`** (first draft, 59 rows, 40 to check): register name, register number, number carried before prep, file now, new file name, PartNo the plan writes, and the D1/D2/D3/D5 notes.

**D15–D23 (Admin, 6 Nov), in `make_plan.py` as proposed:**

| Item | What the plan does |
| --- | --- |
| D15, D18, D21 | Blocks the plan if `-r1` still holds `LCMM_40x80x8_SC08`, `TIE_80x40x8` or the M12x200 custom bolt (SW splits, repoints, or adds the vault configuration) |
| D22 | New "screen file" class: `LS-08x-04.SLDASM`, the roofs, and the walls (B and C share the `LS-08BC-04` walls) keep their names, with no PartNo, at `APEX\SC08\LS-08X-04`. A screen file that carries a PartNo is "decide" |
| D3 / D23, my proposals, Provisional | K-beam parts `08x04-KBP-01..06`. Bracket families `08X04-BKA-01..04` and `08X04-BKP-02..05` (four plate variants). `08X04-BKP-01` (L=150 EA bracket), `-06` (57°), `-07` (90°). `08B04-BKP-02` (L=250, B), `-03` (61°, B). `08X04-PLP-05` (wall plate EA expansion joint), `-06` (floor plate EA bolt to stairs). KBEAM PACKERS + BOLTS is a modelling group |

New in the tool: config `"@top"` in a decision means the file's single top-level configuration; with several, the one the screen uses. The six earlier plans are identical.

**D20 answered:** no v4 top uses `PLATE_FLOOR` FP-574x180 (A, B, C each use FP-150X200, FP-200x200 and FP-350x200, all in the vault). Nothing to do.

**James list updated** (`scratch\import\0804-james-list-A.xlsx`, new first sheet "Suggestions for James"):

| Item | Suggestion |
| --- | --- |
| D16 | 40x40 LCMM's 08X04 numbers (-11..20) are the same as the 40x80 family's, so one set must be renumbered |
| D17 | `GNRIC-LMW` |
| D19 | `GNRIC-BRP-01` as its own file |
| D2 | `RIGHTANGLE` to an 08X04 number |
| Bracket | Its 180 variants are crossed between the assembly and the part |
| Shared parts | Four shared parts carry 08A04 numbers but A, B and C all use them |

Next: SW's list via Admin, then the `-r1` plan (step 5). The probe of each `-r1` must be named `LS-08A-04-r1` etc. (the plan takes the screen from the folder name).

## Earlier: J2 / J3 property update (James's notes 28 Oct, plus D17)

**7 Nov: new change list from James's suggested descriptions (Grant agreed).** The vault changed again on 3, 4 and 6 Nov (PDM check-ins: 253 files, drawings plus 286 property values on 60 sheet files, e.g. `LS-08A-06 SUB FRAME 1 TOP WELDED ASSY`, 32 FAST-HEX PartNos, As Welded PartNos on GNRIC-LM (24) and GNRIC-BRP (7), GNRIC-BRP TIE-184-1XEC now GNRIC-BRW-16, DrawingRef gone on 08A11-SFA-2B/2T/3B), so `--since vault-P-2910` stopped. Rebuilt from a fresh read-only probe `scratch\inventory\vault-P-0711`:
- `props_sheet.py vault-P-0711 … --since vault-P-2810` → `scratch\import\vault-props-J2J3-0711-base.xlsx` (256 rows; changes since 28 Oct kept as current). props_sheet now accepts a D17 PartNo already in the vault if it matches (5 did); it stops if one differs. Regression: the 28 Oct and 29 Oct sheets reproduce identically.
- `tools\importplan\props_overlay_0711.py` lays James's 98 Descriptions over it, fixes Grant's slips (`08X11-LMW-02` SUB-ASSY 2; `08C11-HBA-01..03` without WELDED) and adds James's 5 notes. Where the vault's Description changed since 28 Oct (52 rows: 30 differ only by "WELDED", 14 have no LS- prefix, 8 other wording) the vault's value is kept and James's text shown, for Grant; `--james-wins` takes James's.
- `props_actions … --since vault-P-0711`: kept version `vault-props-J2J3-0711-actions.tsv` 287 changes in 108 files (Description 98, Weight 134, Finish 22, PartNo 4 nuts/washers, DrawingRef 29); James-wins `…-0711-jameswins-actions.tsv` 296 in 109 (Description 107). No existing Finish or Weight is overwritten. 27 of the Weights are on FAST-HEX configurations numbered on 6 Nov (new rows, not on the 28 Oct sheet).

Admin's job, agreed with Grant: Finish once at file level, Description and Weight per configuration (as James's `08A11-SFA`, Weight `"SW-Mass@@<config>@<file>"`), every DrawingRef deleted, drawings left out, As Welded listed only. No overnight run: Grant goes through the sheet with James first. Nothing touches P:\ until Grant has checked out and Admin says go.

**Step 1, sheet: done.** `tools\importplan\props_sheet.py` (read-only, from a DmProbe of P:\APEX and P:\_Shared, plus the ledger for old names) wrote `scratch\import\vault-props-J2J3.xlsx` from a fresh probe `scratch\inventory\vault-P-2810` (identical to the post-import probe). 195 rows (0806 62, 0811 43, Shared 70, fasteners 20 incl. the 9 D17): complete 5, pre-filled 81 (54 with a guess marked to check), blank 109 (Finish 100, Description 22). Weight is pre-filled on every row (formula). DrawingRef: 31 rows, all to delete (sheet DrawingRef). As Welded: 70 configurations, listed only. Questions to Admin: file-level copies once moved to the configuration, configuration-level Finish once moved to file level, file-level-PartNo files, fasteners in or out, D17 count (doc lists 10, vault uses 9), M8x55 described as M8x50, "ASSYY" typo, 0806 SFA-1B copying "ASSY B".

Admin's working assumptions until Grant and James answer (28 Oct): leave file-level copies, keep configuration-level Finish, file-level PartNo stays at file level, 9 D17 PartNos. Fasteners' Description/Finish/Weight are in the sheet as pre-filled (Q4 still open).

**Step 2, writer: done and tested on scratch.**
- `DmEdit batch <actions.tsv> <root> [--checked-out]`. Pass 1 writes nothing unless every file is inside the root, exists, is writable, is outside Dropbox and `.pdm`, and every old value still matches the probe. Pass 2 goes file by file: log old -> new, apply, save, re-open, check that each change landed and nothing else changed; it stops at the first failure.
- `--checked-out` (Admin approved 28 Oct) is the only way to write under P:\, and then only for the files on the list, only when none is read-only, never `.pdm`. Single setprop/delprop still refuse P:\.
- `props_actions.py <sheet> <probe> <out.tsv>` turns the sheet into the change list: blank proposals are skipped, unchanged values left out, Finish must agree across a file's rows.
- `props_compare.py <before> <after> <tsv>`: every property difference must be on the list; files, configurations, components and references must be unchanged.
- Trial on a fresh scratch copy of P:\APEX + _Shared: 288 changes in 106 files (Description 97, Weight 110, Finish 41, PartNo 9, DrawingRef deleted 31), all read back. The compare is clean. A second run refused (old values no longer match). Read-only copies refused.
- Guard tests: P:\ without the flag refused. P:\ with the flag refused while read-only. `.pdm` refused. Outside the root refused. Single setprop on P:\ refused. All 106 P:\ targets were read-only during the tests, so nothing could be written there.
- Re-run after Grant and James edit the sheet: fresh DmProbe of P:\APEX and P:\_Shared, then `props_actions.py`, then batch, then probe, then compare.

**Step 3, rehearsal with SW's units change (29 Oct): done, all checks pass.** Weight: SW's read-only `SwUnits --weights` pass (`rehearsal-J2J3\weights-all.txt`) shows all 110 Weights set by the batch evaluate to a number in kg (props_weights: 110 / 0 wrong / 0 unchecked), and the 470 values read by both passes agree with SwKg's. MDL-HEX-BOLT-WASHERS-NUTS-GNRIC crashes SOLIDWORKS on a read-only open in the configuration loop; it does the same on P:\, and it has no Weight. SW's units recheck: only mass units changed (6 MMGS files also changed system).
Fresh scratch copy of P:\APEX + _Shared at 8:21, in `scratch\import\rehearsal-J2J3\vault` (181 files).
- Before the writes, the copy's probe matched vault-P-2810 exactly.
- DmEdit batch: 288 changes in 106 files, all read back. props_compare (probe0 vs probe1): CLEAN.
- SW's SwKg on the copy: 107 files switched to kg and saved, 74 already in kg (not saved), 0 failures.
- props_compare after SwKg (probe1 vs probe2): no property, configuration or reference changed.
  - Component rows changed only because SOLIDWORKS replaced DM's stale pre-import component names and paths with the vault names. Components not in their assembly's reference table went 127 -> 4, all 4 in 08X06-LMW, which was already kg and not saved.
  - props_compare now normalises component stored paths, as it does references.
- Weight (`props_weights.py` on SwKg's output): 94 of 110 evaluate to a number, 0 wrong. 16 are in files SwKg didn't save. SW is writing `weights-all.txt` (SwUnits --weights, read-only) for every file.
- SwCheck (root = the copy) and SwSuppDump of all 6 +STRUCTURE tops, in `rehearsal-J2J3\swcheck\`:
  - opened with no errors;
  - every loaded component is from the copy;
  - only part links (HB-SKEL, 08X06-SFP-03, 08BXX-MSP-01) load from P:\, read-only;
  - SwSuppDump's P:\ rows are all suppressed and unloaded;
  - asked SW about its "COULD NOT SHOW" lines.
- P:\ was not touched by the rehearsal.
- Scripts: the session scratchpad's props-rehearsal.ps1 and props-rehearsal-after-sw.ps1.

**P:\ changed on 29 Oct, 9:46–9:47, not by Dev or SW (Admin is asking Grant who).**
- 20 new drawings, plus 2 PDFs that aren't read-only (10:46).
- 44 property values changed on 15 existing files, mostly file-level Description, Finish, Weight and Material on 0806 A, 08X06 and 08A11-SFA.
- Four formulas point at another file: SFA-1B and SFA-2T Weight -> SFA-1T; HBW-03 Material and Weight -> HBW-02.
- 11 assemblies re-saved: DM component names refreshed. 08A06-STA-01 gained 6 MDL-SPLICE-JOINT-GNRIC [M14] instances.
- Probe: `scratch\inventory\vault-P-2910`.
- `props_actions --since <sheet's probe>` (68f72e6) now stops if any Description, Finish, Weight, PartNo or DrawingRef on a sheet file has changed since the sheet was made.
- New sheet (Admin, 29 Oct): `scratch\import\vault-props-J2J3-2910.xlsx` from `props_sheet.py vault-P-2910 data\rename-ledger.csv <out> --since vault-P-2810` (654d7e3).
  - Changed values are kept as current: 26 rows marked, 44 values on a "Changed since" sheet, the 4 above flagged "needs fixing by James", 16 file-level values flagged "left as is until Grant decides".
  - 274 actions, none touching a value changed on 29 Oct.
  - The 28 Oct sheet is unchanged; without --since it is reproduced exactly.
- Real run from the new sheet: fresh probe, then `props_actions <sheet> <fresh probe> <tsv> --since vault-P-2910`, then batch `--checked-out`, then probe, then compare.

## Earlier: 0811 import (brief `docs\briefs\import-0811.md`)

**Step 3 (tools read drawings): done for the Document Manager tools; the SOLIDWORKS-side check waits for SOLIDWORKS to be closed** (Grant had it open for the Pack and Go). Tools built on the laptop (`tools\build.ps1`: all six built).

Test set: the SOLIDWORKS 2024 `samples\introsw` files copied to `C:\PDM-work\drawtest\src` (stored paths point at an old `F:\samplefiles\...`, like APEX's old paths). Test vault `C:\PDM-work\drawtest\vault` (not `P:\`). Plan, report and ledger in `scratch\import\drawtest\` (not `data\`). Probes `scratch\inventory\drawtest-src`, `-vault`.

| Tool | Before | Now | Tested |
| --- | --- | --- | --- |
| DmProbe | Read drawings, but logged an E_FAIL line per drawing (configuration list) | Skips the configuration list on drawings | Yes: 4 drawings, all references read |
| Importer | **Crashed on drawings** in the formula step (configuration list, E_FAIL), after copying | Skips configurations on drawings; stops if a PartNo row is on a drawing; a left-out file a drawing reaches only through its model is a note, not a problem | Yes: 9 files incl. 2 drawings renamed and moved, 22 references repointed, re-read all inside the test vault; the PartNo-on-drawing stop tried |
| DmEdit `replace-ref` | Would crash on a drawing (configuration list) | Reads components only on assemblies | Yes, on a test-vault drawing |
| SwCheck | Opened a drawing as a part (fails) | Opens it as a drawing; the "documents in memory" list shows where each model loaded from | **No** (needs SOLIDWORKS closed) |
| SwFixRefs | No configuration use; should work on drawings | Unchanged | **No** (needs SOLIDWORKS closed) |
| Plan tool | Named a drawing after its alphabetically first reference | See below | Yes, on the samples |

**What I learned:** the Document Manager lists a drawing's references as the drawn model **plus everything inside it** (the bolt-assembly drawing lists the assembly, bolt, nut and washer). Reference status `2` is the normal value on every file. ReplaceReference and Save on a drawing work (App hadn't tried them).

**Plan tool and drawings:** no PartNo rows (unchanged). Model = the reference with the drawing's own name, else the only one not inside another; otherwise "decide" with the question. Named after the model's new name, in the model's folder (unchanged). New notes: "drawing also shows X" when it reaches other models; "its model is already in the vault: the drawing is a new file beside it". A drawing already on `P:\` is still caught by the Importer ("a file named ... is already in the vault"), because drawings added from the PDM page aren't in the ledger.

**For step 5 (Admin, 25 Oct):** only SOLIDWORKS files, plus files a model references by name (the end plate's `LS_08A-11_Tie_Bar_equations.txt`), go to `P:\`. Loose CSV, PDF, STEP, SAT, TXT are listed in the plan as left out (the probe lists only SOLIDWORKS files, so the plan needs a list of the other files in the Pack and Go). The equations .txt's home is a question in the plan, not a choice.

**Drawings named by the configuration they show (Admin's proposal to Grant, 25 Oct; not built, waiting for Grant):** the Document Manager can read it. `GetViews()` gives every view with its sheet, model file **name** (no folder) and configuration (`ISwDMView2.ReferencedDocument` / `ReferencedConfiguration`). Tried read-only on the 4 sample drawings and the 2 test-vault drawings (throwaway program in Dev's scratch folder). Findings:

| | |
| --- | --- |
| Several views per drawing, mixed | A drawing can show several models and configurations (the bolt-assembly drawing has assembly and part views; one sample has views on 3 sheets) |
| Odd configurations | An alternate-position view names its own configuration (`AltPosition_Default_1`), which isn't one of the model's real ones |
| Names not updated by repointing | After the test import, the vault drawings' views **still name the old files** (`bolt-assembly.sldasm`), though the references point at the new ones. To check in SOLIDWORKS (SwCheck) whether that matters |
| Weldments | Unknown until real data: a view may name `Default` while the PartNo sits on `Default<As Machined>` |

Proposed rule (for Admin, not decided): take the views' (model, configuration) pairs, dropping configurations the model doesn't have; find each pair's PartNo; the drawing's name already equal to one of them = confirmed; else exactly one PartNo = rename to it; else "decide" with the pairs listed. An old-named drawing whose PartNo another drawing already carries = left out and listed. Folder beside the model. DmProbe would write a `views.csv`.

**SOLIDWORKS checks (25 Oct, done):** test vault: SwFixRefs (list only) 0 stored references outside; SwCheck on both drawings: no errors or warnings, all inside the vault (the old names left in views don't matter). `08C11-SFA-3T` after SW's repoint: passes, no "not the same document", loads C's `SF03-UPPER`. **Bug fixed:** the laptop has SOLIDWORKS 2024 (`SOLIDWORKS (2)`) beside 2026; the plain `SldWorks.Application` started 2024, which refused 0811 files (swFutureVersion). SwCheck and SwFixRefs now start the newest install and print its version (932b66a).

**Plan tool for 0811 (built 25 Oct; decisions in `docs\imports\LS-08X-11-decisions.md`):**

| Decision | In the plan tool | Trial on today's work copies (`scratch\inventory\LS-08x-11-r0`, not `-r1`) |
| --- | --- | --- |
| D2 | DmProbe writes `views.csv`; drawing named by the PartNo its views show (kept / renamed / decide), in the model's folder. A view still naming a repointed model falls back to the drawing's own reference, with a note | A, B, C: every numbered drawing keeps its name beside its model; `08C11-SFA-3T` resolved to C's `SF03-UPPER` |
| D3 | A's 9 older drawings left out (listed) | 9 left out |
| D4 | Replaced by D20: C's `SF03-UPPER` and the `08C11-SFA-3T` drawing are left out | |
| D8, D9 | James's numbers, Provisional, per shaft (B's `SF01-LOWER` gets `08Z11`, D20) | D9 letters confirmed by SW |
| D12 | `PLATE_Bolting_Connector` configurations `GNRIC-MSP-02/03/11/14`, Provisional | |
| D13, D23 | Splice kit and hex bolt kit are modelling groups, named by the decision: `MDL-SPLICE-JOINT-GNRIC`, `MDL-HEX-BOLT-WASHERS-NUTS-GNRIC` in `APEX\GNRIC` | A imports both; B, C reuse |
| D17 | New "Vault changes" sheet: configurations of vault files that imported files refer to, with no PartNo in the ledger | A: exactly D17's 10. B, C: none (A brings the kit) |
| D19 | `--with <A probe> <A files.csv>` (repeatable): files A imports are **reuse** in B and C (their files must point at them), and each copy's configurations and PartNos are compared with A's | B, C: 8 files each, no differences |
| D20 | B's 5 identical subframes named `08Z11-SFA` (family, `-1A`/`-1B`), `-2B`, `-2T`, `-3B`, `-3T` in `LS-08X-11\ShaftBC`, Provisional; their drawings follow (D2). C keeps its own 5 files in `-r1`; the plan makes them **reuse of B's files** (`same_as`, needs `--with` B), so SwFixRefs repoints C's STA at B's. Any difference from B's file (configurations, PartNos with only the B/C shaft letter blanked, as D20 decides; everything else raw, or children per configuration) stops the plan (`decide`). C's drawings of them are left out and listed | B: 5 files, 6 drawings to `08Z11`. C: 5 files reuse, 6 drawings left out; on 2510 no differences. Mock with a changed PartNo, child count and child config: all 3 stopped |
| D21 | An equations `.txt` still linked in `-r1` is "decide" (unlink it; not a vault file) | none linked in today's probes |
| D22, D25 | `08x11-STA-01` PartNo at Default, Provisional; "decide" if the STA has any file-level property (D25: all 7 go, Description sits at Default) | No STA in today's probes (they predate D7), so tested on a mock: Description, Part Number and PartNo all flagged. (Earlier note here said A's STA was flagged: wrong, it isn't in the probe) |
| D14, D28 | Files named as the vault: `08X11-LMW` (01A/01B/02A = `-01..03`, A imports, B and C reuse), `08B11-LMW-01` (B), `08X11-DBP-01` (A imports, C reuses), `08B11-DBP-01` (B). The old `LCMM_40x80x8_SC08` and the 2-size plate `LS-08X-X_PLATE_TIE_BEAM_INTERFACE` still there = "decide". The 4-size plate `LS-08X-X_TIE_BEAM_INTERFACE_PLATE` reuses vault `08XXX-PLP` from the ledger (D28); ledger reuse rows compare nothing (no mass, configurations or PartNos) | Mock -r1 of A: `08X11-LMW` and `08X11-DBP-01` named and filed right (`LS-08X-11\_Shared`), PartNos from the file; old plate stopped. 2510: the 4-size plate's 4 configurations and PartNos match the ledger (checked by hand) |
| Vault check (Admin, all screens) | `--vault <probe>` (fresh read-only DmProbe of `P:\APEX` and `P:\_Shared`, never `.pdm`): every ledger reuse row's vault file must be there with each configuration this screen uses, and the vault PartNo must equal the ledger's and any PartNo already in the copy; else "decide". No mass or geometry. Without `--vault`, one issue says the ledger rows weren't checked. No ledger PartNo and none in the vault = the Vault changes sheet (D17), not a stop | Probe `scratch\inventory\vault-P-2510d` (94 files). 0806 regression A/B/C: all reuse except B's expansion-joint bracket (copy has the live `08B11-MSW-01`, vault `08BXX-MSW-01`, decision 9); 0811 B: the same bracket (`PLATE ONLY`: copy `08B11-PLP-01`, vault `08BXX-PLP-01`). Admin chose (b): `replaced_partnos` for this one file in LS-08B-06 and LS-08B-11 makes the copy's old numbers a note tied to decision 9 (ledger and vault must still match). Now the regression is all reuse, and 0811 B's bracket is reuse with the note (2dae134). 0811 4-size plate passes (D28). Mock vault: a missing file, missing configurations and a changed PartNo all stopped |
| DM stale configuration (SW, 26 Oct) | After Replace Components, DM reports the replaced instance's old configuration. `--swcheck <SwCheck output>` (repeatable): where DM and SOLIDWORKS disagree on what an assembly configuration uses, SOLIDWORKS' list is used (for this screen and the `--with` screens) and the assembly gets a note; assembly configurations no SwCheck covered are listed in one issue. `tools\importplan\swcheck_used.py` also compares a probe with SwCheck output on its own (`--ledger` maps the old names DM keeps inside vault files) | 0811 work copies (2510d/e) vs SW's SwCheck of `08X11-LMW` and `08B11-LMW-01`: the plate is `PL_180x140-Perpendicular slots` in DM, `PL_200x140` in SOLIDWORKS, in all 3 LMW configurations. 0806 vault (`vault-P-2610` vs the B and C `P:\` SwChecks of 24 Oct): 28 / 26 assembly configurations compared, 2 differ, the same plate in `08X06-LMW` [02A] and `08X06-SFW-01` [Default]. 0806 A on `P:\` (SW's `swcheck-vault-LS-08A-06+STRUCTURE.txt`): 29 compared, the same 2 differ, all of A's own assemblies match. 0811 pre-r1 full trees vs 2510e: A 22 compared, 2 differ (the plate in `08X11-LMW` 01A, 02A); B 24 / 3 and C 22 / 3: the plate, plus `SF01-UPPER` [Default] where one tie is `TIE-460-WELDED` in DM, `TIE-385-WELDED` in SOLIDWORKS (SW confirmed: 3 x 385 + 11 x 460 in A, B and C; DM stale in B and C) |
| D10 | SW splits the brace in `-r1`: `08X11-DBP-01` (A, C) and `08B11-DBP-01` (B). The old `LS-08X-11_BRACE` still there = "decide"; a PartNo on an `<As Welded>` configuration of the new files = "decide" (prep deletes James's `-BRP-01`) | Mock (brace renamed in a copy of A's probe): both `-BRP-01` PartNos flagged |
| D26 (Weight formulas) | Flag (doesn't block): each Weight formula must read its own file; `-r1` reports any still foreign. New flag: an imported file's Weight formula reads another file's mass (the Importer only rewrites this plan's renames) | 10 flags: B `SF01-UPPER`, `SF02-UPPER` (the shared `08Z11-SFA-2T`) read A's; C's beams and `SF01-UPPER` read B's; A `TIE_BEAM_2.SLDPRT` reads its assembly; splice kit reads the plate |
| Other files | `others.csv` in the probe; loose non-SOLIDWORKS files listed as left out; an equations `.txt` is a "decide" question; a linked file of a reused part is left out | Hilti `.stp`: left out (its part is in the vault) |

Run order this needs: A dry run, A apply, then B (its reuse rows need A's files in the vault), then C.

Waiting on SW's prep before `-r1`: D7 (STA), D14 (LCMM split), repoints of ties, post and member to their vault names, the two interface-plate files sharing a new name, D16, D21, D24 (post repoint), D10 (brace split), D25 (all 7 file-level properties). Until the beams are saved in SOLIDWORKS, they still name the old post, so the plan sees `08XXX-HBW-01` as unused and leaves its drawing out; `-r1` should fix that. D15 (no old grout kits), D10 (no unsplit brace) and D14 (no old LCMM or 2-size plate) are "decide" rows if `-r1` still has them, so the export stops on them.

D29 settled (Admin, 26 Oct): shaft codes stay (08Z11 for D20, 08X11 for A+C), hold lifted. D28 done: Grant fixed the drain hole in vault `08XXX-PLP` by check-out. Fresh vault probe `scratch\inventory\vault-P-2610` (94 files): configurations and PartNos identical to `vault-P-2510d`; 0811 A on 2510 passes the vault check. Re-probe `P:\` again right before the `-r1` plans.

**-r1 A, first plan (26 Oct, no SwCheck yet, drawings not copied in):** `scratch\import\LS-08A-11-r1-import-plan.xlsx`, vault probe `vault-P-2610b` (unchanged). 40 files: 17 import, 17 reuse, 3 modelling groups, 1 keep name, 1 drawing; 9 Vault changes (D17 fastener PartNos). Clean: D10 (`08X11-DBP-01`, no As Welded PartNo), D14 (`08X11-LMW`, old LCMM and 2-size plate gone), D15, D21, D25 (STA has no file-level properties), D26 (splice kit now a note), vault check. Still stopping: `TIE_80x40x8` (D30: SW repoints every instance to the vault's `GNRIC-BRP`/`GNRIC-BRA` and redoes -r1 for all three; the plan stops on any left). D31 in: the tops become `LS-08x-11+STRUCTURE` in `APEX\SC08\LS-08X-11`, no PartNo (A's `-r1` top has no properties). App confirmed `pdm.exe` reads only the reference table. Pack and Go layout `PDM-work\LS-08A-11Év3\...` is the same as 0806 B/C: no move needed. Component paths into other work copies: the Importer and SwFixRefs match by file name, and the after-import gate reads the reference table, so no false stops.

**-r1 planned (26 Oct).** Vault probe `vault-P-2610c`; all three with `--swcheck` (the 3 `-r1` tops) and `--vault`; plans and exports in `scratch\import\LS-08x-11-r1-import-plan*`.

| Screen | Files | Import | Reuse (vault / earlier screen / D20) | Left out | PartNos (Provisional) | Decide | Dry run |
| --- | --- | --- | --- | --- | --- | --- | --- |
| A | 55 | 36 | 19 / 0 / 0 | 0 | 25 (9) | 0 | 1 problem: `08A11-HBW-03` on TIE_BEAM_3 at both config (As Machined) and file level |
| B | 61 | 33 | 21 / 6 / 0 | 1 (`08X11-DBP-01`, carried along) | 21 (9) | 0 | only "reused file not in the vault" for A's 6 (expected before A is applied) |
| C | 49 | 18 | 19 / 7 / 5 | 0 | 11 (3) | 0 | only "not in the vault" for A's 7 and B's 5 (expected) |

**D32 (26 Oct):** plan writes the beams' numbers at the As Machined configuration, Provisional (beam 1 added, `D32`); a file-level PartNo still on any of the 9 beam parts = "decide". `DmEdit delprop <file> <config|@file> <name>` added (deletes, saves, re-opens and checks it's gone; DmEdit now refuses to write anything under `P:\` or `C:\PDM\`). Tested on a scratch copy of A's TIE_BEAM_3: only that property changed (probe before/after). D32 widened (Admin, 26 Oct): every new import with a file-level PartNo is "decide"; the beam assemblies `08x11-HBA-01..03` and `SF01-UPPER` move to Default, Provisional. Full delprop set for SW: `scratch\import\0811-r1-D32-delprop.csv` (24: A 7, B 10, C 7). Real -r1 now: 7 / 10 / 7 decide; mock with the 24 deleted: 0 decide, every James number at configuration level.

**Final -r1 run (26 Oct, after SW's 27 D32 deletes; D33 on):** plans A 55 / B 61 / C 49 files, 0 decide; PartNos 22 / 18 / 8, all Provisional. Plan fix: a decided number names the file before the register (TIE_BEAM_2/3 were about to be named HBP-01/HBP-02). Dry runs: A clean; B / C only "not in the vault yet" for A's / B's files. Rehearsal (scratch copy of P:\): A, B, C import, SwFixRefs (15 / 16 / 7 repointed) and gate all pass; probe 0 outside, 0 broken. **Stopped before P:\:** SwCheck of the rehearsal tops: errors=none, all paths inside, but 155 / 156 / 183 components NOT LOADED (state unreadable). They are exactly the components shown suppressed before import (A 173+155 = 328, etc.); every unsuppressed component loads (1381 in A, same as before). 0806 on P:\ had 0-1. 08X11-LMW opened on its own after import is clean in all 3 configurations. Reported to Admin; not applied.

**Cause and fix (26 Oct).** Bisect (A, scratch): -r1 top 0 not loaded; after Importer 163; after SwFixRefs 135; after a SOLIDWORKS resave of 08X11-LMW and 08A11-SFA, 0. The Importer's Document Manager renames leave stale instance names in the assemblies (NeedsRegen); on a configuration switch SOLIDWORKS loses the suppression of the renamed components (08A11-SFA PART 1 -> PART 2: 9 components in 08X11-LMW-9 active with no path). New read-only `tools\SwSuppDump` shows it (every configuration of every sub-assembly). Fix: SwResave (SW's) of every imported assembly after SwFixRefs. Full rehearsal with it (`rehearsal3`, legacy SwResave one file per start): every resave saved, gates 0, SwCheck A / B / C 0 not loaded (328 / 365 / 328 suppressed, as before import), SwSuppDump nothing missing in any configuration. Admin approved SwResave on this import's new files only; SW built `SwResave-import.exe --import <files.csv> <vaultRoot>` (allow-list, order from references). 0806 on a scratch copy of P:\: SwSuppDump of the 3 tops, every sub-assembly configuration: only the known `08BXX-MSW-01` in 08B06-STA-01 (Grant confirmed fine); no latent fault.

**0811 A, B, C imported into P:\ (26 Oct, 10:26-10:50, Grant's OK via Admin).** Rehearsal 4 first (SwResave-import, scratch): clean. P:\ unchanged since vault-P-2610d (re-probe 2610e identical). Per screen: Importer --apply (all checks passed), SwFixRefs --apply (15 / 16 / 7), SwResave-import (15 / 13 / 6 assemblies, all saved), gate 0. SwCheck of the three P:\ tops: errors none, 0 not loaded, 0 outside, 0 work/inbox paths, 328 / 365 / 328 suppressed (as before import); A and B report only the accepted ReadOnly warning (from read-only vault files they use). SwSuppDump: nothing missing in any configuration. DmProbe of P:\APEX after: 177 files all open, 438 references all inside P:\ (the fastener links resolve in P:\_Shared\_Fasteners). Ledger: 135 rows (A 58, B 51, C 26). Logs in the session scratchpad (import-P-0811*). Not done: D17 fastener PartNos (Grant's check-out); App's load.

Vault changes (D17), all from A: 9 fastener configurations need a PartNo by check-out (`FAST-HEX` M10x140, M10x60, M6x50, M8x55, M8x90; `FAST-NUT` M6, M8; `FAST-WSH` 6, 8); only M10x60 is reached by the tops. Open: James's beam numbers sit at file level, so the plan carries them onto the `<As Welded>` configurations too (0806: As Machined only); asked Admin.

Rehearsal (trial, not `P:\`): A, B, C applied in order into a scratch copy of `P:\APEX` + `P:\_Shared` with a copy of the ledger (A's TIE_BEAM_3 file-level row dropped): all checks passed; probe of the result: 181 files, all open, 438 references, 0 outside the vault, 0 broken; C's STA points at `ShaftBC\08Z11-*`. SwFixRefs not run (SOLIDWORKS open).

Gates made strict (Admin): the Importer's after-import check fails on any reference under `C:\PDM-work\` or the Pack and Go, even to a left-out file, and its pre-check now stops (was a warning) on a left-out file still named by a suppressed component; the SwFixRefs gate (no `--apply`) fails on any stored link outside the vault. Built; not yet seen failing on a real case.

Run order with D20: plan A, export; plan B `--with` A; export; plan C `--with` A `--with` B. Apply A, then B, then C (C's reuse rows need B's `08Z11` files in the vault).

**Next:** plan from SW's `-r1` probes, dry run, report to Admin.

## Earlier: 0806

Screen 06 (A, B, C) is imported and loaded in the PDM. Small tool fixes noted for later: SwCheck counts the ReadOnly warning on a PDM vault, and it misreads the `08BXX-MSW-01` component as not loaded (Grant confirmed it's fine).

## 0806 B and C: planning history (brief `docs\briefs\import-0806BC.md`)

**Step 4 (24 Oct):** planned from `-r1` (`E:\PDM-work\LS-08B-06-r1`, `-C-06-r1`) with the ledger and `data\` register. Reuse added to the tools (94b3465): `export_actions` writes `reuse` rows, the Importer checks each reused file is in the vault and points the new files at it (no copy, no change, no ledger rows), SwFixRefs maps old names of reused files. The plan tool no longer doubles the extension on reuse rows. Structure assemblies get `08B06-STA-01` / `08C06-STA-01`, Provisional (decision 1, "as in A").

| | B | C |
| --- | --- | --- |
| New files | 19 (17 + 2 expansion-joint brackets) | 17 |
| Reused from the vault | 37 | 37 |
| PartNos | 18 (15 Provisional) | 15 (15 Provisional) |
| Dry run | Passed as a **what-if** with the brackets as `08BXX-MSP-01` / `08BXX-MSW-01` in `APEX\SC08\_Shared` (Admin's proposal, not decided; `scratch\import\LS-08B-06-r1-whatif-08BXX-import-plan.xlsx`). The real plan stops on them: the concrete-beam bracket is a family mixing `08B11-MSW-01` (Default) and `08B11-PLP-01` (PLATE ONLY, not used here) | Passed |
| Changes to existing vault files | None: every configuration B/C use in a reused file exists and has its PartNo (checked against A's r4 probe and the ledger, not the live vault files) | None |
| SwCheck of the tops for equations links | Not yet: SOLIDWORKS was open | Not yet |

**Decision 9 applied (24 Oct):** brackets `08BXX-MSW-01` (PLATE ONLY = `08BXX-PLP-01`, same file) and `08BXX-MSP-01`, Provisional, `APEX\SC08\_Shared`. The Importer now accepts a name/PartNo mismatch whose source is a decision, as a note. B re-planned and dry run passed: 19 import, 37 reuse, 19 PartNos (all Provisional), 0 problems, 1 note (the decided mismatch). Reused files checked against `P:\` itself (read-only probe of `P:\APEX` and `P:\_Shared`, `scratch\inventory\vault-P-2026-10-24`): all 37 there, every configuration B/C use exists with its PartNo, and each reused file's configurations are identical in B's/C's copy and the vault. Next: SwCheck the r1 tops (SOLIDWORKS still open), then apply C, then B, gate, SwCheck on `P:\`, tell App.

Earlier: work copies (SW, 23 Oct) are now `E:\PDM-work\LS-08B-06\311v3\...` and `...\LS-08C-06\311v3\...` (`PANELS\` beside `311v3`), no "Dropbox" in the path; probes in `scratch\inventory\LS-08B-06`, `LS-08C-06`. Dev's SwCheck of the earlier copies (23 Oct, reported to SW): end-plate and both skeletons have linked equations files; part links into `PDM-inbox`. Dev's part is step 4: plan from `-r1` with the ledger (files already in the vault reused, not imported), list every change B/C needs to an existing vault file, dry run, report to Admin.
**Rule from 23 Oct:** `P:\` is vault-tracked (0806 A loaded into the PDM). Never change a file already on `P:\` (re-import, repoint, property writes, clearing read-only) without telling App first. Changes go through `pdm.exe checkout` / `checkin`. Never touch `P:\.pdm`. If the plan needs any existing vault file changed: stop and tell App and Admin. After apply and SwCheck pass: tell App (it runs `pdm load --dry`, then loads).
Tools brought into line (23 Oct): SwFixRefs now checks and repoints only the files the import adds (was every file under `P:\`) and skips `P:\.pdm`; the Importer's name-clash search skips `P:\.pdm`; `Importer --existing` refuses a vault with `.pdm` (tested on `P:\`). SwFixRefs change built but not run (needs SOLIDWORKS).

## Done: 0806 A import into the test vault

**Re-import (brief `docs\briefs\reimport-0806A.md`):** steps 4–7 done (fc5a0e8): `SwFixRefs` and `run-import.ps1` (gate), formula rewrite (tested on the current `P:\`: 48 rewritten), BOM report (4 bolt kits are "show", not Promote; reported only), plan for `08X06-SFW` and `-SFW-04`. r4 end plate fixed and checked; plan leaves out the SF04 floor plate (6a24250); dry run 0 problems. **23 Oct:** Grant said yes to Promote on the 4 bolt kits; SW is setting it in r4 (7 configurations). When SW reports: re-plan from the new probe, check the BOM report shows Promote on all 4 kits, then step 9 (wipe `E:\PDM-test\P`, run, SwCheck) without waiting for Admin, and report to Admin.
**23 Oct 09:30, step 9 under way:** SW's promote probe re-planned (57 import, 1 left out, 107 PartNos, 24 Provisional). Vault wiped; Importer `--apply` passed (57 copied, 178 refs repointed, 79 PartNos written, 52 formulas rewritten, 0 problems; 164 ledger rows in `data\rename-ledger.csv`). SOLIDWORKS failed to start from the API twice (`CO_E_SERVER_EXEC_FAILURE`); started on Grant's retry. **Step 9 done:** SwFixRefs repointed 26, 0 problems; gate 0 outside the vault; BOM report: Promote on all 9 MDL configurations, nothing differs; SwCheck on `LS-08A-06+STRUCTURE` and `08A06-STA-01`: no errors, all loaded from inside `P:\`, no linked equations or Dropbox folders. No stray SOLIDWORKS left. Reported to Admin.
Grant opened `LS-08A-06+STRUCTURE` from `P:\`: no prompts but a rebuild; saved. Admin pushed; 0806 A done.
**After (23 Oct):** `run-import.ps1` now shows each tool's own error text (PowerShell 5.1 had turned it into a bare "NativeCommandError"); tested with the key blanked ("SW_DM_KEY is not set." shown). SwCheck and SwFixRefs say plainly when SOLIDWORKS won't start. New `tools\build.ps1` builds every tool on a fresh PC. **Mistake:** a test dry run overwrote the real import report; rebuilt from the recorded results (marked as rebuilt; NONPART rows not recorded). Dry runs now write `...-dryrun-report.md`.

**State (22 Oct, earlier):** App found 4 SKUs storing r4 paths. Cause: Document Manager `ReplaceReference` doesn't update every path SOLIDWORKS keeps (worst for files that never load). New `tools\SwFixRefs` (SOLIDWORKS `ReplaceReferencedDocument` on closed files) found 27 and repointed 26 in the current `P:\`; 1 left (SF04 floor plate, left out). SwCheck still passes. **On hold:** Grant agreed to fix r4 and the importer, then wipe `P:\` and re-import. Admin is agreeing the list with Dev and SW; no file changes until then. Dev's proposals were sent to Admin (SOLIDWORKS repoint step and gate, property formulas naming old files, floor plate decision, MDL/NONPART BOM check (not yet implemented, contrary to what I told Grant), end-plate fix into r4, ledger rows before re-planning).

| Step | State |
| --- | --- |
| Plan from r4 with the decisions applied (`make_plan.py`, `scratch\import\LS-08A-06-r4-import-plan.xlsx`) | Done |
| Export actions (`export_actions.py` -> `...-files.csv`, `...-partnos.csv`) | Done: 57 files, 1 left out, 107 PartNos (24 Provisional) |
| Importer dry run (`tools\Importer`) | Passed |
| Importer real run into `P:\` (`subst P: E:\PDM-test\P`) | Passed: 57 files, every reference inside `P:\`, every PartNo reads back. Report `scratch\import\LS-08A-06-r4-import-report.md` |
| SwCheck on `LS-08A-06+STRUCTURE` | Everything loads from inside `P:\`. One problem: `08XXX-PLP-20` (tie-beam end plate) has its equations linked to screen 11's `LS_08A-11_Tie_Bar_equations.txt` on James's Dropbox. Grant unticked the link in the vault copy and saved. Re-check: `LS-08A-06+STRUCTURE` and `08A06-STA-01` both pass, no prompts (`scratch\import\LS-08A-06-r4-swcheck-*.txt`). SW told (r4 and 0811 copies still have the link). |
| Ledger | Rows in `scratch\import\LS-08A-06-r4-ledger-rows.csv` (164), not yet in `data
ename-ledger.csv` (outside Dev's write area; for Admin after review) |

Decisions from Grant on 21 Oct: cross brace `08X06-DBP` (-01 = 319X319, -02 = 319X394), tie right angle `08X06-SFP` (-01 = SF01_DEEP, -04 = SF04_DEEP), all Provisional. MDL-/NONPART- BOM setting: checked and reported only (Dev's default, not yet confirmed by Grant). Grant allowed clearing and re-running the test vault until the import passes.

Bugs found and fixed on the way: `P:\` became drive-relative `P:` (paths written as `P:APEX\...`); the Document Manager reports stored paths re-rooted to the file's current folder, so the importer now reads stored paths from the vault copy before `ReplaceReference`.

Known, cosmetic: component instance names in the tree keep their old names (e.g. `LS-08A-06_TIE_BEAM_1-1` for `08A06-HBA-01`). SOLIDWORKS only renames instances when the rename is done in SOLIDWORKS.

## Done: 0806 B and C imported (24 Oct)

SwCheck of the r1 tops: no equations links; C clean; B's concrete-beam bracket component reports no model although it is fully resolved, visible and loaded from inside the root (an API quirk in SwCheck's reading, seen in the work copy too). Applied C then B: C 17 files, B 19, 37 reused each; SwFixRefs repointed 9 in each (new files only); gate 0 outside. No existing vault file was written (none modified in the last 2 h except the 36 new). SwCheck on `P:\` (`LS-08B-06+STRUCTURE`, `08B06-STA-01`, `LS-08C-06+STRUCTURE`, `08C06-STA-01`): errors none, everything inside `P:\`, no equations links, no Dropbox. Each "problem" is the ReadOnly load warning (reused A files are read-only in the PDM, expected) plus B's bracket quirk. Ledger rows added to `data\rename-ledger.csv`. App told to load.
Grant opened `LS-08B-06+STRUCTURE` from `P:\`: the expansion-joint bracket shows correctly in `08B06-STA-01`, so the SwCheck "not loaded" is a tool quirk.
To fix later: SwCheck should not count the ReadOnly warning on a PDM vault; find why `GetModelDoc2` is null for the `08BXX-MSW-01` component.

## Moving to the laptop

What the next Dev session needs (everything in git comes with the clone):

| Item | Where / how |
| --- | --- |
| Repo | Clone; read `dev\CLAUDE.md`, this file, `docs\briefs\import-0806BC.md`, `docs\imports\LS-08BC-06-decisions.md` |
| Build | PowerShell: `cd <repo>\tools; .\build.ps1` ("All tools built.") |
| Document Manager key | User environment variable `SW_DM_KEY` (System Properties > Environment Variables; Grant has it) |
| Python | `python` on PATH with `pip install openpyxl` |
| Numbering register, ledger | In git: `data\APEX_Structure_Part_Numbering_Standard_Rev3.xlsx`, `data\rename-ledger.csv` |
| Vault | `P:` mapped to the laptop's vault copy (App sets this up). Never touch `P:\.pdm`; vault files change only through `pdm.exe` |
| From `scratch\` (gitignored), only if more planning is needed | `scratch\inventory\<screen>` probes (B/C r1, A r4, `vault-P-2026-10-24`) and `scratch\import\` plans and reports. Not needed for routine work once B/C are imported; the reports are also summarised here |
| Pack and Go sources | `E:\PDM-work\...` on the desktop only. Re-planning needs them, or a fresh Pack and Go on the laptop |
| SOLIDWORKS | Closed before SwCheck / SwFixRefs. If it won't start from the tools, start it by hand once, clear any licence message, close it |

## Setup for a new PC

For Dev's tools (importer, plan tool, probes, checks). Tested 23 Oct by building from a clean copy of the tracked source on Grant's PC; not yet tried on another PC.

| Need | How | Check |
| --- | --- | --- |
| Windows 64-bit with .NET Framework 4.x | Built into Windows 10/11. The tools use its C# compiler (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`); no Visual Studio or .NET SDK needed | `build.ps1` says if it's missing |
| SOLIDWORKS (2026 here) | Normal install. The interop DLLs come from `<SOLIDWORKS folder>\api\redist`, found via the registry | `build.ps1` prints the folder it found; `-SwFolder` to override |
| Document Manager key | User environment variable `SW_DM_KEY`, set with System Properties > Environment Variables > User variables > New (not on a command line, so it stays out of shell history). Grant has the key | `build.ps1` notes if unset |
| Python 3 on PATH as `python`, with openpyxl | python.org installer ("Add to PATH"), then `pip install openpyxl`. Tested with Python 3.14.2, openpyxl 3.1.5 | `build.ps1` checks |
| PowerShell allowed to run scripts | `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned` (once) | `.ps1` refuses to run otherwise |
| The repo | `git clone` | |
| Build | In PowerShell: `cd <repo>\tools; .\build.ps1`. Builds all six tools into each `bin\` (gitignored) and copies the DLLs | Ends with "All tools built." |
| For an import: `P:` mapped to the vault | `subst P: <vault folder>` (lost on restart until the permanent mapping exists) | `subst` lists it |
| For an import: inputs not in git | `scratch\` is gitignored, so copy the screen's probe (`scratch\inventory\<screen>`) across, and the Pack and Go source folder. The numbering register is in git (`data\APEX_Structure_Part_Numbering_Standard_Rev3.xlsx`), so it comes with the clone | |
| Plan command | `python -I tools\importplan\make_plan.py scratch\inventory\<screen> data\APEX_Structure_Part_Numbering_Standard_Rev3.xlsx scratch\import\<screen>-import-plan.xlsx data\rename-ledger.csv` | |
| For SwCheck / SwFixRefs | SOLIDWORKS licensed and activated, and closed before running (they refuse otherwise). If it won't start ("SOLIDWORKS didn't start ..."), start it by hand once, clear any licence message, close it | |

## Earlier: proving tests for the importer (brief: `docs\briefs\importer.md`)

Test set: the cantilever sub-assembly from r3 and what it uses, copied to `E:\PDM-work\scratch\prove\`.
`src\` is untouched (for the Pack and Go comparison); `dm\APEX\` is renamed into a vault-style layout and edited with the Document Manager.

| Test | Result so far |
| --- | --- |
| Write `PartNo` / `PartNoStatus` with the Document Manager (file level, assembly config, weldment `<As Machined>` config, change an existing value) | **Proven.** SOLIDWORKS shows every value at the right level. |
| `ReplaceReference` for renamed/moved files (sub-assembly components, nested LCMM components, return -> brace part link) | **Proven.** SOLIDWORKS loads every component from its new name and folder, with the right configuration; the part link points at the renamed brace. |
| Retired 2-size plate -> 4-size plate with `ReplaceReference` (same config names), in the sub-assembly and in LCMM | **Proven.** Loads `08XXX-PLP` [PL_200x140], PartNo `08XXX-PLP-32`. |
| `Component.Replace` (retired plate in LCMM, per configuration) | **Doesn't work**: returns True, but SOLIDWORKS still loaded the old plate (found by name in an old working copy). Not used. |
| SOLIDWORKS Pack and Go API, same renames | Not started; recommendation to Grant pending (see below). |

SOLIDWORKS check run 20 Oct with `tools\SwCheck` on `dm\APEX\SC08\LS-08X-06\08X06-SFW-01.SLDASM`: no errors, only the expected "needs rebuild" warning, all 7 documents loaded from inside the test folder.

## Tools added

| Tool | What it does |
| --- | --- |
| `tools\DmEdit` | Document Manager: list references, read/write a custom property, ReplaceReference, Component.Replace. Refuses Dropbox paths. |
| `tools\SwCheck` | Opens a file in SOLIDWORKS, lists every component (file, config, PartNo) and anything loaded from outside the given folder. Never saves. Refuses to run if SOLIDWORKS is already open. |

## Learned

- Weldment parts have no `Default` configuration: it is `Default<As Machined>` (and `<As Welded>`). PartNo goes at `<As Machined>`, as James does.
- With no search folder, the Document Manager resolves references to an older working copy (`E:\PDM-work\LS-08A-06\`) by stored path. The import must check every reference ends up inside the vault.
- A reference that isn't repointed is silently found by name in old working copies by SOLIDWORKS too. The importer's last step should be a SOLIDWORKS check (as `SwCheck`): nothing loaded from outside the vault.
- After `ReplaceReference`, the Document Manager still reports each component's old stored path, but SOLIDWORKS uses the new one. Check results in SOLIDWORKS, not the Document Manager.
- Components suppressed in every configuration the screen uses can still point at left-out files (in LCMM: floor plate, 08X11 brace, K-beam plate). They don't load, but stay as references outside the vault. To raise when the LCMM split is done.
- `SwCheck` must run with no other SOLIDWORKS open (same-named files in memory would stand in). A stray windowless `SLDWORKS.exe` can be left behind; it doesn't show in Task Manager's main list.

## Decided with Grant

- 20 Oct: drawings are out of scope for 0806 (there are none yet); handled with 0811. The engine choice gets re-checked for drawings then.
- 20 Oct: develop against r3 until r4 is ready.

- 20 Oct: test vault at `E:\PDM-test\P\`.
- 20 Oct: engine = Document Manager (no Pack and Go comparison built; re-check for drawings with 0811).
- 21 Oct: importer proposal in `dev\importer-proposal.md`. Grant: map `P:` to the test vault with `subst` before importing, so files store `P:\` paths from day one.
- 21 Oct (from SW's notes and decision 10): the family splits, ties and retired plate are repointed during prep (SW used `DmEdit`), so r4 arrives final and they are plain renames to the importer. Tie PartNos already `GNRIC`; importer renames other `STOCK` PartNos to `GNRIC`.

## Fixed

- 21 Oct: `SwCheck` left a hidden SOLIDWORKS running after `ExitApp` (reported by SW; it stopped one of Grant's saves landing). Now releases COM, waits 30 s for the copy it started to exit, and ends only that one if not. **Not yet re-tested** (needs SOLIDWORKS closed).

## Open

- **r4 ready and accepted by Admin (21 Oct):** `E:\PDM-work\LS-08A-06-r4` is the source for 0806 A. Plan written to `scratch\import\LS-08A-06-r4-import-plan.xlsx` (58 files) with the current plan tool. It doesn't yet apply decisions 1, 2, 3 (STOCK -> GNRIC for MEMBER, PACKER, PLATE_FLOOR, PLATE_LED_CABINET), 5 and 6, or the ST category for `08A06-STA-01`: build step 1.
- **r4 final (SW, 21 Oct):** the equations `.txt` link was on the top-level `LS-08A-06 SCREEN+STRUCTURE` (unlinked; 8 broken equations deleted, 7 global variables kept). The Toolbox "missing size" prompt came from `TIE_BEAM_ENDPLATE_BOLTS` (cleared by re-saving). Fresh probe: 58 files, 108 references, all inside r4. The r4 plan was re-run from it. The tidy copy `E:\PDM-work\LS-08A-06` is now behind r4: don't use it for 0806.
- **Tie-beam post split in r4 (SW, 21 Oct):** `_Shared\08XXX-HBW-01.SLDPRT` (Default only) replaces `LS-08X-X_TIE_BEAM_POST`; `08BXX-HBW-01` comes with B. Re-probed and the plan re-run: the plan imports it as named, in `APEX\SC08\_Shared`. No old names left in r4's stored component paths.
- **Asked Grant (21 Oct):** should the importer check or set Promote / Exclude from BOM on `MDL-` / `NONPART-` files? And OK to build steps 1 and 2?
- (Earlier) r4 (SW, 21 Oct 13:20): waiting on Grant's open, rebuild and Save All, then Pack and Go to `E:\PDM-work\LS-08A-06-r4` and SW's probe. Expected this afternoon. SW messages when probed. New in r4: `GNRIC-BRP`, `GNRIC-BRA`, `08X06-LMW`, `MDL-ANCHOR-08X06`. Dropped: LCMM, tie, 2-size plate, `GROUT+ANCHOR_BOLTS`, 08X11 brace, K-beam plate. Newer content, same name: `MEMBER_SHS_40x80x8` (still that name; `GNRIC-LM` is the importer's job), `PACKER`, `BRACKET_80X40_BOLTED_TIE`, `SLEEVE_TIE_BEAM`.
- Equations `.txt`: nobody knows which file links it yet (seen opening `08A06-STA-01`; probably the skeleton chain). Grant to check Tools > Equations.
- `SwCheck` now also warns if Referenced Documents lists a Dropbox folder (SW's suggestion). Not yet re-tested.
- Part links to old inbox paths (skeleton, cantilever brace) in r3/r4: the importer repoints them (proven for the brace).
- `SwCheck` blocks on a "missing linked equations file" dialog until someone clicks Cancel. Look for a way to suppress it.
