# Builds FORM and creates the ZIP to share. It needs Revit 2024 and Revit 2026.5 on this computer.
param([string]$OutputDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts\package'))
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$package = Join-Path $root 'package'
$builds = @{ '2024' = 'Revit2024'; '2026' = 'Revit2026-Net10' }

# Start from empty folders so that files of an earlier version are not packed.
foreach ($name in $builds.Values) {
    $folder = Join-Path $root "artifacts\$name"
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
& (Join-Path $PSScriptRoot 'Build-All.ps1')

$version = $null
foreach ($revit in $builds.Keys) {
    $dll = Join-Path $root "artifacts\$($builds[$revit])\FORM.Revit$revit.dll"
    if (-not (Test-Path -LiteralPath $dll)) { throw "Missing build for Revit ${revit}: $dll" }
    $current = (Get-Item -LiteralPath $dll).VersionInfo.ProductVersion.Split('+')[0]
    if ($version -and $current -ne $version) { throw "Different versions: $version and $current" }
    $version = $current
}

$name = "FORM_$version"
# The temporary folder keeps paths under the Windows limit.
$staging = Join-Path ([IO.Path]::GetTempPath()) "FORM-package"
if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
$files = Join-Path $staging "$name\archivos"
New-Item -ItemType Directory -Force -Path $files, $OutputDir | Out-Null
Copy-Item (Join-Path $package '*.cmd') -Destination (Join-Path $staging $name)
Copy-Item (Join-Path $package '*.ps1') -Destination $files
$readme = [IO.File]::ReadAllText((Join-Path $package 'LEEME.txt')).Replace('{VERSION}', $version)
[IO.File]::WriteAllText((Join-Path $staging "$name\LEEME.txt"), $readme, (New-Object Text.UTF8Encoding $true))
foreach ($revit in $builds.Keys) {
    $destination = Join-Path $files "Revit$revit"
    Copy-Item -LiteralPath (Join-Path $root "artifacts\$($builds[$revit])") -Destination $destination -Recurse
    Get-ChildItem -LiteralPath $destination -Recurse -File | Where-Object { $_.Extension -in '.pdb', '.xml' } | Remove-Item -Force
}

# Same name in every version, so that the GitHub link to the latest release does not change.
$zip = Join-Path $OutputDir "FORM.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $staging $name) -DestinationPath $zip
Remove-Item -LiteralPath $staging -Recurse -Force
Write-Host "Created $zip" -ForegroundColor Green
