#!/bin/bash
# A245 (Grant's go, 29 Nov): replay the A235 rehearsal + A244 + the B-06 anchor mates on the CHECKED-OUT vault files, after
# the rename (SwRenameIn --checked-out) and Admin's pdm move. Every command saves only checked-out P:\ files and stops
# the stage on the first failure. Lists from the vault STAs before any change (C:\PDM-work\grout\a245, same as rehearsal).
# Usage: a245_vault.sh <stage>   stages: parts caps bracket kits 11 06A 06B 06C b06   (run in this order)
set -u; st=$1
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; H=/c/code/pdm/tools/sw-macros/bin/SwHoleCfg.exe; K=/c/code/pdm/tools/sw-macros/bin/SwSkEnd.exe
M=/c/code/pdm/tools/sw-macros/bin/SwMate.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe
L='C:\PDM-work\grout\a245'
SH='P:\APEX\SC08\_Shared'; L11='P:\APEX\SC08\LS-08X-11'; L06='P:\APEX\SC08\LS-08X-06'
fail=0
run() { $C close-all --as sw >/dev/null; local out; out=$("$@" --checked-out 2>&1); echo "$out" | grep -E "^(PRE-EXISTING|SET|SAVED|NOT SAVED|POINT|MOVED .*problem|CUT|SUPPRESSION|ADDED|BASE|PROP|FAILED|REFUSED|COMPONENT|CONFIG|COUNT|DELETED|RESULT|RELATION|DIMENSION|OFFSET|MATE|FLOATED|  error)" | grep -v "^MOVED	" | cut -c1-220
  if echo "$out" | grep -qE "^(NOT SAVED|FAILED|REFUSED|SAVE FAILED)"; then echo "!! STOP: $*"; fail=1; fi; }
g() { run $X "$@" --pre-errors-ok; }   # SwGrout with pre-existing errors listed, not counted
chk() { [ $fail -eq 0 ] || { $C close-all --as sw >/dev/null; exit 1; }; }
case $st in
parts)   bash /c/code/pdm/sw/weekend/a234_parts.sh 'P:' --checked-out ;;
caps)    run $K "$L11"'\ShaftA\08A11-HBW-01.SLDPRT' Main_Member coincident LS-08A-11_Outline-08A11-HB-SKEL1 '5,0,0' '0,0,0'; chk
         run $K "$L11"'\ShaftA\08A11-HBW-03.SLDPRT' Sketch5 coincident LS-08A-11_Outline-08A11-HB-SKEL1 '6995,0,0' '7000,0,0'; chk
         run $K "$L06"'\ShaftB\08B06-HBW-03.SLDPRT' Sketch5 coincident 'Tie_Beam_Centerlines B-08B06-HB-SKEL1' '7495,0,0' '7495,0,0' --offset=5 ;;
bracket) PL="$SH"'\08BXX-MSW-01.SLDPRT'; MSA="$L11"'\ShaftB\08BXX-MSA-01.SLDASM'
         for cf in 'PLATE ONLY' 'Default<As Machined>' 'Default<As Welded>'; do run $X setdims "$PL" "$cf" 'Thru Hole Dia.@Sketch6=14'; chk; done
         run $X addcfg "$PL" 'PLATE ONLY' 'PLATE ONLY 2A'; chk
         run $H cutin "$PL" 'PLATE ONLY 2A' 'Top Plane' 14 '0:170,0:-170' 'M12 Clearance Hole1'; chk
         run $X setprops "$PL" 'PLATE ONLY 2A' 'PartNo=08BXX-PLP-02' 'PartNoStatus=Provisional'; chk
         run $X kitcfg "$MSA" Default 2A; chk
         run $X setcomp "$MSA" 2A 08BXX-MSW-01-1 'PLATE ONLY 2A'; chk
         run $X setprops "$MSA" 2A 'PartNo=08BXX-MSA-02' 'Description=EXP JOINT BRACKET ASSY' 'PartNoStatus=Provisional' 'Finish=HDG & PAINTED' 'Weight="SW-Mass@@2A@08BXX-MSA-01.SLDASM"' ;;
kits)    SK="$SH"'\MDL-ROOF-SLEEVE-BOLT-08XXX.SLDASM'; N=SHAFT_B_CONCRETE_BEAM_2A
         run $X kitcfg "$SK" SHAFT_B_CONCRETE_BEAM $N; chk
         run $X matesup "$SK" "Distance1=on@$N"; chk
         run $X setdims "$SK" $N 'D1@Distance1=121'; chk
         run $X kitcfg 'P:\APEX\GNRIC\MDL-ANCHOR-GNRIC.SLDASM' ROOF_260X260_M12x125 BEAM_200X400_M12x125 'D1@Anchor_Position_Sketch=70' 'D2@Anchor_Position_Sketch=170' ;;
11)      for s in A B C; do g movelist "$L11"'\08'$s'11-STA-01.SLDASM' "$L"'\kitmove-'$s'11.tsv'; chk; done
         S="$L11"'\08B11-STA-01.SLDASM'
         for j in "08BXX-MSA-01-2 2A" "08BXX-MSA-01-3 2A" "MDL-ROOF-SLEEVE-BOLT-08XXX-19 SHAFT_B_CONCRETE_BEAM_2A" "MDL-ROOF-SLEEVE-BOLT-08XXX-20 SHAFT_B_CONCRETE_BEAM_2A"; do
           set -- $j; g setcomp "$S" Default $1 $2; chk; done ;;
06A|06B|06C) s=${st:2:1}; id=08${s}06
         for n in 1T 2T 3T 4B 4T 5B; do F="$L06"'\Shaft'$s'\'$id'-SFA-'$n'.SLDASM'
           g delcomp "$F" GNRIC-MSW-01.SLDPRT; chk
           g addfixed "$F" "$L"'\lists-'$s'06\'$id'-SFA-'$n'.tsv'; chk; done
         S="$L06"'\'$id'-STA-01.SLDASM'
         g delcomp "$S" GNRIC-BRA.SLDPRT; chk
         g delcomp "$S" MDL-80X40-TIE-BOLTS-GNRIC.SLDASM; chk
         g addfixed "$S" "$L"'\lists-'$s'06\sta.tsv' ;;
b06)     S="$L06"'\08B06-STA-01.SLDASM'; KA=MDL-ANCHOR-GNRIC; PLc='08BXX-MSA-01-1/08BXX-MSW-01-1'
         g setcomp "$S" Default MDL-ROOF-SLEEVE-BOLT-08XXX-17 SHAFT_B_CONCRETE_BEAM_2A; chk
         g addfixed "$S" "$L"'\anchor-B06.tsv'; chk
         KN=MDL-ANCHOR-GNRIC-1   # the only anchor kit in 08B06-STA-01 (as in the rehearsal); SwMate stops if it is not there
         mm() { echo "concentric;$KN/FAST-HST3-R-M12x125-A4-$1;cyl;$2,100,$3;0,1,0;$PLc;cyl;$2,75,$3;0,1,0"; }
         run $M "$S" --float "$KN" "$(mm 1 -344 -170)" "$(mm 2 -484 170)" "coincident;$KN/FAST-HST3-R-M12x125-A4-1;plane;-344,70,-160;0,1,0;$PLc;plane;-344,70,-140;0,-1,0" "$(mm 3 -344 170)" "$(mm 5 -484 -170)" ;;
*) echo "unknown stage $st"; exit 2 ;;
esac
$C close-all --as sw >/dev/null
[ $fail -eq 0 ] && echo "STAGE $st OK" || { echo "STAGE $st FAILED"; exit 1; }
