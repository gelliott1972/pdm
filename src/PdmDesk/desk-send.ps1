# Leave a message for a session that isn't open (Grant, APEX-A257, 30 Nov). The message waits in its Desk notice
# queue (<desk>\notices\<to>\); the launcher sees it and opens the session, and the session's notice watch prints it.
# Rule for senders: send with SendMessage; if the target isn't in ListAgents, or the send fails, use this instead.
#   powershell -NoProfile -ExecutionPolicy Bypass -File "C:/Users/grant/AppData/Local/PDM-Desk/desk-send.ps1" -From app -To draw -Text "..."
#   (or -File <path to a UTF-8 text file> for a long message)
# Only names in desk-sessions.ps1 are accepted. The text goes into the notice file only, never onto any command line.
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[a-z0-9][a-z0-9-]{0,63}$')][string]$From,
    [Parameter(Mandatory = $true)][ValidatePattern('^[a-z0-9][a-z0-9-]{0,63}$')][string]$To,
    [string]$Text,
    [string]$File,
    [string]$Desk
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'desk-sessions.ps1')
$data = Get-DeskData $Desk

if ($DeskAlwaysOn -contains $To) { Write-Output "Not sent: $To is always open; use SendMessage."; exit 1 }
if (-not $DeskSessions.Contains($To)) { Write-LauncherLog $data "refused send from $From to unknown session $To"; Write-Output "Not sent: $To isn't a session the launcher manages."; exit 1 }
if ($File) { $Text = [System.IO.File]::ReadAllText($File, [System.Text.Encoding]::UTF8) }
if (-not $Text -or -not $Text.Trim()) { Write-Output 'Not sent: the message is empty.'; exit 1 }
if ($Text.Length -gt 100000) { Write-Output 'Not sent: over 100,000 characters; put it in a file in the repo and send the path.'; exit 1 }

$first = ($Text.Trim() -split "`r?`n")[0]
if ($first.Length -gt 200) { $first = $first.Substring(0, 200) + '...' }
$now = [DateTime]::UtcNow
$dir = Join-Path $data "notices\$To"
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$name = '{0}-msg-{1}-{2}.json' -f ($now.ToString('yyyyMMddTHHmmssfff') + 'Z'), $From, ([guid]::NewGuid().ToString('N').Substring(0, 6))
Write-JsonAtomic (Join-Path $dir $name) ([ordered]@{
    kind = 'message'; from = $From; to = $To; at = $now.ToString('yyyy-MM-ddTHH:mm:ssZ')
    summary = "Message from ${From}: $first"; text = $Text
})
Write-LauncherLog $data "message from $From to $To queued ($name)"
$open = (Get-SessionProcess $To).Count -gt 0
if ($open) { Write-Output "Queued for $To. It is open; its notice watch will show it."; exit 0 }

# Closed: promise a launch only if the launcher is really running and really covers this session (state.json is
# rewritten at least every minute while it runs; its pid must be a live launcher).
$covered = $false; $why = 'the launcher is not running'
try {
    $st = Get-Content -Raw -Encoding UTF8 (Join-Path $data 'launcher\state.json') | ConvertFrom-Json
    $age = ([DateTime]::UtcNow - [DateTime]::Parse($st.updatedAt).ToUniversalTime()).TotalSeconds
    $proc = Get-CimInstance Win32_Process -Filter "ProcessId = $([int]$st.pid)" -ErrorAction SilentlyContinue
    if (-not $proc -or $proc.CommandLine -notmatch 'desk-launcher\.ps1' -or $age -gt 180) { $why = 'the launcher is not running' }
    elseif (-not $st.sessions.$To.covered) { $why = "the launcher doesn't cover $To yet" }
    else { $covered = $true }
} catch { }
if ($covered) { Write-Output "Queued for $To. It is closed; the launcher will open it within about a minute." }
else {
    Write-LauncherLog $data "message for $To waits: $why"
    Write-Output "Queued for $To. It isn't opened automatically ($why): open it by hand, or tell Admin."
}
