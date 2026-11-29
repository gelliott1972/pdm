#!/bin/bash
# A235 rehearsal proofs on one copy STA: interference (against job 3's vault result), STEP + every-bolt, rebuild.
# Usage: a234_proofs.sh <copy name, e.g. A11r> <screen id, e.g. 08A11> <LS-08X-nn folder> [root, e.g. P: for the vault (A245); outputs still go to proofs-<copy name>]
set -u; c=$1; id=$2; L=$3; B='\'; W="C:${B}PDM-work${B}grout${B}a234"
X=/c/code/pdm/tools/sw-macros/bin/SwGrout.exe; I=/c/code/pdm/tools/sw-macros/bin/SwInterf.exe; T=/c/code/pdm/tools/sw-macros/bin/SwStep.exe; C=/c/code/pdm/tools/SwCmd/bin/SwCmd.exe
R=${4:-${W}${B}${c}}; F="${R}${B}APEX${B}SC08${B}${L}${B}${id}-STA-01.SLDASM"
cd /c/PDM-work/grout/a234; mkdir -p proofs-$c
$C close-all --as sw >/dev/null
$I "$F" Default "${W}${B}proofs-$c${B}interf-$id.txt" 2>&1 | grep -E "REBUILD|INTERFERENCES|FAILED" | sed "s/^/$id /"
echo "   vault (job 3): $(grep -h INTERFERENCES /c/PDM-work/job3/proofs.log | grep "^$id" | cut -f2-4)"
$C close-all --as sw >/dev/null; rm -f proofs-$c/step-$id.STEP
$T "$F" Default "${W}${B}proofs-$c${B}step-$id.STEP" 2>&1 | grep -E "SAVED|FAIL" | sed "s/^/$id /"
OMP_NUM_THREADS=2 MKL_NUM_THREADS=2 OPENBLAS_NUM_THREADS=2 NUMEXPR_NUM_THREADS=2 python -I /c/code/pdm/sw/sestp/boltholes.py proofs-$c/step-$id.STEP proofs-$c/boltholes-$id.txt $id 2>&1 | tail -1
$C close-all --as sw >/dev/null
