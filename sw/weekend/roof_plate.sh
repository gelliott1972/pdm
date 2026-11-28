#!/bin/bash
# Roof plates (APEX-A167/A168, A151), 28 Nov 2026: one sleeve weldment (08XXX-HBA-01 or 08X11-HBW-04), changed in place in all
# configurations: plate 260x260x16 (top held at the soffit, the extra 6 goes down), tube 6 shorter (sleeve bottom held), the 4
# old Ø13.5 anchor holes suppressed, 16 holes Ø14 from rebar's table (C:\code\apex\rebar\roof plate hole table.md).
# Usage: roof_plate.sh <part> <tube length now> <plate top y now> [--checked-out]
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe; H=/c/code/pdm/tools/sw-macros/bin/SwPlateHoles.exe
F=$1; L=$2; TOP=$3; CO=$4
NEWL=$(python -I -c "print(round($L - 6, 3))")
$C close-all --as sw >/dev/null
$X setdims "$F" '*' "D1@Sketch1=$NEWL" $CO 2>&1 | grep -E "^(SET|CONFIG|SAVED|NOT SAVED|SAVE FAILED|FAILED|REFUSED|PROBLEM)"
$C close-all --as sw >/dev/null
$X gvall "$F" 'Roof_Plate_Edge_Length=260' 'Roof_Plate_Thickness=16' $CO 2>&1 | grep -E "^(GLOBAL|SAVED|NOT SAVED|SAVE FAILED|FAILED|REFUSED|PROBLEM)"
$C close-all --as sw >/dev/null
$H "$F" add ROOF_ANCHOR_HOLES_16 0,1,0 "0,$TOP,0" 1,0,0 14 'C:\PDM-work\grout\roof\holes-sleeve.txt' --suppress 'M12 Clearance Hole1' $CO 2>&1 | grep -E "^(SUPPRESSED|UNSUPPRESSED|HOLES|MISSING|SAVED|NOT SAVED|SAVE FAILED|FAILED|REFUSED)"
$C close-all --as sw >/dev/null
