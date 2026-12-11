---
name: map-game-data
description: Use when mapping a game's items, machines, and recipes to a Factory Planner game definition.
---

# Map game data to a definition

Contract: https://github.com/caneva20/factory-planner/blob/master/docs/game-definitions.md

1. Find where the game exposes its item, machine, and recipe records.
2. Map each record:
   - Items: `id`, `name`, optional `icon`.
   - Machines: `id`, `name`, `speed`.
   - Recipes: `id`, `name`, `machineIds`, `duration`, `inputs` and `outputs` (each with `itemId` and `amount`).
3. Use localized display names, not internal keys, where available.
4. Set `rateUnit` (`second`, `minute`, or `hour`) to the unit the game's rates use. Keep `duration` in the same time base.
5. Derive IDs from the game's internal identifiers as lowercase slugs. Keep them stable across game updates and never renumber.
6. Skip records that cannot produce output, such as recipes with no outputs, and log each skip.
7. Export icons as SVG or PNG of at most 64 KiB, referenced by a path relative to the definition file. If an icon cannot be read, leave `icon` unset.
8. Set `game.id`, `game.version`, and `game.variant` as lowercase slugs. Use one variant per mod set or ruleset.
9. Write one definition per game, version, and variant. Compare it with `example/example-extractor/sample/1-0/vanilla.json`.

List data gaps in the repository README.
