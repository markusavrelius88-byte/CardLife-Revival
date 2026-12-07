using CardLife.Core.Data;
using CardLife.Core.Json;
using CardLife.Core.Models;
using CardLife.Core.Saves;

namespace CardLife.Core.Tests;

/// <summary>Путь к копии игры: переменная CARDLIFE_GAME или папка game\ выше по дереву от тестов.
/// Тесты на файлах игры пропускаются (проходят без проверок), если игры нет — в репозитории её нет.</summary>
internal static class GameFiles
{
    public static readonly string? Root = Find();

    private static string? Find()
    {
        var env = Environment.GetEnvironmentVariable("CARDLIFE_GAME");
        if (env != null && Directory.Exists(Path.Combine(env, "GameData"))) return env;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "game", "GameData"))) return Path.Combine(d.FullName, "game");
        return null;
    }
}

public class LenientJsonTests
{
    [Fact]
    public void ParsesStandardJson()
    {
        var o = LenientJson.ParseObject("""{"a": 1, "b": [true, null, "x\"y"], "c": {"d": -2.5e1}}""");
        Assert.Equal(1L, o["a"]);
        Assert.Equal(new object?[] { true, null, "x\"y" }, (List<object?>)o["b"]!);
        Assert.Equal(-25.0, ((Dictionary<string, object?>)o["c"]!)["d"]);
    }

    [Fact]
    public void ToleratesMissingAndTrailingCommas()
    {
        // Как в GameData\GameSettings.json: пропущенная запятая и лишняя в конце.
        var o = LenientJson.ParseObject("{ \"a\": 1 \n \"b\": [1 2,], }");
        Assert.Equal(1L, o["a"]);
        Assert.Equal(2, ((List<object?>)o["b"]!).Count);
    }

    [Fact]
    public void ReportsPosition()
    {
        var e = Assert.Throws<FormatException>(() => LenientJson.Parse("{\n \"a\": ?}"));
        Assert.Contains("line 2", e.Message);
    }
}

public class GameDataTests
{
    [Fact]
    public void OverwriteMergesObjectsAndReplacesArrays()
    {
        var target = LenientJson.ParseObject("""{"a": 1, "o": {"x": 1, "y": 2}, "arr": [1, 2, 3]}""");
        GameDataSet.Overwrite(target, LenientJson.ParseObject("""{"o": {"y": 5}, "arr": [9]}"""));
        Assert.Equal(1L, target["a"]);
        var o = (Dictionary<string, object?>)target["o"]!;
        Assert.Equal(1L, o["x"]);
        Assert.Equal(5L, o["y"]);
        Assert.Single((List<object?>)target["arr"]!);
    }

