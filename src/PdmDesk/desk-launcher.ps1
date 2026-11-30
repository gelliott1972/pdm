# Opens a closed Claude session when work arrives for it (Grant, APEX-A257, 30 Nov: sessions run only when they have
# work). Started hidden at logon (Startup folder shortcut). Work = any file waiting in <desk>\notices\<session>\: a Desk
# answer, a Desk notice, or a message left with desk-send.ps1. The session's own notice watch takes them once it's open.
#   powershell -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File "C:/Users/grant/AppData/Local/PDM-Desk/desk-launcher.ps1"
# It only opens sessions; it never closes or kills one (sessions close themselves with session-close.ps1).
# Only the sessions in desk-sessions.ps1, with exactly the command copied there plus one fixed first prompt; the
# message text never goes on a command line. Safety: one instance; 30 s after work first appears; one launch at a
# time, 60 s apart; never a second copy of an open session; at most 3 opens per session per hour; no open while the
# PC has under 10 GB free commit (Admin, as for voice). Every open, refusal and hold is logged to <desk>\launcher.log.
param([string]$Desk, [ValidateRange(1, 60)][int]$Every = 5, [switch]$Once, [string[]]$Only)
# -Only (tests): watch only these names. It can only narrow the table, never add to it.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'desk-sessions.ps1')
$data = Get-DeskData $Desk

$mutex = New-Object System.Threading.Mutex($false, 'Local\PdmDeskLauncher')  # one launcher at a time, -Only or not
if (-not $mutex.WaitOne(0)) { Write-Output 'The launcher is already running.'; exit 0 }

# If the launcher was started from inside a Claude session (as in tests), it carries that session's variables
# (CLAUDE_CODE_SESSION_ID, CLAUDE_CODE_CHILD_SESSION, a messaging token...). A session opened with them runs as that
# session's child: no transcript of its own, so it can't be continued. Drop them here, and clear them again in the .cmd.
$ClearVars = @(Get-ChildItem env: | Where-Object { $_.Name -match '^(CLAUDE|AI_AGENT)' } | ForEach-Object Name) + @(
    'CLAUDECODE', 'CLAUDE_PID', 'CLAUDE_EFFORT', 'AI_AGENT', 'CLAUDE_CODE_ENTRYPOINT', 'CLAUDE_CODE_SESSION_ID', 'CLAUDE_CODE_CHILD_SESSION',
    'CLAUDE_CODE_CHILD_NOTES_DIR', 'CLAUDE_CODE_SESSION_ATTENDED', 'CLAUDE_CODE_MESSAGING_SOCKET', 'CLAUDE_CODE_MESSAGING_TOKEN') | Sort-Object -Unique
foreach ($v in $ClearVars) { Remove-Item -LiteralPath "env:$v" -ErrorAction SilentlyContinue }
$Prompt = 'Reopened by the launcher (APEX-A257): Desk notices or messages are waiting for you. Start your Desk notice watch, act on what it shows, then carry on as usual.'
$MinGb = 10
if ($env:DESK_LAUNCH_MIN_GB) { $MinGb = [double]$env:DESK_LAUNCH_MIN_GB }  # test-only override
$runDir = Join-Path $data 'launcher\run'
New-Item -ItemType Directory -Force -Path $runDir | Out-Null
$firstSeen = @{}; $verify = @{}; $lastLaunch = @{}; $launches = @{}; $said = @{}; $lastAny = [DateTime]::MinValue; $lastState = ''
Write-LauncherLog $data "launcher started (pid $PID$(if ($Only) { ', only ' + ($Only -join ' ') } else { ', all sessions' }))"
$lastWrite = [DateTime]::MinValue
$lastPortal = [DateTime]::MinValue

