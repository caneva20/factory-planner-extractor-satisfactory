using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SatisfactoryExtractor.Core;

namespace SatisfactoryExtractor.Game;

/// <summary>Reads the game's own <c>CommunityResources/Docs/en-US.json</c> into <see cref="GameData"/>.</summary>
internal static partial class DocsReader {
    private const string FluidForm = "RF_LIQUID";
    private const string GasForm = "RF_GAS";

    private static readonly string[] ItemNativeClasses = [
        "FGItemDescriptor", "FGItemDescriptorBiomass", "FGItemDescriptorNuclearFuel", "FGItemDescriptorPowerBoosterFuel",
        "FGConsumableDescriptor", "FGEquipmentDescriptor", "FGResourceDescriptor", "FGPowerShardDescriptor",
        "FGAmmoTypeProjectile", "FGAmmoTypeSpreadshot", "FGAmmoTypeInstantHit"
    ];

    public static GameData Read(string docsPath, string version) {
        using var document = JsonDocument.Parse(File.ReadAllText(docsPath, Encoding.Unicode));
        var classes = document.RootElement.EnumerateArray()
            .ToDictionary(
                entry => NativeName(entry.GetProperty("NativeClass").GetString()!),
                entry => entry.GetProperty("Classes").EnumerateArray().Select(element => new DocClass(element)).ToArray(),
                StringComparer.Ordinal
            );

        IReadOnlyList<DocClass> Of(string native) => classes.TryGetValue(native, out var found) ? found : [];

        var resources = Of("FGResourceDescriptor").Select(item => item.Name).ToHashSet(StringComparer.Ordinal);
        var items = ItemNativeClasses
            .SelectMany(Of)
            .Where(item => item.Has("mForm") && item.Has("mDisplayName"))
            .Select(item => new ItemInfo(
                item.Name,
                item.Text("mDisplayName"),
                IconOf(item),
                item.Text("mForm") is FluidForm or GasForm,
                item.Number("mEnergyValue"),
                resources.Contains(item.Name)
            ))
            .DistinctBy(item => item.Class)
            .ToArray();

        var descriptors = Of("FGBuildingDescriptor").ToDictionary(item => item.Name, StringComparer.Ordinal);
        var buildings = new List<BuildingInfo>();

        foreach (var manufacturer in Of("FGBuildableManufacturer").Concat(Of("FGBuildableManufacturerVariablePower"))) {
            buildings.Add(Building(manufacturer, BuildingKind.Manufacturer, descriptors));
        }

        foreach (var native in new[] { "FGBuildableResourceExtractor", "FGBuildableWaterPump", "FGBuildableFrackingExtractor" }) {
            foreach (var extractor in Of(native)) {
                buildings.Add(Building(extractor, BuildingKind.Extractor, descriptors) with { Extractor = Extractor(extractor, native) });
            }
        }

        foreach (var native in new[] { "FGBuildableGeneratorFuel", "FGBuildableGeneratorNuclear", "FGBuildableGeneratorGeoThermal" }) {
            foreach (var generator in Of(native)) {
                buildings.Add(Building(generator, BuildingKind.Generator, descriptors) with { Generator = Generator(generator) });
            }
        }

        var recipes = Of("FGRecipe")
            .Select(recipe => new RecipeInfo(
                recipe.Name,
                recipe.Text("mDisplayName"),
                Stacks(recipe.Text("mIngredients")),
                Stacks(recipe.Text("mProduct")),
                recipe.Number("mManufactoringDuration"),
                Classes(recipe.Text("mProducedIn")),
                recipe.Number("mVariablePowerConsumptionConstant"),
                recipe.Number("mVariablePowerConsumptionFactor")
            ))
            .ToArray();

        var shard = Of("FGPowerShardDescriptor").First(item => item.Number("mExtraPotential") > 0);

        var sloop = Of("FGPowerShardDescriptor").First(item => item.Number("mExtraProductionBoost") > 0);

        return new GameData(
            version,
            items,
            recipes,
            buildings,
            new PowerShardInfo(shard.Name, shard.Number("mExtraPotential")),
            new SomersloopInfo(sloop.Name, sloop.Number("mExtraProductionBoost"))
        );
    }

    private static BuildingInfo Building(DocClass building, BuildingKind kind, IReadOnlyDictionary<string, DocClass> descriptors) {
        var descriptor = descriptors.GetValueOrDefault("Desc_" + building.Name["Build_".Length..]);
        var power = building.Number("mPowerConsumption");

        return new BuildingInfo(
            building.Name,
            building.Text("mDisplayName"),
            descriptor is null ? null : IconOf(descriptor),
            kind,
            power,
            building.Number("mPowerConsumptionExponent"),
            building.Number("mProductionBoostPowerConsumptionExponent"),
            building.Has("mManufacturingSpeed") ? building.Number("mManufacturingSpeed") : 1,
            building.Number("mMinPotential"),
            building.Text("mCanChangePotential") == "True",
            (int) building.Number("mProductionShardSlotSize"),
            building.Has("mEstimatedMaximumPowerConsumption") ? building.Number("mEstimatedMaximumPowerConsumption") : power
        );
    }

    private static ExtractionInfo Extractor(DocClass extractor, string native) => new(
        extractor.Number("mItemsPerCycle"),
        extractor.Number("mExtractCycleTime"),
        native != "FGBuildableResourceExtractor" || extractor.Text("mAllowedResourceForms").Contains(FluidForm, StringComparison.Ordinal),
        extractor.Text("mOnlyAllowCertainResources") == "True" ? Classes(extractor.Text("mAllowedResources")) : []
    );

    private static GeneratorInfo Generator(DocClass generator) => new(
        generator.Number("mPowerProduction"),
        generator.Number("mVariablePowerProductionConstant") + generator.Number("mVariablePowerProductionFactor"),
        generator.Number("mSupplementalToPowerRatio"),
        generator.Has("mFuel")
            ? generator.Array("mFuel")
                .Select(fuel => new FuelInfo(
                    fuel.GetProperty("mFuelClass").GetString()!,
                    NullIfEmpty(fuel.GetProperty("mSupplementalResourceClass").GetString()),
                    NullIfEmpty(fuel.GetProperty("mByproduct").GetString()),
                    Parse(fuel.GetProperty("mByproductAmount").GetString())
                ))
                .ToArray()
            : []
    );

    private static string? IconOf(DocClass descriptor) {
        var icon = descriptor.Text("mSmallIcon");
        return icon.StartsWith("Texture2D ", StringComparison.Ordinal) ? icon : null;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static string NativeName(string native) => native.Split('.')[^1].Trim('\'', '"');

    private static double Parse(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private static IReadOnlyList<StackInfo> Stacks(string text) =>
        StackPattern().Matches(text).Select(match => new StackInfo(match.Groups[1].Value, Parse(match.Groups[2].Value))).ToArray();

    private static IReadOnlyList<string> Classes(string text) =>
        ClassPattern().Matches(text).Select(match => match.Groups[1].Value).ToArray();

    [GeneratedRegex(@"ItemClass=""[^""]*\.(\w+)'?"",Amount=(\d+)")]
    private static partial Regex StackPattern();

    [GeneratedRegex(@"\.(\w+_C)")]
    private static partial Regex ClassPattern();

    private sealed class DocClass(JsonElement element) {
        public string Name => element.GetProperty("ClassName").GetString()!;

        public bool Has(string key) => element.TryGetProperty(key, out _);

        public string Text(string key) => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

        public double Number(string key) => Parse(Text(key));

        public IEnumerable<JsonElement> Array(string key) => element.GetProperty(key).EnumerateArray();
    }
}
