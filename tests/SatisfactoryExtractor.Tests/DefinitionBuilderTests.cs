using SatisfactoryExtractor.Core;

namespace SatisfactoryExtractor.Tests;

public class DefinitionBuilderTests {
    private static readonly string[] Water = ["Desc_Water_C"];

    private static BuildingInfo Machine(string cls, string name, BuildingKind kind, double power = 0, int sloops = 0, bool clock = true, double max = 0) =>
        new(cls, name, null, kind, power, 1.321929, 2, 1, 0.01, clock, sloops, max > 0 ? max : power);

    private static GameData Data() {
        var coalGenerator = Machine("Build_GeneratorCoal_C", "Coal Generator", BuildingKind.Generator) with {
            Generator = new GeneratorInfo(75, 0, 10, [new FuelInfo("Desc_Coal_C", "Desc_Water_C", null, 0)])
        };
        var miner = Machine("Build_MinerMk2_C", "Miner Mk.2", BuildingKind.Extractor, 15) with { Extractor = new ExtractionInfo(1, 0.5, false, []) };
        var pump = Machine("Build_OilPump_C", "Oil Extractor", BuildingKind.Extractor, 40) with { Extractor = new ExtractionInfo(2000, 1, true, ["Desc_LiquidOil_C"]) };

        return new GameData(
            "1.0",
            [
                new ItemInfo("Desc_OreIron_C", "Iron Ore", null, false, 0, true),
                new ItemInfo("Desc_IronIngot_C", "Iron Ingot", null, false, 0, false),
                new ItemInfo("Desc_Coal_C", "Coal", null, false, 300, true),
                new ItemInfo("Desc_Water_C", "Water", null, true, 0, true),
                new ItemInfo("Desc_LiquidOil_C", "Crude Oil", null, true, 0, true),
                new ItemInfo("Desc_CrystalShard_C", "Power Shard", null, false, 0, false)
            ],
            [
                new RecipeInfo("Recipe_IronIngot_C", "Iron Ingot", [new StackInfo("Desc_OreIron_C", 1)], [new StackInfo("Desc_IronIngot_C", 1)], 2, ["Build_SmelterMk1_C"], 0, 1),
                new RecipeInfo("Recipe_Hand_C", "Hand", [new StackInfo("Desc_OreIron_C", 1)], [new StackInfo("Desc_IronIngot_C", 1)], 1, ["BP_BuildGun_C"], 0, 1)
            ],
            [
                Machine("Build_SmelterMk1_C", "Smelter", BuildingKind.Manufacturer, 4, sloops: 2),
                miner,
                pump,
                coalGenerator
            ],
            new PowerShardInfo("Desc_CrystalShard_C", 0.5),
            new SomersloopInfo("Desc_WAT1_C", 1)
        );
    }

    private static DefinitionDocument Build() =>
        DefinitionBuilder.Build(Data(), new BuildOptions("satisfactory", "vanilla", 1, "minute"), new IconResolver("icons/vanilla", _ => null)).Definition;

    [Fact]
    public void PassesTheValidator() => DefinitionValidator.Validate(Build(), []);

    [Fact]
    public void SkipsRecipesNoFactoryMachineRuns() => Assert.DoesNotContain(Build().Recipes, recipe => recipe.Id == "hand");

    [Fact]
    public void BurningCoalMakesItsEnergyOverItsBurnTime() {
        var recipe = Build().Recipes.Single(recipe => recipe.Id == "burn-coal-generatorcoal");

        Assert.Equal(4, recipe.Duration);
        Assert.Equal(300_000_000, recipe.Outputs.Single(stack => stack.ItemId == "electricity").Amount);
        Assert.Equal(3, recipe.Inputs.Single(stack => stack.ItemId == "water").Amount);
    }

    [Fact]
    public void MinerSpeedFollowsItsCycleTimeAndPurityScalesTheOutput() {
        var definition = Build();
        var recipe = definition.Recipes.Single(recipe => recipe.Id == "extract-oreiron-miner-pure");

        Assert.Equal(2, definition.Machines.Single(machine => machine.Id == "miner-mk-2").Speed);
        Assert.Equal(2, recipe.Outputs.Single().Amount);
    }

    [Fact]
    public void FluidsAreCountedInCubicMetres() =>
        Assert.Equal(2, Build().Recipes.Single(recipe => recipe.Id == "extract-liquidoil-oilpump-normal").Outputs.Single().Amount);

    [Fact]
    public void SomersloopSlotsSplitTheBoostAndClockUnlocksWithShards() {
        var smelter = Build().Machines.Single(machine => machine.Id == "smelter");

        Assert.Equal(new MachineModuleSlots(2, 0.5), smelter.ModuleSlots);
        Assert.Equal(new MachineClock(0.01, 2.5, "power-shard", 0.5), smelter.Clock);
        Assert.Equal(new MachinePower("electricity", 4_000_000, 1.321929, 2), smelter.Power);
    }

    [Fact]
    public void VariablePowerUsesTheMaximumOnlyForVariableMachines() {
        var data = Data();
        var variable = Machine("Build_HadronCollider_C", "Particle Accelerator", BuildingKind.Manufacturer, 0, max: 1500);
        var recipe = new RecipeInfo("Recipe_Diamond_C", "Diamonds", [new StackInfo("Desc_Coal_C", 1)], [new StackInfo("Desc_IronIngot_C", 1)], 2, ["Build_HadronCollider_C"], 250, 500);
        var definition = DefinitionBuilder.Build(
            data with { Buildings = [.. data.Buildings, variable], Recipes = [recipe, .. data.Recipes] },
            new BuildOptions("satisfactory", "vanilla", 1, "minute"),
            new IconResolver("icons/vanilla", _ => null)
        ).Definition;

        Assert.Equal(750_000_000, definition.Recipes.Single(candidate => candidate.Id == "diamond").PowerRate);
        Assert.Null(definition.Recipes.Single(candidate => candidate.Id == "ironingot").PowerRate);
        Assert.Equal(1_500_000_000, definition.Machines.Single(machine => machine.Id == "particle-accelerator").Power!.Rate);
    }
}
