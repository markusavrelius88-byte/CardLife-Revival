using CardLife.Core.Data;
using CardLife.Core.Models;
using CardLife.Core.Saves;

// CardLife.Tools — консольные утилиты поверх CardLife.Core.
// Путь к игре: --game <папка> или переменная CARDLIFE_GAME, по умолчанию ..\..\game от репозитория.

string game = GetOption("--game") ?? Environment.GetEnvironmentVariable("CARDLIFE_GAME") ?? FindDefaultGame();
string cmd = args.FirstOrDefault(a => !a.StartsWith("--")) ?? "help";

switch (cmd)
{
    case "gamedata":
    {
        var mods = GetOption("--mods")?.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var set = GameDataSet.Load(game, args.Contains("--server"), mods);
        Console.WriteLine($"Layers: {string.Join(", ", set.LayerNames)}; records: {set.Records.Count}");
        foreach (var e in set.Errors) Console.WriteLine("ERROR " + e);
        foreach (var (type, byKey) in set.Resolved.OrderBy(p => p.Key))
            Console.WriteLine($"  {type,-40} {byKey.Count,5}");
        var withDefault = set.Records.Where(r => r.Key == "Default").Select(r => r.Type).ToHashSet();
        var noDefault = set.Resolved.Keys.Where(t => !withDefault.Contains(t)).OrderBy(t => t).ToList();
        if (noDefault.Count > 0) Console.WriteLine($"Types without Default (own loaders in the game): {string.Join(", ", noDefault)}");
        break;
    }
    case "get":
    {
        var set = GameDataSet.Load(game);
        string type = args[1], key = args[2];
        var obj = set.Get(type, key);
        Console.WriteLine(obj == null ? "not found" : System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        break;
    }
    case "models":
    {
        var models = ExportedModel.LoadAll(Path.Combine(game, "GameData"));
        Console.WriteLine($"Models: {models.Count}");
        foreach (var m in models.Take(args.Contains("--all") ? int.MaxValue : 10))
            Console.WriteLine($"  {m.Name,-40} parts={m.Parts.Count} missingPng={m.Parts.Count(p => !File.Exists(p.OutlineFullPath))}");
        break;
    }
    case "save-info":
    {
        string db = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : SaveDatabase.FindOfflineDatabases().FirstOrDefault()
            ?? throw new FileNotFoundException("No OffLineDB_*.db found in %LocalLow%\\CardLife\\CardLife");
        using var save = SaveDatabase.OpenReadOnly(db);
        Console.WriteLine($"Database: {Path.GetFileName(db)}");
        foreach (var (table, count) in save.TableCounts()) Console.WriteLine($"  {table,-24} {count,8}");
        var t = save.TerrainStats();
        Console.WriteLine($"Terrain cells: {t.Cells}, decompressed OK: {t.DecompressedOk}, size column matches: {t.SizeMatches}, bytes {t.CompressedBytes} -> {t.RawBytes}");
        break;
    }
    case "sql":
    {
        // Только чтение: база открывается в режиме ReadOnly.
        using var save = SaveDatabase.OpenReadOnly(args[1]);
        using var q = save.Connection.CreateCommand();
        q.CommandText = args[2];
        using var r = q.ExecuteReader();
        Console.WriteLine(string.Join(" | ", Enumerable.Range(0, r.FieldCount).Select(r.GetName)));
        while (r.Read())
            Console.WriteLine(string.Join(" | ", Enumerable.Range(0, r.FieldCount).Select(i => r.IsDBNull(i) ? "NULL" : r.GetValue(i) is byte[] b ? $"<{b.Length} bytes>" : r.GetValue(i).ToString())));
        break;
    }
    default:
        Console.WriteLine("Usage: CardLife.Tools [--game <dir>] gamedata [--server] [--mods A,B] | get <Type> <Key> | models [--all] | save-info [db] | sql <db> \"<SELECT ...>\"");
        break;
}

string? GetOption(string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static string FindDefaultGame()
{
    for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, "game", "GameData"))) return Path.Combine(d.FullName, "game");
    throw new DirectoryNotFoundException("Game folder not found: pass --game <dir>");
}