    [Fact]
    public void DefaultsThenLayersInOrder()
    {
        string root = Path.Combine(Path.GetTempPath(), "cl-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "GameData"));
            Directory.CreateDirectory(Path.Combine(root, "Mods", "M"));
            File.WriteAllText(Path.Combine(root, "GameData", "T.json"),
                """{"Default": {"Type": "T", "Data": {"hp": 10, "speed": 1}}, "Wolf": {"Type": "T", "Data": {"hp": 50}}}""");
            File.WriteAllText(Path.Combine(root, "Mods", "M", "T.json"),
                """{"Wolf": {"Type": "T", "Data": {"speed": 3}}, "Empty": {}}""");
            var set = GameDataSet.Load(root, mods: ["M"]);
            var wolf = set.Get("T", "Wolf")!;
            Assert.Equal(50L, wolf["hp"]);
            Assert.Equal(3L, wolf["speed"]);
            Assert.Null(set.Get("T", "Empty"));
            Assert.Empty(set.Errors);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void BrokenModIsDroppedWhole()
    {
        string root = Path.Combine(Path.GetTempPath(), "cl-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "GameData"));
            Directory.CreateDirectory(Path.Combine(root, "Mods", "Bad"));
            File.WriteAllText(Path.Combine(root, "GameData", "T.json"), """{"A": {"Type": "T", "Data": {"v": 1}}}""");
            File.WriteAllText(Path.Combine(root, "Mods", "Bad", "a.json"), """{"A": {"Type": "T", "Data": {"v": 2}}}""");
            File.WriteAllText(Path.Combine(root, "Mods", "Bad", "b.json"), """{"A": {"Type": "T", "Data": {"v": }}""");
            var set = GameDataSet.Load(root, mods: ["Bad"]);
            Assert.Equal(1L, set.Get("T", "A")!["v"]);
            Assert.Single(set.Errors);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void AllGameFilesParse()
    {
        if (GameFiles.Root == null) return;
        var set = GameDataSet.Load(GameFiles.Root, isServer: true);
        Assert.Empty(set.Errors);
        Assert.True(set.Records.Count > 4000);
        Assert.True(set.Resolved["Recipe"].Count > 0);
        Assert.NotNull(set.Get("DayNight", "DayNight") ?? set.Resolved.Values.SelectMany(v => v.Values).FirstOrDefault());
    }

    [Fact]
    public void BundledCreativeModLoads()
    {
        if (GameFiles.Root == null || !Directory.Exists(Path.Combine(GameFiles.Root, "Mods", "CreativeMode"))) return;
        var set = GameDataSet.Load(GameFiles.Root, mods: ["CreativeMode"]);
        Assert.Empty(set.Errors);
        Assert.Equal(2, set.LayerNames.Count);
    }
}

public class ModelTests
{
    [Fact]
    public void AllModelsHaveOutlines()
    {
        if (GameFiles.Root == null) return;
        var models = ExportedModel.LoadAll(Path.Combine(GameFiles.Root, "GameData"));
        Assert.True(models.Count >= 200);
        var missing = models.SelectMany(m => m.Parts).Where(p => p.OutlinePath != "" && !File.Exists(p.OutlineFullPath))
                            .Select(p => p.OutlinePath).ToList();
        // Известно: 6 деталей PC_FK ссылаются на PNG с другим написанием имени, чем файлы на диске
        // (Leg_R__mirror_Leg_L.png ↔ Leg_R__mirror__Leg_L.png). Игра может строить модель из готовых
        // контуров (CraftingToolImporter.BuildModelFromOutline), а не из PNG — см. docs/NOTES.md.
        Assert.True(missing.All(p => p.StartsWith("ExportedModels/PC_FK/")) && missing.Count <= 6,
            "Missing: " + string.Join(", ", missing.Take(10)));
    }

    [Fact]
    public void PlayerModelHierarchy()
    {
        if (GameFiles.Root == null) return;
        var pc = ExportedModel.LoadAll(Path.Combine(GameFiles.Root, "GameData")).Single(m => m.Name == "PC_FK");
        Assert.Equal(26, pc.Parts.Count);
        var names = pc.Parts.Select(p => p.Name).ToHashSet();
        Assert.All(pc.Parts, p => Assert.True(p.Parent == "Root" || names.Contains(p.Parent), p.Name));
        Assert.Contains(pc.ChildrenOf("Head_Front__drawn"), p => p.Name.StartsWith("Hair_Front"));

        // Эвристика поиска PNG: зеркальные руки/ноги и вставки волос находятся; у Torso_Back_L файла на диске нет.
        var unresolved = pc.Parts.Where(p => p.FindOutlineFile() == null).Select(p => p.Name).ToList();
        Assert.Equal(["Torso_Back_L__inset__SA_XY_Chest_Front"], unresolved);
        Assert.EndsWith("Hair_R__inset__SA_Y_Hair_Front__MP_XY_Head_Front.png",
            pc.Parts.Single(p => p.Name.StartsWith("Hair_R")).FindOutlineFile());
        // Правило игры (IsInset: вторая секция по "__" равна "inset"): "Hair_R__inset_Hair_Front__…" — не вставка.
        Assert.Equal(["Head_Back__inset__SA_XY", "Torso_Back_L__inset__SA_XY_Chest_Front"],
            pc.Parts.Where(p => p.IsInset).Select(p => p.Name).Order());
    }
}

public class SaveTests
{
    [Fact]
    public void Lz4RoundTrip()
    {
        var data = Enumerable.Range(0, 10000).Select(i => (byte)(i % 7 == 0 ? i : 0)).ToArray();
        var packed = SaveDatabase.Compress(data);
        Assert.True(packed.Length < data.Length);
        Assert.Equal(data, SaveDatabase.TryDecompress(packed));
    }

    /// <summary>Таблицы и колонки реальной базы совпадают со схемой из docs/SAVE_FORMAT.md (выписана из кода игры).</summary>
    [Fact]
    public void RealSaveMatchesDocumentedSchema()
    {
        var db = SaveDatabase.FindOfflineDatabases().FirstOrDefault();
        string? doc = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null && doc == null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "docs", "SAVE_FORMAT.md"))) doc = Path.Combine(d.FullName, "docs", "SAVE_FORMAT.md");
        if (db == null || doc == null) return;

        var documented = new Dictionary<string, HashSet<string>>();
        var text = File.ReadAllText(doc);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                     text, @"CREATE TABLE IF NOT EXISTS [`""]?(\w+)[`""]?\s*\((.*?)\n\);", System.Text.RegularExpressions.RegexOptions.Singleline))
        {
            var cols = m.Groups[2].Value.Split('\n').Select(l => l.Trim())
                .Where(l => l.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(l, @"^(PRIMARY\s+KEY|UNIQUE|CONSTRAINT|FOREIGN\s+KEY)\b\s*\(?", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                .Select(l => l.Split(' ', '\t')[0].Trim('`', '"')).ToHashSet();
            documented[m.Groups[1].Value] = cols;
        }
        Assert.True(documented.Count >= 10, $"parsed {documented.Count} tables from SAVE_FORMAT.md");

        string copy = Path.Combine(Path.GetTempPath(), "cl-save-" + Guid.NewGuid().ToString("N") + ".db");
        File.Copy(db, copy);
        try
        {
            using (var save = SaveDatabase.OpenReadOnly(copy))
            {
                var problems = new List<string>();
                foreach (var table in save.Tables().Where(t => t != "sqlite_sequence"))
                {
                    if (!documented.TryGetValue(table, out var want)) { problems.Add($"{table}: not documented"); continue; }
                    using var cmd = save.Connection.CreateCommand();
                    cmd.CommandText = $"PRAGMA table_info(\"{table}\")";
                    var actual = new HashSet<string>();
                    using (var r = cmd.ExecuteReader()) while (r.Read()) actual.Add(r.GetString(1));
                    if (!actual.SetEquals(want)) problems.Add($"{table}: db [{string.Join(",", actual.Order())}] doc [{string.Join(",", want.Order())}]");
                }
                Assert.True(problems.Count == 0, string.Join("\n", problems));
            }
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
        finally { File.Delete(copy); }
    }

    [Fact]
    public void RealSaveTerrainDecompresses()
    {
        // Копия реальной базы: тест не меняет оригинал (открытие только для чтения, плюс копия во временную папку).
        var db = SaveDatabase.FindOfflineDatabases().FirstOrDefault();
        if (db == null) return;
        string copy = Path.Combine(Path.GetTempPath(), "cl-save-" + Guid.NewGuid().ToString("N") + ".db");
        File.Copy(db, copy);
        try
        {
            using (var save = SaveDatabase.OpenReadOnly(copy))
            {
                Assert.Contains("terrain", save.Tables());
                var t = save.TerrainStats();
                Assert.Equal(t.Cells, t.DecompressedOk);
                Assert.Equal(t.Cells, t.SizeMatches); // size = длина сжатого блоба
            }
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
        finally { File.Delete(copy); }
    }
}
