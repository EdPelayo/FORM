# Installs FORM for the current Windows user in each supported Revit version found. No administrator rights needed.
$ErrorActionPreference = 'Stop'
$installed = @()

# An antivirus can hold files that were just copied for a moment, so try a few times.
function Invoke-WithRetry([scriptblock]$Action) {
    for ($attempt = 1; ; $attempt++) {
        try { & $Action; return }
        catch { if ($attempt -ge 6) { throw }; Start-Sleep -Milliseconds 700 }
    }
}

try {
    if (Get-Process Revit -ErrorAction SilentlyContinue) {
        throw 'Revit está abierto. Guarda tu trabajo, ciérralo y vuelve a abrir Instalar.cmd.'
    }

    foreach ($version in '2024', '2026') {
        $revit = Join-Path $env:ProgramFiles "Autodesk\Revit $version\Revit.exe"
        if (-not (Test-Path -LiteralPath $revit)) { continue }
        if ($version -eq '2026') {
            $info = (Get-Item -LiteralPath $revit).VersionInfo
            if ($info.FileMajorPart -ne 26 -or $info.FileMinorPart -lt 5) {
                Write-Host "Revit 2026: tienes la versión $($info.FileVersion). FORM necesita la 2026.5 o posterior, así que no se instala aquí." -ForegroundColor Yellow
                continue
            }
        }

        $source = Join-Path $PSScriptRoot "Revit$version"
        $addins = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$version"
        $target = Join-Path $addins 'FORM'
        New-Item -ItemType Directory -Force -Path $addins | Out-Null
        Invoke-WithRetry {
            if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
            Copy-Item -LiteralPath $source -Destination $target -Recurse
            # Windows marks downloaded files, and Revit may not load a marked add-in.
            Get-ChildItem -LiteralPath $target -Recurse -File | Unblock-File
        }

        $assembly = [Security.SecurityElement]::Escape((Join-Path $target "FORM.Revit$version.dll"))
        Set-Content -LiteralPath (Join-Path $addins 'FORM.addin') -Encoding UTF8 -Value @"
<?xml version="1.0" encoding="utf-8" standalone="no"?>
<RevitAddIns>
  <AddIn Type="Application">
    <Name>FORM</Name>
    <Assembly>$assembly</Assembly>
    <AddInId>8F2B1D7A-2E61-4D0A-9C3A-7B7D5A1F2024</AddInId>
    <FullClassName>FORM.Revit.FORMApplication</FullClassName>
    <VendorId>FORM</VendorId>
    <VendorDescription>FORM BIM product library prototype</VendorDescription>
  </AddIn>
</RevitAddIns>
"@
        $installed += $version
        Write-Host "FORM instalado en Revit $version." -ForegroundColor Green
    }

    if (-not $installed) { throw 'No se ha encontrado Revit 2024 ni Revit 2026.5 en este ordenador. No se ha instalado nada.' }

    $client = '{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
    $webView = 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients', 'HKLM:\SOFTWARE\Microsoft\EdgeUpdate\Clients', 'HKCU:\Software\Microsoft\EdgeUpdate\Clients' |
        Where-Object { Test-Path -LiteralPath "$_\$client" }
    if (-not $webView) {
        Write-Host 'Aviso: no se ha encontrado Microsoft Edge WebView2 Runtime. Sin él, el panel de FORM no se abrirá. Pide a IT que lo instale.' -ForegroundColor Yellow
    }
    Write-Host 'Listo. Abre Revit y, si pregunta por FORM, elige "Cargar siempre".'
} catch {
    Write-Host "No se ha completado la instalación: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
