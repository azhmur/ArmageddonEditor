<img src="assets/ArmageddonEditor.svg" alt="" width="72" align="right">

# Armageddon Campaign Editor

[Download the latest signed EXE](https://github.com/azhmur/ArmageddonEditor/releases/latest/download/ArmageddonEditor.exe) · [Release notes](https://github.com/azhmur/ArmageddonEditor/releases/latest)

A Windows editor for single-player campaign saves from **Warhammer 40,000 Armageddon (Classic)**. It supports version 1.10, save format 14.

- Browse the unit catalog by faction and class. Each row shows the base prestige cost. Search by unit name, weapon or ID.
- Replace a deployed or reserve unit while retaining its position, identity, morale, XP, kills and history.
- Select a unit to see its stats and weapons on the right. Press F2 for details.
- Add units to reserves with optional transports and XP.
- Revive eligible casualties recorded in the current save, retaining their identities, XP, equipment and history.
- Preview the projected core size and optionally raise the current mission limit.

The editor reads unit definitions and artwork from your local installation. It validates the edited roster and writes a new file. Existing saves cannot be overwritten.

## Build and run

The editor targets **.NET Framework 4.8** on Windows. To compile it, install a current .NET SDK and the .NET Framework 4.8 Developer Pack. The editor and save logic share one project. A separate console project tests the editor. Neither project has third-party dependencies.

From the repository root in PowerShell, run

~~~powershell
.\Build.ps1
.\artifacts\ArmageddonEditor\ArmageddonEditor.exe
~~~

The script builds and runs the tests, publishes only the editor, and checks that the tested and published EXEs are identical. Keep the EXE and configuration file together. The application uses the installed .NET Framework runtime. Both trimming and Native AOT are disabled.

To publish directly, run **dotnet publish ArmageddonEditor.csproj -c Release**. For development open ArmageddonEditor.sln or the project itself in Visual Studio.

Steam libraries are detected automatically. For other installations, use **Game folder…** to browse or paste the directory containing `data\unittypes.whdat`. The editor remembers the selection under `%LOCALAPPDATA%\ArmageddonEditor`. **Detect Steam** restores automatic detection. Only the Steam game data has been tested.

## Deterministic builds and symbols

Both Debug and Release embed a portable PDB and the compiled C# sources in the EXE. Anyone receiving the executable can read the source. The compiler maps the checkout directory to **/_/**. Compare hashes using the same SDK, targeting pack, configuration and source bytes.

## Signing releases

Release signing is separate from the ordinary build. The maintainer runs tools/SignRelease.ps1 after the Release tests, supplying the public certificate file, hardware provider and key container. The script uses SignTool to add the project URL with /du, applies a SHA-256 timestamp and checks the resulting signature. The provider prompts for the PIN locally. Rebuilding replaces the signed copy with an unsigned build.

## Editing a campaign

Open a save, queue additions or revivals and choose **Save new copy**. Use a new filename in the game's SAVE folder and load it in the game. For immediate deployment, choose a save made before deployment ended. The restart snapshot stays unchanged, so restarting the scenario can discard your edits.

Use **Roster → Replace unit…** to preview a new type and queue a change. Remaining health scales proportionally. The editor retains compatible transports and warns before removing an incompatible one. Mounted units require a compatible replacement until dismounted.

Only the first player's roster is edited. Recovery requires a supported casualty record still present in that save. Replacement, revival and limit changes have been checked on save copies but have not been confirmed in-game. Keep your original files.

See the [quick start guide](docs/QuickStart.txt) for controls, deployment and campaign limitations.

## Code layout

- [Core](src/Core) reads the game catalog and saves, applies changes, validates the result and writes a new file.
- [Editor](src/Editor) contains startup, game folder selection and the Windows Forms interface.
- [Tests](tests) reference the editor through Armageddon.Tests.csproj. The test project is excluded from publishing.

## Testing against your installation

The default tests generate both supported rule layouts in memory. They exercise recruitment, revival, replacement, unit numbering, mission limits, duplicate revival rejection and truncated saves. They need no game files.

For additional checks, place copies of supported campaign saves in a separate directory. Supply paths to the game installation and that directory.

```powershell
.\Build.ps1 -GameRoot 'C:\Games\Warhammer 40000 Armageddon' -SampleDirectory 'C:\CampaignSamples'
```

Integration tests use the stock game catalog, compare record bytes, verify that source files stay intact and check refusal to overwrite existing files. They check XP and history for replacements and revivals. The test runner also exercises the Windows Forms catalog and dialogs using a sample save. Each run writes new save copies under `artifacts\tests`. These files can contain personal campaign data. Keep them out of source control.
