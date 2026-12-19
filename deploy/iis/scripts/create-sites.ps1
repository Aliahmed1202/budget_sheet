<#
.SYNOPSIS
    Creates IIS Application Pools, Sites, HTTPS bindings, and least-privilege NTFS ACLs.
.PARAMETER ApiSiteName
    IIS site name for the ASP.NET Core API.
.PARAMETER SpaSiteName
    IIS site name for the React SPA.
.PARAMETER ApiHostName
    HTTPS host header for the API site.
.PARAMETER SpaHostName
    HTTPS host header for the SPA site.
.PARAMETER CertificateThumbprint
    TLS certificate thumbprint in Cert:\LocalMachine\My.
.PARAMETER BaseDeployPath
    Root folder on disk for sites, logs, uploads, and backups.
#>
[CmdletBinding()]
param(
    [string]$ApiSiteName = 'HammerBudgetApi',
    [string]$SpaSiteName = 'HammerBudgetSpa',
    [string]$ApiHostName = 'api-budget.hammer-group.local',
    [string]$SpaHostName = 'budget.hammer-group.local',
    [Parameter(Mandatory = $true)]
    [string]$CertificateThumbprint,
    [string]$BaseDeployPath = 'C:\inetpub\HammerBudget'
)

$ErrorActionPreference = 'Stop'
Import-Module WebAdministration

$apiPoolName = "${ApiSiteName}Pool"
$spaPoolName = "${SpaSiteName}Pool"
$apiPath = Join-Path $BaseDeployPath 'api\current'
$spaPath = Join-Path $BaseDeployPath 'spa\current'
$logsPath = Join-Path $apiPath 'logs'
$uploadsPath = Join-Path $apiPath 'uploads'
$backupsPath = Join-Path $BaseDeployPath 'backups'

foreach ($dir in @($apiPath, $spaPath, $logsPath, $uploadsPath, $backupsPath)) {
    if (-not (Test-Path $dir)) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
    }
}

function Ensure-AppPool {
    param([string]$PoolName)
    $poolPath = "IIS:\AppPools\$PoolName"
    if (-not (Test-Path $poolPath)) {
        New-WebAppPool -Name $PoolName | Out-Null
    }
    Set-ItemProperty $poolPath -Name managedRuntimeVersion -Value ''
    Set-ItemProperty $poolPath -Name processModel.identityType -Value 'ApplicationPoolIdentity'
    Set-ItemProperty $poolPath -Name enable32BitAppOnWin64 -Value $false
}

Ensure-AppPool -PoolName $apiPoolName
Ensure-AppPool -PoolName $spaPoolName

function Ensure-HttpsSite {
    param(
        [string]$SiteName,
        [string]$PoolName,
        [string]$PhysicalPath,
        [string]$HostName,
        [string]$Thumbprint
    )
    $sitePath = "IIS:\Sites\$SiteName"
    if (-not (Test-Path $sitePath)) {
        New-WebSite -Name $SiteName -PhysicalPath $PhysicalPath -ApplicationPool $PoolName -HostHeader $HostName -Port 443 -Ssl | Out-Null
    }
    else {
        Set-ItemProperty $sitePath -Name physicalPath -Value $PhysicalPath
        Set-ItemProperty $sitePath -Name applicationPool -Value $PoolName
    }

    $binding = Get-WebBinding -Name $SiteName -Protocol https -Port 443 -HostHeader $HostName -ErrorAction SilentlyContinue
    if ($null -eq $binding) {
        New-WebBinding -Name $SiteName -Protocol https -Port 443 -HostHeader $HostName -SslFlags 1 | Out-Null
        $binding = Get-WebBinding -Name $SiteName -Protocol https -Port 443 -HostHeader $HostName
    }
    $binding.AddSslCertificate($Thumbprint, 'My')
}

Ensure-HttpsSite -SiteName $ApiSiteName -PoolName $apiPoolName -PhysicalPath $apiPath -HostName $ApiHostName -Thumbprint $CertificateThumbprint
Ensure-HttpsSite -SiteName $SpaSiteName -PoolName $spaPoolName -PhysicalPath $spaPath -HostName $SpaHostName -Thumbprint $CertificateThumbprint

Write-Host "Applying least-privilege NTFS permissions for $apiPoolName..." -ForegroundColor Cyan
$apiIdentity = "IIS AppPool\$apiPoolName"
$spaIdentity = "IIS AppPool\$spaPoolName"

# Read & Execute on application root
icacls $apiPath /grant "${apiIdentity}:(OI)(CI)RX" /T | Out-Null
icacls $spaPath /grant "${spaIdentity}:(OI)(CI)RX" /T | Out-Null

# Modify only on logs and uploads
icacls $logsPath /grant "${apiIdentity}:(OI)(CI)M" /T | Out-Null
icacls $uploadsPath /grant "${apiIdentity}:(OI)(CI)M" /T | Out-Null

Write-Host "IIS sites and least-privilege app pools configured successfully." -ForegroundColor Green
