using System.Globalization;
using CardLife.Core.Data;

namespace CardLife.Core.Gameplay;

/// <summary>Категории инструментов (ToolStats.ToolCategories, TerrainStats.allowed/optimalToolCategories).</summary>
[Flags]
public enum ToolCategory { None = 0, Dig = 1, Mine = 2, Log = 4, Harvest = 8 }

public sealed record ToolStats(string Key, ToolCategory Categories, int Age, int Level, double DigMineRadius, double LogRadius,
    double BaseTime, double OptimumMultiplier, double NonOptimumMultiplier, double SameAge, double OneAge, double TwoAge, double ThreeAge,
    double FlatteningMultiplier);

public sealed record TerrainStats(string Key, ToolCategory Allowed, ToolCategory Optimal, int MinToolLevel, int MaterialAge, double Toughness);

public sealed record ItemDef(string Key, string Type, string Name, string? SpriteTexture, int ItemsPerUnit, string? ToolStatsKey, string? Consumable);

public sealed record Drop(string Item, int Min, int Max, double Chance);

public sealed record FloraDef(string Key, string Category, string TerrainStatsKey, string? ModelName, List<Drop> Drops);

/// <summary>Стоимость рецепта: Count штук любого из Components (взаимозаменяемые, например породы дерева).</summary>
public sealed record RecipeCost(List<string> Components, int Count);

public sealed record Recipe(string Key, string Creates, int Quantity, double CraftTime, string Age, int SortOrder,
    List<RecipeCost> Cost, List<string> CraftingTables, List<string> Categories);

