$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$versions = @('2024', '2025', '2026')
foreach ($version in $versions) {
    $revitDir = "C:\Program Files\Autodesk\Revit $version"
    $apiPath = Join-Path $revitDir 'RevitAPI.dll'
    if (!(Test-Path $apiPath)) {
        Write-Warning "Revit $version API not found at $revitDir. Skipping."
        continue
    }
    $projectName = "FORM.Revit$version.csproj"
    if ($version -eq '2026') {
        $revitExe = Join-Path $revitDir 'Revit.exe'
        $fileVersion = if (Test-Path $revitExe) { (Get-Item $revitExe).VersionInfo.FileVersion } else { '' }
        if ($fileVersion -match '^26\.5\.') {
            $projectName = 'FORM.Revit2026.Net10.csproj'
            Write-Host "Revit 2026.5 detected ($fileVersion); building the .NET 10 add-in." -ForegroundColor Yellow
        }
    }
    $project = Join-Path $root "src\FORM.Revit$version\$projectName"
    Write-Host "Building FORM for Revit $version..." -ForegroundColor Cyan
    dotnet build $project -c Release "-p:RevitInstallDir=$revitDir"
    if ($LASTEXITCODE -ne 0) { throw "Build failed for Revit $version" }
}
Write-Host 'Build process completed.' -ForegroundColor Green
