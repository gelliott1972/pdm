# pdm-vault.ps1 - cheap, repeatable vault steps for the PDM (admin command line). One line per file.
#   locks                          list every check-out in the vault (who, PC, since)
#   get                            Download latest (pdm get), summary line only
#   checkout <files...>            pdm checkout, then shows each file's state
#   checkin  <files...> -Note "x"  pdm checkin (parts first: give them in that order), then verify
#   verify   <files...>            per file: in vault, unlocked, PartNos, missing refs, local read-only
#   partnos  <PartNo...>           are these PartNos free in the register?
# Needs: the PDM app installed (pdm.exe), the AWS pdm-admin SSO login. Runs one pdm command at a time; logs to %TEMP%.
param([Parameter(Position=0)][string]$Cmd, [Parameter(Position=1, ValueFromRemainingArguments=$true)][string[]]$Items, [string]$Note)
$ErrorActionPreference = 'Continue'
$pdm = "$env:LOCALAPPDATA\PDM\current\pdm.exe"
$aws = @('--profile', 'pdm-admin', '--region', 'ap-east-1', '--output', 'json')
$log = Join-Path $env:TEMP ("pdm-vault-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + ".txt")

function Key($f) { ($f -replace '^[Pp]:[\\/]', '') -replace '\\', '/' }
function Index { (aws dynamodb scan --table-name pdm-files @aws | ConvertFrom-Json).Items }
function V($x) { if ($null -eq $x) { '' } else { ($x.PSObject.Properties | Select-Object -First 1).Value } }
function RunPdm([string[]]$a) { & $pdm @a *> $log; Get-Content $log | Where-Object { $_ -notmatch '^Vault:' } }

function Verify([string[]]$files) {
  $idx = Index; $by = @{}; foreach ($i in $idx) { $by[(V $i.path).ToLower()] = $i }
  foreach ($f in $files) {
    $k = (Key $f).ToLower(); $i = $by[$k]
    $ro = if (Test-Path $f) { if ((Get-Item $f).IsReadOnly) { 'read-only' } else { 'WRITABLE' } } else { 'no local file' }
    if (-not $i) { "{0}: NOT IN VAULT ({1})" -f $f, $ro; continue }
    $lock = V $i.lockedBy; $pn = @($i.partNos.L | ForEach-Object { $_.M.partNo.S } | Select-Object -Unique) -join ','
    $miss = @($i.missingRefs.L).Count
    "{0}: in vault {1} by {2} | {3} | PartNo {4} | missing refs {5} | {6}" -f $f, (V $i.updatedAt), (V $i.updatedBy),
      ($(if ($lock) { "CHECKED OUT by $lock on $(V $i.lockMachine)" } else { 'unlocked' })), ($(if ($pn) { $pn } else { '-' })), $miss, $ro
  }
}

switch ($Cmd) {
  'locks'    { $l = Index | Where-Object { V $_.lockedBy }; if (-not $l) { 'No check-outs.' } else { $l | ForEach-Object { "{0} | {1} on {2} since {3}" -f (V $_.path), (V $_.lockedBy), (V $_.lockMachine), (V $_.lockedAt) } } }
  'get'      { RunPdm @('get') | Select-Object -Last 1 }
  'checkout' { RunPdm (@('checkout') + $Items); Verify $Items }
  'checkin'  { if (-not $Note) { 'Give -Note "why (decision)".'; exit 2 }; RunPdm (@('checkin') + $Items + @('--note', $Note)); Verify $Items }
  'verify'   { Verify $Items }
  'partnos'  { $kf = Join-Path $env:TEMP 'pdm-vault-key.json'
               foreach ($p in $Items) { [IO.File]::WriteAllText($kf, '{"partNo":{"S":"' + $p + '"}}')
                 $r = aws dynamodb get-item --table-name pdm-partnos --key "file://$kf" @aws | ConvertFrom-Json
                 if ($LASTEXITCODE -ne 0) { "{0}: CHECK FAILED (AWS login?)" -f $p } else { "{0}: {1}" -f $p, $(if ($r.Item) { 'TAKEN' } else { 'free' }) } } }
  default    { Get-Content $PSCommandPath | Select-Object -First 8 }
}
