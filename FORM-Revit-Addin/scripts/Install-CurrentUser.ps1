param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('2024','2025','2026')]
    [string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$artifactName = "Revit$Version"
if ($Version -eq '2026') {
    $revitExe = "C:\Program Files\Autodesk\Revit 2026\Revit.exe"
    if ((Test-Path $revitExe) -and (Get-Item $revitExe).VersionInfo.FileVersion -match '^26\.5\.') {
        $artifactName = 'Revit2026-Net10'
    }
}
$sourceDir = Join-Path $root "artifacts\$artifactName"
$source = Join-Path $sourceDir "FORM.Revit$Version.dll"
if (!(Test-Path $source)) { throw "Build output not found: $source. Run scripts\Build-All.ps1 for the installed Revit version first." }
$fileVersion = (Get-Item -LiteralPath $source).VersionInfo.FileVersion
$installDir = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$Version"
$pluginDir = Join-Path $installDir 'FORM'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
$versionSuffix = $fileVersion -replace '\.', '_'
$destination = Join-Path $pluginDir "FORM.Revit$Version.$versionSuffix.dll"
Get-ChildItem -LiteralPath $sourceDir -Force | Where-Object { $_.Name -ne "FORM.Revit$Version.dll" } | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $pluginDir -Recurse -Force
}
Copy-Item -LiteralPath $source -Destination $destination -Force
$frontendSource = Join-Path $sourceDir ("frontend-" + $fileVersion)
if (!(Test-Path $frontendSource)) { throw "Frontend build output not found: $frontendSource" }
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
Write-Host "Installed FORM for Revit $Version ($artifactName) at $pluginDir" -ForegroundColor Green
Write-Host 'The Microsoft Edge WebView2 Evergreen Runtime must be installed for the configurator panel.'
Write-Host 'Close and restart Revit to load the add-in.'
