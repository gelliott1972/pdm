#!/bin/bash
# A248/A250: add + mate the planned anchor kits in one STA, then the proofs. Rehearsal (copy) or vault (--vault, checked out).
# Usage: a248_run.sh <tag e.g. B11> <LS e.g. LS-08B-11> <STA path> <kit path> [--vault]
set -u; tag=$1; LS=$2; S=$3; K=$4; V=${5:-}
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; M=/c/code/pdm/tools/sw-macros/bin/SwMate.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe
W='C:\PDM-work\grout\a248'; P=$([ "$V" = --vault ] && echo v || echo r); co=$([ "$V" = --vault ] && echo --checked-out || echo)
cd /c/PDM-work/grout/a248
low() { powershell -NoProfile -Command 'Get-Process SLDWORKS -ErrorAction SilentlyContinue | ForEach-Object { $_.PriorityClass = "BelowNormal" }'; }
stop() { echo "!! STOP $tag: $1"; $C close-all --as sw >/dev/null; exit 1; }
$C close-all --as sw >/dev/null; low
$X xforms "$S" Default "$W\\$P-$tag-before.txt" | tail -1
$C close-all --as sw >/dev/null
KIT248="$K" python -I /c/code/pdm/sw/weekend/mates248.py list "${PLAN:-plan.tsv}" $LS $P-$tag-list.tsv || stop list
$X addfixed "$S" "$W\\$P-$tag-list.tsv" --pre-errors-ok $co > $P-$tag-add.txt 2>&1
grep -E "^(SAVED|NOT SAVED|FAILED|REFUSED|PRE-EXISTING)" $P-$tag-add.txt | cut -c1-200
grep -q "^SAVED" $P-$tag-add.txt || stop addfixed
$C close-all --as sw >/dev/null
KIT248="$K" python -I /c/code/pdm/sw/weekend/mates248.py mates "${PLAN:-plan.tsv}" $LS $P-$tag-add.txt $P-$tag-mates.txt $P-$tag-floats.txt || stop mates
fl=(); while read -r k; do k=${k%$'\r'}; fl+=(--float "$k"); done < $P-$tag-floats.txt
$M "$S" $co "${fl[@]}" "@$W\\$P-$tag-mates.txt" > $P-$tag-mate.txt 2>&1
grep -E "^(RESULT|SAVED|NOT SAVED|REFUSED)|FAILED" $P-$tag-mate.txt | head -10 | cut -c1-200
grep -q "^SAVED" $P-$tag-mate.txt || stop mate
$C close-all --as sw >/dev/null
$X xforms "$S" Default "$W\\$P-$tag-after.txt" | tail -1
$C close-all --as sw >/dev/null
python -I /c/code/pdm/sw/weekend/a234_xfdiff.py $P-$tag-before.txt $P-$tag-after.txt 'MDL-ANCHOR-GNRIC' 'FAST-HST3' > $P-$tag-xfdiff.txt
head -1 $P-$tag-xfdiff.txt
echo "DONE $tag"
