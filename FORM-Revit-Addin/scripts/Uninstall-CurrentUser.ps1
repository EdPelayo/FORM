param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('2024','2025','2026')]
    [string]$Version
)
$installDir = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$Version"
Remove-Item (Join-Path $installDir 'FORM.addin') -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $installDir 'FORM') -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "FORM removed for Revit $Version."
