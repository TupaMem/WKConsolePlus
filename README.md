# WKConsole++

A GUI spawn menu for White Knuckle, built on top of the game console.

- Press **F7** (configurable) in a run to open it.
- **Items** tab: 3D previews where a mesh can be rendered (2D sprite otherwise), grouped by category. LMB gives 1, Shift+LMB gives 5, Ctrl+LMB spawns one where you look. The game's inventory pickup sound plays when an item is added.
- **Entities** tab: enemies and other entities from the game database, grouped into Peripherals (Lambda, Zeta), Mechanisms and Other, with 3D previews. Duplicates of the Items tab are not listed. LMB spawns one where you look. Two buttons at the bottom right: delete all loaded entities (never the player, props or items in your inventory), or delete only the entities you spawned by hand.
- **Props** tab: 3D previews in two categories. Grips are the handhold props, climbing holds and ladders of the game, read from the game's asset database (not only the ones loaded in the current level); they are copied visually, so they do not climb or break. Objects are all other props. LMB spawns one where you look.
- **Perks** tab: inventory icons, grouped by category, description on hover. LMB adds, Shift+LMB adds 5, RMB removes one stack. A short chime plays when a perk is added.
- Cheats are required. The first time you open the menu with cheats off, it asks to enable them (stats saving is disabled while cheats are on).
- Languages: English, Russian (config: Language = auto/en/ru).

Config: BepInEx/config/com.wkconsoleplus.cfg
