# Joint 8.2 on the 06s and 11s (APEX-A234): rehearsal plan

SW, 29 Nov 2026. Planning only: nothing starts until Grant's go.

## What changes

| Item | Now | After |
| --- | --- | --- |
| Seat (11s) | 08X11-MSP-01, EA75x50x5 x45, hole 22.5 from the ends | **08XXX-MSP** (renamed), x46 centred on the post's 80 face (17 each side), Ø14 hole centred (23 from each end), 31 from the post face |
| Rail (11s) | 08X11-BRA-01, SHS 40x40x4, 436, Default only | **08XXX-BRA**, configurations 436 and 936 |
| 06s, each of A/B/C | 4 GNRIC-BRA (3 x TIE-460, 1 x TIE-960), 8 GNRIC-MSW-01 cleats in 6 SFAs, 16 M10x65 kits | 4 x 08XXX-BRA (3 x 436, 1 x 936), 8 x 08XXX-MSP in the same 6 SFAs, 8 x M12x65 kits |

Where the two parts are used today (from the plain exports' positions.txt):

- **Rail 08X11-BRA-01:** 12 per STA, in 08A11-STA-01, 08B11-STA-01 and 08C11-STA-01.
- **Seat 08X11-MSP-01:** 24 per 11, in 13 SFA files:
  - 08A11-SFA-1T, -2, -2B, -2T, -3B, -3T
  - 08Z11-SFA-2, -2B, -2T, -3B, -3T (shared by B-11 and C-11)
  - 08B11-SFA-1T and 08C11-SFA-1T
- **06 SFAs holding the 8.2 cleats:** 08x06-SFA-1T, -2T, -3T, -4B, -4T and -5B, for x = A, B and C (18 files).
- **GNRIC-MSW-01 stays as a part**, because the 04s use it. Only its 8.2 instances come out of the 06s.

## Step 0: the rename on a copy (part of the rehearsal)

The rename follows the C18 recipe (docs\briefs\c18-0811C-braces.md, R1 to R6).

1. Pack and Go LS-08A-11+STRUCTURE and LS-08A-06+STRUCTURE into `C:\PDM-work\a234\pg` (include suppressed; vault files untouched).
2. On the copy, open 08A11-STA-01 with everything loaded. Save As (not copy) both parts to their new names in the same `_Shared` folder:
   - 08X11-BRA-01 → 08XXX-BRA
   - 08X11-MSP-01 → 08XXX-MSP
   
   The open parents then follow. Save the parents.
3. Set the new PartNo on every configuration that has one, and fix any Weight formula that names the old file.
4. Close All. Run a Document Manager probe: no file still references an old name.
5. Check: xforms identical to before apart from the names; masses identical.

## Step 1: the 11s seat on the copy

1. 08XXX-MSP: length 45 → 46, centred on the post face. The hole stays centred, so 23 from each end; 31 from the post face. Unchanged: the 75 leg on top, the 50 leg on the face, the level, the projection.
2. First read the seat's mates in one SFA. If it's located by its centre/hole on the rail bolt, the 1 mm grows ½ mm each side and nothing else moves. If it's located by an end face, re-mate to the centre, as the spec is centred.
3. Proofs on A-11:
   - every-bolt
   - interference (0 new)
   - nothing else moves
   - seat clearance: 3 mm each side of the rail, 5 mm to each radius of the post's 56 flat
   - the M12 on the hole centre.

## Step 2: the 06s on the copy (A-06)

1. 08XXX-BRA: add configuration 936, with the 436 caps and the 7 mm gap rule. PartNo per configuration (436 and 936 need two numbers; Grant to name).
2. In each of the 6 SFAs:
   - Delete the 8.2 GNRIC-MSW-01 instances.
   - Insert 08XXX-MSP with the same mates as an 11 seat: 50 leg on the post's 80 face, centred, top level as the 11s. The level relative to the rail must be checked: today the rail sits on cleats at z -570 / -4270.
3. In the STA:
   - Delete the 4 GNRIC-BRA and the 16 M10x65 kits.
   - Insert 4 x 08XXX-BRA (436 x3, 936 x1), each centred between its post faces with a 7 mm gap each end, sitting on its two seats.
   - Insert 8 M12x65 kits (as the 11s' kit) through the rail and seat holes.
4. Proofs and pictures for Grant:
   - every-bolt 0 problems
   - interference 0 (apart from known items)
   - nothing else moves (xforms against before)
   - rail 436/936 with 7 mm gaps
   - seat 3/5 mm clearances
   - rebuild 0
   - rail centreline unchanged (z -550 / -4250, y -20..20)
   - the welded GNRIC-BRP rails 45 mm beyond (joint 8.3) untouched
   - pictures of one 436 and the 936 joint, from the side and from below.

Report to Admin and Grant: stop there for the go.

## Step 3: on P:\ (after Grant's go on the rehearsal)

1. Record versions, then check out:
   - the 2 parts
   - the 3 x 11 STAs and 13 x 11 SFAs
   - the 3 x 06 STAs and 18 x 06 SFAs
   - the M12 kit, if a new configuration is needed.
   
   That's about 39 files.
2. Rename via Save As in SOLIDWORKS. Then Admin runs `pdm move` (dry run first, then real) for the 2 old → new paths. That keeps each fileId and its history.
3. Replay steps 1 and 2 on A/B/C-11 and A/B/C-06, with the same proofs on all six screens.
4. Combined with the end caps (A183/A195/A198) in the same set, if apex-admin says so: the same 3 segment files.
5. One check-in, citing A232/A234 (and A183/A195/A198).
6. Then one plain export per screen; square-edge where wanted.

## Rough time (SOLIDWORKS, low priority)

| Stage | Time |
| --- | --- |
| Rehearsal (steps 0-2 on copies) | 2.5 to 3.5 h |
| P:\ replay and proofs, six screens | 3 to 4 h |
| End caps added | about 1 h |
| Exports, about 17 min per screen | about 2 h for six |

## Open before the go

- **PartNos:** with Grant. Admin recommends 08XXX-MSP-01, 08XXX-BRA-01 (436), 08XXX-BRA-02 (936), none in use yet; Admin does the pdm move and ledger rows. Do the 08X11 PartNo rows get retired or re-pointed?
- **06 seat level:** answered (calc-08a-06): rails KEEP their level. Seat top (75 leg) at z -570 / -4270, centred on the post's 80 face; SHS underside -570 / -4270, top -530 / -4230, centreline -550 / -4250, y -20..20. Proof added: rail centreline unchanged (analysis members 121-124 on the same nodes).
- **M12 kit length:** answered: M12x65 8.8 on the 06s too (calc-08a-06 Q4).
- **Drawings:** come separately (Draw). Old 08X11-BRA-01 / MSP-01 drawings, if any: none found in `_Shared`.

## Go and hand-over (APEX-A235, 29 Nov)

- Go for STEP 1 only, the rehearsal on copies. PartNos: 08XXX-MSP-01 (seat 46), 08XXX-BRA-01 (436), 08XXX-BRA-02 (936). 08X11-BRA-01 / -MSP-01 retire; Admin does the pdm move and the ledger rows.
- At the end, for Grant:
  - keep both copies, saved and closed
  - SOLIDWORKS idle with nothing open; round paused
  - send Admin the folders, tops and configuration; the instance paths of one 436 and the 936 joint on A-06, and one seat on A-11; the proofs; and 2 pictures
  - warning line: close any P:\ copies of the same screens first (same file names), and open the copy's top via File > Open from the copy folder.
- Nothing on P:\ until Grant says go. After the vault check-in, PAUSE before the exports so Grant can open the vault versions.

## Additions (29 Nov, ~09:35Z)

- **APEX-A236:** bolt 31 from the post face on the 06s and 11s. Seat hole 31 / 44 to the toe / 23 from the cut ends. Rail hole 19 from the tube end, so the 11s' rail holes move 1 mm each: 436 rail holes 398 apart (was 400), 936 rail holes 898 apart. The 11s' bolts move with them.
- **APEX-A237:** all open joints on the six 06/11 screens go into this job. First addition: the B-11 concrete-beam bracket (A165), 08BXX-MSW-01 at J329/J330, two anchors at ±170 on the plate's long centreline (400x200x10, HST3-R M12, Ø14), in place of four at ±170/±70.
  - CAUTION: configuration "PLATE ONLY" (08BXX-PLP-01) is used by 08B11-MSA-01 AND 08BXX-MSA-01, and the latter also sits on B-06. Find the J329/J330 instances and every other use. If it's shared, propose a new configuration plus a PartNo, and tell Admin first.
- **Stairs dropped for tonight:** no A38, no square-edge A-07/BC-07.
- **A165 confirmed:** only J329/J330 change. New 08BXX-MSW-01 (and MSA) configuration for those two only; PartNo left blank for Grant. List the instance paths. Rehearse on a B-11 copy; send the proposal with the proofs.
- **Bolt value on HOLD:** 31 or 32 from the post face (Grant/apex-admin). Keep it as ONE editable dimension, with the rail hole spacing following from it. Report at 31 and say how fast 32 swaps in.
- **B-11 copy, look as one item (don't fix):** brackets -2/-3 are in the WSH-9 clash with roof sleeve kits -19/-20, whose nut and washer sit 1 mm off. Why do -19/-20 solve differently, and does the 2A plate touch it? PartNos 08BXX-PLP-02 / 08BXX-MSA-02 are free (Grant to confirm).
- **J329/J330 confirmed by wireframe:** J329 = 08B11-STA-01-1/08B11-08BXX-MSA-01-2, J330 = -3. J328 = -1 (unchanged). The 2A change is on -2 and -3 only.

## Grant's answers (29 Nov ~10:00Z): rehearse all of them, then stop for his look

- **A238:** bolt 32 from the post face on the 06s and 11s.
  - Rail hole 20 from the tube end: holes 396 apart on the 436 rail, 896 on the 936.
  - Seat hole 32 from the post face, 43 to the toe, 23 from the cut ends.
  - Tube ends sawn square (drawing note).
- **A239:** 08BXX-MSW-01 "PLATE ONLY 2A" = 08BXX-PLP-02; 08BXX-MSA-01 "2A" = 08BXX-MSA-02. Used on 08B11-STA-01's 08BXX-MSA-01-2 and -3 only.
- **A240:** B-06 bracket (8.14): plate holes Ø13.5 → Ø14, and 4 HST3-R M12x125 anchors added. "PLATE ONLY" is changed IN PLACE (option a), so J328 (B-11 -1) gets Ø14 too; its 4-anchor layout stays. Proofs: list every instance whose hole size changes, and confirm the hole positions are unchanged.
- **A241:** the 8.4/8.5 slots stay 15x25. No change.
- **From calc's A237 list:**
  - B-11 roof sleeve kits -19/-20 at J329/J330: their own configuration with the bracket's grip, washer mated to the angle face. Proofs: clash 0, no move (flexcheck), kit -1 etc. unchanged.
  - A-11 HBW-03 1724 → 1729 with the A195 end caps.
- **Copies:** C:\PDM-work\grout\a234\A11, A06, B11, B06 (Pack and Go, 29 Nov).
- **A242 (Draw note):** joint 8.2 seat ends sawn or machine cut, and rail tube ends sawn square (A238). Drawing notes only, not in the Description. Goes on the hand-over list for Draw.
