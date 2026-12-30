# Removes FORM for the current Windows user. Families already placed in projects are not touched.
$ErrorActionPreference = 'Stop'
try {
    if (Get-Process Revit -ErrorAction SilentlyContinue) {
        throw 'Revit está abierto. Guarda tu trabajo, ciérralo y vuelve a abrir Desinstalar.cmd.'
    }
    $found = $false
    foreach ($version in '2024', '2025', '2026') {
        foreach ($name in 'FORM.addin', 'FORM') {
            $path = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$version\$name"
            if (Test-Path -LiteralPath $path) {
                Remove-Item -LiteralPath $path -Recurse -Force
                $found = $true
            }
        }
    }
    if ($found) { Write-Host 'FORM se ha desinstalado. Los módulos ya colocados siguen en tus proyectos.' -ForegroundColor Green }
    else { Write-Host 'FORM no estaba instalado para este usuario.' }
} catch {
    Write-Host "No se ha completado la desinstalación: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
