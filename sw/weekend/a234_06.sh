#!/bin/bash
# A235/A238 rehearsal on a 06 copy: joint 8.2 swap (as change E did for the 11s). In the 6 SFAs: GNRIC-MSW-01 out, 08XXX-MSP-01
# seats in (fixed, from a234_lists.py); in the STA: GNRIC-BRA and MDL-80X40-TIE-BOLTS-GNRIC out, 08XXX-BRA-01 rails and M12x65 kits in.
# Usage: a234_06.sh <copy, e.g. A06> <id, e.g. 08A06> <lists folder>
set -u; c=$1; id=$2; Ls=$3; B='\'
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe
D="C:${B}PDM-work${B}grout${B}a234${B}${c}${B}APEX${B}SC08${B}LS-08X-06"
run() { $C close-all --as sw >/dev/null; $X "$@" --pre-errors-ok 2>&1 | grep -E "^(PRE-EXISTING|DELETED|COUNT|ADDED|SAVED|NOT SAVED|FAILED|REFUSED|WHATSWRONG|errors)"; }
for t in /c/PDM-work/grout/a234/$Ls/${id}-SFA-*.tsv; do
  n=$(basename $t .tsv); f=$(find /c/PDM-work/grout/a234/$c/APEX/SC08/LS-08X-06 -iname "$n.SLDASM" | head -1); w=$(cygpath -w "$f")
  run delcomp "$w" GNRIC-MSW-01.SLDPRT
  run addfixed "$w" "$(cygpath -w $t)"
done
S="${D}${B}${id}-STA-01.SLDASM"
run delcomp "$S" GNRIC-BRA.SLDPRT
run delcomp "$S" MDL-80X40-TIE-BOLTS-GNRIC.SLDASM
run addfixed "$S" "$(cygpath -w /c/PDM-work/grout/a234/$Ls/sta.tsv)"
$C close-all --as sw >/dev/null
