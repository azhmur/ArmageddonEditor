# Armageddon Campaign Editor

A Windows editor for single-player campaign saves from **Warhammer 40,000 Armageddon (Classic)** on Steam. It supports version 1.10, save format 14.

- Browse the unit catalog by faction and class. Search by unit name, weapon or ID.
- Select a unit to see its stats and weapons on the right. Press F2 for details.
- Add units to reserves with optional transports and XP.
- Revive eligible casualties recorded in the current save, retaining their identities, XP, equipment and history.
- Preview the projected core size and optionally raise the current mission limit.

The editor reads unit definitions and artwork from your local installation. It validates the edited roster and writes a new file. Existing saves cannot be overwritten.

## Build and run

Use Windows with a current .NET SDK and the .NET Framework 4.8 Developer Pack. The solution uses Windows Forms and has no third-party package dependencies.

From the repository root in PowerShell, run

```powershell
.\Build.ps1
.\artifacts\ArmageddonEditor\ArmageddonEditor.exe
```

The script builds all three projects, runs the synthetic tests and puts the application and quick start guide in `artifacts\ArmageddonEditor`. Keep the executable, configuration file and `Armageddon.Core.dll` together. You can also open `ArmageddonEditor.sln` in Visual Studio and select `ArmageddonEditor` as the startup project.

Steam libraries are detected automatically. If prompted, select `data\unittypes.whdat` from the game installation.

## Editing a campaign

Open a save, queue additions or revivals and choose **Save new copy**. Use a new filename in the game's SAVE folder and load it in the game. For immediate deployment, choose a save made before deployment ended. The restart snapshot stays unchanged, so restarting the scenario can discard your edits.

Only the first player's roster is edited. Recovery requires a supported casualty record still present in that save. Revival and limit changes have been checked on save copies but have not been confirmed in-game. Keep your original files.

See the [quick start guide](docs/QuickStart.txt) for controls, deployment and campaign limitations.

## Code layout

| Project | Responsibility |
| --- | --- |
| [Armageddon.Core](src/Armageddon.Core) | Reads game catalogs, parses campaign records, applies and validates edits, and writes new files. |
| [ArmageddonEditor](src/ArmageddonEditor) | Locates the Steam installation and runs the Windows Forms interface. View files separate layout, filtering, the queue, roster, losses and stats. |
| [Armageddon.Tests](tests/Armageddon.Tests) | Runs stand-alone tests on generated data and optional integration checks on local campaign copies. |

## Testing against your installation

The default tests generate both supported rule layouts in memory. They exercise recruitment, revival, unit numbering, mission limits, duplicate revival rejection and truncated saves. They need no game files.

For additional checks, place copies of supported campaign saves in a separate directory. Supply paths to the game installation and that directory.

```powershell
.\Build.ps1 -GameRoot 'C:\Games\Warhammer 40000 Armageddon' -SampleDirectory 'C:\CampaignSamples'
```

Integration tests use the stock game catalog, compare record bytes, verify that source files stay intact and check refusal to overwrite existing files. Each run writes new save copies under `artifacts\tests`. These files can contain personal campaign data. Keep them out of source control.
