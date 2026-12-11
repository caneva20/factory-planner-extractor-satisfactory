---
name: create-extractor
description: Use when creating a new Factory Planner extractor, a game mod or tool that writes source folders, from this template.
---

# Create an extractor

Contract: https://github.com/caneva20/factory-planner/blob/master/docs/extractors.md

1. Check whether the game supports mods. Prefer a mod: it reads the game as loaded, including other mods. Otherwise write a standalone tool.
2. Choose a source ID unlikely to clash, such as the repository name.
3. Choose the output folder:
   - Default: the drop folder, `~/.config/FactoryPlanner/local-sources/` on Linux or `%APPDATA%\FactoryPlanner\local-sources\` on Windows.
   - If the mod API or a Proton prefix blocks that path, write to a game-specific folder and request an `integrations` entry in `default-source/index.json` of the Factory Planner repository.
4. Map the game's data to a definition with the `map-game-data` skill.
5. Write the export, using a temporary file plus rename for each file:
   1. The definition and icons for the exported game, version, and variant.
   2. `index.json` last. Read the existing one, replace only this entry, keep the others, and raise `revision` only when the definition's SHA-256 changed.
6. Compare the output with `example/example-extractor/`.
7. Validate `index.json` and the definition against the schemas in `docs/schemas/` of the Factory Planner repository.
8. Press Reload in Sources and confirm the source appears with a loaded timestamp.

Keep the folder and `index.json` path the same across exports. Factories record it.
