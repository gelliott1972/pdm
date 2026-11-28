# D on P:\ (APEX-A128/A145/A147/A149, 28 Nov 2026), the 52 files checked out first. Each stage stops the script on any
# NOT SAVED / PROBLEM / FAILED / REFUSED line. Stages: parts, asms (LMWs, SFW-01, HBAs from d_lists.py), skel (6 HB-SKEL),
# seg (re-save the 18 header segments against the new skeletons), kits (the two MDL-TIE-BEAM kits).
# Usage: d_apply.ps1 -Stage parts|asms|skel|seg|kits
param([string]$Stage)
$X = 'C:\code\pdm\tools\sw-macros\bin\SwGrout.exe'; $SWC = 'C:\code\pdm\tools\SwCmd\bin\SwCmd.exe'
$script:stop = $false
function Run([string[]]$argv) {
  if ($script:stop) { return }
  & $SWC close-all --as sw | Out-Null
  $out = & $X @argv '--checked-out' 2>&1 | ForEach-Object { "$_" }
  $out | Select-String '^(SET|GLOBAL|ADDED|PROP|COMPONENT|POINT|MATEDIST|EQ ADDED|FIXED|CFG|COUNT|SAVED|NOT SAVED|SAVE FAILED|PROBLEM|FAILED|REFUSED|DISTANCE)' | ForEach-Object { '  ' + $_.Line.Substring(0, [Math]::Min(180, $_.Line.Length)) }
  if ($out | Select-String '^(NOT SAVED|SAVE FAILED|PROBLEM|FAILED|REFUSED)') { $script:stop = $true; "STOPPED at: $($argv -join ' ')" }
}
$S = 'P:\APEX\SC08\_Shared'
if ($Stage -eq 'parts') {
  "08XXX-PLP: x16 configurations"
  Run @('addcfg', "$S\08XXX-PLP.SLDPRT", 'PL_200x140', 'PL_200x140x16')
  Run @('addcfg', "$S\08XXX-PLP.SLDPRT", 'PL_200x140-Perpendicular slots', 'PL_200x140x16-Perpendicular slots')
  Run @('setdims', "$S\08XXX-PLP.SLDPRT", 'PL_200x140x16', 'D1@Boss-Extrude1=16', 'Thru Hole Depth@Sketch4=16', 'Thru Hole Depth@Sketch9=16')
  Run @('setdims', "$S\08XXX-PLP.SLDPRT", 'PL_200x140x16-Perpendicular slots', 'D1@Boss-Extrude1=16', 'Thru Hole Depth@Sketch7=16', 'Thru Hole Depth@Sketch9=16')
  Run @('setprops', "$S\08XXX-PLP.SLDPRT", 'PL_200x140x16', 'PartNo=08XXX-PLP-34', 'Description=HB INTERFACE PLATE 200x140x16 v1')
  Run @('setprops', "$S\08XXX-PLP.SLDPRT", 'PL_200x140x16-Perpendicular slots', 'PartNo=08XXX-PLP-35', 'Description=HB INTERFACE PLATE 200x140x16 v2')
  "08XXX-PLP-20: 16"
  Run @('gvall', "$S\08XXX-PLP-20.SLDPRT", 'End_Plate_Thickness=16')
  "GNRIC-LM: PL-383 configurations"
  $L = 'P:\APEX\GNRIC\GNRIC-LM.SLDPRT'
  $lm = @(@('PL-395+6M+250-SPL', 'GNRIC-LMP-21', 'RHS 40x80x8mm MEMBER x2133mm'), @('PL-395+1M+204-MITRE', 'GNRIC-LMP-22', 'RHS 40x80x8mm MEMBER x837mm MITRED'),
          @('PL-395+5M+250-SPL', 'GNRIC-LMP-23', 'RHS 40x80x8mm MEMBER x1883mm'), @('PL-395+3M+0-EC', 'GNRIC-LWP-25', 'RHS 40x80x8mm MEMBER x1128mm +EC'))
  foreach ($c in $lm) { $new = ($c[0] -replace '^PL-395', 'PL-383') + '<As Machined>'
    Run @('addcfg', $L, ($c[0] + '<As Machined>'), $new); Run @('gv', $L, $new, 'Start_Offset=383'); Run @('setprops', $L, $new, "PartNo=$($c[1])", "Description=$($c[2])") }
  "08X06-SFW-04: Updated-12"
  $F4 = 'P:\APEX\SC08\LS-08X-06\_Shared\08X06-SFW-04.SLDPRT'
  Run @('addcfg', $F4, 'Updated<As Machined>', 'Updated-12<As Machined>')
  Run @('setdims', $F4, 'Updated-12<As Machined>', 'D2@Sketch1-08X06-SFP-031=757')
  Run @('setprops', $F4, 'Updated-12<As Machined>', 'PartNo=08X06-SFW-05', 'Description=LS-08X-06 SUB FRAME TOP SUB-ASSY 1A (top 12 lower, APEX-A147)')
}
if ($Stage -eq 'asms') {
  foreach ($t in Get-ChildItem 'C:\PDM-work\d-run\lists' -Filter '*.tsv') {
    $f = Get-ChildItem P:\APEX\SC08 -Recurse -Filter ($t.BaseName + '.SLDASM') | Where-Object { $_.FullName -notmatch '\\\.pdm' } | Select-Object -First 1
    "$($t.BaseName)"; Run @('setcomplist', $f.FullName, $t.FullName) }
}
if ($Stage -eq 'skel') {
  foreach ($s in 'A', 'B', 'C') {
    "08$($s)11-HB-SKEL"; Run @('gvall', "P:\APEX\SC08\LS-08X-11\Shaft$s\08$($s)11-HB-SKEL.SLDPRT", 'End_Plate_Thickness=16')
    $k = "P:\APEX\SC08\LS-08X-06\Shaft$s\08$($s)06-HB-SKEL.SLDPRT"
    "08$($s)06-HB-SKEL"; Run @('setdims', $k, '*', 'D7@Tie_Beam_Centerline=16', 'D12@Tie_Beam_Centerline=16'); Run @('gvall', $k, 'End_Plate_Thickness=16')
  }
}
if ($Stage -eq 'kits') {
  $K1 = "$S\MDL-TIE-BEAM-TO-SUBFRAME-BOLTS-08XXX.SLDASM"; $K2 = "$S\MDL-TIE-BEAM-ENDPLATE-BOLTS-08XXX.SLDASM"
  "TO-SUBFRAME kit (150x90): M12x65 ISO 4014, stack 25 -> 37"
  Run @('setcomp', $K1, '150x90', 'FAST-HEX-8.8-HDG-2', 'ISO 4014 - M12 x 65-N')
  Run @('matedist', $K1, 'Distance1', '12')
  "ENDPLATE kit (Default): M12x55, stack 20 -> 32"
  Run @('setcomp', $K2, 'Default', 'FAST-HEX-8.8-HDG-1', 'ISO 4017 - M12 x 55-N')
  Run @('movecomp', $K2, 'Default', 'FAST-WSH-8.8-HDG-2', '-12 0 0')
}
& $SWC close-all --as sw | Out-Null
if ($script:stop) { "STAGE $Stage STOPPED" } else { "STAGE $Stage done" }
