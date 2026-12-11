# Factory Planner extractor template

Template for a [Factory Planner](https://github.com/caneva20/factory-planner) extractor: a game mod or tool that exports a game's items, machines, recipes, and icons.

## Start

1. Select **Use this template** and name the repository `factory-planner-extractor-<game>`.
2. Pick a source ID unlikely to clash with others, such as the repository name.
3. Write your output in the layout of [`example/example-extractor/`](example/example-extractor).
4. Run the export, then press **Reload** on the Sources page in Factory Planner.

Prefer a game mod over a standalone tool where the game supports mods.

## Output

Write to `<drop folder>/<source-id>/`:

| OS | Drop folder |
|---|---|
| Linux | `~/.config/FactoryPlanner/local-sources/` |
| Windows | `%APPDATA%\FactoryPlanner\local-sources\` |

- Keep one folder and one `index.json` per extractor, at a stable path.
- Include icons whenever you can read them.
- On each export, replace only the exported version and variant in `index.json`.
- Raise `revision` only when the definition's SHA-256 changes.
- Write each file to a temporary name, then rename it. Write `index.json` last.

## Contract

- [Extractors](https://github.com/caneva20/factory-planner/blob/master/docs/extractors.md): folders, layout, exports
- [Source index](https://github.com/caneva20/factory-planner/blob/master/docs/sources.md): `index.json`
- [Game definition](https://github.com/caneva20/factory-planner/blob/master/docs/game-definitions.md): items, machines, recipes, icons
- [JSON Schemas](https://github.com/caneva20/factory-planner/tree/master/docs/schemas)

## Releases

Keep [CHANGELOG.md](CHANGELOG.md) current under `Unreleased`. To release, move its entries under the new version, then run `gh release create <tag> <files> --notes "$(scripts/release-notes.sh <tag>)"`.

## AI skills

- [`create-extractor`](skills/create-extractor/SKILL.md): build a new extractor.
- [`map-game-data`](skills/map-game-data/SKILL.md): map a game's data to a definition.
