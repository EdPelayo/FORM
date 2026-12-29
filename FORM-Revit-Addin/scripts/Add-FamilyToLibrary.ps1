# Copies a family into a library folder and writes its catalogo.json. It does not upload anything.
param(
    [Parameter(Mandatory=$true)][string]$FamilyPath,
    [Parameter(Mandatory=$true)][ValidatePattern('^[\w-]+$')][string]$Category,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9]+(\.[0-9]+)*$')][string]$Version,
    [Parameter(Mandatory=$true)][string]$LibraryDir
)
$ErrorActionPreference = 'Stop'
$family = Get-Item -LiteralPath $FamilyPath
if ($family.Extension -ne '.rfa') { throw "Not a Revit family: $FamilyPath" }

$LibraryDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($LibraryDir)
$relativePath = "$Category/$($family.BaseName)/$Version/$($family.Name)"
$target = Join-Path $LibraryDir $relativePath
if (Test-Path -LiteralPath $target) { throw "Version $Version is already in the library. Use a new version number." }
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
Copy-Item -LiteralPath $family.FullName -Destination $target

$catalogPath = Join-Path $LibraryDir 'catalogo.json'
$others = @()
if (Test-Path -LiteralPath $catalogPath) {
    $catalog = [IO.File]::ReadAllText($catalogPath) | ConvertFrom-Json
    $others = @($catalog.families | Where-Object { $_.name -ne $family.BaseName })
}
$entry = [pscustomobject]@{
    name = $family.BaseName
    category = $Category
    version = $Version
    file = $relativePath
    sha256 = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
}
$json = [pscustomobject]@{ families = @($others + $entry) } | ConvertTo-Json -Depth 5
[IO.File]::WriteAllText($catalogPath, $json, (New-Object Text.UTF8Encoding $false))
Write-Host "Added $($family.BaseName) $Version to $LibraryDir. Publish that folder to make it available." -ForegroundColor Green
