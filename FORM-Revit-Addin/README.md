# FORM for Revit — prototype 0.1

A starter Revit add-in for Revit 2024, 2025 and 2026. It creates a FORM ribbon tab and a command that loads a local `.rfa` family into the active project, then starts Revit's interactive placement mode.

## Compatibility

- Revit 2024: .NET Framework 4.8
- Revit 2025: .NET 8 (`net8.0-windows`)
- Revit 2026: .NET 8 (`net8.0-windows`)

Revit 2025 and 2026 use distinct Revit API assemblies, so compile a separate DLL against each installed Revit version. Revit 2026.5 may require a .NET 10 add-in build; check the exact Revit point release before deployment. This starter targets the standard Revit 2026 .NET 8 API.

## Requirements on Windows

- Revit 2024, 2025 and/or 2026 installed.
- Visual Studio 2022 with **.NET desktop development** workload, or the matching .NET SDKs.
- .NET Framework 4.8 Developer Pack / targeting pack to build the Revit 2024 project.
- .NET 8 SDK to build the Revit 2025/2026 projects.

## Build

1. Extract the ZIP to a normal folder, e.g. `C:\\Dev\\FORM-Revit-Addin`.
2. Open PowerShell in that folder.
3. Run:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\scripts\Build-All.ps1
```

The script detects the default Autodesk installation paths and builds only versions found. Output DLLs are written to `artifacts\\Revit2024`, `artifacts\\Revit2025`, and `artifacts\\Revit2026`.

If Revit is installed in a custom folder, build each project manually:

```powershell
dotnet build .\src\FORM.Revit2024\FORM.Revit2024.csproj -c Release -p:RevitInstallDir="D:\\Autodesk\\Revit 2024"
dotnet build .\src\FORM.Revit2025\FORM.Revit2025.csproj -c Release -p:RevitInstallDir="D:\\Autodesk\\Revit 2025"
dotnet build .\src\FORM.Revit2026\FORM.Revit2026.csproj -c Release -p:RevitInstallDir="D:\\Autodesk\\Revit 2026"
```

## Install for your Windows user

Close Revit first. After building, run one command for each installed version:

```powershell
.\scripts\Install-CurrentUser.ps1 -Version 2024
.\scripts\Install-CurrentUser.ps1 -Version 2025
.\scripts\Install-CurrentUser.ps1 -Version 2026
```

The installer copies the matching DLL to `%APPDATA%\\Autodesk\\Revit\\Addins\\<version>\\FORM` and writes `FORM.addin` in that version's Addins folder. Restart Revit. You should see a **FORM** tab with an **Insert BIM Family** button.

## Test

1. Open a project in Revit.
2. Select the FORM tab > Insert BIM Family.
3. Choose a local `.rfa` file.
4. Revit loads the family and asks you to place an instance. Click in the model or press Esc to cancel placement.

Use a disposable test project first. This prototype loads the first available family type; it does not yet show a product browser, authenticate users, call the FORM web API, or download from cloud storage.

## Uninstall

```powershell
.\scripts\Uninstall-CurrentUser.ps1 -Version 2024
.\scripts\Uninstall-CurrentUser.ps1 -Version 2025
.\scripts\Uninstall-CurrentUser.ps1 -Version 2026
```

## Important implementation notes

- The code uses Autodesk's Revit API and Windows file picker. The API assemblies are referenced from the installed Revit folder and are not copied into the add-in output.
- The first prototype is intentionally local-file based. Cloud authentication, signed download URLs, manufacturer permissions, versioning, and audit logs are future work.
- Revit API calls must run in a valid Revit API context. Do not call Revit API objects from background threads or directly from web callbacks.
