# Beyond Storage 3 - Everything Is Your Inventory
I would appreciate it if you could [support me on Ko-fi](https://ko-fi.com/gazorper), as **hundreds of hours** go into making a mod like this, keeping it up to date with newer game versions, not to mention supporting it.

[![Support me on Ko-fi](https://raw.githubusercontent.com/superguru/superguru/refs/heads/master/images/superguru-kofi-orange.png)](https://ko-fi.com/gazorper)

Please go to [![#beyond-storage3](https://img.shields.io/badge/%23beyond--storage3-4c5fd7)](https://discord.gg/hAF5T4P9pE) on [![Discord](https://img.shields.io/badge/%23Discord-f46f30)](https://discord.gg/q4uajGgpr) for mod support.

Also see [Docs\README.md](https://github.com/superguru/7d2d_mod_BeyondStorage3/blob/master/BeyondStorage/ModPackage/Docs/README.md) in the mod package for the full documentation.

You should also look at the Media Gallery on the mod distribution site where you downloaded this mod from.

-----------------------------------------
If you can do it using items in your inventory, you can now also do it by PULLING from items in nearby storage crates, vehicles, drones, workstations, collectors, etc.

In addition, you can easily PUSH from any of those sources to nearby crates, for excellent inventory management. 

This version is for 7 Days to Die v3, which is why the mod is called 'Beyond Storage 3'.

```text
You can look in the Old Files section on Nexus Mods for previous versions of the mod
that supported various editions of 7 Days to Die v2.

Additionally, check the History section below for versions that work on v1 of the game.
```

## Installation

Use a Mod Manager to install the mod, or unzip the contents of this mod into your 7 Days to Die Mods folder.

INSTALL THE SAME VERSION OF THE MOD ON BOTH SERVER AND CLIENT.

See the Troubleshooting section on the mod page if you have any issues.

The compiled and packaged mod is available from:
- [Nexus Mods](https://www.nexusmods.com/7daystodie/mods/7809)
- [7 Days to Die Mods](https://7daystodiemods.com/mods/beyond-storage-3)
- [The Fun Pimps](https://community.thefunpimps.com/resources/beyond-storage-3-everything-is-your-inventory.203/)

## Configuration

The mod can be configured by editing the `modconfig.json` file in the `Mods/BeyondStorage3` folder.

By default (`includeAlliedStorage` set to `false` / Off), remote crafting, repairing, reloading, and Smart Push/Pull only work with storage crates, vehicles, and drones that you own, even if another player's crate is unlocked or shares a PIN. You can still open unlocked or PIN-shared containers in person like normal. Set `includeAlliedStorage` to `true` (or On in Gears) if you want shared remote access with allies and party members.

Please refer to the mod [README.md](https://github.com/superguru/7d2d_mod_BeyondStorage3/blob/master/BeyondStorage/ModPackage/Docs/README.md) file for details of the configuration options.

## License

This mod is licensed under the [Apache-2.0 License](https://www.apache.org/licenses/LICENSE-2.0.html). See [LICENSE.txt](https://github.com/superguru/7d2d_mod_BeyondStorage3/blob/master/LICENSE.txt) for details.

## ⌛History

[url=https://www.snowbeegaming.com/undead-legacy]Undead Legacy[/url] by Subquake was almost certainly the first mod to introduce the "remote broadcasting" of items for crafting, as if you had a gigantic inventory that included your storage crates.

[url=https://www.nexusmods.com/7daystodie/mods/2196?file_id=28586]CraftFromContainers[/url] by aedenthorn implemented this for later versions of the game, as Undead Legacy was not available for post A21 at the time. The source code is at https://github.com/aedenthorn/7D2DMods.

[url=https://www.nexusmods.com/7daystodie/mods/5087]1.0 Beyond Storage[/url] was refactored and updated for 7 Days to Die v1 by unv-annihilator and extended this idea, based on the code from aedenthorn. This brought the addition of vehicles to pull items from. The code quality and stability of this mod high. See [url=https://github.com/unv-annihilator/7D2D_Mods/tree/main]https://github.com/unv-annihilator/7D2D_Mods/tree/main[/url] for that fork.

[url=https://www.nexusmods.com/7daystodie/mods/7809]Beyond Storage 3[/url] added pulling from all conceivable sources, like drones, workstation outputs, dew collectors. Also added all inventory operations like paying for items at a trader, painting, lock picking. The mod also fixes many notification bugs from the original game, and all operations are seamless. Pushing items from any place you can pull from, in order to auto-sort items, was also added.

## Credits
- [Undead Legacy](https://www.snowbeegaming.com/undead-legacy) by Subquake for inspiring us all
- [aedenthorn](https://github.com/aedenthorn) for the original mod
- [unv-annihilator](https://github.com/unv-annihilator) for the 7 Days to Die v1 fork
- [superguru](https://github.com/superguru) for the 7 Days to Die v2 refactor
- [gazorper](https://next.nexusmods.com/profile/gazorper/mods) for the Beyond Storage 3 mod
- For v2.5.x mod series: Compatibility code copied (with permission) from Jakmeister999's Enhanced HUD (V2.3) mod
- The 7 Days to Die community for their support and contributions

## Contributors
- [RobotsNeverDie](https://github.com/RBND/) for the includeAlliedStorage config setting and supporting code, as well as performance optimisations for multi-player

*** GITHUB REPO PAGE aka SOLUTION `README.md` EOF ***