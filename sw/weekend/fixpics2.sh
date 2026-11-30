#!/bin/bash
# A254 pictures, redo of items 2 and 6 (STEP names carry no instance numbers: keys by file name, boxes from positions.txt).
P=/c/Users/grant/AppData/Local/Programs/Python/Python312/python.exe; F=/c/code/pdm/sw/weekend/fixpic.py
O='C:\code\pdm\docs\handover\04-fix-list-2026-11-30'
A='C:\PDM-work\sestp\runs\LS-08A-04 plain 2026-11-29T0853Z\LS-08A-04_STR.STEP'
Bs='C:\PDM-work\sestp\runs\LS-08B-04 plain 2026-11-29T2254Z\LS-08B-04_STR.STEP'
Cs='C:\PDM-work\sestp\runs\LS-08C-04 plain 2026-11-29T2351Z\LS-08C-04_STR.STEP'
export OMP_NUM_THREADS=1
pic() { $P $F "$@" 2>&1 | grep -E "OVERLAP|saved|Error|Traceback" | cut -c1-160; }
pic "$Cs" "$O\2-C04-thermal-bolts.png" '4738,0,-3878' '110,110,110' 'C-04: thermal-expansion bolts pass through solid beam wall' \
  --hl 'EA-THERMAL-EXP-BOLT=thermal-expansion bolts' --hl 'KBA-05/08C04-KBP-04=K-beam' --views '25,-60;0,-90'
pic "$Cs" "$O\2-C04-thermal-bolts-b.png" '172,40,-3226' '110,110,110' 'C-04: thermal-expansion bolts pass through solid beam wall (second place)' \
  --hl 'SHS-THERMAL-EXP-BOLT=thermal-expansion bolts' --hl 'KBA-02/08C04-KBP-01=K-beam' --views '25,-60;0,-90'
pic "$Bs" "$O\2-B04-shs-thermal-bolt.png" '672,0,-4635' '110,110,110' 'B-04: thermal-expansion bolt passes through solid beam wall' \
  --hl 'SHS-THERMAL-EXP-BOLT=thermal-expansion bolts' --hl 'KBA-02/08B04-KBP-01=K-beam' --views '25,-60;0,-90'
pic "$A" "$O\6-A04-tie-bolts.png" '2224,-1061,-3440' '70,70,70' 'A-04: tie bolts cut into the edge of the bracket block' \
  --hl 'TIE-BOLTS=tie bolts' --hl 'LCMM40X40-03/GNRIC-MSW-01=bracket block' --views '25,-60;0,0'
echo PICS2 DONE
