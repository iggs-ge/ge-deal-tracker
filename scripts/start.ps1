# Starts PostgreSQL if needed, builds the web app and the backend, and runs the app on http://127.0.0.1:5080.
# -NoCollect opens the app without calling any site. It still calculates and saves the daily backup.
param([switch]$NoCollect)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$tools = Join-Path $env:USERPROFILE 'ge-deal-tools'
$pgBin = Join-Path $tools 'postgres\pgsql\bin'
$dotnet = Join-Path $tools 'dotnet\dotnet.exe'
$link = 'http://127.0.0.1:5080'
$logs = Join-Path $root 'logs'
$appFolder = Join-Path $root 'src\GeDeals.Api\bin\Release\net10.0'
$appDll = Join-Path $appFolder 'GeDeals.Api.dll'

foreach ($path in $dotnet, $pgBin, (Join-Path $root '.secrets\appsettings.Local.json')) {
    if (-not (Test-Path $path)) { throw "Missing: $path" }
}
New-Item -ItemType Directory -Force $logs | Out-Null

# The portable .NET SDK, for the programs started here only.
$env:DOTNET_ROOT = Join-Path $tools 'dotnet'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

if (Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($appDll) }) {
    Write-Host "The app is already running: $link (to restart it, run scripts\stop.ps1 first)"
    exit 0
}
if (Get-NetTCPConnection -LocalPort 5080 -State Listen -ErrorAction SilentlyContinue) {
    throw 'Another program uses port 5080.'
}

# Runs a program without a window, with its output in a file. It goes through the shell, so that the program does not
# hold on to the output of this window. Otherwise a script that calls this one would wait for ever.
function Start-Hidden([string]$command, [string]$logFile, [string]$folder) {
    Start-Process cmd.exe -ArgumentList "/d /c `"$command > `"$logFile`" 2>&1`"" -WorkingDirectory $folder -WindowStyle Hidden -PassThru
}

function Invoke-Step([string]$name, [scriptblock]$step) {
    Write-Host $name
    # Windows PowerShell turns warnings of programs into errors; only the exit code counts.
    $ErrorActionPreference = 'Continue'
    & $step
    if ($LASTEXITCODE -ne 0) { throw "$name failed (exit code $LASTEXITCODE)." }
}

& (Join-Path $pgBin 'pg_isready.exe') -q -h 127.0.0.1 -p 5433
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Starting PostgreSQL'
    $pg = Start-Hidden "`"$pgBin\pg_ctl.exe`" -D `"$tools\pgdata`" -l `"$tools\postgres.log`" -w start" (Join-Path $logs 'pg_ctl.log') $tools
    for ($i = 0; $i -lt 60 -and -not $pg.HasExited; $i++) { Start-Sleep -Seconds 1 }
    & (Join-Path $pgBin 'pg_isready.exe') -q -h 127.0.0.1 -p 5433
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL did not start. See $tools\postgres.log" }
}

Push-Location (Join-Path $root 'web')
try {
    if (-not (Test-Path 'node_modules')) { Invoke-Step 'Installing web packages' { npm.cmd ci --no-audit --no-fund } }
    Invoke-Step 'Building the web app' { npm.cmd run build }
}
finally { Pop-Location }
Invoke-Step 'Building the backend' {
    & $dotnet build (Join-Path $root 'src\GeDeals.Api\GeDeals.Api.csproj') -c Release -v quiet --disable-build-servers
}

# One log file for each start, the newest ten are kept.
Get-ChildItem $logs -Filter 'app-*.log' | Sort-Object LastWriteTime -Descending | Select-Object -Skip 9 | Remove-Item
$log = Join-Path $logs "app-$(Get-Date -Format 'yyyyMMdd-HHmmss').log"

if ($NoCollect) { $env:Worker__Enabled = 'false' }
try { $app = Start-Hidden "`"$dotnet`" `"$appDll`"" $log $appFolder }
finally { if ($NoCollect) { Remove-Item Env:Worker__Enabled } }

for ($i = 0; $i -lt 60 -and -not $app.HasExited; $i++) {
    Start-Sleep -Seconds 1
    try {
        if ((Invoke-WebRequest "$link/api/health" -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200) {
            Write-Host "The app is running: $link"
            Write-Host "Log: $log"
            exit 0
        }
    }
    catch { } # not open yet
}
Get-Content $log -Tail 20 -ErrorAction SilentlyContinue | Write-Host
throw "The app did not start. Log: $log"
