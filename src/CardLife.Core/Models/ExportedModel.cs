using System.Globalization;
using CardLife.Core.Data;

namespace CardLife.Core.Models;

public readonly record struct Vec2(double X, double Y);
public readonly record struct Vec3(double X, double Y, double Z);
public readonly record struct Rgba(byte R, byte G, byte B, byte A);

/// <summary>
/// Деталь модели из GameData\ExportedModels\...\*.json (Data.CraftedParts[]). Поля — как в файлах игры.
/// Иерархия по Parent ("Root" — корень). Контур — PNG по OutlinePath относительно GameData.
/// Гипотеза: LocalRotation — углы Эйлера в градусах (значения вида 9.445; проверить по коду
/// построения детали в Assembly-CSharp). Тип детали (drawn / disc / inset / mirror) и модификаторы
/// (MA_X, SA_XY, MP_X …) записаны в имени детали и файла после "__" — их смысл ещё не разобран.
/// </summary>
public sealed record ModelPart(
    string Name, string Parent, string OutlinePath, string OutlineFullPath, string Texture, string CardType,
    Rgba Color, Vec3 LocalPosition, Vec3 LocalRotation, double PixelDensity, double VerticesZOffset, Vec2 MinUv, Vec2 MaxUv)
{
    /// <summary>Рамка контура детали в её координатах, как её сохранила игра (CraftedPartData.minVertex/maxVertex).</summary>
    public Vec2 MinVertex { get; init; }
    public Vec2 MaxVertex { get; init; }
    /// <summary>Поворот UV в градусах (CraftedPartData.uvAngleOffset, Quaternion.AngleAxis).</summary>
    public double UvAngleOffset { get; init; }

    /// <summary>Части имени после базового: ["drawn"], ["disc","MA_X","SA_Y"] и т.п.</summary>
    public string[] NameTags => Name.Split("__").Skip(1).ToArray();

    /// <summary>
    /// Вставка: вторая секция имени — "inset" (CraftingToolHierarchyParser.IsInset). Импорт ImportInsets: каждый внешний
    /// контур PNG — отдельный кусок. У обычной детали (ImportPng) игра берёт один внешний контур.
    /// </summary>
    public bool IsInset => NameTags.FirstOrDefault() == "inset";

    /// <summary>
    /// Файл контура: OutlineFullPath, а если его нет — PNG в той же папке, чьё имя совпадает без учёта "_"
    /// (в PC_FK: "Leg_R__mirror_Leg_L.png" в JSON, "Leg_R__mirror__Leg_L.png" на диске). Эвристика проекта,
    /// не поведение игры; null — файла нет (игра может брать готовый контур, см. NOTES.md).
    /// </summary>
    public string? FindOutlineFile()
    {
        if (File.Exists(OutlineFullPath)) return OutlineFullPath;
        string? dir = Path.GetDirectoryName(OutlineFullPath);
        if (dir == null || !Directory.Exists(dir)) return null;
        static string Key(string s) => Path.GetFileNameWithoutExtension(s).Replace("_", "").ToLowerInvariant();
        string want = Key(OutlineFullPath);
        var files = Directory.GetFiles(dir, "*.png");
        var exact = files.FirstOrDefault(f => Key(f) == want);
        if (exact != null) return exact;
        // PC_FK: "Hair_R__inset__SA_Y_Hair_Front__MP_XY.png" в JSON, "..._Head_Front.png" на диске — берём единственный
        // файл с тем же началом «Имя__тип» (тоже эвристика проекта).
        var sections = Path.GetFileNameWithoutExtension(OutlineFullPath).Split("__");
        if (sections.Length < 2) return null;
        string prefix = sections[0] + "__" + sections[1].Split('_')[0]; // "inset_Hair_Front" → тип "inset"
        var byPrefix = files.Where(f => Path.GetFileName(f).StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase)
                                        || Path.GetFileNameWithoutExtension(f).Equals(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
        return byPrefix.Count == 1 ? byPrefix[0] : null;
    }
}

public sealed record ExportedModel(string Name, string Type, string FilePath, List<ModelPart> Parts, double OutlineEditToleranceFactor)
{
    public IEnumerable<ModelPart> ChildrenOf(string parent) => Parts.Where(p => p.Parent == parent);

    /// <summary>Все модели из ExportedModels (каждый *.json внутри — файл GameData с одной или несколькими записями).</summary>
    public static List<ExportedModel> LoadAll(string gameDataDir)
    {
        var result = new List<ExportedModel>();
        foreach (var file in Directory.GetFiles(Path.Combine(gameDataDir, "ExportedModels"), "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            foreach (var rec in GameDataSet.ReadFile(file))
                if (rec.Data.ContainsKey("CraftedParts")) result.Add(FromRecord(rec, gameDataDir));
        return result;
    }

    public static ExportedModel FromRecord(GameDataRecord rec, string gameDataDir)
    {
        var parts = new List<ModelPart>();
        foreach (var item in rec.Data["CraftedParts"] as List<object?> ?? [])
        {
            if (item is not Dictionary<string, object?> p) continue;
            string outline = Str(p, "outlinePath");
            parts.Add(new ModelPart(
                Str(p, "name"), Str(p, "parent"), outline, ResolveOutline(gameDataDir, outline),
                Str(p, "texture"), Str(p, "cardType"), Color(p, "color"),
                V3(p, "localPosition"), V3(p, "localRotation"), Num(p, "pixelDensity"), Num(p, "verticesZOffset"),
                V2(p, "minUv"), V2(p, "maxUv"))
            { MinVertex = V2(p, "minVertex"), MaxVertex = V2(p, "maxVertex"), UvAngleOffset = Num(p, "uvAngleOffset") });
        }
        return new ExportedModel(rec.Key, rec.Type, rec.FileName, parts, Num(rec.Data, "outlineEditToleranceFactor"));
    }

    /// <summary>В файлах встречаются оба вида разделителей и ведущий "\" ("\\ExportedModels\\Armor\\Age01\\Heavy/SquireArmor/…").</summary>
    public static string ResolveOutline(string gameDataDir, string outlinePath)
    {
        string rel = outlinePath.Replace('\\', '/').TrimStart('/');
        return Path.GetFullPath(Path.Combine(gameDataDir, rel));
    }

    private static string Str(Dictionary<string, object?> d, string k) => d.TryGetValue(k, out var v) ? v as string ?? "" : "";

    internal static double Num(Dictionary<string, object?> d, string k) =>
        d.TryGetValue(k, out var v) ? v switch { long l => l, double x => x, string s => double.Parse(s, CultureInfo.InvariantCulture), _ => 0 } : 0;

    private static Dictionary<string, object?> Obj(Dictionary<string, object?> d, string k) =>
        d.TryGetValue(k, out var v) && v is Dictionary<string, object?> o ? o : [];

    private static Vec3 V3(Dictionary<string, object?> d, string k) { var o = Obj(d, k); return new(Num(o, "x"), Num(o, "y"), Num(o, "z")); }
    private static Vec2 V2(Dictionary<string, object?> d, string k) { var o = Obj(d, k); return new(Num(o, "x"), Num(o, "y")); }

    private static Rgba Color(Dictionary<string, object?> d, string k)
    {
        var o = Obj(d, k);
        if (o.Count == 0) return new Rgba(255, 255, 255, 255);
        return new((byte)Num(o, "r"), (byte)Num(o, "g"), (byte)Num(o, "b"), (byte)Num(o, "a"));
    }
}
