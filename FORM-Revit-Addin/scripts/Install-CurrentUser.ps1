param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('2024','2025','2026')]
    [string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root "artifacts\Revit$Version\FORM.Revit$Version.dll"
if (!(Test-Path $source)) { throw "Build output not found: $source. Run scripts\Build-All.ps1 first." }
$installDir = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$Version"
$pluginDir = Join-Path $installDir 'FORM'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
$destination = Join-Path $pluginDir "FORM.Revit$Version.dll"
Copy-Item $source $destination -Force
$addin = @"
<?xml version="1.0" encoding="utf-8" standalone="no"?>
<RevitAddIns>
  <AddIn Type="Application">
    <Name>FORM</Name>
    <Assembly>$destination</Assembly>
    <AddInId>8F2B1D7A-2E61-4D0A-9C3A-7B7D5A1F2024</AddInId>
    <FullClassName>FORM.Revit.FORMApplication</FullClassName>
    <VendorId>FORM</VendorId>
    <VendorDescription>FORM BIM product library prototype</VendorDescription>
  </AddIn>
</RevitAddIns>
"@
$manifest = Join-Path $installDir 'FORM.addin'
Set-Content -Path $manifest -Value $addin -Encoding UTF8
Write-Host "Installed FORM for Revit $Version at $pluginDir" -ForegroundColor Green
Write-Host 'Close and restart Revit to load the add-in.'
