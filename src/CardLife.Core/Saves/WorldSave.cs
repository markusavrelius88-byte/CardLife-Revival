using System.Text.Json;

namespace CardLife.Core.Saves;

/// <summary>
/// Сохранение мира нового порта (свой формат JSON, не SQLite оригинала): зерно, журнал правок ландшафта,
/// срубленная флора, постройки, игроки по имени (позиция и слоты инвентаря). Запись атомарная (через .tmp),
/// предыдущие версии — в &lt;имя&gt;.bak1 … .bakN (ротация).
/// </summary>
public sealed class WorldSave
{
    public int Version { get; set; } = 1;
    public int Seed { get; set; }
    public DateTime Saved { get; set; }
    /// <summary>Правки ландшафта: [x, y, z, радиус, величина].</summary>
    public List<float[]> Edits { get; set; } = [];
    public List<long> FloraGone { get; set; } = [];
    public List<StructureSave> Structures { get; set; } = [];
    public Dictionary<string, PlayerSave> Players { get; set; } = [];

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static WorldSave? Load(string path)
    {
        if (!File.Exists(path)) return null;
        return JsonSerializer.Deserialize<WorldSave>(File.ReadAllText(path), Options);
    }

    public void Save(string path, int keepBackups = 5)
    {
        Saved = DateTime.UtcNow;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
        if (File.Exists(path))
        {
            for (int i = keepBackups - 1; i >= 1; i--)
                if (File.Exists($"{path}.bak{i}")) File.Move($"{path}.bak{i}", $"{path}.bak{i + 1}", true);
            if (keepBackups > 0) File.Copy(path, $"{path}.bak1", true);
        }
        File.Move(tmp, path, true);
    }
}

public sealed record StructureSave(long Id, string Item, float X, float Y, float Z, float Yaw);

public sealed class PlayerSave
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public double Health { get; set; }
    public double Hunger { get; set; }
    /// <summary>Слоты по порядку: ключ предмета или null, количество.</summary>
    public List<string?> Items { get; set; } = [];
    public List<int> Counts { get; set; } = [];
}
