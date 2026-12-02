# WKConsole++

A GUI spawn menu for White Knuckle, built on top of the game console.

- Press **F7** (configurable) in a run to open it.
- **Items** tab: 3D previews where a mesh can be rendered (2D sprite otherwise), grouped by category. LMB gives 1, Shift+LMB gives 5, Ctrl+LMB spawns one where you look. Items marked EXP use an experimental spawn that is not tested in game; every such spawn is logged. The game's inventory pickup sound plays when an item is added.
- **Perks** tab: inventory icons, grouped by category, description on hover. LMB adds, Shift+LMB adds 5, RMB removes one stack. A short chime plays when a perk is added.
- Cheats are required. The first time you open the menu with cheats off, it asks to enable them (stats saving is disabled while cheats are on).
- Languages: English, Russian (config: Language = auto/en/ru).

Config: BepInEx/config/com.wkconsoleplus.cfg
