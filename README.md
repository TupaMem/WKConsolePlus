# WKConsole++

A GUI spawn menu for White Knuckle, built on top of the game console.

- Press **F7** (configurable) in a run to open it.
- **Items** tab: 3D previews where a mesh can be rendered (2D sprite otherwise), grouped by category. LMB gives 1, Shift+LMB gives 5, Ctrl+LMB spawns one where you look. The game's inventory pickup sound plays when an item is added.
- **Entities** tab: the game's entities with 3D previews, grouped as Props, Enemies, Items and Other. LMB spawns one where you look. The EXP category lists the entities the game's spawn command does not know; they are spawned by our own code and marked EXP. Not tested in game.
- **Perks** tab: inventory icons, grouped by category, description on hover. LMB adds, Shift+LMB adds 5, RMB removes one stack. A short chime plays when a perk is added.
- Cheats are required. The first time you open the menu with cheats off, it asks to enable them (stats saving is disabled while cheats are on).
- Languages: English, Russian (config: Language = auto/en/ru).

Config: BepInEx/config/com.wkconsoleplus.cfg
