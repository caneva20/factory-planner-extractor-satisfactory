using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SatisfactoryExtractor.Core;

/// <summary>Checks the rules from Factory Planner's docs/game-definitions.md that the JSON Schema cannot express.</summary>
internal static class DefinitionValidator {
    private const int MaxIconBytes = 64 * 1024;

    public static void Validate(DefinitionDocument definition, IReadOnlyList<IconFile> icons) {
        if (definition.SchemaVersion != 1) {
            throw new InvalidDataException($"Unsupported schema version '{definition.SchemaVersion}'.");
        }

        if (definition.Revision < 1) {
            throw new InvalidDataException("Revision must be at least 1.");
        }

        RequireSlug(definition.Game.Id, "game ID");
        RequireVersion(definition.Game.Version);
        RequireSlug(definition.Game.Variant, "variant ID");

        if (definition.RateUnit is not ("second" or "minute" or "hour")) {
            throw new InvalidDataException($"Unsupported rate unit '{definition.RateUnit}'.");
        }

        var itemIds = Unique(definition.Items.Select(item => item.Id), "item");
        var machineIds = Unique(definition.Machines.Select(machine => machine.Id), "machine");
        Unique(definition.Recipes.Select(recipe => recipe.Id), "recipe");

        foreach (var item in definition.Items) {
            RequireName(item.Name, item.Id);

            if (item.Unit is { } unit && unit.Trim().Length == 0) {
                throw new InvalidDataException($"Power item '{item.Id}' has no unit.");
            }
        }

        var powerItemIds = definition.Items.Where(item => item.Unit is not null).Select(item => item.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var machine in definition.Machines) {
            RequireName(machine.Name, machine.Id);

            if (machine.Power is { } power) {
                if (!powerItemIds.Contains(power.ItemId)) {
                    throw new InvalidDataException($"Machine '{machine.Id}' power '{power.ItemId}' is not a power item.");
                }

                if (power.Rate <= 0 || !IsFinite(power.Rate)) {
                    throw new InvalidDataException($"Machine '{machine.Id}' power rate must be positive.");
                }
            }

            if (machine.Speed <= 0 || !IsFinite(machine.Speed)) {
                throw new InvalidDataException($"Machine '{machine.Id}' speed must be positive.");
            }
            foreach (var (family, speed) in machine.FamilySpeeds) {
                RequireSlug(family, $"family of machine '{machine.Id}'");
                if (speed <= 0 || !IsFinite(speed)) {
                    throw new InvalidDataException($"Machine '{machine.Id}' family '{family}' speed must be positive.");
                }
                if (!definition.Recipes.Any(recipe => recipe.Families.Contains(family))) {
                    throw new InvalidDataException($"Machine '{machine.Id}' family '{family}' is not used by any recipe.");
                }
            }
        }

        foreach (var recipe in definition.Recipes) {
            RequireName(recipe.Name, recipe.Id);

            if (recipe.Duration <= 0 || !IsFinite(recipe.Duration)) {
                throw new InvalidDataException($"Recipe '{recipe.Id}' duration must be positive.");
            }

            if (recipe.MachineIds.Count == 0) {
                throw new InvalidDataException($"Recipe '{recipe.Id}' lists no machine.");
            }

            Unique(recipe.MachineIds, $"machine of recipe '{recipe.Id}'");
            Unique(recipe.Families, $"family of recipe '{recipe.Id}'");

            foreach (var machineId in recipe.MachineIds) {
                if (!machineIds.Contains(machineId)) {
                    throw new InvalidDataException($"Recipe '{recipe.Id}' references unknown machine '{machineId}'.");
                }
                var machine = definition.Machines.First(candidate => candidate.Id == machineId);
                var speeds = recipe.Families.Where(machine.FamilySpeeds.ContainsKey).Select(family => machine.FamilySpeeds[family]).Distinct();
                if (speeds.Count() > 1) {
                    throw new InvalidDataException(
                        $"Recipe '{recipe.Id}' has several families with different speeds on machine '{machineId}'."
                    );
                }
            }

            if (recipe.Outputs.Count == 0) {
                throw new InvalidDataException($"Recipe '{recipe.Id}' has no output.");
            }

            var drawn = recipe.MachineIds
                .Select(id => definition.Machines.First(machine => machine.Id == id).Power?.ItemId)
                .OfType<string>();

            if (recipe.Inputs.Any(stack => drawn.Contains(stack.ItemId))) {
                throw new InvalidDataException($"Recipe '{recipe.Id}' lists the power item of its machine as an input.");
            }

            if (recipe.Inputs.Any(stack => stack.Chance != 1)) {
                throw new InvalidDataException($"Recipe '{recipe.Id}' has an input with a chance.");
            }

            foreach (var stack in recipe.Inputs.Concat(recipe.Outputs)) {
                if (!itemIds.Contains(stack.ItemId)) {
                    throw new InvalidDataException($"Recipe '{recipe.Id}' references unknown item '{stack.ItemId}'.");
                }

                if (stack.Amount <= 0 || !IsFinite(stack.Amount)) {
                    throw new InvalidDataException(
                        $"Recipe '{recipe.Id}' amount for '{stack.ItemId}' must be positive."
                    );
                }

                if (stack.Chance <= 0 || stack.Chance > 1 || !IsFinite(stack.Chance)) {
                    throw new InvalidDataException(
                        $"Recipe '{recipe.Id}' chance for '{stack.ItemId}' must be greater than 0 and at most 1."
                    );
                }
            }
        }

        ValidateIcons(definition, icons);
    }

    private static void ValidateIcons(DefinitionDocument definition, IReadOnlyList<IconFile> icons) {
        var files = new HashSet<string>(StringComparer.Ordinal);

        foreach (var icon in icons) {
            if (!icon.Path.StartsWith("icons/", StringComparison.Ordinal)
                || !icon.Path.EndsWith(".png", StringComparison.Ordinal)
                || icon.Path.Contains("..")) {
                throw new InvalidDataException($"Icon path '{icon.Path}' must be a PNG under icons/.");
            }

            if (!files.Add(icon.Path)) {
                throw new InvalidDataException($"Duplicate icon file '{icon.Path}'.");
            }

            if (icon.Bytes.Length > MaxIconBytes) {
                throw new InvalidDataException($"Icon '{icon.Path}' exceeds 64 KiB.");
            }
        }

        var references = definition.Items.Select(item => item.Icon)
            .Concat(definition.Machines.Select(machine => machine.Icon))
            .Concat(definition.Recipes.Select(recipe => recipe.Icon))
            .OfType<string>()
            .ToArray();

        foreach (var reference in references) {
            if (!files.Contains(reference)) {
                throw new InvalidDataException($"Icon '{reference}' is not a written file.");
            }
        }
    }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static HashSet<string> Unique(IEnumerable<string> ids, string what) {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var id in ids) {
            RequireSlug(id, what);

            if (!seen.Add(id)) {
                throw new InvalidDataException($"Duplicate {what} ID '{id}'.");
            }
        }

        return seen;
    }

    private static void RequireSlug(string value, string what) {
        if (!Naming.IsSlug(value)) {
            throw new InvalidDataException($"The {what} '{value}' is not a valid identifier.");
        }
    }

    private static void RequireVersion(string value) {
        if (!Naming.IsVersion(value)) {
            throw new InvalidDataException($"Game version '{value}' is not a valid version identifier.");
        }
    }

    private static void RequireName(string value, string id) {
        if (value.Trim().Length == 0) {
            throw new InvalidDataException($"ID '{id}' has no name.");
        }
    }
}
