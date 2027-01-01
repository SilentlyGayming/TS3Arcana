# Arcana - An Occult Overhaul

Arcana is a script mod for The Sims 3 that overhauls Witches, Genies, and Fairies through expanded magical progression, unique perks and specializations, new abilities, spell research, and enchanting. The mod introduces a redesigned Supernatural Journal and a functional Grandiose Grimoire.

## Build Requirements

* Windows
* [Python](https://www.python.org/downloads/) 3.9 or newer
* .NET Framework 4.x C# compiler or [.NET SDK](https://dotnet.microsoft.com/download)
* A local installation of The Sims 3

## User Requirements

* The Sims 3
* The Sims 3: Supernatural
* The Sims 3: Showtime

Additional expansion-specific features require their respective expansion packs.

## Building

Run from the repository root:

```bat
build.bat
```

The build automatically locates The Sims 3, extracts the required game assemblies, compiles the C# source, and packages the mod.

If the game installation is not detected, specify its location manually:

```bat
build.bat --game-dir "C:\Path\To\The Sims 3"
```

Output: `build/output/Arcana - An Occult Overhaul.package`.

## Installation

Place the generated `.package` file in:

`Documents/Electronic Arts/The Sims 3/Mods/Packages`

## Finding UI artwork

Start in `assets/UI/Icons` and choose the surface where the icon appears.

| Folder | Contents |
| --- | --- |
| `Moodlets/Enchantments` | Enchanted effects and both Tragic Clown images |
| `Moodlets/Occults` | Fairy, Genie and Witch fizzle icons |
| `Moodlets/Potions` | Love Potion artwork used by Irresistible |
| `Perks/{Fairy,Genie,Witch}` | Perk tree artwork by occult |
| `HUD`, `Menus`, `Skills`, `LifeStates` | Matching artwork for all three occults together |
| `Grimoire` | Category icons |

The Fairy needs overlay and its layout stay together in `assets/UI/Needs`.
The build reads the artwork through `Arcana - UI.py` and `Arcana - Resources.py`.
Keep filenames stable when replacing art. New moodlets require a matching resource registration.
EnchantedBane has no dedicated PNG in the supplied project and retains its existing fallback.

## Mystic Matchmaker

In `src/Mystic`, use the collapsible regions to navigate the two C# files.

- `ARCMysticService.cs` covers settings, identity, outfit, phone, dispatch, visit states and social restrictions.
- `ARCMysticShop.cs` covers transactions, stock, placement and the Love Potion.

The two XML resources retain their original names and tuning bindings.
