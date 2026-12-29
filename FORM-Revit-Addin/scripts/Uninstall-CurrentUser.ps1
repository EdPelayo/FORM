param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('2024','2025','2026')]
    [string]$Version
)
$installDir = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$Version"
$manifest = Join-Path $installDir 'FORM.addin'
if (Test-Path $manifest) {
    try {
        $xml = [xml](Get-Content -Raw -LiteralPath $manifest)
        $assembly = [string]$xml.RevitAddIns.AddIn.Assembly
        if ($assembly) {
            Remove-Item -LiteralPath (Split-Path -Parent $assembly) -Recurse -Force -ErrorAction SilentlyContinue
        }
    } catch { }
}
Remove-Item -LiteralPath $manifest -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $installDir 'FORM') -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "FORM removed for Revit $Version."
