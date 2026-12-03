# Stops the app and its portable PostgreSQL. Other programs are not touched.
# -KeepDatabase leaves PostgreSQL running.
param([switch]$KeepDatabase)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$tools = Join-Path $env:USERPROFILE 'ge-deal-tools'
$pgBin = Join-Path $tools 'postgres\pgsql\bin'
$appDll = Join-Path $root 'src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll'

# Only a process that was started with this project's own file. Every page is stored in one transaction, so a hard stop is safe.
$running = @(Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($appDll) })
foreach ($process in $running) { Stop-Process -Id $process.ProcessId -Force }
Write-Host $(if ($running.Count -gt 0) { 'The app is stopped.' } else { 'The app was not running.' })

if (-not $KeepDatabase) {
    & (Join-Path $pgBin 'pg_ctl.exe') -D (Join-Path $tools 'pgdata') status | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'PostgreSQL was not running.'
    }
    else {
        & (Join-Path $pgBin 'pg_ctl.exe') -D (Join-Path $tools 'pgdata') -m fast -w stop | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL did not stop.' }
        Write-Host 'PostgreSQL is stopped.'
    }
}
exit 0