/// <summary>
/// Правила из GameData установленной игры (чистая реализация по данным и по описанию кода в docs/NOTES.md).
/// Время операции — как Game.Handhelds.ToolOperationTimeEngine.SetOperationTime (проверено по коду):
/// BaseTime · materialToughness · (оптимальный ? OptimumToolMultiplier : NonOptimumToolMultiplier) · множитель
/// по разнице materialAge − Age (1/2/3, иначе SameAge). Разрешено, если категории пересекаются и minToolLevel ≤ Level.
/// </summary>
public sealed class GameRules
{
    public GameDataSet Data { get; }
    public Localization Loc { get; }
    public int StackCap { get; }
    public Dictionary<string, ItemDef> Items { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, FloraDef> Flora { get; } = new(StringComparer.Ordinal);
    public List<Recipe> Recipes { get; } = [];
    private readonly Dictionary<string, ToolStats> _toolStats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TerrainStats> _terrainStats = new(StringComparer.Ordinal);

    /// <summary>Типы-предметы (как в ItemCatalog.MappedTypes).</summary>
    private static readonly string[] ItemTypes = ItemCatalog.MappedTypes;

    public GameRules(GameDataSet data, Localization loc)
    {
        Data = data; Loc = loc;
        StackCap = Int(data.Get("CharacterBaseStats", "Default"), "InventoryResourceCountCap", 99);

        foreach (var (key, d) in All("ToolStats"))
            _toolStats[key] = new ToolStats(key, Cats(d, "ToolCategories"), Int(d, "Age", 1), Int(d, "Level", 0),
                Dbl(d, "DigMineRadius", 0.375), Dbl(d, "LogRadius", 0.15), Dbl(d, "BaseTime", 2),
                Dbl(d, "OptimumToolMultiplier", 1), Dbl(d, "NonOptimumToolMultiplier", 1.3), Dbl(d, "SameAgeMultiplier", 1),
                Dbl(d, "OneAgeMultiplier", 2), Dbl(d, "TwoAgeMultiplier", 6), Dbl(d, "ThreeAgeMultiplier", 18), Dbl(d, "FlatteningMultiplier", 0.4));
        foreach (var (key, d) in All("TerrainStats"))
            _terrainStats[key] = new TerrainStats(key, Cats(d, "allowedToolCategories"), Cats(d, "optimalToolCategories"),
                Int(d, "minToolLevel", 0), Int(d, "materialAge", 1), Dbl(d, "materialToughness", 1));

        foreach (var type in ItemTypes)
            foreach (var (key, d) in All(type))
            {
                string? sprite = Str(d, "Sprite") is { } s && Data.Get("UISprite", s) is { } sd ? Str(sd, "Texture") : null;
                Items.TryAdd(key, new ItemDef(key, type, loc.Get(Str(d, "Name") ?? key), sprite, Math.Max(1, Int(d, "ItemsPerUnit", 1)),
                    type == "Tool" ? Str(d, "ToolStats") : null, Str(d, "Consumable") is { Length: > 0 } c ? c : null));
            }

        foreach (var (key, d) in All("Flora"))
        {
            var drops = new List<Drop>();
            if (Str(d, "Drops") is { } dk && Data.Get("FloraDrops", dk) is { } dd && dd.GetValueOrDefault("DropStats") is List<object?> list)
                foreach (var o in list.OfType<Dictionary<string, object?>>())
                    if (Str(o, "Drop") is { } item)
                        drops.Add(new Drop(item, Int(o, "CountMin", 1), Int(o, "CountMax", 1), Dbl(o, "Chance", 1)));
            string? model = Str(d, "FloraModel") is { } fm && Data.Get("FloraModelParameters", fm) is { } md ? Str(md, "ModelName") : null;
            Flora[key] = new FloraDef(key, Str(d, "FloraCategory") ?? "", Str(d, "MaterialStats") ?? "TreeStats", model, drops);
        }

        foreach (var (key, d) in All("Recipe"))
        {
            if (Str(d, "CreatedTool") is not { } created) continue;
            var cost = new List<RecipeCost>();
            if (d.GetValueOrDefault("RecipeCost") is List<object?> rc)
                foreach (var o in rc.OfType<Dictionary<string, object?>>())
                    cost.Add(new RecipeCost(Strs(o, "Components"), Int(o, "Count", 1)));
            Recipes.Add(new Recipe(key, created, Math.Max(1, Int(d, "Quantity", 1)), Dbl(d, "CraftTime", 1), Str(d, "Age") ?? "",
                Int(d, "SortOrder", 0), cost, Strs(d, "CraftingTables"), Strs(d, "Categories")));
        }
    }

    public ToolStats? Tool(string? statsKey) => statsKey != null ? _toolStats.GetValueOrDefault(statsKey) : null;
    public ToolStats Hand => _toolStats.GetValueOrDefault("HandStats") ?? _toolStats.Values.First();
    public TerrainStats? Terrain(string key) => _terrainStats.GetValueOrDefault(key);

    /// <summary>Инструмент предмета (ключ Tools.json) или рука.</summary>
    public ToolStats ToolOf(string? itemKey) =>
        itemKey != null && Items.TryGetValue(itemKey, out var it) && Tool(it.ToolStatsKey) is { } t ? t : Hand;

    public static bool Allowed(ToolStats tool, TerrainStats terrain) =>
        (tool.Categories & terrain.Allowed) != ToolCategory.None && terrain.MinToolLevel <= tool.Level;

    public static double OperationTime(ToolStats tool, TerrainStats terrain)
    {
        double optimal = (tool.Categories & terrain.Optimal) != ToolCategory.None ? tool.OptimumMultiplier : tool.NonOptimumMultiplier;
        double age = (terrain.MaterialAge - tool.Age) switch { 1 => tool.OneAge, 2 => tool.TwoAge, 3 => tool.ThreeAge, _ => tool.SameAge };
        return tool.BaseTime * terrain.Toughness * optimal * age;
    }

    /// <summary>Выпавшие предметы (случайность — у вызывающего: сервер решает, клиенты получают итог).</summary>
    public static List<(string Item, int Count)> Roll(IEnumerable<Drop> drops, Random rng) =>
        drops.Where(d => rng.NextDouble() <= d.Chance).Select(d => (d.Item, rng.Next(d.Min, d.Max + 1))).Where(x => x.Item2 > 0).ToList();

    /// <summary>Модель постройки: Structure.CraftableResource → CraftableResource.Model (имя в ExportedModels).</summary>
    public string? StructureModel(string itemKey) =>
        Data.Get("Structure", itemKey) is { } s && Str(s, "CraftableResource") is { } cr && Data.Get("CraftableResource", cr) is { } c ? Str(c, "Model") : null;

    public bool IsStructure(string itemKey) => Items.TryGetValue(itemKey, out var d) && d.Type == "Structure";

    public string NameOf(string itemKey) => Items.TryGetValue(itemKey, out var i) ? i.Name : itemKey;

    // ---- чтение полей ----
    private IEnumerable<(string Key, Dictionary<string, object?> D)> All(string type) =>
        Data.Resolved.TryGetValue(type, out var byKey) ? byKey.Select(kv => (kv.Key, kv.Value)) : [];
    private static string? Str(Dictionary<string, object?>? d, string k) => d?.GetValueOrDefault(k) as string;
    private static int Int(Dictionary<string, object?>? d, string k, int def) =>
        d?.GetValueOrDefault(k) is { } v && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? (int)x : def;
    private static double Dbl(Dictionary<string, object?>? d, string k, double def) =>
        d?.GetValueOrDefault(k) is { } v && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : def;
    private static List<string> Strs(Dictionary<string, object?> d, string k) =>
        d.GetValueOrDefault(k) is List<object?> l ? l.OfType<string>().ToList() : [];
    private static ToolCategory Cats(Dictionary<string, object?> d, string k) =>
        Strs(d, k).Aggregate(ToolCategory.None, (a, s) => a | (Enum.TryParse<ToolCategory>(s, true, out var c) ? c : ToolCategory.None));
}

/// <summary>
/// Инвентарь по слотам: ресурсы складываются в стопки до StackCap (CharacterBaseStats.InventoryResourceCountCap),
/// инструменты и прочие не-ресурсы — по одному в слоте (гипотеза: в игре у них своя прочность и стопок нет).
/// Количества — в единицах, как их видит игрок (в сохранении игры — фрагменты, см. ItemCatalog).
/// </summary>
public sealed class SlotInventory
{
    public sealed record Slot(string Item, int Count);
    private readonly Slot?[] _slots;
    private readonly GameRules _rules;
    public event Action? Changed;

