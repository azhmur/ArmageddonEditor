<img src="assets/ArmageddonEditor.svg" alt="" width="72" align="right">

# Warhammer 40k Armageddon Save Game Editor

### Developed with ChatGPT

[Download the latest EXE](https://github.com/azhmur/ArmageddonEditor/releases/latest/download/ArmageddonEditor.exe) · [Release notes](https://github.com/azhmur/ArmageddonEditor/releases/latest) · [Quick start](docs/QuickStart.txt)

Edit single-player campaign saves from **Warhammer 40,000 Armageddon** on Windows. The editor supports Classic v1.10 and Community v1.11 with MegaMod, both using save format 14.

**Version 1.5.4 is signed with a Certum code-signing certificate.** The [release notes](https://github.com/azhmur/ArmageddonEditor/releases/tag/v1.5.4) include the SHA-256 checksum for the executable.

![MegaMod catalog filtered to Death Korps units. The selected Grenadiers have four weapons and cost 90 prestige to recruit.](docs/screenshots/catalog.png)

## Getting started

1. Download `ArmageddonEditor.exe` and run it on Windows with .NET Framework 4.8.
2. Check the edition in the title bar. If needed, choose **Game folder…** and select the installation you used to create the save.
3. Open a campaign, queue your changes and check the projected prestige and core size.
4. Choose **Save new copy** and load that file in the game. The editor validates the changes and leaves your original save intact.

## Features

- Search the catalog by unit name, weapon or ID. Browse by faction and class, inspect the unit card or press **F2** for details.
- Compare prestige costs and estimated damage against your choice of light and armored targets.
- Add recruits to reserves with optional transports and XP. Raise the mission's core limit if needed.
- Replace deployed or reserve units while keeping their position, morale, XP, kills and history.
- Revive eligible casualties with their original identity, XP, equipment and history.
- Edit XP for free and see how each rank affects unit stats and weapons.
- Adjust mission turns and prestige. Review roster costs before saving.
- Transfer rosters through JSON files or the clipboard and review replacements before applying them.

## Choosing a game folder

Steam libraries are detected automatically. For other installations, use **Game folder…** to browse or paste the directory containing `data\unittypes.whdat`. The editor remembers the selection under `%LOCALAPPDATA%\ArmageddonEditor`. **Detect Steam** restores automatic detection.

### Community v1.11 with MegaMod

Choose **Game folder → Find MegaMod → Use folder**, or select the modded installation manually. The editor recognizes the MegaMod notes file or `data/availkrieg1.whdat`. It lists saves from `Documents\My Games\Warhammer 40,000 Armageddon Community\SAVE` and checks the save version before loading. Open the new copy with that installation's own `ArmageddonGame.exe`. The title bar identifies the active edition.

The catalog reads all four weapon slots and retains repeated weapons. When definitions repeat, the first usable row for each ID wins. Entries with invalid factions or zero HP are skipped. The tested MegaMod catalog contains 1,201 usable types, including 251 with four weapons. Damage estimates use catalog HP and omit difficulty bonuses and mod-specific combat effects. The game shows base stats on its unit card. The editor estimates the additional effect of XP.

## Editing a campaign

Open a save, queue additions or revivals and choose **Save new copy**. Use a new filename in the game's SAVE folder and load it in the game. For immediate deployment, choose a save made before deployment ended. The restart snapshot stays unchanged, so restarting the scenario can discard your edits.

The roster, unit catalog and stats card share one window. Click either list to update the card. Drag either dotted divider to give long names more room. On narrow screens, switch between **Roster** and **Catalog**.

To replace a unit, select it in the roster, then choose a type from the catalog. The card shows the catalog price and preview XP. The **Replace** button under the roster shows the cost or refund. The veteran keeps its XP and history. Remaining health scales proportionally. The editor retains compatible transports and warns before removing an incompatible one. Mounted units require a compatible replacement until dismounted.

To use the same replacement again, select another compatible roster unit and click **Replace**. The catalog keeps your selection and the button shows the new cost or refund.

Casualties appear at the bottom of the roster, marked **LOST**. Use **Lost units** to jump to them. Select **Revive** for one casualty or **Revive all eligible** for the group. Use **Undo revival** to remove an individual revival from the queue.

Only the first player's roster is edited. Recovery requires a supported casualty record still present in that save. Revival and core limit changes have been checked on copies and remain unverified in-game. Keep your original files.

See the [quick start guide](docs/QuickStart.txt) for controls, deployment and campaign limitations.

### Experience

Select a deployed or reserve unit and enter XP below the roster. Review the card and choose **Queue XP** before selecting another unit. **Reset** restores the saved value. Use **Undo XP** or **Queue XP** to apply the reset. XP changes are free and preserve the unit's position, equipment, damage and history. Use **Save new copy** to write the changes.

![The XP editor shows a Macharius Vanquisher going from 654 to 800 XP, with rank 8 bonuses in green.](docs/screenshots/experience.png)

Use **XP each** on the main screen to preview the catalog and set recruit XP. Each full 100 XP earns a rank, up to 10. The installed game's `data/exp.whdat` supplies the bonuses. Stock ranks add 5 percentage points to melee and ranged accuracy and 1 each to initiative, attack and defense. The card shows effective values with increases in parentheses and caps accuracy at 100%. The estimate applies the attack bonus to weapon strength. This is a modeling assumption.

### Turns and prestige

**Turns + prestige** allows mission edits without a roster change. Remaining turns include the current turn. Changing the remaining count adjusts the final turn. Changing the current counter can skip or repeat scenario events. Scripted objectives may still end a mission early.

![Extending a mission from 44 to 46 turns and checking the 2,910 prestige left after recruiting Grenadiers.](docs/screenshots/mission.png)

Replacements use the difference between the new and saved unit prices, including for JSON imports. Swapping a 300 P unit for a 200 P unit refunds 100 P. You can use that refund for other changes in the same queue. Revising a pending swap always compares against the saved unit.

Recruits, revivals and newly acquired or restored transports cost full price. Keeping or removing a transport has no cost or refund. The final balance must fit between 0 and 2,147,483,647. Free editing disables both charges and refunds until you clear the queue or load a save.

### JSON roster

**Roster JSON** above the roster opens the saved lineup for export, paste, editing or file import. Use **Preview changes** before queueing. For example,

~~~json
[
  {"unit":622, "transport":687},
  {"unit":"Reaver Battle Titan", "xp":100}
]
~~~

The unit and transport accept IDs or unambiguous catalog names. The optional name is descriptive. Omit transport to remove it. Existing units keep their XP and history. The XP field applies to recruits. Core rows replace deployed core slots first and reserve slots next. Additional core rows enter reserves. Auxiliary rows use a separate order and require explicit opt-in. Missing rows leave units intact. The preview uses the original save. Applying a new plan prompts before replacing any pending roster changes.

### Attack estimates

Use **L target** to choose Ork infantry and **H target** to choose an armored opponent. The defaults are Slugga Boyz and a Skullhamma Battlefortress. In Classic they have 31 and 90 defense respectively. In MegaMod they have 46 and 98. Switching either target updates the catalog, unit card and detail views without editing the save.

In Classic, a standard lascannon has strength 65 and ignores 20% of defense. The Skullhamma's effective defense is 72, giving a hit a 43% chance to damage it. A Gargant's effective defense is 104, reducing that chance to 11%. At zero XP and one hex, Mordian Anti-Tank scores nine expected hits, averaging 3.87 HP against the Skullhamma and 0.99 against the Gargant.

Each estimate uses one full-strength attack at the most effective legal range for that target, including the melee round for assault units. Estimates combine model count, shots, accuracy, range loss, armor piercing and defense. The estimate assumes a fresh model of the same type takes the place of each casualty. This lets the HP estimate exceed the target squad's total HP. Excess damage from a single shot is discarded when it kills a model. On the unit card, the number in parentheses shows how much the selected XP adds to each attack estimate when space allows. Hover over the card to see the zero-XP baseline and XP contribution for both targets. A dash signals missing data.

The calculation follows the community [Guide to Game Mechanics](https://steamcommunity.com/app/312370/discussions/0/1458455461491282867/). It uses the attacker's previewed XP, an unranked target, neutral morale and open ground. It omits cover, retaliation, initiative order, special effects and scripted modifiers. Actual battle results vary.

## Build and run

The editor targets **.NET Framework 4.8** on Windows. To compile it, install a current .NET SDK and the .NET Framework 4.8 Developer Pack. The editor and save logic share one project. A separate console project tests the editor. Neither project has third-party dependencies.

From the repository root in PowerShell, run

~~~powershell
.\Build.ps1
.\artifacts\ArmageddonEditor\ArmageddonEditor.exe
~~~

The script builds and runs the tests, publishes only the editor, and checks that the tested and published EXEs are identical. Keep the EXE and configuration file together. The application uses the installed .NET Framework runtime. Both trimming and Native AOT are disabled.

To publish directly, run **dotnet publish ArmageddonEditor.csproj -c Release**. For development open ArmageddonEditor.sln or the project itself in Visual Studio.

## Deterministic builds and symbols

Both Debug and Release embed a portable PDB and the compiled C# sources in the EXE. Anyone receiving the executable can read the source. The compiler maps the checkout directory to **/_/**. Compare hashes using the same SDK, targeting pack, configuration and source bytes.

## Optional release signing

Release signing is separate from the ordinary build. The maintainer runs tools/SignRelease.ps1 after the Release tests, supplying the public certificate file, hardware provider and key container. The script uses SignTool to add the project URL with /du, applies a SHA-256 timestamp and checks the resulting signature. The provider prompts for the PIN locally. Rebuilding replaces the signed copy with an unsigned build.

## Code layout

- [Core](src/Core) reads the game catalog and saves, applies changes, validates the result and writes a new file.
- [Editor](src/Editor) contains startup, game folder selection and the Windows Forms interface.
- [Tests](tests) reference the editor through Armageddon.Tests.csproj. The test project is excluded from publishing.

## Testing against your installation

The default tests generate sample campaigns in memory. They exercise recruitment, revival, replacement, unit numbering, mission limits, duplicate revival rejection and truncated saves. They need no game files.

For additional checks, place copies of supported campaign saves in a separate directory. Supply paths to the game installation and that directory.

```powershell
.\Build.ps1 -GameRoot 'C:\Games\Warhammer 40000 Armageddon' -SampleDirectory 'C:\CampaignSamples'
```

Use a matching directory of save copies for each installation. Integration tests exercise the Classic or MegaMod catalog, compare record bytes, verify that source files stay intact and check refusal to overwrite existing files. They check XP and history for replacements and revivals. The test runner also exercises the Windows Forms catalog and dialogs using a sample save. Each run writes new save copies under `artifacts\tests`. These files can contain personal campaign data. Keep them out of source control.
