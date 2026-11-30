# A session closes itself when it has nothing to do (Grant, APEX-A257, 30 Nov). Run by the session itself, never by
# the launcher, after it has saved its notes: at a notice-watch expiry with no work open.
#   powershell -NoProfile -ExecutionPolicy Bypass -File "C:/Users/grant/AppData/Local/PDM-Desk/session-close.ps1" -Session draw -Note "one-line handover"
# It refuses (and changes nothing) when: the name isn't managed or is always-on; Desk notices or messages are waiting
# for it; it holds or is queued for SOLIDWORKS; or there isn't exactly one claude.exe with "-n <name>". Otherwise it
# sets the session's Desk status to closed, logs it, and ends that claude.exe and the helpers it started (notice
# watch etc.). The conversation is already saved, so the launcher's "claude --continue" carries on from here.
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[a-z0-9][a-z0-9-]{0,63}$')][string]$Session,
    [string]$Note = '',
    [string]$Desk,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'desk-sessions.ps1')
$data = Get-DeskData $Desk
function Stop-Refused([string]$why) { Write-LauncherLog $data "close refused for ${Session}: $why"; Write-Output "Not closed: $why"; exit 1 }

if ($DeskAlwaysOn -contains $Session) { Stop-Refused 'it is an always-open session.' }
if (-not $DeskSessions.Contains($Session)) { Stop-Refused "$Session isn't a session the launcher manages." }

$waiting = @(Get-ChildItem -LiteralPath (Join-Path $data "notices\$Session") -Filter *.json -File -ErrorAction SilentlyContinue)
if ($waiting.Count) { Stop-Refused "$($waiting.Count) Desk notice(s) or message(s) are waiting; deal with them first." }

# SOLIDWORKS: the gate lock and queue (desk\sw\).
$lock = $null; $queue = $null
$lp = Join-Path $data 'sw\lock.json'; $qp = Join-Path $data 'sw\queue.json'
if (Test-Path -LiteralPath $lp) { try { $lock = Get-Content -Raw -Encoding UTF8 $lp | ConvertFrom-Json } catch { Stop-Refused "the SOLIDWORKS lock file can't be read." } }
if (Test-Path -LiteralPath $qp) { try { $queue = Get-Content -Raw -Encoding UTF8 $qp | ConvertFrom-Json } catch { Stop-Refused "the SOLIDWORKS queue file can't be read." } }
if ($lock -and $lock.holder -eq $Session) { Stop-Refused 'it holds the SOLIDWORKS lock.' }
if ($queue -and @($queue.items | Where-Object { $_.session -eq $Session }).Count) { Stop-Refused 'it is queued for SOLIDWORKS.' }

$procs = Get-SessionProcess $Session
if ($procs.Count -ne 1) { Stop-Refused "found $($procs.Count) claude.exe with -n $Session (need exactly one)." }
$claude = $procs[0]

# Its helpers (notice watch, shells), but not this script or the shells that started it.
$all = @(Get-CimInstance Win32_Process)
$mine = @{}; $p = $PID
while ($p) { $mine[[int]$p] = 1; $p = ($all | Where-Object ProcessId -eq $p | Select-Object -First 1).ParentProcessId; if ($mine.ContainsKey([int]$p)) { break } }
$kids = New-Object System.Collections.Generic.List[int]; $todo = @([int]$claude.ProcessId)
while ($todo.Count) {
    $next = @()
    foreach ($id in $todo) { foreach ($c in $all | Where-Object ParentProcessId -eq $id) { if (-not $mine.ContainsKey([int]$c.ProcessId)) { $kids.Add([int]$c.ProcessId) }; $next += [int]$c.ProcessId } }
    $todo = $next
}

if ($DryRun) { Write-Output "Dry run: would close $Session (claude.exe $($claude.ProcessId)) and $($kids.Count) helper process(es)."; exit 0 }

$statusPath = Join-Path $data "status\$Session.json"
$st = [ordered]@{ name = $Session }
try { (Get-Content -Raw -Encoding UTF8 $statusPath | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $st[$_.Name] = $_.Value } } catch { }
$st.state = 'closed'
$st.doing = 'Closed, idle; reopens when work arrives' + $(if ($Note) { ". Last: $Note" } else { '' })
$st.waitingOn = ''
$st.updatedAt = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
Write-JsonAtomic $statusPath $st
Write-LauncherLog $data "closed $Session (claude.exe $($claude.ProcessId), $($kids.Count) helpers)$(if ($Note) { ': ' + $Note })"

foreach ($id in $kids) { try { Stop-Process -Id $id -Force -ErrorAction Stop } catch { } }
Stop-Process -Id $claude.ProcessId -Force
Write-Output "Closed $Session."
