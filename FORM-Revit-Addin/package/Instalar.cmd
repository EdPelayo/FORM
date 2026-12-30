@echo off
if not exist "%~dp0archivos\Instalar.ps1" (
  echo Primero extrae el ZIP: clic derecho, "Extraer todo". Despues abre Instalar.cmd en la carpeta extraida.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0archivos\Instalar.ps1"
pause
