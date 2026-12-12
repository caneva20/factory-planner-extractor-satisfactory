using System;
using System.Collections.Generic;
using System.Linq;

namespace SatisfactoryExtractor.Core;

internal sealed record BuildResult(
    DefinitionDocument Definition,
    IReadOnlyList<SkippedRecipe> Skipped,
    IReadOnlyList<IconFile> Icons,
    int UnusedMachines
);

internal sealed record SkippedRecipe(string Identifier, string Name, string Reason);

internal sealed record BuildOptions(string GameId, string VariantId, int Revision, string RateUnit);

/// <summary>
/// Maps the game's data onto the definition contract. Fluids are items measured in cubic metres, power is one
/// electricity item in watts, and extractors, generators and fuel burning become ordinary recipes. A machine that
/// draws a variable amount is exported at its maximum.
/// </summary>
internal static class DefinitionBuilder {
    private const string PowerItemId = "electricity";
    private const string PowerUnit = "W";
    private const string MinerPrefix = "Build_MinerMk";
    private const double WattsPerMegawatt = 1_000_000;
    private const double FluidUnitsPerCubicMetre = 1000;
    private const int ClockShardSlots = 3;

    private static readonly (string Name, double Multiplier)[] Purities = [("Impure", 0.5), ("Normal", 1), ("Pure", 2)];

    public static BuildResult Build(GameData data, BuildOptions options, IconResolver icons) {
        var items = data.Items.ToDictionary(item => item.Class, StringComparer.Ordinal);
        var buildings = data.Buildings.ToDictionary(building => building.Class, StringComparer.Ordinal);
        var skipped = new List<SkippedRecipe>();
        var drafts = new List<RecipeDraft>();

        drafts.AddRange(CraftingRecipes(data, items, buildings, skipped));
        drafts.AddRange(ExtractionRecipes(data, items));
        drafts.AddRange(GeneratorRecipes(data, items, skipped));

        var usedBuildings = drafts.SelectMany(draft => draft.Machines).ToHashSet(StringComparer.Ordinal);
        var machines = data.Buildings.Where(building => usedBuildings.Contains(building.Class)).ToArray();
        var clocked = machines.Any(machine => machine.CanClock);
        var sloops = machines.Any(machine => machine.SomersloopSlots > 0);

        var usedItems = drafts
            .SelectMany(draft => draft.Inputs.Concat(draft.Outputs))
            .Select(stack => stack.Class)
            .Where(itemClass => itemClass != PowerItemId)
            .Concat(clocked ? [data.PowerShard.Class] : [])
            .Distinct()
            .OrderBy(itemClass => itemClass, StringComparer.Ordinal)
            .ToArray();

        var itemIds = Slugs(usedItems, itemClass => items[itemClass].Name, itemClass => itemClass);
        var machineIds = Slugs(machines.Select(machine => machine.Class), machineClass => buildings[machineClass].Name, machineClass => machineClass);
        var recipeIds = Slugs(drafts.Select(draft => draft.Class), recipeClass => recipeClass, recipeClass => recipeClass);

        var itemDefinitions = usedItems.ToDictionary(
            itemClass => itemClass,
            itemClass => new ItemDefinition(itemIds[itemClass], items[itemClass].Name, icons.ForItem(itemIds[itemClass], items[itemClass].Icon)),
            StringComparer.Ordinal
        );
        var machineDefinitions = machines.ToDictionary(
            machine => machine.Class,
            machine => Machine(machine, machineIds[machine.Class], icons, data, clocked ? itemIds[data.PowerShard.Class] : null),
            StringComparer.Ordinal
        );

        var definition = new DefinitionDocument(
            1,
            options.Revision,
            new GameReference(options.GameId, data.Version, options.VariantId),
            options.RateUnit,
            itemDefinitions.Values
                .Concat([new ItemDefinition(PowerItemId, "Electricity", null, PowerUnit)])
                .OrderBy(item => item.Id, StringComparer.Ordinal)
                .ToArray(),
            sloops && items.TryGetValue(data.Somersloop.Class, out var sloop)
                ? [new ModuleDefinition("somersloop", sloop.Name, icons.ForItem("somersloop", sloop.Icon), data.Somersloop.ExtraProductivity)]
                : [],
            machineDefinitions.Values
                .OrderBy(machine => machine.Id, StringComparer.Ordinal)
                .ToArray(),
            drafts
                .Select(draft => new RecipeDefinition(
                    recipeIds[draft.Class],
                    draft.Name,
                    RecipeIcon(draft, itemDefinitions, machineDefinitions),
                    [],
                    draft.Machines.Select(machineClass => machineIds[machineClass]).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                    draft.Duration,
                    draft.Inputs.Select(stack => Stack(stack, itemIds)).ToArray(),
                    draft.Outputs.Select(stack => Stack(stack, itemIds)).ToArray(),
                    draft.PowerRate
                ))
                .OrderBy(recipe => recipe.Id, StringComparer.Ordinal)
                .ToArray()
        );

        return new BuildResult(definition, skipped, icons.Files, data.Buildings.Count - machines.Length);
    }

