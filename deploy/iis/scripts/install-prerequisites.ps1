<#
.SYNOPSIS
    Installs Windows Server IIS prerequisites for Hammer Group Enterprise Budgeting.
.DESCRIPTION
    Enables required IIS features, disables directory browsing globally, and checks for
    the .NET 8 ASP.NET Core Hosting Bundle and IIS URL Rewrite Module 2.1.
    Run in an elevated PowerShell session on Windows Server.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

Write-Host "Installing required IIS Windows features..." -ForegroundColor Cyan
$features = @(
    'Web-Server',
    'Web-Common-Http',
    'Web-Default-Doc',
    'Web-Static-Content',
    'Web-Http-Errors',
    'Web-Http-Redirect',
    'Web-Stat-Compression',
    'Web-Dyn-Compression',
    'Web-Filtering',
    'Web-Mgmt-Console'
)

foreach ($feature in $features) {
    $state = Get-WindowsOptionalFeature -Online -FeatureName $feature -ErrorAction SilentlyContinue
    if ($null -eq $state -or $state.State -ne 'Enabled') {
        Enable-WindowsOptionalFeature -Online -FeatureName $feature -All -NoRestart | Out-Null
        Write-Host "  Enabled $feature" -ForegroundColor Green
    }
    else {
        Write-Host "  Already enabled: $feature" -ForegroundColor DarkGray
    }
}

Import-Module WebAdministration

Write-Host "Hardening IIS defaults (disabling directory browsing)..." -ForegroundColor Cyan
Set-WebConfigurationProperty -Filter "system.webServer/directoryBrowse" -PSPath "IIS:\" -Name "enabled" -Value $false

Write-Host "Checking .NET 8 ASP.NET Core Module V2..." -ForegroundColor Cyan
$ancmPath = Join-Path $env:ProgramFiles "IIS\Asp.Net Core Module\V2\aspnetcorev2.dll"
if (-not (Test-Path $ancmPath)) {
    Write-Warning ".NET 8 Hosting Bundle (AspNetCoreModuleV2) not found at '$ancmPath'. Install the .NET 8.0 Hosting Bundle before running create-sites.ps1."
}
else {
    Write-Host "  Found AspNetCoreModuleV2." -ForegroundColor Green
}

Write-Host "Checking IIS URL Rewrite Module..." -ForegroundColor Cyan
$rewritePath = Join-Path $env:SystemRoot "System32\inetsrv\rewrite.dll"
if (-not (Test-Path $rewritePath)) {
    Write-Warning "IIS URL Rewrite Module 2.1 not found at '$rewritePath'. Install URL Rewrite 2.1 for SPA routing."
}
else {
    Write-Host "  Found URL Rewrite Module." -ForegroundColor Green
}

Write-Host "Prerequisites check complete." -ForegroundColor Cyan
