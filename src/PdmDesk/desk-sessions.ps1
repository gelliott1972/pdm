# The sessions the launcher may open (Grant, APEX-A257, 30 Nov: Claude sessions run only when they have work).
# Hard-coded on purpose: desk-launcher.ps1, desk-send.ps1 and session-close.ps1 refuse any name not listed here.
# Each command is copied exactly from C:\code\pdm\start-pdm.cmd or C:\code\apex\start-apex.cmd (same flags, same
# name), so reopening a session changes nothing about its permissions. The launcher adds one fixed first prompt.
# Always-on sessions (admin, apex-admin) are never opened or closed by these scripts.
$DeskAlwaysOn = @('admin', 'apex-admin')
$DeskCC = 'claude --continue --dangerously-skip-permissions'
$DeskSessions = [ordered]@{
    # PDM
    'dev'             = @{ title = 'Dev';          folder = 'C:\code\pdm\dev';   args = "-n dev" }
    'sw'              = @{ title = 'SW';           folder = 'C:\code\pdm\sw';    args = "-n sw" }
    'app'             = @{ title = 'App';          folder = 'C:\code\pdm\app';   args = "-n app" }
    'draw'            = @{ title = 'Draw';         folder = 'C:\code\pdm\draw';  args = "-n draw" }
    # APEX
    'wireframe'       = @{ title = 'Wireframe';    folder = 'C:\code\wireframe';       args = "-n wireframe" }
    'wireframe-calcs' = @{ title = 'Calcs';        folder = 'C:\code\wireframe\calcs'; args = "-n wireframe-calcs" }
    'calc-08a-11'     = @{ title = '08A-11';       folder = 'C:\code\wireframe\calcs\LS-08A-11 REAR PROSCENIUM';   args = "-n calc-08a-11" }
    'calc-08a-06'     = @{ title = '08A-06';       folder = 'C:\code\wireframe\calcs\LS-08A-06 SECOND PROSCENIUM'; args = "-n calc-08a-06" }
    'calc-08x-04'     = @{ title = '08X-04';       folder = 'C:\code\wireframe\calcs\LS-08A-04 FIRST PROSCENIUM';  args = '--model "opus[1m]" -n calc-08x-04' }
    'calc-08x-07'     = @{ title = '08X-07';       folder = 'C:\code\wireframe\calcs\LS-08A-07 LED STEPS';         args = "-n calc-08x-07" }
    'hilti'           = @{ title = 'Hilti';        folder = 'C:\code\apex\hilti';        args = "-n hilti" }
    'rebar'           = @{ title = 'Rebar';        folder = 'C:\code\apex\rebar';        args = "-n rebar --remote-control rebar" }
    'kevin-portal'    = @{ title = 'Kevin portal'; folder = 'C:\code\apex\kevin-portal'; args = "-n kevin-portal" }
    'submit'          = @{ title = 'Submit';       folder = 'C:\code\apex\submit';       args = "-n submit" }
    'led-wiring'      = @{ title = 'LED wiring';   folder = 'C:\code\apex\led\wiring';   args = "-n led-wiring" }
    'led'             = @{ title = 'LED';          folder = 'C:\code\apex\led';          args = "-n led" }
    'led-reports'     = @{ title = 'LEDreports';   folder = 'C:\code\apex\led\reports';  args = "-n led-reports" }
    'led-hw'          = @{ title = 'LED hw';       folder = 'C:\code\apex\led\led-hw';   args = "-n led-hw" }
    'led-fix'         = @{ title = 'LED fix';      folder = 'C:\code\apex\led\led-fix'; args = "-n led-fix"; unnamedGuard = $true }  # Grant may start it by hand without -n (22 Dec)
    'site-structures' = @{ title = 'SiteStruct';   folder = 'C:\code\apex\site-structures'; args = "-n site-structures" }
    'air'             = @{ title = 'AIR';          folder = 'C:\code\air';              args = "--model opus -n air" }
    # revsim-editor (A474): Grant may start it by hand without -n, so like oversight it isn't opened while an unnamed
    # Claude Code runs (it might be that copy: a second one would continue the same conversation).
    'revsim-editor'   = @{ title = 'RevSim edit';  folder = 'C:\code\sysdev\joint-tool\revsim-editor'; args = "-n revsim-editor"; unnamedGuard = $true }
    'jt2'             = @{ title = 'JT2';          folder = 'C:\code\sysreview';        args = "-n jt2"; unnamedGuard = $true }  # joint tool v2; always-on in start-sessions; first copy started by hand without -n (28 Dec)
    # oversight is started by hand today without -n, so "is it open" can't see it by name: while any claude.exe runs
    # with no -n at all, the launcher won't open oversight (it might be a duplicate). Once it runs with -n, this is moot.
    'oversight'       = @{ title = 'Oversight';    folder = 'C:\code\apex\oversight';    args = "-n oversight"; unnamedGuard = $true }
}

# claude.exe processes with no -n name at all (started by hand).
function Get-UnnamedClaude($From) {
    if ($null -eq $From) { $From = Get-CimInstance Win32_Process -Filter "Name = 'claude.exe'" }
    # Only the command-line Claude Code (claude --continue ...), not the Claude desktop app, whose processes are also claude.exe.
    # (21 Dec: the desktop app now runs from WindowsApps, a hand start may use --allow-dangerously-skip-permissions,
    # and Claude Code's helper processes such as "rg --ant-search-server" are also claude.exe.)
    return ,@($From | Where-Object { $_.CommandLine -notmatch '(^|\s)-n\s' -and $_.CommandLine -notmatch 'AnthropicClaude|WindowsApps|--type=' -and $_.CommandLine -match '^"?([^"]*\\)?claude(\.exe)?"?(\s|$)' })
}

# The data folder: dataFolder in settings.json beside these scripts, else C:\code\pdm\desk.
function Get-DeskData([string]$Desk) {
    if ($Desk) { return $Desk }
    $d = 'C:\code\pdm\desk'
    try { $f = (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot 'settings.json') | ConvertFrom-Json).dataFolder; if ($f) { $d = $f } } catch { }
    return $d
}

# The claude.exe processes whose command line has "-n <name>" as exact tokens.
function Get-SessionProcess([string]$Name, $From) {
    if ($null -eq $From) { $From = Get-CimInstance Win32_Process -Filter "Name = 'claude.exe'" }
    $pat = '(^|\s)-n\s+"?' + [regex]::Escape($Name) + '"?(\s|$)'
    return ,@($From | Where-Object { $_.CommandLine -match $pat })
}

# Free commit (what Windows can still hand out, RAM + page file) in GB.
function Get-FreeCommitGb { [math]::Round((Get-CimInstance Win32_OperatingSystem).FreeVirtualMemory / 1MB, 1) }

function Write-LauncherLog([string]$Data, [string]$Line) {
    $log = Join-Path $Data 'launcher.log'
    $stamp = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    for ($i = 0; $i -lt 5; $i++) { try { Add-Content -LiteralPath $log -Value "$stamp $Line" -Encoding UTF8; return } catch { Start-Sleep -Milliseconds 200 } }
}

# Atomic JSON write (temp file, then rename), as the Desk does.
function Write-JsonAtomic([string]$Path, $Object) {
    $tmp = "$Path.$PID.tmp"
    [System.IO.File]::WriteAllText($tmp, ($Object | ConvertTo-Json -Depth 6), (New-Object System.Text.UTF8Encoding $false))
    Move-Item -LiteralPath $tmp -Destination $Path -Force
}
