#!/bin/bash
# Brace roof plate (APEX-A167/A168, Admin Q2 option (a)), 28 Nov 2026: 08X11-DBW-01 changed in place, all configurations.
# Plate 220x300x10 -> 260x340x16 (x along the 260 side), its top held at the soffit (y 580) and its centre held (z 509.261);
# the brace centreline's top point drops 570 -> 564 with the bottom joint held, so the angle goes 54.000 -> 54.444 deg from
# vertical (centreline 629.48 -> 625.97); old 4 Ø13.5 suppressed; 16 Ø14 from rebar's table.
# Usage: dbw_plate.sh <part> [--checked-out]
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe; H=/c/code/pdm/tools/sw-macros/bin/SwPlateHoles.exe
F=$1; CO=$2
$C close-all --as sw >/dev/null
$X setdims "$F" '*' 'D1@Sketch1=564' 'D6@Sketch1=950.232067' $CO 2>&1 | grep -E "^(SET|SAVED|NOT SAVED|SAVE FAILED|FAILED|REFUSED|PROBLEM)"
$C close-all --as sw >/dev/null
$X setdims "$F" '*' 'D1@Sketch12=260' 'D2@Sketch12=340' 'D1@ROOF_PLATE=16' $CO 2>&1 | grep -E "^(SET|SAVED|NOT SAVED|SAVE FAILED|FAILED|REFUSED|PROBLEM)"
$C close-all --as sw >/dev/null
$H "$F" add ROOF_ANCHOR_HOLES_16 0,1,0 0,580,509.261 1,0,0 14 'C:\PDM-work\grout\roof\holes-brace.txt' --suppress 'M12 Clearance Hole1' $CO 2>&1 | grep -E "^(SUPPRESSED|UNSUPPRESSED|HOLES|MISSING|SAVED|NOT SAVED|SAVE FAILED|FAILED|REFUSED)"
$C close-all --as sw >/dev/null
$X sklines "$F" Sketch1 2>&1 | grep SEG
$C close-all --as sw >/dev/null
