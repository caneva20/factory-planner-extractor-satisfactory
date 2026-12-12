# Factory Planner Extractor for Satisfactory

Exports Satisfactory's items, recipes, machines, power and icons as a [Factory Planner](https://github.com/caneva20/FactoryPlanner) game definition. It reads your own installed game, so no game data is redistributed.

## Run

Requires the .NET 10 SDK and a Steam install of Satisfactory on Windows or Linux.

```
dotnet run --project src/SatisfactoryExtractor
```

The tool finds the install through Steam. Options:

| Option | Meaning |
|---|---|
| `--game <path>` | Satisfactory install folder |
| `--out <path>` | Output folder. Default: `%APPDATA%\FactoryPlanner\local-sources` on Windows, `$XDG_CONFIG_HOME/FactoryPlanner/local-sources` on Linux |
| `--variant <name>` | Variant name. Default: `Vanilla` |
| `--force` | Export again even if the game and tool are unchanged |

Factory Planner loads the result from its local sources folder. The first run downloads Oodle, which the game's paks need, into `~/.local/share/factory-planner-extractor-satisfactory` (`%LOCALAPPDATA%` on Windows).

## What it exports

- Items, including fluids in cubic metres, and recipes for every factory machine.
- Miners, oil and water extractors and resource well extractors, with one recipe per node purity.
- Generators as recipes: fuel burning with supplemental water and byproducts, and geothermal per purity.
- Machine power with the clock exponent, Power Shard clocking up to 250%, and Somersloop slots.
- Icons from the game's paks.

## Known gaps

- Machines with variable power draw (Particle Accelerator, Converter, Quantum Encoder) export at their maximum.
- The Resource Well Pressurizer's 150 MW is not modeled.
- Geothermal exports its average output per purity.
- Belt and pipe throughput, sink points and mod content are not exported.

## Layout

- `src/SatisfactoryExtractor/Game`: install lookup, `Docs/en-US.json` reader, icon reader and the `FactoryGame.usmap` reader.
- `src/SatisfactoryExtractor/Core`: definition builder, validator and drop folder writer.

## AI skills
- [`create-extractor`](skills/create-extractor/SKILL.md): build a new extractor.
- [`map-game-data`](skills/map-game-data/SKILL.md): map game data onto the definition.
