using CardLife.Core.Data;
using CardLife.Core.Gameplay;
using Xunit;

namespace CardLife.Core.Tests;

public class SurvivalTests
{
    private static readonly Lazy<GameRules> Rules = new(() => new GameRules(GameDataSet.Load(GameFiles.Root!), Localization.Load(GameFiles.Root!)));

    [Fact]
    public void HungerDropsAndStarvingHurts()
    {
        if (GameFiles.Root == null) return;
        var s = new Survival(Rules.Value.Data);
        Assert.Equal(500, s.MaxHealth);
        Assert.Equal(100, s.Hunger);
        s.Tick(100, walking: true, sprinting: false);              // 0.234375/с · 100 с
        Assert.Equal(100 - 23.4375, s.Hunger, 3);
        for (int i = 0; i < 1000 && s.Hunger > 0; i++) s.Tick(10, false, true);
        double hp = s.Health;
        s.Tick(10, false, false);                                  // Starving: −0.5 % в секунду
        Assert.True(s.Health < hp);

        var berry = Rules.Value.Consumable("SpringberryResource") ?? Rules.Value.Items.Keys.Select(k => Rules.Value.Consumable(k)).First(c => c != null)!;
        s.Eat(berry);
        Assert.True(s.Hunger > 0 && s.Digestion > 0);
    }

    [Fact]
    public void CreaturesHaveStatsModelsAndDrops()
    {
        if (GameFiles.Root == null) return;
        var c = Rules.Value.Creatures();
        var wolf = c["Wolf"];
        Assert.Equal(756, wolf.Health);
        Assert.True(wolf.Hostile);
        Assert.NotNull(wolf.ModelName);
        Assert.NotEmpty(wolf.Drops);
        var hand = Rules.Value.WeaponDamage(null);
        Assert.True(hand.Max >= hand.Min && hand.Min > 0);
    }
}
