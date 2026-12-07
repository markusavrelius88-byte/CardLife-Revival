using CardLife.Core.Json;

namespace CardLife.Core.Data;

/// <summary>Одна запись файла GameData: ключ → {Type, Description?, Data}.</summary>
public sealed record GameDataRecord(string Key, string Type, string Description, Dictionary<string, object?> Data, string FileName, int Layer);

/// <summary>
/// Загрузка игровых данных так же, как это делает игра (по коду, см. docs/NOTES.md, этап 4):
/// Requests.Local.LoadGameDataRequest — слои: GameData\ (все *.json рекурсивно), ServerGameData\ (только сервер),
/// затем активные моды по порядку (папка Mods\&lt;имя&gt;\ рекурсивно или файл Mods\&lt;имя&gt;.json).
/// Записи с пустым объектом пропускаются. Ошибка разбора мода отключает только этот мод.
/// Game.DataLoader.GeneralDataLoader — для каждого типа: сначала все записи "Default" этого типа (всех слоёв),
/// затем записи самого ключа по слоям; каждое наложение — по полям (JsonUtility.FromJsonOverwrite).
/// Типы без "Default" (Recipe, Creature, CardCraftedModel …) GeneralDataLoader не обрабатывает, их читают
/// отдельные загрузчики (например Game.DataLoader.CardData через MiniJSON); здесь они накладываются
/// только по слоям, без Default — гипотеза для каждого такого типа, проверять по его загрузчику.
/// Отличие от игры: в базовом слое игра при ошибке разбора прекращает чтение остальных файлов слоя
/// (исключение в ReadGameData), здесь пропускается только ошибочный файл.
/// Гипотеза: вложенные объекты накладываются по полям, массивы заменяются целиком (поведение
/// JsonUtility.FromJsonOverwrite; проверить сравнением с объектом из игры).
/// </summary>
public sealed class GameDataSet
{
    public List<GameDataRecord> Records { get; } = [];
    public List<string> Errors { get; } = [];
    public List<string> LayerNames { get; } = [];

    public static GameDataSet Load(string gameRoot, bool isServer = false, IEnumerable<string>? mods = null)
    {
        var set = new GameDataSet();
        set.AddLayer("GameData", Directory.GetFiles(Path.Combine(gameRoot, "GameData"), "*.json", SearchOption.AllDirectories), true);
        if (isServer)
        {
            string sg = Path.Combine(gameRoot, "ServerGameData");
            if (Directory.Exists(sg)) set.AddLayer("ServerGameData", Directory.GetFiles(sg, "*.json", SearchOption.AllDirectories), true);
        }
        foreach (var mod in mods ?? [])
        {
            string dir = Path.Combine(gameRoot, "Mods", mod);
            string[] files = Directory.Exists(dir)
                ? Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories)
                : [Path.Combine(gameRoot, "Mods", mod + ".json")];
            set.AddLayer("Mods/" + mod, files, false);
        }
        return set;
    }

    /// <param name="partialOk">true — как у базовых слоёв в игре: ошибка файла не отменяет слой (здесь
    /// пропускается файл и пишется ошибка); false — как у мода: при ошибке слой отбрасывается целиком.</param>
    private void AddLayer(string name, string[] files, bool partialOk)
    {
        int layer = LayerNames.Count;
        var records = new List<GameDataRecord>();
        Array.Sort(files, StringComparer.Ordinal);
        foreach (var file in files)
        {
            try { records.AddRange(ReadFile(file, layer)); }
            catch (Exception e)
            {
                Errors.Add($"{name}: {Path.GetFileName(file)}: {e.Message}");
                if (!partialOk) return;
            }
        }
        LayerNames.Add(name);
        Records.AddRange(records);
    }

    public static IEnumerable<GameDataRecord> ReadFile(string file, int layer = 0)
    {
        var root = LenientJson.ParseObject(File.ReadAllText(file));
        var result = new List<GameDataRecord>();
        foreach (var (key, value) in root)
        {
            if (value is not Dictionary<string, object?> { Count: > 0 } d) continue;
            string type = d.TryGetValue("Type", out var t) ? t as string ?? throw new FormatException($"{key}: Type is not a string")
                                                           : throw new FormatException($"{key}: no Type");
            string desc = d.TryGetValue("Description", out var ds) ? ds as string ?? "" : "";
            var data = d.TryGetValue("Data", out var dt) ? dt as Dictionary<string, object?> ?? [] : [];
            result.Add(new GameDataRecord(key, type, desc, data, file, layer));
        }
        return result;
    }

    private Dictionary<string, Dictionary<string, Dictionary<string, object?>>>? _resolved;

    /// <summary>Тип → ключ → итоговые данные после наложения Default и слоёв.</summary>
    public IReadOnlyDictionary<string, Dictionary<string, Dictionary<string, object?>>> Resolved => _resolved ??= Resolve();

    /// <summary>Итоговые данные записи. Ключ «Default» — наложение всех записей Default этого типа по слоям
    /// (в <see cref="Resolved"/> их нет: они только основа для остальных ключей).</summary>
    public Dictionary<string, object?>? Get(string type, string key)
    {
        if (key == "Default")
        {
            var defs = Records.Where(r => r.Key == "Default" && r.Type == type).ToList();
            if (defs.Count == 0) return null;
            var obj = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var d in defs) Overwrite(obj, d.Data);
            return obj;
        }
        return Resolved.TryGetValue(type, out var byKey) && byKey.TryGetValue(key, out var v) ? v : null;
    }

    private Dictionary<string, Dictionary<string, Dictionary<string, object?>>> Resolve()
    {
        var defaults = Records.Where(r => r.Key == "Default").GroupBy(r => r.Type)
                              .ToDictionary(g => g.Key, g => g.ToList());
        var result = new Dictionary<string, Dictionary<string, Dictionary<string, object?>>>();
        foreach (var r in Records)
        {
            if (r.Key == "Default") continue;
            var defs = defaults.GetValueOrDefault(r.Type) ?? [];
            if (!result.TryGetValue(r.Type, out var byKey)) result[r.Type] = byKey = new(StringComparer.Ordinal);
            if (!byKey.TryGetValue(r.Key, out var obj))
            {
                byKey[r.Key] = obj = new(StringComparer.Ordinal);
                foreach (var d in defs) Overwrite(obj, d.Data);
            }
            Overwrite(obj, r.Data);
        }
        return result;
    }

    /// <summary>Наложение по полям: объекты рекурсивно, остальное (включая массивы) заменяется.</summary>
    public static void Overwrite(Dictionary<string, object?> target, Dictionary<string, object?> source)
    {
        foreach (var (k, v) in source)
        {
            if (v is Dictionary<string, object?> sv && target.TryGetValue(k, out var tv) && tv is Dictionary<string, object?> tvd)
                Overwrite(tvd, sv);
            else target[k] = DeepCopy(v);
        }
    }

    private static object? DeepCopy(object? v) => v switch
    {
        Dictionary<string, object?> d => d.ToDictionary(p => p.Key, p => DeepCopy(p.Value), StringComparer.Ordinal),
        List<object?> l => l.Select(DeepCopy).ToList(),
        _ => v,
    };
}
