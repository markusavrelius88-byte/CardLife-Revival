using CardLife.Core.Data;
using CardLife.Core.Gameplay;
using Xunit;

namespace CardLife.Core.Tests;

public class GameRulesTests
{
    private static readonly Lazy<GameRules> Rules = new(() =>
    {
        string game = GameFiles.Root!;
        return new GameRules(GameDataSet.Load(game), Localization.Load(game));
    });

    [Fact]
    public void OperationTimeFollowsGameFormula()
    {
        if (GameFiles.Root == null) return;
        var r = Rules.Value;
        var tree = r.Terrain("TreeStats")!;
        // Рука: BaseTime 2 · прочность дерева 1.2 · оптимально (Log) 1 · тот же возраст 1.
        Assert.True(GameRules.Allowed(r.Hand, tree));
        Assert.Equal(2.4, GameRules.OperationTime(r.Hand, tree), 6);
        var hatchet = r.ToolOf("WoodenHatchet");
        Assert.Equal("WoodenHatchetStats", hatchet.Key);
        Assert.True(GameRules.OperationTime(hatchet, tree) < 2.4);
    }

    [Fact]
    public void FloraHasModelAndDrops()
    {
        if (GameFiles.Root == null) return;
        var oak = Rules.Value.Flora["OakTree"];
        Assert.Equal("TreeOak_A", oak.ModelName);
        Assert.Contains(oak.Drops, d => d.Item == "OakWoodResource" && d.Min == 8 && d.Max == 10);
        Assert.True(Rules.Value.Items.ContainsKey("OakWoodResource"));
    }

    [Fact]
    public void CraftWoodenSpadeConsumesAnyWood()
    {
        if (GameFiles.Root == null) return;
        var r = Rules.Value;
        var recipe = r.Recipes.Single(x => x.Key == "WoodenSpadeRecipe");
        var inv = new SlotInventory(r, 20);
        inv.Add("OakWoodResource", 5); inv.Add("SpruceWoodResource", 5); inv.Add("FiberResource", 9);
        Assert.False(inv.CanCraft(recipe));
        inv.Add("FiberResource", 1);
        Assert.True(inv.Craft(recipe));
        Assert.Equal(1, inv.Count("WoodenSpade"));
        Assert.Equal(2, inv.Count("OakWoodResource") + inv.Count("SpruceWoodResource"));
        Assert.Equal(0, inv.Count("FiberResource"));
    }

    [Fact]
    public void StacksAreCappedAndToolsDoNotStack()
    {
        if (GameFiles.Root == null) return;
        var r = Rules.Value;
        var inv = new SlotInventory(r, 3);
        Assert.Equal(0, inv.Add("OakWoodResource", r.StackCap + 1));
        Assert.Equal(r.StackCap, inv[0]!.Count);
        Assert.Equal(1, inv[1]!.Count);
        Assert.Equal(1, inv.Add("WoodenSpade", 2));   // один слот свободен — второй не влез
    }
}
