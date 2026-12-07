using System.Globalization;
using CardLife.Core.Data;

namespace CardLife.Core.Gameplay;

public sealed record ConsumableStats(double Hunger, double Digestion, double Health);

public sealed record CreatureDef(string Key, string Name, string? ModelName, double Health, int DamageMin, int DamageMax,
    double AttackRange, double AttackSpeed, double WalkSpeed, double RunSpeed, double AggroRadius, double GiveUpChase,
    double WanderRadius, List<Drop> Drops)
{
    public bool Hostile => AggroRadius > 0 && DamageMax > 0;
}

/// <summary>
/// Здоровье и голод игрока по GameData: CharacterBaseStats.Health, HungerPoints (максимумы и расход в секунду
/// по действиям), HungerStates (диапазоны сытости → процент здоровья в секунду; у Starving — потеря).
/// Гипотеза по буферу пищеварения (MaxHungerDigestionPoints): еда кладёт HungerDigestionPointsGain в буфер,
/// расход голода сначала списывается из буфера. Точный алгоритм игры не перенесён — проверить по коду
/// HungerEngine/движкам голода (см. docs/NOTES.md, B1 HungerRate).
/// </summary>
public sealed class Survival
{
    private readonly (double Min, double Max, double HealthPct)[] _states;
    public double MaxHealth { get; }
    public double MaxHunger { get; }
    public double MaxDigestion { get; }
    public double Health { get; private set; }
    public double Hunger { get; private set; }
    public double Digestion { get; private set; }
    private readonly double _lossIdle, _lossWalk, _lossSprint, _lossJump, _lossHarvest, _lossAttack;
    public double HungerRate { get; set; } = 1;
    public bool Dead => Health <= 0;

    public Survival(GameDataSet data)
    {
        var bs = data.Get("CharacterBaseStats", "Default");
        var hp = data.Get("HungerPoints", "Default");
        MaxHealth = D(bs, "Health", 500);
        MaxHunger = D(hp, "MaxHungerPoints", 100);
        MaxDigestion = D(hp, "MaxHungerDigestionPoints", 50);
        _lossIdle = D(hp, "LossPerSecondByDefault", 0.078125);
        _lossWalk = D(hp, "LossPerSecondByWalking", 0.234375);
        _lossSprint = D(hp, "LossPerSecondBySprinting", 0.3125);
        _lossJump = D(hp, "LossPerJump", 0.3125);
        _lossHarvest = D(hp, "LossPerHarvest", 0.3125);
        _lossAttack = D(hp, "LossPerAttack", 0.3125);
        _states = data.Resolved.TryGetValue("HungerStates", out var st)
            ? st.Values.Select(v => (D(v, "MinValue", 0), D(v, "MaxValue", 0), D(v, "HealthPercentageGainPerSecond", 0))).Where(s => s.Item2 > s.Item1).ToArray()
            : [];
        Health = MaxHealth; Hunger = MaxHunger;
    }

    public void Tick(double dt, bool walking, bool sprinting)
    {
        if (Dead) return;
        Spend((sprinting ? _lossSprint : walking ? _lossWalk : _lossIdle) * dt);
        var state = _states.FirstOrDefault(s => Hunger >= s.Min && Hunger <= s.Max);
        Health = Math.Clamp(Health + MaxHealth * state.HealthPct * dt, 0, MaxHealth);
    }

    public void OnJump() => Spend(_lossJump);
    public void OnHarvest() => Spend(_lossHarvest);
    public void OnAttack() => Spend(_lossAttack);

    private void Spend(double amount)
    {
        amount *= HungerRate;
        double fromBuffer = Math.Min(Digestion, amount);
        Digestion -= fromBuffer;
        Hunger = Math.Max(0, Hunger - (amount - fromBuffer));
    }

    public void Eat(ConsumableStats c)
    {
        Hunger = Math.Min(MaxHunger, Hunger + c.Hunger);
        Digestion = Math.Min(MaxDigestion, Digestion + c.Digestion);
        Health = Math.Min(MaxHealth, Health + c.Health);
    }

    public void Damage(double amount) => Health = Math.Max(0, Health - amount);

    public void Respawn() { Health = MaxHealth; Hunger = Math.Max(Hunger, MaxHunger * 0.5); }