    /// <summary>A recipe shows its first product's icon, then its first input's, then its machine's.</summary>
    private static string? RecipeIcon(
        RecipeDraft draft,
        IReadOnlyDictionary<string, ItemDefinition> items,
        IReadOnlyDictionary<string, MachineDefinition> machines
    ) =>
        draft.Outputs.Concat(draft.Inputs)
            .Where(stack => stack.Class != PowerItemId)
            .Select(stack => items[stack.Class].Icon)
            .FirstOrDefault(icon => icon is not null)
        ?? machines[draft.Machines[0]].Icon;

    private static MachineDefinition Machine(BuildingInfo machine, string id, IconResolver icons, GameData data, string? shardItemId) {
        var draw = machine.MaxPowerConsumption * WattsPerMegawatt;
        var speed = machine.Extractor is { } extractor ? 1 / extractor.CycleTime : machine.Speed;

        return new MachineDefinition(
            id,
            machine.Name,
            icons.ForMachine(id, machine.Icon),
            Round(speed),
            new Dictionary<string, double>(),
            draw > 0
                ? new MachinePower(PowerItemId, Round(draw), Round(machine.ClockExponent), machine.SomersloopSlots > 0 ? Round(machine.ProductivityExponent) : 0)
                : null,
            machine.CanClock && shardItemId is not null
                ? new MachineClock(machine.MinClock, 1 + ClockShardSlots * data.PowerShard.ExtraPotential, shardItemId, data.PowerShard.ExtraPotential)
                : null,
            machine.SomersloopSlots > 0 ? new MachineModuleSlots(machine.SomersloopSlots, Round(1.0 / machine.SomersloopSlots)) : null
        );
    }

    private static StackDefinition Stack(StackDraft stack, IReadOnlyDictionary<string, string> itemIds) =>
        new(stack.Class == PowerItemId ? PowerItemId : itemIds[stack.Class], Round(stack.Amount));

    private static IEnumerable<RecipeDraft> CraftingRecipes(
        GameData data,
        IReadOnlyDictionary<string, ItemInfo> items,
        IReadOnlyDictionary<string, BuildingInfo> buildings,
        List<SkippedRecipe> skipped
    ) {
        foreach (var recipe in data.Recipes.OrderBy(recipe => recipe.Class, StringComparer.Ordinal)) {
            var machines = recipe.ProducedIn.Where(machine => buildings.TryGetValue(machine, out var building) && building.Kind == BuildingKind.Manufacturer).ToArray();

            if (machines.Length == 0) {
                continue;
            }

            var all = recipe.Ingredients.Concat(recipe.Products).ToArray();

            if (recipe.Products.Count == 0 || recipe.Duration <= 0 || all.Any(stack => !items.ContainsKey(stack.ItemClass))) {
                skipped.Add(new SkippedRecipe(recipe.Class, recipe.Name, recipe.Duration <= 0 ? "no crafting time" : "no output or unknown item"));
                continue;
            }

            var variable = machines.Any(machine => buildings[machine].MaxPowerConsumption != buildings[machine].PowerConsumption)
                ? recipe.VariablePowerConstant + recipe.VariablePowerFactor
                : 0;

            yield return new RecipeDraft(
                recipe.Class,
                recipe.Name,
                machines,
                Round(recipe.Duration),
                Merge(recipe.Ingredients, items),
                Merge(recipe.Products, items),
                variable > 0 ? Round(variable * WattsPerMegawatt) : null
            );
        }
    }

    private static IEnumerable<RecipeDraft> ExtractionRecipes(GameData data, IReadOnlyDictionary<string, ItemInfo> items) {
        var extractors = data.Buildings.Where(building => building.Extractor is not null).ToArray();
        var groups = extractors.GroupBy(building => building.Class.StartsWith(MinerPrefix, StringComparison.Ordinal) ? "miner" : building.Class).ToArray();
        var resources = data.Items.Where(item => item.IsResource).ToArray();

        foreach (var resource in resources.OrderBy(resource => resource.Class, StringComparer.Ordinal)) {
            var reaching = groups
                .Where(group => Reaches(group.First().Extractor!, resource))
                .ToArray();

            foreach (var group in reaching) {
                var first = group.First();
                var extractor = first.Extractor!;
                var perCycle = extractor.ItemsPerCycle / (resource.IsFluid ? FluidUnitsPerCubicMetre : 1);
                var where = group.Key == "miner" || reaching.Length == 1 ? "" : first.Name;
                var machines = group.Select(building => building.Class).ToArray();
                var hasPurity = first.Class != "Build_WaterPump_C";

                foreach (var (purity, multiplier) in hasPurity ? Purities : [("", 1.0)]) {
                    var qualifiers = string.Join(", ", new[] { purity, where }.Where(text => text.Length > 0));

                    yield return new RecipeDraft(
                        $"Extract_{Clean(resource.Class)}_{Clean(group.Key)}_{purity}",
                        qualifiers.Length == 0 ? resource.Name : $"{resource.Name} ({qualifiers})",
                        machines,
                        1,
                        [],
                        [new StackDraft(resource.Class, perCycle * multiplier)],
                        null
                    );
                }
            }
        }

        static bool Reaches(ExtractionInfo extractor, ItemInfo resource) =>
            extractor.AllowedResources.Count == 0 ? !resource.IsFluid : extractor.AllowedResources.Contains(resource.Class);
    }