    public SlotInventory(GameRules rules, int size) { _rules = rules; _slots = new Slot?[size]; }

    public int Size => _slots.Length;
    public Slot? this[int i] => _slots[i];

    private int CapOf(string item) =>
        _rules.Items.TryGetValue(item, out var d) && d.Type is "Tool" or "Weapon" or "Armor" or "Accessories" ? 1 : _rules.StackCap;

    public int Count(string item) => _slots.Where(s => s?.Item == item).Sum(s => s!.Count);

    /// <summary>Добавить; возвращает сколько не поместилось.</summary>
    public int Add(string item, int count)
    {
        int cap = CapOf(item);
        for (int pass = 0; pass < 2 && count > 0; pass++)
            for (int i = 0; i < _slots.Length && count > 0; i++)
            {
                var s = _slots[i];
                if (pass == 0 && s != null && s.Item == item && s.Count < cap)
                {
                    int n = Math.Min(cap - s.Count, count); _slots[i] = s with { Count = s.Count + n }; count -= n;
                }
                else if (pass == 1 && s == null)
                {
                    int n = Math.Min(cap, count); _slots[i] = new Slot(item, n); count -= n;
                }
            }
        Changed?.Invoke();
        return count;
    }

    public bool Remove(string item, int count)
    {
        if (Count(item) < count) return false;
        for (int i = _slots.Length - 1; i >= 0 && count > 0; i--)
            if (_slots[i] is { } s && s.Item == item)
            {
                int n = Math.Min(s.Count, count); count -= n;
                _slots[i] = s.Count - n > 0 ? s with { Count = s.Count - n } : null;
            }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Поставить содержимое слота напрямую (загрузка сохранения).</summary>
    public void SetSlot(int i, string item, int count) { _slots[i] = new Slot(item, count); Changed?.Invoke(); }

    public void Swap(int a, int b) { (_slots[a], _slots[b]) = (_slots[b], _slots[a]); Changed?.Invoke(); }

    public void Clear() { Array.Clear(_slots); Changed?.Invoke(); }

    /// <summary>Хватает ли на рецепт (каждая строка стоимости — из любых своих компонентов вместе).</summary>
    public bool CanCraft(Recipe r) => r.Cost.All(c => c.Components.Sum(Count) >= c.Count);

    /// <summary>
    /// Скрафтить: списать стоимость (по строкам; внутри строки — сначала компонент, которого больше всего,
    /// гипотеза: порядок списания в игре не проверен) и добавить результат. false — не хватает ресурсов.
    /// </summary>
    public bool Craft(Recipe r)
    {
        if (!CanCraft(r)) return false;
        foreach (var c in r.Cost)
        {
            int need = c.Count;
            foreach (var comp in c.Components.OrderByDescending(Count))
            {
                int n = Math.Min(need, Count(comp));
                if (n > 0) { Remove(comp, n); need -= n; }
                if (need == 0) break;
            }
        }
        Add(r.Creates, r.Quantity);
        return true;
    }
}
