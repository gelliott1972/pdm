# Kevin's portal check (Grant, APEX-A262, 30 Nov: Kevin's comments sat unseen for hours while kevin-portal was closed).
# Read-only: lists what Kevin's page has written to the portal bucket (inbox/) and compares it with what kevin-portal
# last pulled (its inbox\pulled.json, read only). Anything new or changed that hasn't been reported yet drops one notice
# in <desk>\notices\kevin-portal\, which opens kevin-portal through the launcher. It never pulls, never writes to
# the bucket or to kevin-portal's files. The launcher runs it every 15 minutes; it can also be run by hand:
#   powershell -NoProfile -ExecutionPolicy Bypass -File "C:/Users/grant/AppData/Local/PDM-Desk/portal-watch.ps1"
# AWS: the same SSO profile kevin-portal uses (pdm-admin), short-lived. When the login has run out it says so in the
# launcher log (once an hour) and drops nothing.
param([string]$Desk)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'desk-sessions.ps1')
$data = Get-DeskData $Desk
$kp = 'C:\code\apex\kevin-portal'
$seenPath = Join-Path $data 'launcher\portal-seen.json'
New-Item -ItemType Directory -Force -Path (Join-Path $data 'launcher') | Out-Null

try { $o = Get-Content -Raw -Encoding UTF8 (Join-Path $kp 'aws\outputs.json') | ConvertFrom-Json }
catch { Write-LauncherLog $data "portal check: can't read kevin-portal's aws\outputs.json"; exit 1 }

$env:AWS_PAGER = ''
$out = & aws s3api list-objects-v2 --bucket $o.data_bucket --prefix 'inbox/' --profile pdm-admin --region $o.region --query 'Contents[].{k: Key, e: ETag}' --output json 2>&1
if ($LASTEXITCODE -ne 0) {
    $why = (($out | Out-String) -split "`r?`n" | Where-Object { $_.Trim() } | Select-Object -Last 1)
    $last = $null; try { $last = (Get-Content -Raw $seenPath | ConvertFrom-Json).failSaidAt } catch { }
    if (-not $last -or ([DateTime]::UtcNow - [DateTime]::Parse($last).ToUniversalTime()).TotalMinutes -ge 60) {
        Write-LauncherLog $data "portal check failed (AWS login may have run out; Grant runs: aws sso login --profile pdm-admin): $why"
        $seen0 = [ordered]@{ objects = @{}; failSaidAt = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ') }
        try { $old = Get-Content -Raw $seenPath | ConvertFrom-Json; if ($old.objects) { $seen0.objects = $old.objects } } catch { }
        Write-JsonAtomic $seenPath $seen0
    }
    exit 1
}
$parsed = ($out | Out-String) | ConvertFrom-Json
# whoami.json is rewritten each time Kevin opens the page (it only says whose folder it is): not news.
$objs = @($parsed | ForEach-Object { $_ } | Where-Object { $_ -and $_.k -and $_.k -notmatch '/whoami\.json$' })
$pulled = @{}
try { (Get-Content -Raw -Encoding UTF8 (Join-Path $kp 'inbox\pulled.json') | ConvertFrom-Json).files.PSObject.Properties | ForEach-Object { $pulled[$_.Name] = $_.Value.etag } } catch { }
$reported = @{}
try { (Get-Content -Raw $seenPath | ConvertFrom-Json).objects.PSObject.Properties | ForEach-Object { $reported[$_.Name] = $_.Value } } catch { }

# New = in the bucket, not pulled with this ETag, and not already reported with this ETag.
$new = @($objs | Where-Object { $pulled[$_.k] -ne $_.e -and $reported[$_.k] -ne $_.e })
$now = [DateTime]::UtcNow
$keep = @{}; foreach ($x in $objs) { if ($pulled[$x.k] -ne $x.e) { $keep[$x.k] = $x.e } }  # still unpulled
if ($new.Count) {
    $screens = @($new | ForEach-Object { if ($_.k -match '/(LS-[\w-]+)/') { $Matches[1] } } | Sort-Object -Unique)
    $what = if ($screens) { ' (' + ($screens -join ', ') + ')' } else { '' }
    $dir = Join-Path $data 'notices\kevin-portal'
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $name = '{0}-portal-{1}.json' -f ($now.ToString('yyyyMMddTHHmmssfff') + 'Z'), ([guid]::NewGuid().ToString('N').Substring(0, 6))
    Write-JsonAtomic (Join-Path $dir $name) ([ordered]@{
        kind = 'portal'; at = $now.ToString('yyyy-MM-ddTHH:mm:ssZ')
        summary = "Kevin's portal has $($new.Count) new or changed item(s)$what since your last pull. Run your pull and act on them."
    })
    Write-LauncherLog $data "portal check: $($new.Count) new item(s)$what; notice left for kevin-portal"
}
Write-JsonAtomic $seenPath ([ordered]@{ objects = $keep; checkedAt = $now.ToString('yyyy-MM-ddTHH:mm:ssZ') })
Write-Output "Portal: $($objs.Count) object(s), $($keep.Count) not pulled yet, $($new.Count) newly reported."
