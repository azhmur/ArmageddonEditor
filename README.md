<img src="assets/ArmageddonEditor.svg" alt="" width="72" align="right">

# Warhammer 40k Armageddon Save Game Editor

[Download the latest signed EXE](https://github.com/azhmur/ArmageddonEditor/releases/latest/download/ArmageddonEditor.exe) · [Release notes](https://github.com/azhmur/ArmageddonEditor/releases/latest)

A Windows editor for single-player campaign saves from **Warhammer 40,000 Armageddon**. The preview supports Classic v1.10 and Community v1.11 with MegaMod, both using save format 14.

**Signed release 1.4.1** includes unit browsing, recruitment, replacement, revival and manual game folder selection. The executable keeps its original filename, `ArmageddonEditor.exe`. See the [1.4.1 guide](https://github.com/azhmur/ArmageddonEditor/blob/v1.4.1/docs/QuickStart.txt) for that version.

**1.5.0 Preview 3** can be built locally for the features below. Keep your original saves. An edited Krieg campaign loaded in MegaMod with the expected prestige, turn limit, four-weapon replacement and new reserve unit.

### New in the preview

- Switch between Classic and Community with MegaMod. Load the matching save folder, factions and up to four weapons per unit.
- Change XP for deployed or reserve units for free. Preview rank bonuses and their effect on damage.
- Edit current, remaining or final turns and adjust the first player's prestige.
- Preview prestige charges and compare attack damage against two independently selectable Ork targets.
- Transfer rosters using JSON files or the clipboard, with a preview of replacements and new recruits.

### Available in both versions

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

Steam libraries are detected automatically. For other installations, use **Game folder…** to browse or paste the directory containing `data\unittypes.whdat`. The editor remembers the selection under `%LOCALAPPDATA%\ArmageddonEditor`. **Detect Steam** restores automatic detection.

### Community v1.11 with MegaMod

Choose **Game folder → Find MegaMod → Use folder**, or select the modded installation manually. The editor recognizes the MegaMod notes file or `data/availkrieg1.whdat`. It lists saves from `Documents\My Games\Warhammer 40,000 Armageddon Community\SAVE` and checks the save version before loading. Open the new copy with that installation's own `ArmageddonGame.exe`. The title bar identifies the active edition.

The catalog reads all four weapon slots and retains repeated weapons. When definitions repeat, the first usable row for each ID wins. Entries with invalid factions or zero HP are skipped. The tested MegaMod catalog contains 1,201 usable types, including 251 with four weapons. Damage estimates use catalog HP and omit difficulty bonuses and mod-specific combat effects. The game shows base stats on its unit card. The editor estimates the additional effect of XP.

## Deterministic builds and symbols

Both Debug and Release embed a portable PDB and the compiled C# sources in the EXE. Anyone receiving the executable can read the source. The compiler maps the checkout directory to **/_/**. Compare hashes using the same SDK, targeting pack, configuration and source bytes.

## Signing releases

Release signing is separate from the ordinary build. The maintainer runs tools/SignRelease.ps1 after the Release tests, supplying the public certificate file, hardware provider and key container. The script uses SignTool to add the project URL with /du, applies a SHA-256 timestamp and checks the resulting signature. The provider prompts for the PIN locally. Rebuilding replaces the signed copy with an unsigned build.

## Editing a campaign

Open a save, queue additions or revivals and choose **Save new copy**. Use a new filename in the game's SAVE folder and load it in the game. For immediate deployment, choose a save made before deployment ended. The restart snapshot stays unchanged, so restarting the scenario can discard your edits.

Use **Roster → Replace unit…** to preview a new type and queue a change. Remaining health scales proportionally. The editor retains compatible transports and warns before removing an incompatible one. Mounted units require a compatible replacement until dismounted.

Only the first player's roster is edited. Recovery requires a supported casualty record still present in that save. Revival and core limit changes have been checked on copies and remain unverified in-game. Keep your original files.

See the [quick start guide](docs/QuickStart.txt) for controls, deployment and campaign limitations.

## Preview features

### Experience

Choose **Roster → Edit XP** for a deployed or reserve unit. Enter a value up to the mission limit and review the card. **Queue XP** stages a free change. To undo it, reopen that unit, choose **Restore saved XP**, then **Undo XP edit**. Changing XP preserves the unit's position, equipment, damage and history. If you also replace it, only the replacement is charged. Use **Save new copy** to write the changes.

Use **XP each** on the main screen to preview the catalog and set recruit XP. Each full 100 XP earns a rank, up to 10. The installed game's `data/exp.whdat` supplies the bonuses. Stock ranks add 5 percentage points to melee and ranged accuracy and 1 each to initiative, attack and defense. The card shows effective values with increases in parentheses and caps accuracy at 100%. The estimate applies the attack bonus to weapon strength. This is a modeling assumption.

### Turns and prestige

**Turns + prestige** allows mission edits without a roster change. Remaining turns include the current turn. Changing the remaining count adjusts the final turn. Changing the current counter can skip or repeat scenario events. Scripted objectives may still end a mission early.

The first player's new balance is the entered prestige minus all pending charges. Recruits, replacements and revivals cost the full resulting unit price plus newly acquired or restored transports, with no trade-in refund. Retained transports are free. This pricing rule belongs to the editor. A shortfall blocks saving. Disabling charges requires confirmation and expires on Clear or load.

### JSON roster

**Roster → Roster JSON** opens the saved lineup for export, paste, editing or file import. Use **Preview changes** before queueing. For example,

~~~json
[
  {"unit":622, "transport":687},
  {"unit":"Reaver Battle Titan", "xp":100}
]
~~~

The unit and transport accept IDs or unambiguous catalog names. The optional name is descriptive. Omit transport to remove it. Existing units keep their XP and history. The XP field applies to recruits. Core rows replace deployed core slots first and reserve slots next. Additional core rows enter reserves. Auxiliary rows use a separate order and require explicit opt-in. Missing rows leave units intact. The preview uses the original save. Applying a new plan prompts before replacing any pending roster changes.

### Attack estimates

Use **L target** to choose Ork infantry and **H target** to choose an armored opponent. The defaults are Gretchin (9 defense) and a Skullhamma Battlefortress (90 defense). Other armored targets range from a Kill Krusha (70) to a Gargant (130). Switching either target updates the catalog, unit card and detail views without editing the save.

For example, a standard lascannon has strength 65 and ignores 20% of defense. The Skullhamma's effective defense is 72, giving a hit a 43% chance to damage it. A Gargant's effective defense is 104, reducing that chance to 11%. At zero XP and one hex, Mordian Anti-Tank scores nine expected hits, averaging 3.87 HP against the Skullhamma and 0.99 against the Gargant.

Each estimate uses one full-strength attack at the most effective legal range for that target, including the melee round for assault units. Estimates combine model count, shots, accuracy, range loss, armor piercing and defense. The model tracks remaining HP after each shot so damage cannot spill over to another model or exceed the target's health. A dash signals missing data.

The calculation follows the community [Guide to Game Mechanics](https://steamcommunity.com/app/312370/discussions/0/1458455461491282867/). It uses the attacker's previewed XP, an unranked target, neutral morale and open ground. It omits cover, retaliation, initiative order, special effects and scripted modifiers. Actual battle results vary.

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

Use a matching directory of save copies for each installation. Integration tests exercise the Classic or MegaMod catalog, compare record bytes, verify that source files stay intact and check refusal to overwrite existing files. They check XP and history for replacements and revivals. The test runner also exercises the Windows Forms catalog and dialogs using a sample save. Each run writes new save copies under `artifacts\tests`. These files can contain personal campaign data. Keep them out of source control.
