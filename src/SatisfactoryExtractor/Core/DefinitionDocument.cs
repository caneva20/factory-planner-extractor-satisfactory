using System;
using System.Collections.Generic;
using System.Linq;

namespace SatisfactoryExtractor.Core;

internal sealed record DefinitionDocument(
    int SchemaVersion,
    int Revision,
    GameReference Game,
    string RateUnit,
    IReadOnlyList<ItemDefinition> Items,
    IReadOnlyList<ModuleDefinition> Modules,
    IReadOnlyList<MachineDefinition> Machines,
    IReadOnlyList<RecipeDefinition> Recipes
);

internal sealed record GameReference(string Id, string Version, string Variant);

/// <summary>An item. A <c>Unit</c> makes it a power item.</summary>
internal sealed record ItemDefinition(string Id, string Name, string? Icon, string? Unit = null);

internal sealed record MachineDefinition(
    string Id,
    string Name,
    string? Icon,
    double Speed,
    IReadOnlyDictionary<string, double> FamilySpeeds,
    MachinePower? Power = null,
    MachineClock? Clock = null,
    MachineModuleSlots? ModuleSlots = null
);

/// <summary><c>ClockExponent</c> and <c>ProductivityExponent</c> shape how power scales with clock and productivity.</summary>
internal sealed record MachinePower(string ItemId, double Rate, double ClockExponent = 1, double ProductivityExponent = 0);

internal sealed record MachineClock(double Min, double Max, string? UnlockItemId = null, double UnlockStep = 0);

internal sealed record MachineModuleSlots(int Count, double EffectScale = 1);

/// <summary>A module a machine slot takes. <c>Productivity</c> is a fraction added to the base, so 1 is +100%.</summary>
internal sealed record ModuleDefinition(string Id, string Name, string? Icon, double Productivity);

internal sealed record RecipeDefinition(
    string Id,
    string Name,
    string? Icon,
    IReadOnlyList<string> Families,
    IReadOnlyList<string> MachineIds,
    double Duration,
    IReadOnlyList<StackDefinition> Inputs,
    IReadOnlyList<StackDefinition> Outputs,
    double? PowerRate = null
);

internal sealed record StackDefinition(string ItemId, double Amount, double Chance = 1);

internal static class DefinitionJson {
    public const string OutputChanceFeature = "outputChance";
    public const string FamilySpeedsFeature = "machineFamilySpeeds";
    public const string PowerFeature = "power";
    public const string ClockFeature = "machineClock";
    public const string ModulesFeature = "machineModules";

    public static byte[] Serialize(DefinitionDocument definition) => Json.ToBytes(WithFeatures(definition, new JsonObject {
        ["schemaVersion"] = definition.SchemaVersion,
        ["revision"] = definition.Revision,
        ["game"] = new JsonObject {
            ["id"] = definition.Game.Id,
            ["version"] = definition.Game.Version,
            ["variant"] = definition.Game.Variant
        },
        ["rateUnit"] = definition.RateUnit,
        ["items"] = definition.Items.Select(item => (object?) Named(item.Id, item.Name, item.Icon, ("kind", item.Unit is null ? null : "power"), ("unit", item.Unit))).ToList(),
        ["modules"] = definition.Modules.Count == 0 ? null : definition.Modules.Select(module => (object?) Named(module.Id, module.Name, module.Icon, ("effects", new JsonObject { ["productivity"] = module.Productivity }))).ToList(),
        ["machines"] = definition.Machines.Select(machine => (object?) Named(
            machine.Id,
            machine.Name,
            machine.Icon,
            ("speed", machine.Speed),
            ("familySpeeds", FamilySpeeds(machine)),
            ("power", Power(machine)),
            ("clock", Clock(machine)),
            ("moduleSlots", ModuleSlots(machine))
        )).ToList(),
        ["recipes"] = definition.Recipes.Select(recipe => (object?) Named(
            recipe.Id,
            recipe.Name,
            recipe.Icon,
            ("families", recipe.Families.Count == 0 ? null : recipe.Families.Cast<object?>().ToList()),
            ("machineIds", recipe.MachineIds.Cast<object?>().ToList()),
            ("duration", recipe.Duration),
            ("inputs", Stacks(recipe.Inputs)),
            ("outputs", Stacks(recipe.Outputs)),
            ("power", recipe.PowerRate is { } rate ? new JsonObject { ["rate"] = rate } : null)
        )).ToList()
    }));

