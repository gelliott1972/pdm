#!/bin/bash
# A235/A238 rehearsal, step 1: the shared joint 8.2 parts in a copy's APEX\SC08\_Shared (after a234_rename.sh / SwRenameIn).
# Seat 08XXX-MSP-01: 46 long (centred extrusion), hole 32 from the post face. Rail 08XXX-BRA-01: holes 20 from the tube ends
# (+-198 on Default = 436), new configuration 936 (tube 936, caps at +-468, holes +-448 in their own cut). PartNos per A235.
# Usage: a234_parts.sh <copy folder, Windows path> [--checked-out]
set -u; R="$1\APEX\SC08\_Shared"; co=${2:-}
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; H=/c/code/pdm/tools/sw-macros/bin/SwHoleCfg.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe
run() { $C close-all --as sw >/dev/null; "$@" $co 2>&1 | grep -E "^(SET|SAVED|NOT SAVED|POINT|MOVED|CUT|SUPPRESSION|REBUILD|ADDED|BASE|PROP|FAILED|REFUSED)" ; }
M="$R\08XXX-MSP-01.SLDPRT"; A="$R\08XXX-BRA-01.SLDPRT"
echo "== seat"; run $X setdims "$M" Default 'D1@Boss-Extrude1=46'
run $H move "$M" Sketch2 '31=32'
run $X setprops "$M" Default 'PartNo=08XXX-MSP-01' 'Description=EA SEAT 75x50x5mm x46mm (joint 8.2)'
echo "== rail 436"; run $H move "$A" Sketch4 '199=198,-199=-198'
run $X setprops "$A" Default 'PartNo=08XXX-BRA-01'
echo "== rail 936"; run $X addcfg "$A" Default 936
run $X setdims "$A" 936 'D1@Boss-Extrude1=936' 'D19@Boss-Extrude2=468' 'D19@Boss-Extrude3=468'
run $H addcut "$A" Cut-Extrude1 936 '-448,448'
run $X setprops "$A" 936 'PartNo=08XXX-BRA-02' 'Description=SHS 40x40x4mm x936mm RAIL + 2 END CAPS (joint 8.2)'
$C close-all --as sw >/dev/null
