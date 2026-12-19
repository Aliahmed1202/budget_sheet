<#
.SYNOPSIS
    Rolls back Hammer Group API and SPA IIS deployments to a previous timestamped backup.
#>
[CmdletBinding()]
param(
    [string]$BackupTimestamp = '',
    [string]$ApiSiteName = 'HammerBudgetApi',
    [string]$SpaSiteName = 'HammerBudgetSpa',
    [string]$BaseDeployPath = 'C:\inetpub\HammerBudget',
    [string]$HealthBaseUrl = 'https://api-budget.hammer-group.local'
)

$ErrorActionPreference = 'Stop'
Import-Module WebAdministration

$backupRoot = Join-Path $BaseDeployPath 'backups'
if ([string]::IsNullOrWhiteSpace($BackupTimestamp)) {
    $latest = Get-ChildItem -Path $backupRoot -Directory | Sort-Object Name -Descending | Select-Object -First 1
    if ($null -eq $latest) { throw "No backups found in $backupRoot" }
    $BackupTimestamp = $latest.Name
}

$backupDir = Join-Path $backupRoot $BackupTimestamp
if (-not (Test-Path $backupDir)) {
    throw "Backup directory not found: $backupDir"
}

$apiPoolName = "${ApiSiteName}Pool"
$spaPoolName = "${SpaSiteName}Pool"
$apiTarget = Join-Path $BaseDeployPath 'api\current'
$spaTarget = Join-Path $BaseDeployPath 'spa\current'

Write-Host "Stopping IIS Application Pools..." -ForegroundColor Cyan
if ((Get-WebAppPoolState -Name $apiPoolName).Value -ne 'Stopped') { Stop-WebAppPool -Name $apiPoolName }
if ((Get-WebAppPoolState -Name $spaPoolName).Value -ne 'Stopped') { Stop-WebAppPool -Name $spaPoolName }
Start-Sleep -Seconds 2

Write-Host "Restoring backup '$BackupTimestamp'..." -ForegroundColor Cyan
robocopy (Join-Path $backupDir 'api') $apiTarget /MIR /XD logs uploads /NFL /NDL /NJH /NJS | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Robocopy API restore failed with exit code $LASTEXITCODE" }

robocopy (Join-Path $backupDir 'spa') $spaTarget /MIR /NFL /NDL /NJH /NJS | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Robocopy SPA restore failed with exit code $LASTEXITCODE" }

Write-Host "Starting IIS Application Pools..." -ForegroundColor Cyan
Start-WebAppPool -Name $apiPoolName
Start-WebAppPool -Name $spaPoolName

$live = Invoke-RestMethod -Uri "$HealthBaseUrl/health/live" -Method Get -TimeoutSec 15
$ready = Invoke-RestMethod -Uri "$HealthBaseUrl/health/ready" -Method Get -TimeoutSec 15
Write-Host "Rollback verified: /health/live=$($live.status), /health/ready=$($ready.status)" -ForegroundColor Green
