# A235 rehearsal on copies: result (29 Nov 2026)

Nothing on P:\ was changed. No check-outs. Four Pack and Go copies, saved and closed; SOLIDWORKS idle with nothing open.

## Where to look (Grant)

Close any P:\ version of the same screen first (same file names), then File > Open the copy's top from the copy folder.

| Screen | Folder | Top assembly | Configuration |
| --- | --- | --- | --- |
| A-11 | `C:\PDM-work\grout\a234\A11r\APEX\SC08\LS-08X-11` | `LS-08A-11+STRUCTURE.SLDASM` | Default |
| A-06 | `C:\PDM-work\grout\a234\A06\APEX\SC08\LS-08X-06` | `LS-08A-06+STRUCTURE.SLDASM` | Default |
| B-11 | `C:\PDM-work\grout\a234\B11\APEX\SC08\LS-08X-11` | `LS-08B-11+STRUCTURE.SLDASM` | Default |
| B-06 | `C:\PDM-work\grout\a234\B06\APEX\SC08\LS-08X-06` | `LS-08B-06+STRUCTURE.SLDASM` | Default |

(A-11 is in `A11r`: the first A-11 copy was redone.)

Instance paths (inside the top's STA):

- A-06 436 joint: `08A06-STA-01-1/08XXX-BRA-01-1` (Default), seat `08A06-STA-01-1/08A06-SFA-1T-1/08XXX-MSP-01-1`, bolt `08A06-STA-01-1/FAST-HEX-8.8-HDG-2`
- A-06 936 joint: `08A06-STA-01-1/08XXX-BRA-01-2` (936), seat `08A06-STA-01-1/08A06-SFA-2T-1/08XXX-MSP-01-1`, bolt `08A06-STA-01-1/FAST-HEX-8.8-HDG-4`
- A-11 seat: `08A11-STA-01-1/08A11-SFA-1T-1/08XXX-MSP-01-1`
- B-11 J329 / J330: `08B11-STA-01-1/08BXX-MSA-01-2` / `-3` (configuration 2A); sleeve kits `MDL-ROOF-SLEEVE-BOLT-08XXX-19` / `-20` (SHAFT_B_CONCRETE_BEAM_2A)
- B-06 bracket: `08B06-STA-01-1/08BXX-MSA-01-1`, anchors `08B06-STA-01-1/MDL-ANCHOR-GNRIC-1` (BEAM_200X400_M12x125)

Pictures: `C:\PDM-work\grout\a234\pic-A06-436.png`, `C:\PDM-work\grout\a234\pic-A06-936.png` (from the copy's STEP).

## What changed

| Item | Change |
| --- | --- |
| Rename | 08X11-BRA-01 → `APEX\SC08\_Shared\08XXX-BRA-01`, 08X11-MSP-01 → `08XXX-MSP-01` (SOLIDWORKS Save As; parents follow) |
| Seat 08XXX-MSP-01 | 45 → 46 (centred extrusion), hole 31 → 32 from the heel (43 to the toe, 23 from each cut end). PartNo 08XXX-MSP-01 |
| Rail 08XXX-BRA-01 Default (436) | holes ±199 → ±198 (396 apart, 20 from the tube ends). PartNo 08XXX-BRA-01 |
| Rail configuration 936 | new: tube 936, caps at ±470.5, holes ±448 (896 apart) in their own cut. PartNo 08XXX-BRA-02 |
| 11s (A-11, B-11) | 24 M12 kits each moved 1 mm with the rail holes (bolt 32 from the post face) |
| 06s (A-06, B-06) | 4 GNRIC-BRA, 8 GNRIC-MSW-01 cleats and 8 MDL-80X40-TIE-BOLTS (16 M10x65) out; 4 x 08XXX-BRA-01 (3 Default, 1 x 936), 8 x 08XXX-MSP-01 and 8 x M12x65 kits in, all fixed. Rail centreline kept |
| End caps | A-11 08A11-HBW-01 3224 → 3229, 08A11-HBW-03 1724 → 1729 (path end now on the outline end, as C-11); B-06 08B06-HBW-03 3224 → 3229 (path end 5 mm beyond the tie-beam point, held by a 5 mm dimension) |
| 08BXX-MSW-01 "PLATE ONLY" | holes Ø13.5 → Ø14 in place (positions unchanged) |
| "PLATE ONLY 2A" (08BXX-PLP-02) | new: 2 x Ø14 at ±170 on the long centreline |
| 08BXX-MSA-01 "2A" (08BXX-MSA-02) | new; used by B-11 -2 and -3 only |
| Sleeve kit configuration SHAFT_B_CONCRETE_BEAM_2A | new: washer grip mate Distance1 on at 121 (the base configuration leaves the washer free) |
| B-06 anchors | MDL-ANCHOR-GNRIC new configuration BEAM_200X400_M12x125 (4 x HST3-R M12x125 at ±70 / ±170), one kit on the B-06 bracket |

## Proofs

| Proof | A-11 | A-06 | B-11 | B-06 |
| --- | --- | --- | --- | --- |
| Nothing else moves (every component, vault top vs copy top) | 1304 same, only the 96 kit parts moved 1.000 | 1236 same, only the listed swaps | 1104 same, only kits, J329/J330 configs | 1125 same, only the listed swaps |
| Every bolt (STEP) | 288 / 0 problems | 280 / 0 | 175 / 0 | 189 / 0 (incl. 4 new anchors) |
| Interference vs vault | same 18 | 0 → 3 (0.4-0.5 mm3 seat heel on post, same class as the 11s' known ones) | 10 → 6: the 4 x 227 mm3 WSH-9 clashes gone | 2 → 5 (the same 0.4-0.7 mm3 seat class) |
| Rebuild | 0 errors | 0 (*) | 0 | 0 (*) |
| 7 mm gaps | n/a | all 8 rail ends 7.000 | n/a | all 8 rail ends 7.000 |
| Seat clearances | 46 centred on the rail (3 each side) and on the post's 80 face (5 to each end of the 56 flat), by construction | same | same | same |
| Rail centreline | | -550 / -4250, y ±20 | | -550 / -4250 |
| Joint 8.3 GNRIC-BRP | | unchanged | | unchanged |
| Old names left (Document Manager, all four copies) | 0 | 0 | 0 | 0 |

(*) 08A06-SFA-2T/-3T and 08B06-SFA-2T/-3T: mate Coincident10 (a post's PLP face to the SFA Top Plane) is already in error in the vault after a full rebuild; it was there before and is unchanged.

Old part values (measured): seat hole Ø14 at 31 from the heel; rail holes Ø14 at ±199 (400 apart, 19 from the tube ends).

Sleeve kits: -1 (J328) is flexible and its washer is mated to the angle face in the STA (washer at 124, nut 142). -19/-20 had no such mate, so their washer sat at the kit's free position (123/141), 1 mm into the angle. With the 2A configuration they match -1 exactly (124/142). The 2A plate does not touch the kit.

32 vs 31: one sketch point per part (seat Sketch2, rail Sketch4/Sketch5) plus one movelist; about 20 min per screen to change.

## Open points

1. B-06's sleeve kit -17 at its bracket has the same 227 mm3 washer clash (pre-existing, in the vault). Switching it to SHAFT_B_CONCRETE_BEAM_2A would fix it. Not done (not in the list).
2. "PLATE ONLY" is Ø14 now; the plate's Default / As Welded configurations are still Ø13.5 (only PLATE ONLY was asked). 08B11-MSA-01 (vault, in no screen top) also uses PLATE ONLY, so it gets Ø14 too.
3. For Draw: seat ends sawn or machine cut, rail tube ends sawn square (A238/A242), drawing notes only. Drawings affected: 08BXX-PLP-01 (Ø14), new PLP-02/MSA-02, the 08XXX-BRA/MSP parts, the three header beams.

## Update 29 Nov evening (A244)

- B-06 sleeve kit -17 → SHAFT_B_CONCRETE_BEAM_2A: the 2 x 227 mm3 washer clash is gone (B-06 interference 3 listed, all the 0.4-0.7 mm3 seat touches). Flexcheck: 0 moves.
- 08BXX-MSW-01 Default<As Machined> and Default<As Welded>: the 4 anchor holes are now Ø14 (all four configurations 14; the 22 x 42 slots unchanged). Done in the B-06 and B-11 copies.
- B-06 anchors "outside the plate": not in the saved files. Proved by a STEP from a clean SOLIDWORKS (4 anchors 0.00 mm off the hole axes). Reproduced the cause: with the A-06 copy open first, SOLIDWORKS reuses A-06's MDL-ANCHOR-GNRIC (same name, already in memory). That copy has no BEAM_200X400_M12x125 configuration, so B-06 shows ROOF_260X340_M12x125 (anchors at ±110 / ±152, outside the 200-wide plate). Same risk for B-11's sleeve kits -19/-20 if A-11 was open first (the 2A configuration exists only in the B copies). In the vault there is one file of each, so it can't happen there.
- Rule for looking at copies: File > Close All before opening each copy's top.
- Picture looking up: C:\PDM-work\grout\a234\anchors-B06-up.png. Clash picture: clash-B06-kit17.png.
