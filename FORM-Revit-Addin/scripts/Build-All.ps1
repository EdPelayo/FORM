$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$versions = @('2024', '2025', '2026')
foreach ($version in $versions) {
    $revitDir = "C:\Program Files\Autodesk\Revit $version"
    if (!(Test-Path (Join-Path $revitDir 'RevitAPI.dll'))) {
        Write-Warning "Revit $version API not found at $revitDir. Skipping."
        continue
    }
    $project = Join-Path $root "src\FORM.Revit$version\FORM.Revit$version.csproj"
    Write-Host "Building FORM for Revit $version..." -ForegroundColor Cyan
    dotnet build $project -c Release "-p:RevitInstallDir=$revitDir"
    if ($LASTEXITCODE -ne 0) { throw "Build failed for Revit $version" }
}
Write-Host 'Build process completed.' -ForegroundColor Green
