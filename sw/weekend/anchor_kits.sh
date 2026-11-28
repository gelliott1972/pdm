#!/bin/bash
# Roof anchor kits for the 260 plates (APEX-A168, hilti: HST3-R M12x125 stays; 4 anchors in the main holes), 28 Nov 2026:
# new configurations of MDL-ANCHOR-GNRIC derived from the 220 ones, Anchor_Position_Sketch 85/85 -> 110/110 and 85/125 -> 110/152.
# Usage: anchor_kits.sh <MDL-ANCHOR-GNRIC.SLDASM> [--checked-out]
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe; K=$1; CO=$2
run() { $C close-all --as sw >/dev/null; $X "$@" $CO 2>&1 | grep -E "^(BASE|ADDED|SET|SAVED|NOT SAVED|SAVE FAILED|FAILED|REFUSED|PROBLEM)" | cut -c1-200; }
run addcfg "$K" ROOF_220X220_M12x125 ROOF_260X260_M12x125
run setdims "$K" ROOF_260X260_M12x125 'D1@Anchor_Position_Sketch=110' 'D2@Anchor_Position_Sketch=110'
run addcfg "$K" ROOF_220X300_M12x125 ROOF_260X340_M12x125
run setdims "$K" ROOF_260X340_M12x125 'D1@Anchor_Position_Sketch=110' 'D2@Anchor_Position_Sketch=152'
$C close-all --as sw >/dev/null
