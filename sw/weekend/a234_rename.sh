#!/bin/bash
# A235 rehearsal, step 0: rename 08X11-BRA-01 -> 08XXX-BRA-01 and 08X11-MSP-01 -> 08XXX-MSP-01 in a Pack and Go copy, the parts
# moving to APEX\SC08\_Shared. Copies the parts, repoints every assembly that uses them (Document Manager), removes the old
# files, and proves no reference to an old name is left. Usage: a234_rename.sh <copy folder, e.g. /c/PDM-work/grout/a234/A11>
set -u; c=$1; D=/c/code/pdm/tools/sw-macros/bin
old=$c/APEX/SC08/LS-08X-11/_Shared; new=$c/APEX/SC08/_Shared; mkdir -p "$new"
for p in BRA MSP; do cp "$old/08X11-$p-01.SLDPRT" "$new/08XXX-$p-01.SLDPRT"; done
find "$c" -iname "*.SLDASM" | while read -r f; do cygpath -w "$f"; done > "$c.asms.txt"
$D/DmRefPaths.exe @"$c.asms.txt" > "$c.refs-before.txt" 2>&1
for p in BRA MSP; do
  grep -P "^COMP" "$c.refs-before.txt" | grep -i "08X11-$p-01" | cut -f2 | sort -u | while read -r a; do
    $D/DmRepoint.exe comp "$a" "08X11-$p-01.SLDPRT" "$(cygpath -w "$new/08XXX-$p-01.SLDPRT")" 2>&1 | grep -cE "^REPLACE.*True" | sed "s|^|  $(basename "$a"): replaced |"
  done
done
$D/DmRefPaths.exe @"$c.asms.txt" > "$c.refs-after.txt" 2>&1
n_old=$(grep -P "^COMP" "$c.refs-after.txt" | grep -ic "08X11-\(BRA\|MSP\)-01")
n_new=$(grep -P "^COMP" "$c.refs-after.txt" | grep -ic "08XXX-\(BRA\|MSP\)-01")
echo "REFERENCES after: old names $n_old, new names $n_new"
[ "$n_old" = 0 ] && rm -f "$old/08X11-BRA-01.SLDPRT" "$old/08X11-MSP-01.SLDPRT" && echo "old files removed from the copy"