# The same list as C:\code\apex\tools\start-sessions.ps1 (start-apex.cmd)? Read it as text (never run it) and log any
# difference, so the two lists don't drift apart. This table stays the one the launcher uses.
try {
    $ss = Get-Content -Raw -Encoding UTF8 'C:\code\apex\tools\start-sessions.ps1'
    $theirs = @{}
    foreach ($m in [regex]::Matches($ss, "@\('([\w-]+)',\s*'[^']*',\s*""\`$code\\([^""]*)"",\s*'([^']*)',\s*\`$(true|false)\)")) {
        $theirs[$m.Groups[1].Value] = @{ folder = 'C:\code\' + $m.Groups[2].Value; flags = $m.Groups[3].Value; always = $m.Groups[4].Value -eq 'true' }
    }
    $diff = @()
    foreach ($n in $theirs.Keys) {
        $t = $theirs[$n]
        if ($t.always) { if ($DeskAlwaysOn -notcontains $n) { $diff += "$n is always-on there, not here" }; continue }
        if (-not $DeskSessions.Contains($n)) { $diff += "$n is missing here"; continue }
        $mine = $DeskSessions[$n]
        if ($mine.folder -ne $t.folder) { $diff += "$n folder differs" }
        $myFlags = (($mine.args -replace ('(^|\s)-n\s+' + [regex]::Escape($n) + '(\s|$)'), ' ').Trim() -replace '\s+', ' ')
        if ($myFlags -ne ($t.flags.Trim() -replace '\s+', ' ')) { $diff += "$n flags differ ('$myFlags' here, '$($t.flags)' there)" }
    }
    foreach ($n in $DeskSessions.Keys) { if (-not $theirs.ContainsKey($n)) { $diff += "$n is not in start-sessions.ps1" } }
    if (-not $theirs.Count) { $diff += 'could not read its list' }
    if ($diff) { Write-LauncherLog $data ('table differs from start-sessions.ps1: ' + ($diff -join '; ')) } else { Write-LauncherLog $data "table matches start-sessions.ps1 ($($theirs.Count) sessions)" }
} catch { Write-LauncherLog $data "could not compare with start-sessions.ps1: $($_.Exception.Message)" }

function Say-Once([string]$key, [string]$line, [int]$minutes = 30) {
    # Log a hold once, then again only every $minutes, so a long hold doesn't fill the log.
    $now = [DateTime]::UtcNow
    if (-not $said.ContainsKey($key) -or ($now - $said[$key]).TotalMinutes -ge $minutes) { $said[$key] = $now; Write-LauncherLog $data $line }
}

function Set-Status([string]$name, [string]$state, [string]$doing) {
    $p = Join-Path $data "status\$name.json"
    $st = [ordered]@{ name = $name }
    try { (Get-Content -Raw -Encoding UTF8 $p | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $st[$_.Name] = $_.Value } } catch { }
    $st.state = $state; $st.doing = $doing; $st.updatedAt = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    try { Write-JsonAtomic $p $st } catch { }
}

function Open-Session([string]$name) {
    $s = $DeskSessions[$name]
    if (-not (Test-Path -LiteralPath $s.folder)) { Say-Once "nofolder-$name" "not opening ${name}: folder $($s.folder) is missing"; return $false }
    # Since 30 Nov (A262/A263) through apex-admin's start-sessions.ps1 (behind start-apex.cmd): just this session, no Desk
    # page, minimised, CLAUDE*/AI_AGENT* cleared, its flags plus --remote-control <name>, and this fixed first prompt.
    $ss = 'C:\code\apex\tools\start-sessions.ps1'
    if (Test-Path -LiteralPath $ss) {
        $argLine = "-NoProfile -ExecutionPolicy Bypass -File `"$ss`" -OnlyNamed -NoDesk -Prompt `"$Prompt`" $name"
        Start-Process -FilePath 'powershell.exe' -ArgumentList $argLine -WindowStyle Hidden | Out-Null
        return $true
    }
    # Fallback if that script is missing: the launcher's own command, in a small .cmd so no quoting passes through wt.
    $cmd = Join-Path $runDir "$name.cmd"
    $lines = @('@echo off', "rem Written by desk-launcher.ps1 for $name (APEX-A257).") + @($ClearVars | ForEach-Object { "set `"$_=`"" }) +
             @("$DeskCC $($s.args) `"$Prompt`"", 'exit /b 0')
    [System.IO.File]::WriteAllLines($cmd, $lines, (New-Object System.Text.UTF8Encoding $false))
    # A new window each time, minimised, so it never takes focus from what Grant is doing (Grant, 30 Nov).
    $wtArgs = "-w new new-tab --title `"$($s.title)`" --suppressApplicationTitle -d `"$($s.folder)`" cmd /c `"$cmd`""
    Start-Process -FilePath 'wt.exe' -ArgumentList $wtArgs -WindowStyle Minimized | Out-Null
    return $true
}

while ($true) {
    $now = [DateTime]::UtcNow
    $state = [ordered]@{}
    $unnamed = $null
    $claudes = @(Get-CimInstance Win32_Process -Filter "Name = 'claude.exe'")
    foreach ($name in $DeskAlwaysOn) { $state[$name] = [ordered]@{ open = (Get-SessionProcess $name $claudes).Count -gt 0; covered = $false; alwaysOn = $true } }
    foreach ($name in @($DeskSessions.Keys)) {
        if ($Only -and $Only -notcontains $name) {
            $state[$name] = [ordered]@{ open = (Get-SessionProcess $name $claudes).Count -gt 0; covered = $false }
            continue
        }
        $s = $DeskSessions[$name]
        $pending = @(Get-ChildItem -LiteralPath (Join-Path $data "notices\$name") -Filter *.json -File -ErrorAction SilentlyContinue).Count
        $open = (Get-SessionProcess $name $claudes).Count -gt 0
        if (-not $open -and $s.unnamedGuard -and $pending) {
            if ($null -eq $unnamed) { $unnamed = (Get-UnnamedClaude $claudes).Count }
            if ($unnamed) { $open = $true; Say-Once "unnamed-$name" "not opening ${name}: a claude.exe without -n is running and might be it" }
        }
        $state[$name] = [ordered]@{ open = $open; covered = $true; waiting = $pending; lastOpened = $(if ($lastLaunch[$name]) { $lastLaunch[$name].ToString('yyyy-MM-ddTHH:mm:ssZ') } else { $null }) }
        if ($verify.ContainsKey($name) -and ($now - $verify[$name]).TotalSeconds -ge 90) {
            # Did the tab really start it? (A failed start closes its tab at once, so look for the process.)
            if ($open) { Write-LauncherLog $data "$name is running" }
            else { Write-LauncherLog $data "opened $name but it isn't running 90 s later: the start failed (try its tab by hand)"; Set-Status $name 'closed' 'Closed; the launcher could not start it, see launcher.log' }
            $verify.Remove($name)
        }
        if (-not $pending -or $open) { $firstSeen.Remove($name); continue }
        if (-not $firstSeen.ContainsKey($name)) { $firstSeen[$name] = $now; continue }
        if (($now - $firstSeen[$name]).TotalSeconds -lt 30) { continue }                         # let a burst settle
        if ($lastLaunch[$name] -and ($now - $lastLaunch[$name]).TotalMinutes -lt 3) { continue }  # still starting
        if (($now - $lastAny).TotalSeconds -lt 60) { continue }                                   # one at a time
        $recent = @($launches[$name] | Where-Object { $_ -and ($now - $_).TotalMinutes -lt 60 })
        if ($recent.Count -ge 3) { Say-Once "loop-$name" "not opening ${name}: opened 3 times in the last hour; check it by hand"; continue }
        $gb = Get-FreeCommitGb
        if ($gb -lt $MinGb) {
            Say-Once "mem-$name" "not opening ${name}: only $gb GB free commit (needs $MinGb GB)" 10
            Set-Status $name 'closed' "Closed; work is waiting but the PC is low on memory ($gb GB free), so it opens when memory frees up"
            continue
        }
        if (Open-Session $name) {
            $lastLaunch[$name] = $now; $lastAny = $now; $verify[$name] = $now; $launches[$name] = @($recent + $now)
            Write-LauncherLog $data "opened $name ($pending waiting, $gb GB free commit)"
            Set-Status $name 'opening' 'Opening: work arrived for it'
            $state[$name].lastOpened = $now.ToString('yyyy-MM-ddTHH:mm:ssZ')
        }
    }
    # Kevin's portal, every 15 minutes while kevin-portal is covered (portal-watch.ps1: read-only; a notice if new).
    if ((-not $Only -or $Only -contains 'kevin-portal') -and ($now - $lastPortal).TotalMinutes -ge 15) {
        $lastPortal = $now
        try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'portal-watch.ps1') -Desk $data | Out-Null } catch { }
    }
    $json = $state | ConvertTo-Json -Depth 4
    if ($json -ne $lastState) {
        $lastState = $json
        try { Write-JsonAtomic (Join-Path $data 'launcher\state.json') ([ordered]@{ updatedAt = $now.ToString('yyyy-MM-ddTHH:mm:ssZ'); pid = $PID; sessions = $state }) } catch { }
        $lastWrite = $now
    } elseif (($now - $lastWrite).TotalSeconds -ge 60) {
        # A heartbeat, so desk-send.ps1 and the Desk can tell the launcher is alive.
        try { Write-JsonAtomic (Join-Path $data 'launcher\state.json') ([ordered]@{ updatedAt = $now.ToString('yyyy-MM-ddTHH:mm:ssZ'); pid = $PID; sessions = $state }) } catch { }
        $lastWrite = $now
    }
    if ($Once) { break }
    Start-Sleep -Seconds $Every
}
