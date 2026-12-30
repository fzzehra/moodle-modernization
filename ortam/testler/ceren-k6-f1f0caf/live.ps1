param(
    [ValidateRange(1,65535)][int]$Users = 50,
    [ValidateRange(1,65535)][int]$OldPort = 8000,
    [ValidateRange(1,65535)][int]$NewPort = 8080
)
$ErrorActionPreference = 'Stop'
$k6 = (Get-Command k6.exe).Source
$scriptPath = Join-Path $PSScriptRoot 'live.js'
if ($OldPort -eq $NewPort) { throw 'Use two different application ports.' }
if ($env:DEMO_HOST) { throw 'Clear DEMO_HOST before using the localhost demo.' }
foreach ($port in 5665,5666,6565,6566) {
    if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) {
        throw "Port $port is in use."
    }
}
# Check system identity before sending any synthetic login.
function Assert-Page($url, $pattern) {
    $body = & curl.exe --silent --show-error --fail --max-time 10 --noproxy '*' $url
    if ($LASTEXITCODE -ne 0 -or ($body -join ' ') -notmatch $pattern) {
        throw "Check the test system at $url"
    }
}
Assert-Page "http://localhost:$OldPort/login/index.php" 'name="logintoken"'
Assert-Page "http://localhost:$NewPort/api/v1/auth/session" '"authenticated"'

function Start-Demo($system, $port, $dashboard, $api) {
    $arguments = @('run', '--no-usage-report', '--address', "127.0.0.1:$api",
        '--out', "web-dashboard=host=127.0.0.1&port=$dashboard&period=2s&open=true",
        '-e', "SYSTEM=$system", '-e', "USERS=$Users", '-e', "PORT=$port", "`"$scriptPath`"")
    $p = Start-Process -FilePath $k6 -ArgumentList $arguments -PassThru -NoNewWindow
    $null = $p.Handle
    return $p
}

$old = Start-Demo old $OldPort 5665 6565
$new = Start-Demo new $NewPort 5666 6566
$old.WaitForExit()
$new.WaitForExit()
Write-Host "Moodle exit: $($old.ExitCode) / Modern exit: $($new.ExitCode)"
if ($old.ExitCode -ne 0 -or $new.ExitCode -ne 0) { throw 'Check session, page and HTTP errors.' }
