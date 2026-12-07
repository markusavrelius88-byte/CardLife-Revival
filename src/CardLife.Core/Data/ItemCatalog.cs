using System.Globalization;

namespace CardLife.Core.Data;

/// <summary>
/// Тексты игры: GameData\LocalizationFiles\Localization_&lt;Язык&gt;.txt, строки «ключ=значение»
/// (имя файла — LanguageData.LanguageFileName в LanguageFiles.json).
/// </summary>
public sealed class Localization
{
    private readonly Dictionary<string, string> _strings = new(StringComparer.Ordinal);

    public static Localization Load(string gameRoot, string language = "Russian")
    {
        var loc = new Localization();
        string dir = Path.Combine(gameRoot, "GameData", "LocalizationFiles");
        foreach (var lang in new[] { "English", language }.Distinct()) // английский — запасной
        {
            string file = Path.Combine(dir, $"Localization_{lang}.txt");
            if (!File.Exists(file)) continue;
            foreach (var line in File.ReadLines(file))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) loc._strings[line[..eq].Trim()] = line[(eq + 1)..];
            }
        }
        return loc;
    }

    public string Get(string key) => _strings.TryGetValue(key, out var v) ? v : key;
    public int Count => _strings.Count;
}

public sealed record ItemInfo(string HashId, string Key, string Type, string NameKey, string Name, int ItemsPerUnit);

/// <summary>
/// Справочник предметов по хэшу из сохранений (inventory.itemHashId, buildings.itemHashId).
/// Хэш — поле Data.ID записи GameData (Game.InventoryHashIds.MappingHashIdItemKeyEngine строит словарь ID → ключ
/// только по 12 типам данных в порядке <see cref="MappedTypes"/>; при повторе ID побеждает первый). Строка типа —
/// свойство BaseData.type соответствующего класса (WeaponData → "Weapon", AccessoryResourceData → "Accessories" …).
/// Другие типы тоже имеют поле ID (например CreatureStats повторяет ID существ), но в словарь игры не попадают.
/// В базе количество хранится во фрагментах: единиц = itemCount / ItemsPerUnit (наблюдение: песок 206 → 20 в игре).
/// </summary>
public sealed class ItemCatalog
{
    /// <summary>Порядок вызовов Load*Data в MappingHashIdItemKeyEngine.</summary>
    public static readonly string[] MappedTypes =
    [
        "Weapon", "Tool", "Structure", "TerrainResource", "FloraResource", "CreatureResource",
        "CreatureSoulResource", "CraftingMat", "Accessories", "Armor", "Projectile", "UsableResource",
    ];

    private readonly Dictionary<string, ItemInfo> _byHash = new(StringComparer.Ordinal);
    /// <summary>Повторы ID внутри словаря игры (первый выигрывает, как в игре).</summary>
    public List<string> DuplicateIds { get; } = [];

    public static ItemCatalog Build(GameDataSet data, Localization loc)
    {
        var cat = new ItemCatalog();
        foreach (var type in MappedTypes)
        {
            if (!data.Resolved.TryGetValue(type, out var byKey)) continue;
            foreach (var (key, d) in byKey)
            {
                if (!d.TryGetValue("ID", out var idObj) || idObj is not string id || id.Length == 0) continue;
                string nameKey = d.TryGetValue("Name", out var n) && n is string s ? s : key;
                int perUnit = d.TryGetValue("ItemsPerUnit", out var p) ? Convert.ToInt32(p, CultureInfo.InvariantCulture) : 1;
                var info = new ItemInfo(id, key, type, nameKey, loc.Get(nameKey), Math.Max(1, perUnit));
                if (!cat._byHash.TryAdd(id, info)) cat.DuplicateIds.Add($"{id}: {cat._byHash[id].Type}/{cat._byHash[id].Key} vs {type}/{key}");
            }
        }
        return cat;
    }

    public ItemInfo? Find(string hashId) => _byHash.GetValueOrDefault(hashId);

    public IEnumerable<ItemInfo> All => _byHash.Values;

    /// <summary>Поиск по хэшу, ключу или названию: сначала точное совпадение, иначе все вхождения подстроки.</summary>
    public List<ItemInfo> Search(string query)
    {
        var exact = _byHash.Values.Where(i => i.HashId.Equals(query, StringComparison.OrdinalIgnoreCase)
                                              || i.Key.Equals(query, StringComparison.OrdinalIgnoreCase)
                                              || i.Name.Equals(query, StringComparison.OrdinalIgnoreCase)).ToList();
        if (exact.Count > 0) return exact;
        return _byHash.Values.Where(i => i.Key.Contains(query, StringComparison.OrdinalIgnoreCase)
                                         || i.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                             .OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    public int Count => _byHash.Count;
}
