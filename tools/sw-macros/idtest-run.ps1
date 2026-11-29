# ID survival test (APEX-A184): one SOLIDWORKS slot, through the gate, on a Pack and Go copy only.
#   powershell -NoProfile -ExecutionPolicy Bypass -File C:\code\pdm\tools\sw-macros\idtest-run.ps1 [-Top <P:\...\x.SLDASM>] [-Plan <plan.txt>]
# 1. takes the SOLIDWORKS lock as dev (the head of the queue: queue add first if others wait)
# 2. Pack and Go of -Top (read only on P:\) into C:\PDM-work\idtest\<stamp>\model, then closes SOLIDWORKS
# 3. SwIdTest run on the copy: dumps and survival.tsv in C:\PDM-work\idtest\<stamp>\out
# 4. closes SOLIDWORKS (close-all --exit) and unlocks. Nothing on P:\ or in the vault changes.
param(
    [string] $Top = 'P:\APEX\SC08\LS-08X-04\ShaftB\08B04-SFA-3T.SLDASM',   # has LocalLPattern1 (13 Nov); multi-body members
    [string] $Plan = ''
)
$ErrorActionPreference = 'Stop'
$SwCmd = 'C:\code\pdm\tools\SwCmd\bin\SwCmd.exe'
$Id = 'C:\code\pdm\tools\sw-macros\bin\SwIdTest.exe'
$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmm')
$base = "C:\PDM-work\idtest\$stamp"
$t0 = Get-Date
function Step($what, [scriptblock] $b) { Write-Host "== $what ($([int]((Get-Date) - $t0).TotalSeconds) s)"; & $b; if ($LASTEXITCODE -ne 0) { Write-Host "STOPPED at: $what (exit $LASTEXITCODE)"; & $SwCmd close-all --exit --as dev; & $SwCmd unlock --as dev; exit 1 } }
# the lock first, on its own: if it isn't ours, stop at once and touch nothing (Admin 29 Nov: no close-all, no unlock)
Write-Host "== lock"
& $SwCmd lock --as dev --purpose "ID survival test (A184) on a Pack and Go copy" --minutes 60
if ($LASTEXITCODE -ne 0) { Write-Host "STOPPED: no SOLIDWORKS lock for dev (exit $LASTEXITCODE). Nothing was done."; exit 1 }
Step 'Pack and Go (reads P:\ only)' { & $SwCmd pack-and-go $Top "$base\model" --as dev }
Step 'close SOLIDWORKS' { & $SwCmd close-all --exit --as dev }
$copy = Get-ChildItem "$base\model" -Recurse -Filter (Split-Path $Top -Leaf) | Select-Object -First 1
if ($null -eq $copy) { Write-Host "STOPPED: the copied top isn't in $base\model"; & $SwCmd unlock --as dev; exit 1 }
$a = @('run', $copy.FullName, "$base\out"); if ($Plan -ne '') { $a += @('--plan', $Plan) }
& $Id @a 2>&1 | Tee-Object "$base\swidtest.log"
$rc = $LASTEXITCODE
& $SwCmd close-all --exit --as dev | Out-Null
& $SwCmd unlock --as dev
Write-Host "Done in $([int]((Get-Date) - $t0).TotalMinutes) min, exit $rc. Table: $base\out\survival.tsv"
exit $rc
