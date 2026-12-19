<#
.SYNOPSIS
    Deploys Hammer Group API and SPA artifacts to IIS with backup, separate-account EF migrations, and smoke tests.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ApiPublishDir,
    [Parameter(Mandatory = $true)]
    [string]$SpaDistDir,
    [Parameter(Mandatory = $true)]
    [string]$MigrationConnectionString,
    [string]$MigrationBundlePath = '',
    [string]$ApiSiteName = 'HammerBudgetApi',
    [string]$SpaSiteName = 'HammerBudgetSpa',
    [string]$BaseDeployPath = 'C:\inetpub\HammerBudget',
    [string]$HealthBaseUrl = 'https://api-budget.hammer-group.local'
)

$ErrorActionPreference = 'Stop'
Import-Module WebAdministration

$apiPoolName = "${ApiSiteName}Pool"
$spaPoolName = "${SpaSiteName}Pool"
$apiTarget = Join-Path $BaseDeployPath 'api\current'
$spaTarget = Join-Path $BaseDeployPath 'spa\current'
$backupRoot = Join-Path $BaseDeployPath 'backups'
$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupDir = Join-Path $backupRoot $timestamp

$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$iisRoot = Split-Path -Parent $scriptRoot

Write-Host "1. Creating backup at $backupDir..." -ForegroundColor Cyan
New-Item -ItemType Directory -Path (Join-Path $backupDir 'api') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $backupDir 'spa') -Force | Out-Null
if (Test-Path $apiTarget) { Copy-Item -Path "$apiTarget\*" -Destination (Join-Path $backupDir 'api') -Recurse -Force -ErrorAction SilentlyContinue }
if (Test-Path $spaTarget) { Copy-Item -Path "$spaTarget\*" -Destination (Join-Path $backupDir 'spa') -Recurse -Force -ErrorAction SilentlyContinue }

Write-Host "2. Stopping IIS Application Pools..." -ForegroundColor Cyan
if ((Get-WebAppPoolState -Name $apiPoolName).Value -ne 'Stopped') { Stop-WebAppPool -Name $apiPoolName }
if ((Get-WebAppPoolState -Name $spaPoolName).Value -ne 'Stopped') { Stop-WebAppPool -Name $spaPoolName }
Start-Sleep -Seconds 2

try {
    Write-Host "3. Copying API and SPA artifacts..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Path $apiTarget -Force | Out-Null
    New-Item -ItemType Directory -Path $spaTarget -Force | Out-Null

    robocopy $ApiPublishDir $apiTarget /MIR /XD logs uploads /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Robocopy API failed with exit code $LASTEXITCODE" }
    Copy-Item -Path (Join-Path $iisRoot 'web.api.config') -Destination (Join-Path $apiTarget 'web.config') -Force

    robocopy $SpaDistDir $spaTarget /MIR /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Robocopy SPA failed with exit code $LASTEXITCODE" }
    Copy-Item -Path (Join-Path $iisRoot 'web.spa.config') -Destination (Join-Path $spaTarget 'web.config') -Force

    if (-not [string]::IsNullOrWhiteSpace($MigrationBundlePath)) {
        Write-Host "4. Running EF Core migration bundle with dedicated migration account..." -ForegroundColor Cyan
        & $MigrationBundlePath --connection $MigrationConnectionString
        if ($LASTEXITCODE -ne 0) { throw "EF migration bundle failed with exit code $LASTEXITCODE" }
    }
    else {
        Write-Host "4. Skipping migration bundle (MigrationBundlePath not supplied)." -ForegroundColor Yellow
    }

    Write-Host "5. Starting IIS Application Pools..." -ForegroundColor Cyan
    Start-WebAppPool -Name $apiPoolName
    Start-WebAppPool -Name $spaPoolName

    Write-Host "6. Running smoke tests against $HealthBaseUrl..." -ForegroundColor Cyan
    $live = Invoke-RestMethod -Uri "$HealthBaseUrl/health/live" -Method Get -TimeoutSec 15
    $ready = Invoke-RestMethod -Uri "$HealthBaseUrl/health/ready" -Method Get -TimeoutSec 15
    Write-Host "   /health/live => $($live.status); /health/ready => $($ready.status)" -ForegroundColor Green
}
catch {
    Write-Error "Deployment failed: $_. Run rollback.ps1 -BackupTimestamp $timestamp to restore."
    exit 1
}