    private static JsonObject WithFeatures(DefinitionDocument definition, JsonObject node) {
        var features = new List<object?>();

        if (definition.Recipes.Any(recipe => recipe.Outputs.Any(stack => stack.Chance < 1))) {
            features.Add(OutputChanceFeature);
        }

        if (definition.Machines.Any(machine => machine.FamilySpeeds.Count > 0)) {
            features.Add(FamilySpeedsFeature);
        }

        if (definition.Machines.Any(machine => machine.Power is not null) || definition.Recipes.Any(recipe => recipe.PowerRate is not null) || definition.Items.Any(item => item.Unit is not null)) {
            features.Add(PowerFeature);
        }

        if (definition.Machines.Any(machine => machine.Clock is not null)) {
            features.Add(ClockFeature);
        }

        if (definition.Modules.Count > 0 || definition.Machines.Any(machine => machine.ModuleSlots is not null)) {
            features.Add(ModulesFeature);
        }

        if (features.Count > 0) {
            node["requiredFeatures"] = features;
        }

        return node;
    }

    private static JsonObject Named(string id, string name, string? icon, params (string Key, object? Value)[] more) {
        var node = new JsonObject { ["id"] = id, ["name"] = name };

        if (icon is not null) {
            node["icon"] = icon;
        }

        foreach (var (key, value) in more) {
            if (value is not null) {
                node[key] = value;
            }
        }

        return node;
    }

    private static JsonObject? FamilySpeeds(MachineDefinition machine) {
        if (machine.FamilySpeeds.Count == 0) {
            return null;
        }

        var node = new JsonObject();

        foreach (var (family, speed) in machine.FamilySpeeds.OrderBy(entry => entry.Key, StringComparer.Ordinal)) {
            node[family] = speed;
        }

        return node;
    }

    private static JsonObject? Power(MachineDefinition machine) {
        if (machine.Power is not { } power) {
            return null;
        }

        var node = new JsonObject { ["itemId"] = power.ItemId, ["rate"] = power.Rate };

        if (power.ClockExponent != 1) {
            node["clockExponent"] = power.ClockExponent;
        }

        if (power.ProductivityExponent != 0) {
            node["productivityExponent"] = power.ProductivityExponent;
        }

        return node;
    }

    private static JsonObject? Clock(MachineDefinition machine) {
        if (machine.Clock is not { } clock) {
            return null;
        }

        var node = new JsonObject { ["min"] = clock.Min, ["max"] = clock.Max };

        if (clock.UnlockItemId is not null) {
            node["unlockItem"] = new JsonObject { ["itemId"] = clock.UnlockItemId, ["step"] = clock.UnlockStep };
        }

        return node;
    }

    private static JsonObject? ModuleSlots(MachineDefinition machine) {
        if (machine.ModuleSlots is not { } slots) {
            return null;
        }

        var node = new JsonObject { ["count"] = slots.Count };

        if (slots.EffectScale != 1) {
            node["effectScale"] = slots.EffectScale;
        }

        return node;
    }

    private static List<object?> Stacks(IReadOnlyList<StackDefinition> stacks) =>
        stacks.Select(stack => (object?) Stack(stack)).ToList();

    private static JsonObject Stack(StackDefinition stack) {
        var node = new JsonObject { ["itemId"] = stack.ItemId, ["amount"] = stack.Amount };

        if (stack.Chance < 1) {
            node["chance"] = stack.Chance;
        }

        return node;
    }
}
