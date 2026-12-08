# Changelog for Beyond Storage 3

## Work In Progress

__🚧 WIP v3.5.2__
- ♻ Fixed: Resolved `Log.Error` overload dynamically in `ModLogger` so a single build works across v3.4, v3.5.0 server (`Log.Error(string, string, SdtdErrorCodes?)`), and v3.5.0 client (`Log.Error(string)`) without `MissingMethodException` (falling back to `Log.Warning` once-warned if no compatible overload is found), and deduplicated `HarmonyLogBridge`'s overload check onto `ModLogger.HasLegacyErrorOverload`.
- TODO: check if Useables processing could be avoided if showUseables is false
- !! Available on Discord first !! Website releases later.
- 🤐 Preview channel members already have all these features, which you can also get access to if you like this update message...


## History

__🚀 Released v3.5.1__
- ♻ Fixed: Compatibility with game V3.5.0 - the Harmony wrapper shipped with the game still calls the removed `Log.Error(string)` overload, so any Harmony error aborted mod startup and hid the real cause. The mod now forwards Harmony log messages itself.
- ✨ Changed: Harmony patch classes are applied individually, so a single patch that no longer matches the game no longer disables the whole mod
- ✨ Changed: The new includeAlliedStorage now defaults to true for improved backwards compatibility
- ♻ Fixed: Vehicle bag updates after pushing to it might not update in multi-player games (regression since mod v3.3.2)

__🚀 Released v3.4.2__
- ✅ Added: includeAlliedStorage config setting to include or exclude allied owned storage into the storage network. Contributed by RobotsNeverDie aka RBND.
- ✨ Changed: Performance optimisation when using range > 0. Contributed by RobotsNeverDie aka RBND.
- ✨ Changed: Performance optimisation when enumerating stored items, especially helpful in multiplayer. Contributed by RobotsNeverDie aka RBND.
- ✨ Changed: Slight performance optimisation for Useables window. Contributed by RobotsNeverDie aka RBND.

__🚀 Released v3.4.0__
- ♻ Fixed: Smart push / pull loadout buttons no longer missing from the Backpack and Loot windows with game V3.4
- !! Available on Discord first !! Website releases later.

__🚀 Released v3.3.2__
- ♻ Fixed: Useables window no longer removes food/drink/medical items from storage without applying their effect (eating, drinking and healing work again)
- ♻ Fixed: Item action list and Stats vs Description info now displays correctly when selected items in Useables window

__🚀 Released v3.3.1__
- ♻ Fixed: Smart push from Vehicles on a dedicated server no longer causes pushed items to reappear in the vehicle inventory minutes to hours later
- ♻ Fixed: Same item-reappearance bug applied to smart push to and pull from Drones on a dedicated server
- ✨ Changed: Dropped redundant per-target vehicle and drone bag sync packets, so less network traffic now
- ✨ Changed: Updated GearsAPI support to the new Gears v2 XML format for the Gears v3.3 library/mod
- ✅ Added: Debug-only diagnostic logging for the new vehicle and drone bag broadcast packets

__🚀 Released v3.3.0__
- ✨ Update mod to work with game V3.3.0_b13/b14 EXP

__🚀 Released v3.2.6__
- ♻ Fixed: Editing the craft count from backpack no longer triggers Useables using an item for keys 1-6

__🚀 Released v3.2.5__
- ♻ Fixed: Useables window no longer appears when turning in quests
- ♻ Fixed: Useables window no longer appears on Combine Station screen
- ♻ Fixed: Multiplayer games sometimes uses the default max stack size instead of the server sandbox stack size multiplier size
- ✨ Changed: Disabling a container/block will now remove it from the inventory network, so Pull/Pull/Consume/Use will not see it
- ✨ Changed: Split documentation into QUICK_START.md (intro, mod page front matter) and README.md (full documentation)
- ✨ Changed: Ship modconfig.defaults.json (and no modconfig.json) so user custom settings aren't clobbered when installing a new version

__🚀 Released v3.2.4 (Discord only)__
- ✨ Changed: Disabling a container/block will now remove it from the inventory network, so Pull/Pull/Consume/Use will not see it
- ♻ Fixed: Multiplayer games sometimes uses the default max stack size instead of the server sandbox stack size multiplier size

__🚀 Released v3.2.3 (Discord only)__
- ♻ Fixed: Useables window no longer appears on Combine Station screen
- ✨ Changed: Ship modconfig.defaults.json (and no modconfig.json) so user custom settings aren't clobbered when installing a new version
- ✨ Changed: Split documentation into QUICK_START.md (intro, mod page front matter) and README.md (full documentation)

__🚀 Released v3.2.2 (Discord only)__
- ♻ Fixed: Useables window no longer appears when turning in quests
- ✨ Changed: updated documentation with some better formatting and clearer information

