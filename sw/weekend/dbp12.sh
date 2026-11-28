#!/bin/bash
# D (APEX-A147), 28 Nov 2026: kick braces 12 shorter at the top. New configurations of 08X11-DBP-01 (A-11, C-11) and
# 08B11-DBP-01 (B-11): Sketch1 D5 692 -> 680 (vertical rise 12 less; the top end stays at the part's top, so in the post the
# top still meets the head plate and the bottom end comes back to its old place). Old configurations untouched.
# Usage: dbp12.sh <folder holding 08X11-DBP-01.SLDPRT> <folder holding 08B11-DBP-01.SLDPRT> [--checked-out]
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe
F1="$1\\08X11-DBP-01.SLDPRT"; F2="$2\\08B11-DBP-01.SLDPRT"; CO=$3
run() { $C close-all --as sw >/dev/null; echo "> $*"; $X "$@" $CO 2>&1 | grep -E "^(SET|CFG|ADDED|PROP|COUNT|SAVED|NOT SAVED|SAVE FAILED|PROBLEM|FAILED|REFUSED|CONFIG)" | cut -c1-200; }
run addcfg "$F1" 'Default<As Machined>' 'Default-12<As Machined>'
run setdims "$F1" 'Default-12<As Machined>' 'D5@Sketch1=680'
run setprops "$F1" 'Default-12<As Machined>' 'PartNo=08X11-DBP-02' 'Description=RHS 40x80x8mm BRACE, SHAFTS A&C, x16 head pair (top 12 lower, APEX-A147)' 'PartNoStatus=Provisional'
run addcfg "$F2" 'SHAFT_B<As Machined>' 'SHAFT_B-12<As Machined>'
run setdims "$F2" 'SHAFT_B-12<As Machined>' 'D5@Sketch1=680'
run setprops "$F2" 'SHAFT_B-12<As Machined>' 'PartNo=08B11-DBP-02' 'Description=RHS 40x80x8mm BRACE, SHAFT B, x16 head pair (top 12 lower, APEX-A147)' 'PartNoStatus=Provisional'
$C close-all --as sw >/dev/null
