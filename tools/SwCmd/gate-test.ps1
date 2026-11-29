# Gate test on a scratch desk folder; no command here reaches SOLIDWORKS (refused calls stop before it; lock, unlock,
# queue and step never touch it).
$ErrorActionPreference = 'Continue'
$D = 'C:\code\pdm\scratch\gate-test'
Remove-Item -Recurse -Force $D -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$D\sw" | Out-Null
$env:PDM_DESK_DIR = $D
$env:SWCMD_GATE_TEST = '1'
$X = 'C:\code\pdm\tools\SwCmd\bin\SwCmd-next.exe'
$fails = 0
function Run($label, [int]$want, [string[]]$a) {
    $out = & $X @a 2>&1 | ForEach-Object { "$_" }
    $rc = $LASTEXITCODE
    $ok = $rc -eq $want
    if (-not $ok) { $script:fails++ }
    "{0} {1} (exit {2}, want {3})" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $label, $rc, $want
    $out | ForEach-Object { "      $_" }
}
function Show { $l = if (Test-Path "$D\sw\lock.json") { Get-Content -Raw "$D\sw\lock.json" } else { '(none)' }; $p = if (Test-Path "$D\sw\pause.json") { Get-Content -Raw "$D\sw\pause.json" } else { '(none)' }; "      lock: $l"; "      pause: $p" }