    public void Restore(double health, double hunger) { Health = Math.Clamp(health, 1, MaxHealth); Hunger = Math.Clamp(hunger, 0, MaxHunger); }

    public string StateName => _stateNames.FirstOrDefault(s => Hunger >= s.Min && Hunger <= s.Max).Name ?? "";
    private static readonly (double Min, double Max, string Name)[] _stateNames =
        [(99, 100, "Сыт"), (80, 99, "Хорошо накормлен"), (60, 80, "Накормлен"), (40, 60, "Голоден"), (20, 40, "Очень голоден"), (1, 20, "Крайне голоден"), (0, 1, "Истощение")];

    /// <summary>Число из поля данных (строка или число), иначе def.</summary>
    public static double D(Dictionary<string, object?>? d, string k, double def) =>
        d?.GetValueOrDefault(k) is { } v && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : def;
}

public static class SurvivalRules
{
    /// <summary>Еда: предмет.Consumable → ConsumableResources.ConsumableStats → ConsumableStats.</summary>
    public static ConsumableStats? Consumable(this GameRules r, string itemKey)
    {
        if (!r.Items.TryGetValue(itemKey, out var item) || item.Consumable == null) return null;
        if (r.Data.Get("ConsumableResource", item.Consumable)?.GetValueOrDefault("ConsumableStats") is not string sk || r.Data.Get("ConsumableStats", sk) is not { } s) return null;
        return new ConsumableStats(Survival.D(s, "HungerPointsGain", 0), Survival.D(s, "HungerDigestionPointsGain", 0), Survival.D(s, "HealthPointsGain", 0));
    }

    /// <summary>Урон удара предметом (WeaponStats по ключу из Tool/Weapon.WeaponStats; без оружия — HandStats).</summary>
    public static (int Min, int Max) WeaponDamage(this GameRules r, string? itemKey)
    {
        string? ws = null;
        foreach (var type in new[] { "Weapon", "Tool" })
            if (itemKey != null && r.Data.Get(type, itemKey)?.GetValueOrDefault("WeaponStats") is string w) { ws = w; break; }
        var s = r.Data.Get("WeaponStats", ws ?? "HandStats") ?? r.Data.Get("WeaponStats", "Default");
        return ((int)Survival.D(s, "DamageMin", 10), (int)Survival.D(s, "DamageMax", 15));
    }

    /// <summary>Существа: Creature → CreatureStats, CraftableResource.Model, CreatureDrops (формат как FloraDrops).</summary>
    public static Dictionary<string, CreatureDef> Creatures(this GameRules r)
    {
        var result = new Dictionary<string, CreatureDef>(StringComparer.Ordinal);
        if (!r.Data.Resolved.TryGetValue("Creature", out var all)) return result;
        foreach (var (key, d) in all)
        {
            var st = d.GetValueOrDefault("CreatureStats") is string sk ? r.Data.Get("CreatureStats", sk) : null;
            if (st == null) continue;
            string? model = d.GetValueOrDefault("CraftableResource") is string cr && r.Data.Get("CraftableResource", cr) is { } c ? c.GetValueOrDefault("Model") as string : null;
            var drops = new List<Drop>();
            if (d.GetValueOrDefault("Drops") is string dk && r.Data.Get("CreatureDrops", dk)?.GetValueOrDefault("DropStats") is List<object?> list)
                foreach (var o in list.OfType<Dictionary<string, object?>>())
                    if (o.GetValueOrDefault("Drop") is string item)
                        drops.Add(new Drop(item, (int)Survival.D(o, "CountMin", 1), (int)Survival.D(o, "CountMax", 1), Survival.D(o, "Chance", 1)));
            result[key] = new CreatureDef(key, r.Loc.Get(d.GetValueOrDefault("Name") as string ?? key), model,
                Survival.D(st, "Health", 100), (int)Survival.D(st, "DamageMin", 0), (int)Survival.D(st, "DamageMax", 0),
                Survival.D(st, "AtkRangeMax", 1.3), Math.Max(0.2, Survival.D(st, "AttackSpeed", 1)), Survival.D(st, "WalkSpeed", 2), Survival.D(st, "RunSpeed", 3.5),
                Survival.D(st, "AggroRadius", 0), Survival.D(st, "GiveUpChaseDist", 10), Survival.D(st, "WanderingPseudoRadius", 20), drops);
        }
        return result;
    }
}
