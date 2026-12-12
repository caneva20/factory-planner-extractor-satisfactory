using System.Collections.Generic;

namespace SatisfactoryExtractor.Core;

/// <summary>What the extractor reads from the game's docs before it maps them onto a definition. Class names are the game's, such as <c>Desc_IronPlate_C</c>.</summary>
internal sealed record GameData(
    string Version,
    IReadOnlyList<ItemInfo> Items,
    IReadOnlyList<RecipeInfo> Recipes,
    IReadOnlyList<BuildingInfo> Buildings,
    PowerShardInfo PowerShard,
    SomersloopInfo Somersloop
);

internal sealed record ItemInfo(string Class, string Name, string? Icon, bool IsFluid, double EnergyValue, bool IsResource);

internal sealed record StackInfo(string ItemClass, double Amount);

internal sealed record RecipeInfo(
    string Class,
    string Name,
    IReadOnlyList<StackInfo> Ingredients,
    IReadOnlyList<StackInfo> Products,
    double Duration,
    IReadOnlyList<string> ProducedIn,
    double VariablePowerConstant,
    double VariablePowerFactor
);

internal enum BuildingKind { Manufacturer, Extractor, Generator }

/// <summary>
/// A building the planner can use. Power is in megawatts. Sections that do not apply to the kind stay at their defaults.
/// </summary>
internal sealed record BuildingInfo(
    string Class,
    string Name,
    string? Icon,
    BuildingKind Kind,
    double PowerConsumption,
    double ClockExponent,
    double ProductivityExponent,
    double Speed,
    double MinClock,
    bool CanClock,
    int SomersloopSlots,
    double MaxPowerConsumption,
    ExtractionInfo? Extractor = null,
    GeneratorInfo? Generator = null
);

internal sealed record ExtractionInfo(
    double ItemsPerCycle,
    double CycleTime,
    bool Fluid,
    IReadOnlyList<string> AllowedResources
);

internal sealed record GeneratorInfo(
    double PowerProduction,
    double VariablePowerFactor,
    double SupplementalToPowerRatio,
    IReadOnlyList<FuelInfo> Fuels
);

internal sealed record FuelInfo(string FuelClass, string? SupplementalClass, string? ByproductClass, double ByproductAmount);

internal sealed record PowerShardInfo(string Class, double ExtraPotential);

internal sealed record SomersloopInfo(string Class, double ExtraProductivity);