    private static IEnumerable<RecipeDraft> GeneratorRecipes(GameData data, IReadOnlyDictionary<string, ItemInfo> items, List<SkippedRecipe> skipped) {
        foreach (var building in data.Buildings.Where(building => building.Generator is not null)) {
            var generator = building.Generator!;

            if (generator.Fuels.Count == 0 && generator.VariablePowerFactor > 0) {
                foreach (var (purity, multiplier) in Purities) {
                    yield return new RecipeDraft(
                        $"Generate_{Clean(building.Class)}_{purity}",
                        $"{building.Name} ({purity})",
                        [building.Class],
                        1,
                        [],
                        [new StackDraft(PowerItemId, generator.VariablePowerFactor * multiplier * WattsPerMegawatt)],
                        null
                    );
                }

                continue;
            }

            foreach (var fuel in generator.Fuels) {
                if (!items.TryGetValue(fuel.FuelClass, out var fuelItem) || generator.PowerProduction <= 0) {
                    skipped.Add(new SkippedRecipe($"Burn_{fuel.FuelClass}", fuel.FuelClass, "unknown fuel"));
                    continue;
                }

                var energy = fuelItem.EnergyValue * (fuelItem.IsFluid ? FluidUnitsPerCubicMetre : 1);

                if (energy <= 0) {
                    skipped.Add(new SkippedRecipe($"Burn_{fuel.FuelClass}", fuelItem.Name, "no energy value"));
                    continue;
                }

                var inputs = new List<StackDraft> { new(fuel.FuelClass, 1) };

                if (fuel.SupplementalClass is { } supplemental && items.TryGetValue(supplemental, out var supplementalItem) && generator.SupplementalToPowerRatio > 0) {
                    inputs.Add(new StackDraft(supplemental, energy * generator.SupplementalToPowerRatio / (supplementalItem.IsFluid ? FluidUnitsPerCubicMetre : 1)));
                }

                var outputs = new List<StackDraft> { new(PowerItemId, energy * WattsPerMegawatt) };

                if (fuel.ByproductClass is { } byproduct && items.TryGetValue(byproduct, out var byproductItem) && fuel.ByproductAmount > 0) {
                    outputs.Add(new StackDraft(byproduct, fuel.ByproductAmount / (byproductItem.IsFluid ? FluidUnitsPerCubicMetre : 1)));
                }

                yield return new RecipeDraft(
                    $"Burn_{Clean(fuel.FuelClass)}_{Clean(building.Class)}",
                    $"{fuelItem.Name} ({building.Name})",
                    [building.Class],
                    Round(energy / generator.PowerProduction),
                    inputs,
                    outputs,
                    null
                );
            }
        }
    }

    private static IReadOnlyList<StackDraft> Merge(IEnumerable<StackInfo> stacks, IReadOnlyDictionary<string, ItemInfo> items) =>
        stacks
            .GroupBy(stack => stack.ItemClass, StringComparer.Ordinal)
            .Select(group => new StackDraft(group.Key, group.Sum(stack => stack.Amount) / (items[group.Key].IsFluid ? FluidUnitsPerCubicMetre : 1)))
            .ToArray();

    /// <summary>Gives every class a slug of its display text, and adds the class when two share one.</summary>
    private static Dictionary<string, string> Slugs(IEnumerable<string> classes, Func<string, string> text, Func<string, string> fallback) {
        var ordered = classes.Distinct().OrderBy(value => value, StringComparer.Ordinal).ToArray();
        var counts = ordered.GroupBy(value => Naming.Slug(Clean(text(value)))).ToDictionary(group => group.Key, group => group.Count());

        return ordered.ToDictionary(
            value => value,
            value => {
                var slug = Naming.Slug(Clean(text(value)));
                return counts[slug] > 1 ? Naming.Slug(Clean(fallback(value))) : slug;
            },
            StringComparer.Ordinal
        );
    }

    private static string Clean(string identifier) {
        var text = identifier;

        foreach (var prefix in new[] { "Recipe_", "Desc_", "Build_" }) {
            if (text.StartsWith(prefix, StringComparison.Ordinal)) {
                text = text[prefix.Length..];
            }
        }

        return text.EndsWith("_C", StringComparison.Ordinal) ? text[..^2] : text;
    }

    private static double Round(double value) => Math.Round(value, 9);

    private sealed record StackDraft(string Class, double Amount);

    private sealed record RecipeDraft(
        string Class,
        string Name,
        IReadOnlyList<string> Machines,
        double Duration,
        IReadOnlyList<StackDraft> Inputs,
        IReadOnlyList<StackDraft> Outputs,
        double? PowerRate
    );
}
