namespace CardLife.Core.Models;

/// <summary>
/// Текстуры материалов из проекта Unity, который AssetRipper экспортирует из установленной игры
/// (`ExportedProject\Assets`, папка `extracted\` вне git). Ассеты игры в репозиторий не попадают: здесь только
/// чтение этого экспорта.
/// <list type="bullet">
/// <item>Resources.Load("Materials/Card/M_AFlute_Face") → `Assets\Resources\Materials\Card\M_AFlute_Face.mat` (регистр
///   у AssetRipper другой, Windows его не различает);</item>
/// <item>в .mat (YAML) — `m_TexEnvs: _MainTex: m_Texture: {fileID: 2800000, guid: …}`;</item>
/// <item>guid → файл: строка `guid:` в `&lt;файл&gt;.meta`. Индекс строится один раз и кешируется рядом (guid-index.tsv).</item>
/// </list>
/// </summary>
public sealed class UnityMaterials
{
    public string AssetsDir { get; }
    private readonly Dictionary<string, string> _guidToFile;
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _matCache = new(StringComparer.OrdinalIgnoreCase);

    private UnityMaterials(string assetsDir, Dictionary<string, string> index) { AssetsDir = assetsDir; _guidToFile = index; }

    /// <summary>Открыть экспорт: папка Assets или любая из её родителей (ExportedProject, корень экспорта).</summary>
    public static UnityMaterials? TryOpen(string? dir)
    {
        if (dir == null) return null;
        foreach (var cand in new[] { dir, Path.Combine(dir, "Assets"), Path.Combine(dir, "ExportedProject", "Assets") })
            if (Directory.Exists(Path.Combine(cand, "Resources"))) return new UnityMaterials(Path.GetFullPath(cand), LoadIndex(cand));
        return null;
    }

    private static Dictionary<string, string> LoadIndex(string assets)
    {
        string cache = Path.Combine(assets, "..", "guid-index.tsv");
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(cache))
        {
            foreach (var line in File.ReadLines(cache))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0) map[line[..tab]] = line[(tab + 1)..];
            }
            return map;
        }
        foreach (var meta in Directory.EnumerateFiles(assets, "*.meta", SearchOption.AllDirectories))
        {
            string? guid = null;
            foreach (var line in File.ReadLines(meta))
                if (line.StartsWith("guid: ", StringComparison.Ordinal)) { guid = line[6..].Trim(); break; }
            if (guid != null) map[guid] = Path.GetRelativePath(assets, meta[..^5]);
        }
        File.WriteAllLines(cache, map.Select(p => p.Key + "\t" + p.Value));
        return map;
    }

    /// <summary>Текстуры материала: имя свойства (_MainTex, _BumpMap…) → полный путь к файлу. Пусто, если материала нет.</summary>
    public IReadOnlyDictionary<string, string> Textures(string resourcePath)
    {
        if (_matCache.TryGetValue(resourcePath, out var cached)) return cached;
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string mat = Path.Combine(AssetsDir, "Resources", resourcePath.Replace('/', Path.DirectorySeparatorChar) + ".mat");
        if (File.Exists(mat))
        {
            bool inTex = false;
            string? prop = null;
            foreach (var raw in File.ReadLines(mat))
            {
                string line = raw.TrimEnd();
                if (line.Trim() == "m_TexEnvs:") { inTex = true; continue; }
                if (!inTex) continue;
                if (line.StartsWith("    m_", StringComparison.Ordinal) && !line.StartsWith("     ", StringComparison.Ordinal)) break; // следующий раздел (m_Floats…)
                string t = line.Trim();
                if (t.StartsWith("- ", StringComparison.Ordinal)) t = t[2..]; // старый формат списка
                if (t.EndsWith(':') && t.StartsWith('_')) { prop = t[..^1]; continue; }
                if (prop != null && t.StartsWith("m_Texture:", StringComparison.Ordinal))
                {
                    int g = t.IndexOf("guid: ", StringComparison.Ordinal);
                    if (g > 0)
                    {
                        string guid = t[(g + 6)..].Split(',', '}')[0].Trim();
                        if (_guidToFile.TryGetValue(guid, out var rel)) result[prop] = Path.Combine(AssetsDir, rel);
                    }
                    prop = null;
                }
            }
        }
        _matCache[resourcePath] = result;
        return result;
    }

    /// <summary>Основная текстура (_MainTex) материала или null.</summary>
    public string? MainTexture(string? resourcePath) =>
        resourcePath != null && Textures(resourcePath).TryGetValue("_MainTex", out var p) ? p : null;
}