"== 1. empty queue: anyone locks; --minutes sets until; step"
Run 'r1 lock --minutes 20' 0 @('lock','--as','r1','--purpose','round one','--minutes','20')
Run 'r1 step' 0 @('step','--as','r1','file 3 of 9')
Run 'r2 step refused (not holder)' 5 @('step','--as','r2','x')
Run 'r1 renew keeps step' 0 @('lock','--as','r1')
Show
"== 2. queue order: r2 then r3 queue; lock held by r1"
Run 'r2 queue add' 0 @('queue','add','--as','r2','--purpose','job two','--minutes','10')
Run 'r3 queue add' 0 @('queue','add','--as','r3','--purpose','job three','--minutes','5')
Run 'r2 duplicate add refused' 2 @('queue','add','--as','r2','--purpose','again','--minutes','5')
Run 'r2 lock while r1 holds' 5 @('lock','--as','r2')
Run 'r2 one-off command while r1 holds' 5 @('rebuild','C:\code\pdm\scratch\0807\plp\08XXX-PLP-20.SLDPRT','--as','r2')
Run 'r1 unlock' 0 @('unlock','--as','r1')
Run 'r3 lock out of turn' 5 @('lock','--as','r3')
Run 'r9 (not queued) one-off command' 5 @('rebuild','C:\code\pdm\scratch\0807\plp\08XXX-PLP-20.SLDPRT','--as','r9')
Run 'r2 lock (head)' 0 @('lock','--as','r2','--purpose','job two','--minutes','10')
Show
Run 'queue list' 0 @('queue','list')
"== 3. urgent let-through while r2 holds a round"
Run 'r4 queue add --urgent' 0 @('queue','add','--as','r4','--purpose','quick check','--minutes','3','--urgent')
Show
Run 'r2 non-safe-point command now paused' 4 @('rebuild','C:\code\pdm\scratch\0807\plp\08XXX-PLP-20.SLDPRT','--as','r2')
Run 'r3 lock refused while pause for r4' 4 @('lock','--as','r3')
Run 'r2 unlock (yields)' 0 @('unlock','--as','r2')
Run 'queue list (r4, r2 yielded, r3)' 0 @('queue','list')
Run 'r4 lock' 0 @('lock','--as','r4')
Run 'r4 unlock (clears pause)' 0 @('unlock','--as','r4')
Show
Run 'r3 lock out of turn (r2 is next)' 5 @('lock','--as','r3')
Run 'r2 lock again' 0 @('lock','--as','r2')
Run 'r2 unlock' 0 @('unlock','--as','r2')
"== 4. letthrough.json from the Desk: r5 behind r3, Grant lets r5 through"
Run 'r5 queue add' 0 @('queue','add','--as','r5','--purpose','five','--minutes','4')
Run 'r3 lock (head)' 0 @('lock','--as','r3','--minutes','30')
$id = ((Get-Content -Raw "$D\sw\queue.json" | ConvertFrom-Json).items | Where-Object { $_.session -eq 'r5' }).id
'{"id":"' + $id + '","by":"grant","at":"2026-11-29T10:00:00Z"}' | Set-Content -Encoding ascii "$D\sw\letthrough.json"
Run 'queue list applies letthrough' 0 @('queue','list')
"      letthrough.json still there: $(Test-Path "$D\sw\letthrough.json")"
Show
Run 'r3 unlock (yields to r5)' 0 @('unlock','--as','r3')
Run 'r5 lock' 0 @('lock','--as','r5')
Run 'r5 unlock' 0 @('unlock','--as','r5')
Run 'r3 lock again' 0 @('lock','--as','r3')
"== 5. Grant's Pause and Resume during r3's round"
'{"requestedAt":"2026-11-29T10:05:00Z","by":"grant"}' | Set-Content -Encoding ascii "$D\sw\pause.json"
Run 'r3 non-safe-point paused' 4 @('rebuild','C:\code\pdm\scratch\0807\plp\08XXX-PLP-20.SLDPRT','--as','r3')
Run 'r3 unlock' 0 @('unlock','--as','r3')
Run 'queue list (r3 first again after Grant pause)' 0 @('queue','list')
Run 'r1 queue add while Grant paused' 0 @('queue','add','--as','r1','--purpose','other','--minutes','5')
Run 'grant lock' 0 @('lock','--as','grant')
Remove-Item "$D\sw\pause.json"
Run 'grant unlock (Resume)' 0 @('unlock','--as','grant')
Run 'r1 lock refused (r3 first)' 5 @('lock','--as','r1')
Run 'r3 lock again after Resume' 0 @('lock','--as','r3')
Run 'r3 unlock' 0 @('unlock','--as','r3')
Run 'r1 lock' 0 @('lock','--as','r1')
Run 'r1 unlock' 0 @('unlock','--as','r1')
"== 6. stale lock, letthrough for a missing id, queue remove rules"
'{"holder":"r6","purpose":"crashed","since":"2026-11-29T09:00:00Z","kind":"command","pid":999999}' | Set-Content -Encoding ascii "$D\sw\lock.json"
Run 'r7 lock over a stale command lock' 0 @('lock','--as','r7')
Run 'r7 unlock' 0 @('unlock','--as','r7')
'{"id":"qnothere","by":"grant","at":"x"}' | Set-Content -Encoding ascii "$D\sw\letthrough.json"
Run 'missing letthrough id cleared' 0 @('queue','list')
"      letthrough.json still there: $(Test-Path "$D\sw\letthrough.json")"
Run 'r8 queue add' 0 @('queue','add','--as','r8','--purpose','eight','--minutes','5')
$id8 = ((Get-Content -Raw "$D\sw\queue.json" | ConvertFrom-Json).items | Where-Object { $_.session -eq 'r8' }).id
Run 'r9 removes r8 item refused' 2 @('queue','remove','--as','r9',$id8)
Run 'grant removes it' 0 @('queue','remove','--as','grant',$id8)
"== 7. two queue add at once (20 sessions in parallel)"
$jobs = 1..20 | ForEach-Object { $n = $_; Start-Job -ScriptBlock { param($x, $d, $n) $env:PDM_DESK_DIR = $d; & $x queue add --as ("p" + $n) --purpose "parallel" --minutes 1 2>&1 | Out-Null; $LASTEXITCODE } -ArgumentList $X, $D, $n }
$codes = $jobs | Wait-Job | Receive-Job; $jobs | Remove-Job
$count = ((Get-Content -Raw "$D\sw\queue.json" | ConvertFrom-Json).items | Where-Object { $_.session -like 'p*' }).Count
$ok = ($count -eq 20) -and (@($codes | Where-Object { $_ -ne 0 }).Count -eq 0)
if (-not $ok) { $fails++ }
"{0} 20 parallel adds -> {1} items, exits: {2}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $count, (($codes | Sort-Object -Unique) -join ',')
"== 8. recycle (test mode: fake memory and documents; SOLIDWORKS never touched)"
foreach ($i in (Get-Content -Raw "$D\sw\queue.json" | ConvertFrom-Json).items) { & $X queue remove --as grant $i.id *> $null }
Run 'r1 lock' 0 @('lock','--as','r1','--purpose','long export')
Run 'r2 recycle refused (not holder)' 5 @('recycle','--as','r2')
$env:SWCMD_FAKE_GB = $null
Run 'not running: nothing to recycle' 0 @('recycle','--as','r1')
$env:SWCMD_FAKE_GB = '10'
Run 'under the limit: not recycled' 0 @('recycle','--as','r1')
$env:SWCMD_FAKE_GB = '77.3'; $env:SWCMD_FAKE_DOCS = '3'
Run 'documents open: refused' 2 @('recycle','--as','r1')
$env:SWCMD_FAKE_DOCS = '0'
Run 'over the limit, nothing open: recycled' 0 @('recycle','--as','r1')
Show
$env:SWCMD_FAKE_GB = '5'
Run '--force under the limit: recycled' 0 @('recycle','--as','r1','--force','--limit-gb','30')
Run 'renew keeps lastRecycle' 0 @('lock','--as','r1','--minutes','10')
$ok = (Get-Content -Raw "$D\sw\lock.json") -match '"lastRecycle":\{"at":"[^"]+","fromGB":5\.0,"oldPid":4242,"newPid":0\}'
if (-not $ok) { $fails++ }; "{0} lastRecycle kept in lock.json after renew" -f ($(if ($ok) { 'PASS' } else { 'FAIL' }))
$n = @(Get-Content "$D\sw\recycle.log").Count
$ok = $n -eq 2; if (-not $ok) { $fails++ }; "{0} recycle.log has {1} lines" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $n
Run '--limit-gb only for recycle' 2 @('lock','--as','r1','--limit-gb','5')
Run 'r1 unlock' 0 @('unlock','--as','r1')
$env:SWCMD_FAKE_GB = $null; $env:SWCMD_FAKE_DOCS = $null
"== RESULT: $fails failure(s)"


