# FORM for Revit — v0.3.0 pilot

FORM has a dockable right-side configurator panel hosted in Microsoft WebView2. The HTML, CSS and JavaScript live together in `frontend/`; Revit builds package those same files with each add-in build. A browser application can serve this directory as its static frontend.

The ribbon button is **Configurador de familias**. In Revit, it opens the panel. The panel's **Aplicar y colocar** action downloads the published family if the active project does not have it yet, loads it, and enters Revit placement mode. Multiple placements remain available until Esc.

## Family library

- `form.config.json` sets `catalogLocation`: an https address or a local/synced folder path to `catalogo.json`. Environment variables such as `%USERPROFILE%` work. To move the library, change that line; an installed add-in has its own copy in its `FORM` folder.
- Downloads are checked against the catalog's SHA-256 and kept in `%LOCALAPPDATA%\FORM\Familias`. Without a connection, FORM uses the last download.
- **Actualización disponible** turns on, in light orange, only when the library has a newer version than the active project. It loads that version, which can change modules already placed and discards changes made to the family in the project. FORM saves the loaded version inside the project; a family loaded before this existed counts as 0.1.0.

To publish a version, add it to a local clone or folder of the library, then commit and push it (or let OneDrive sync it):

```powershell
.\scripts\Add-FamilyToLibrary.ps1 -FamilyPath "D:\Familias\CWK_Kitchen_Module_RVT24.rfa" -Category CWK-Casework -Version 1.0.0 -LibraryDir "D:\FORM-Familias"
```

Files are stored as `<category>/<family>/<version>/<family>.rfa`, using the 011h BIM Library category names. Keep the family's file name in every version: Revit identifies families by it.

## Modify a placed module

Select a module and use **Modificar** in the panel; without a selection, FORM asks for one. The panel opens with its values, and **Actualizar** moves only that object to the type for the new values. Modules nested in another family cannot be edited this way.

## Family types

Each combination of dimensions and door gets its own family type, named like the family's own types in millimetres, width x length x height: `COC_MuebleCocina-PuertaIzquierda_600x600x800mm`. If the type exists it is reused without changes; if not, it is created. FORM stops with a message when an existing type does not have the values its name says.

## Compatibility

- Revit 2024: .NET Framework 4.8 (`net48`)
- Revit 2025: .NET 8 (`net8.0-windows`)
- Revit 2026 through 2026.4: .NET 8 (`net8.0-windows`)
- Revit 2026.5: .NET 10 (`net10.0-windows`), built from `FORM.Revit2026.Net10.csproj`

The add-in references `RevitAPI.dll` and `RevitAPIUI.dll` from each installed Revit folder. Those Autodesk assemblies are not copied to the plugin directory. Build separately against each installed Revit version.

## Requirements

- Windows and Revit 2024, 2025 and/or 2026.
- Visual Studio 2022 with the .NET desktop development workload, or matching .NET SDKs.
- .NET Framework 4.8 Developer Pack for Revit 2024.
- .NET 8 SDK for Revit 2025 and standard Revit 2026.
- .NET 10 SDK for Revit 2026.5.
- Microsoft Edge WebView2 Evergreen Runtime. The add-in uses the Microsoft WebView2 SDK package and expects the Runtime to be present on the workstation.

## Build

From the repository folder:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\scripts\Build-All.ps1
```

The script checks the standard Autodesk installation folders and skips versions whose Revit API assemblies are missing. It detects Revit 2026.5 from `Revit.exe` and builds its .NET 10 project. Outputs are written to `artifacts\Revit2024`, `artifacts\Revit2025`, `artifacts\Revit2026`, or `artifacts\Revit2026-Net10`.

To build a specific release from a custom installation folder:

```powershell
dotnet build .\src\FORM.Revit2024\FORM.Revit2024.csproj -c Release -p:RevitInstallDir="D:\Autodesk\Revit 2024"
dotnet build .\src\FORM.Revit2025\FORM.Revit2025.csproj -c Release -p:RevitInstallDir="D:\Autodesk\Revit 2025"
dotnet build .\src\FORM.Revit2026\FORM.Revit2026.csproj -c Release -p:RevitInstallDir="D:\Autodesk\Revit 2026"
dotnet build .\src\FORM.Revit2026\FORM.Revit2026.Net10.csproj -c Release -p:RevitInstallDir="D:\Autodesk\Revit 2026"
```

Only build the .NET 10 project for Revit 2026.5. Both 2026 projects share the Revit 2026 API directory but produce separate artifact folders.

## Preview the panel without Revit

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Preview-Frontend.ps1
```

Open http://localhost:8741/. Revit's answers are simulated and the page reloads when a file in `frontend/` changes.

## Package to share

```powershell
.\scripts\Build-Package.ps1
```

Creates `artifacts\package\FORM.zip` with an installer that runs with a double click, an uninstaller and instructions in Spanish (texts in `package/`). It covers Revit 2024 and Revit 2026.5 or later. Increase the version in the four `.csproj` files before sharing a new package. Attach the ZIP to a GitHub release with that version as its tag (`v0.3.0`); https://github.com/EdPelayo/FORM/releases/latest/download/FORM.zip always downloads the latest release.

## Install for your Windows user

Close Revit first. After building, run one command for each installed version:

```powershell
.\scripts\Install-CurrentUser.ps1 -Version 2024
.\scripts\Install-CurrentUser.ps1 -Version 2025
.\scripts\Install-CurrentUser.ps1 -Version 2026
```

The installer copies the add-in build output, WebView2 SDK assemblies, and the shared frontend into `%APPDATA%\Autodesk\Revit\Addins\<version>\FORM`, then writes `FORM.addin` in that version's Addins folder. Restart Revit. The add-in panel opens when you select **FORM > Configurador de familias**.

## Revit API boundary

WebView2 sends the `insert-family` action through `CoreWebView2.WebMessageReceived`. The handler raises a Revit `ExternalEvent`; all Revit document and family operations run inside that API callback. The frontend itself does not call Autodesk APIs.

The docked pane sets a 720 px minimum so that the drawing and the form fit side by side; below 600 px the page stacks them. Revit exposes a minimum width for docked panes and persists a user's later layout, so the exact first-session width should be verified in each supported Revit release and display scaling setup.

## Uninstall

```powershell
.\scripts\Uninstall-CurrentUser.ps1 -Version 2024
.\scripts\Uninstall-CurrentUser.ps1 -Version 2025
.\scripts\Uninstall-CurrentUser.ps1 -Version 2026
```
