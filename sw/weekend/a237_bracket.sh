#!/bin/bash
# A237/A239/A240 rehearsal: 08BXX-MSW-01 "PLATE ONLY" holes 13.5 -> 14 (in place, every configuration); with --2a also
# "PLATE ONLY 2A" (2 x 14 at +-170 on the long centreline, PartNo 08BXX-PLP-02) and 08BXX-MSA-01 "2A" (08BXX-MSA-02) using it.
# Usage: a237_bracket.sh <plate .SLDPRT> <MSA .SLDASM or -> [--2a]
set -u; PL=$1; MSA=$2; two=${3:-}
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; H=/c/code/pdm/tools/sw-macros/bin/SwHoleCfg.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe
run() { $C close-all --as sw >/dev/null; "$@" 2>&1 | grep -E "^(SET|SAVED|NOT SAVED|CUT|SUPPRESSION|REBUILD|ADDED|BASE|PROP|FAILED|REFUSED|COMPONENT|CONFIG|SETCOMP|OLD|NEW)"; }
echo "== plate holes 14"; run $X setdims "$PL" 'PLATE ONLY' 'Thru Hole Dia.@Sketch6=14'
[ "$two" = --2a ] || { $C close-all --as sw >/dev/null; exit 0; }
echo "== PLATE ONLY 2A"; run $X addcfg "$PL" 'PLATE ONLY' 'PLATE ONLY 2A'
run $H cutin "$PL" 'PLATE ONLY 2A' 'Top Plane' 14 '0:170,0:-170' 'M12 Clearance Hole1'
run $X setprops "$PL" 'PLATE ONLY 2A' 'PartNo=08BXX-PLP-02' 'PartNoStatus=Provisional'
echo "== MSA 2A"; run $X kitcfg "$MSA" Default 2A
run $X setcomp "$MSA" 2A 08BXX-MSW-01-1 'PLATE ONLY 2A'
run $X setprops "$MSA" 2A 'PartNo=08BXX-MSA-02' 'Description=EXP JOINT BRACKET ASSY' 'PartNoStatus=Provisional' 'Finish=HDG & PAINTED' 'Weight="SW-Mass@@2A@08BXX-MSA-01.SLDASM"'
$C close-all --as sw >/dev/null
