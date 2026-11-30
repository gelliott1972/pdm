#!/bin/bash
# A254 picture ask: one close-up per 04 fix item (2-7) from the plain STEPs. Read-only, one Python at a time, 1 thread.
P=/c/Users/grant/AppData/Local/Programs/Python/Python312/python.exe; F=/c/code/pdm/sw/weekend/fixpic.py
O='C:\code\pdm\docs\handover\04-fix-list-2026-11-30'
A='C:\PDM-work\sestp\runs\LS-08A-04 plain 2026-11-29T0853Z\LS-08A-04_STR.STEP'
Bs='C:\PDM-work\sestp\runs\LS-08B-04 plain 2026-11-29T2254Z\LS-08B-04_STR.STEP'
Cs='C:\PDM-work\sestp\runs\LS-08C-04 plain 2026-11-29T2351Z\LS-08C-04_STR.STEP'
export OMP_NUM_THREADS=1
pic() { $P $F "$@" 2>&1 | grep -E "OVERLAP|saved|Error|Traceback" | cut -c1-160; }
pic "$Cs" "$O\\2-C04-thermal-bolts.png" '4842,0,-3878' '130,90,90' 'Item 2, C-04 KBA-05: thermal-expansion bolts run through solid steel (no slots)' \
  --hl 'KBA-05/08C04-KBP-04=08C04-KBP-04 (K-beam weldment)' --hl 'EA-THERMAL-EXP-BOLT-08X04-2=EA thermal bolt kit -2' --views '25,-60;0,-90'
pic "$Bs" "$O\\2-B04-shs-thermal-bolt.png" '672,0,-4726' '90,110,140' 'Item 2, B-04 KBA-02: SHS thermal bolt kit -4 cuts the beam' \
  --hl 'KBA-02/08B04-KBP-01=08B04-KBP-01 (K-beam)' --hl 'SHS-THERMAL-EXP-BOLT-08X04-4=SHS thermal bolt kit -4' --views '25,-60;90,-90'
pic "$A" "$O\\3-A04-gnric-splice.png" '7790,-2280,-3426' '70,70,60' 'Item 3, A-04: GNRIC splice joint kit 7 bolts into the SFA-5B GNRIC-MSW-01 block' \
  --hl 'SFA-5B/GNRIC-MSW-01=GNRIC-MSW-01 in SFA-5B (shared part)' --hl '08X04-SFP-04=08X04-SFP-04' --hl 'MDL-SPLICE-JOINT-GNRIC=splice joint kit' --views '25,-60;0,0'
pic "$A" "$O\\4-A04-interface-bolts.png" '8040,-190,-3271' '70,60,50' 'Item 4, A-04 SFA-3T: K-beam interface bolt kit 26 into the 40x40 tube wall' \
  --hl 'LMW-40X40=08X04-LMW-40X40 tube (GNRIC-LMW)' --hl 'K-BEAM-INTERFACE-BOLTS=K-beam interface bolt kit' --views '25,-60;0,-90'
pic "$A" "$O\\5-A04-hbw06-tube.png" '2269,-200,-3400' '60,60,70' 'Item 5, A-04 SFA-3: the 40x40 tube end cap sits inside HBW-06' \
  --hl 'HBW-06=08X04-HBW-06' --hl 'LMW-40X40=08X04-LMW-40X40 tube' --views '25,-60;0,0'
pic "$A" "$O\\6-A04-tie-bolts.png" '2224,-1110,-3425' '50,60,60' 'Item 6, A-04 SFA-3: tie-bolt kit 4 cuts the GNRIC-MSW-01 block edge' \
  --hl 'SFA-3/GNRIC-MSW-01=GNRIC-MSW-01 block' --hl '80X40-TIE-BOLTS=tie-bolt kit' --views '25,-60;90,-90'
pic "$A" "$O\\7-A04-hbw01.png" auto '150,150,150' 'Item 7, A-04: 08A04-HBW-01 (1243.5) and what its ends meet' --hl 'HBW-01=08A04-HBW-01' --views '20,-60;0,-90'
pic "$Cs" "$O\\7-C04-hbw01.png" auto '150,150,150' 'Item 7, C-04: 08C04-HBW-01 (1240) and what its ends meet' --hl 'HBW-01=08C04-HBW-01' --views '20,-60;0,-90'
echo PICS DONE