__🚀 Released v3.2.1__
- ✅ Added Useables window on the Inventory screen with contextual, needs-based medical and food items
- ✅ Add ShowUseables config setting
- ✅ Added more descriptive messages for smart push and smart pull depending on what actually happened
- ♻ Fixed: The default property name in the config for incuding vehicles in the network was misspelled, thereby defaulting to true unless changed via Gears or manually fixed
- ♻ Fixed: Do not use land claim blocks as Shift Push targets for storage
- ♻ Fixed: Config logged at game start was not localised
- ✨ Changed: renamed config.json to modconfig.json

__🚀 Released v3.1.7__
- ✅ Added Shift+Push information to the relevant button tooltips
- ✅ Improve smart push notification message content
- ✅ Allow push from any loot window
- ♻ Fixed that eligible storages was sorted by type then closest, instead of just closest
- ♻ Fixed that pushing to allies' vehicles didn't work
- ♻ Fixed that Shift Push to empty vehicles didn't work

__🚀 Released v3.1.4__
- ✅ Added GEARS support for all mod settings
- ✅ Allow smart push to vehicles of allied players as well as your own, On by default
- ✅ Added new config setting `allowPushToAlliedVehicles` to control this behaviour, default is On
- ✅ Added Shift Push to bulk transfer any leftover items after normal push to nearby storages, whether they already have other items of that type or not
- 🚼 Renamed the consumeXXX config settings to includeXXXInNetwork, as that is what they really do. Localisation, source code and documentation need to be updated too.

__🚀 Released v3.1.3__
- ✅ Use the localised name for Backpack rather than player name for messages about smart sorting functions
- ✅ Do not allow quest items to be moved during smart sorting operations (for future features)
- ✅ Improve messages about source and target storages for smart sorting
- ♻ Move Creative only mode button Clear inventory so it doesn't clash with Smart buttons

__🚀 Released v3.1.2 [Discord Secret Club exclusive]__
- 🪲 Don't bulk move quest items such as the White River Supplies during Smart Push to overflow storages (move to overflow hidden feature)
- ✅ Use the localised name for Backpack rather than player name for messages about smart sorting functions
- 🙋 Any bugs to report?
 
__🚀 Released v3.1.1__
- ❌ Remove the concept of On Mission. It was an attempt to auto-detect if vehicles should be pushed to, but it didn't work out there in the wild.
- ✅ Everything will now Smart Push to the **Load Out slots (locked slots)** of Vehicle and Drones first, and after that fill the surrounding storages
- ✅ When all your storages are filled up, then the remaining items are pushed to Vehicles and Drones that already have items of that type
- ✅ Support the stack size multiplier in Sandbox Options (game V3.1.0 feature)
- ✅ Update README with how multiplayer works, and update the documentation in general with the current mod features and behaviour
- ✅ Enable using items produced in community workstations, aka the working ones found in the wild
- ♻ Fixed Item Type counting in transfer smart report only counted the total items, not the different item types as well
- ♻ Remove Smart Pull button that accidentally showed up on Dropped Loot containers
- ♻ Implemented Smart Push button on Dropped Loot containers
- ❌ Remove **serverSyncConfig** config option. There is no reason to ever set it to False.
- ♻ Small bug fixes that no-one even noticed :)

## Templates and Snippets section

📢 This mod version will only support game V3.1.0/3.2.0 and later
📍 See the pinned message to find release sites for this update.

📍 See the pinned message in [![#beyond-storage3](https://img.shields.io/badge/%23beyond--storage3-4c5fd7)](https://discord.gg/hAF5T4P9pE) on [![Discord](https://img.shields.io/badge/%23Discord-f46f30)](https://discord.gg/hAF5T4P9pE) to find release sites for this update.


- 📜 TODO: 
- 📜 TODO: 
- 📜 TODO: Fix iterating through same sources. There must be a pruning condition.
- 📜 TODO: Shift Push from vehicles/drones: should just exclude other vehicles/drones

```text
For V3.3.x: Fixed Useables window not applying actions regression bug. Read CHANGELOG.md for more.

Minor updates released on Discord. Go to #beyond-storage3 on Discord for support. First read the Docs/README.md file.
```

```text
You can also get this version from any of the release sites in the pinned message of this channel.
```


```text
__🔬 Experimental v__
__🚧 WIP v__
__🚀 Released v__

- ✅ Added: 
- ✨ Changed:
- ♻ Fixed: 
- ❌ Removed: 
- 👉🏼 WIP: 
- 📜 TODO: 
- 💭 Considering: 

- 🤐 Secret feature which you can get access to if you like this update...

- 🙋 Any bugs to report?
```

*** PACKAGED aka MOD CHANGELOG.md EOF ***