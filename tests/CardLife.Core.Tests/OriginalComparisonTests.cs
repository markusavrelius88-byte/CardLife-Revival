using System.Collections;
using System.Reflection;
using CardLife.Core.Json;
using CardLife.Core.Saves;

namespace CardLife.Core.Tests;

/// <summary>
/// Сверка с оригиналом: код игры загружается из копии игры пользователя (game\Cardlife_Data\Managed) через
/// рефлексию и не копируется в репозиторий. Используются только классы без зависимостей от Unity:
/// MiniJson.Json (разбор GameData) и LZ4Sharp.LZ4 (блобы сохранений) из Assembly-CSharp-firstpass.dll.
/// Без игры тесты проходят без проверок.
/// </summary>
public class OriginalComparisonTests
{
    private static readonly Lazy<Assembly?> Firstpass = new(LoadFirstpass);

    private static Assembly? LoadFirstpass()
    {
        if (GameFiles.Root == null) return null;
        string managed = Path.Combine(GameFiles.Root, "Cardlife_Data", "Managed");
        string path = Path.Combine(managed, "Assembly-CSharp-firstpass.dll");
        if (!File.Exists(path)) return null;
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string f = Path.Combine(managed, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(f) ? Assembly.LoadFrom(f) : null;
        };
        return Assembly.LoadFrom(path);
    }

    private static object? GameJson(string text) =>
        Firstpass.Value!.GetType("MiniJson.Json", true)!.GetMethod("Deserialize", [typeof(string)])!.Invoke(null, [text]);

    [Fact]
    public void JsonMatchesGameParserOnAllGameData()
    {
        if (Firstpass.Value == null) return;
        var files = Directory.GetFiles(GameFiles.Root!, "*.json", SearchOption.AllDirectories)
            .Where(f => f.Contains($"{Path.DirectorySeparatorChar}GameData{Path.DirectorySeparatorChar}") ||
                        f.Contains($"{Path.DirectorySeparatorChar}ServerGameData{Path.DirectorySeparatorChar}") ||
                        f.Contains($"{Path.DirectorySeparatorChar}Mods{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.True(files.Count > 100);
        var diffs = new List<string>();
        foreach (var f in files)
        {
            string text = File.ReadAllText(f);
            object? theirs = GameJson(text);
            object? ours;
            try { ours = LenientJson.Parse(text); } catch (FormatException e) { ours = null; if (theirs != null) diffs.Add($"{f}: ours failed: {e.Message}"); continue; }
            string? d = Diff(theirs, ours, "$");
            if (d != null) diffs.Add($"{Path.GetFileName(f)}: {d}");
        }
        Assert.True(diffs.Count == 0, string.Join("\n", diffs.Take(10)));
    }

    /// <summary>null — равны; иначе путь первого отличия.</summary>
    private static string? Diff(object? a, object? b, string path)
    {
        switch (a)
        {
            case null: return b == null ? null : $"{path}: game null";
            case IDictionary da when b is Dictionary<string, object?> db:
                if (da.Count != db.Count) return $"{path}: keys {da.Count} vs {db.Count}";
                foreach (DictionaryEntry e in da)
                {
                    if (!db.TryGetValue((string)e.Key, out var v)) return $"{path}.{e.Key}: missing";
                    var d = Diff(e.Value, v, $"{path}.{e.Key}");
                    if (d != null) return d;
                }
                return null;
            case IList la when b is List<object?> lb:
                if (la.Count != lb.Count) return $"{path}: length {la.Count} vs {lb.Count}";
                for (int i = 0; i < la.Count; i++) { var d = Diff(la[i], lb[i], $"{path}[{i}]"); if (d != null) return d; }
                return null;
            default:
                return Equals(a, b) ? null : $"{path}: game {a} ({a.GetType().Name}) vs ours {b} ({b?.GetType().Name})";
        }
    }

    private static Type Lz4 => Firstpass.Value!.GetType("LZ4Sharp.LZ4", true)!;

    [Fact]
    public void OurLz4IsReadableByGame()
    {
        if (Firstpass.Value == null) return;
        var data = Enumerable.Range(0, 50000).Select(i => (byte)(i * 31 % 251 < 40 ? i : 7)).ToArray();
        var ours = SaveDatabase.Compress(data);
        var unpacked = (byte[])Lz4.GetMethod("Decompress", [typeof(byte[])])!.Invoke(null, [ours])!;
        Assert.Equal(data, unpacked);
    }

    [Fact]
    public void GameLz4IsReadableByUs()
    {
        if (Firstpass.Value == null) return;
        var data = Enumerable.Range(0, 50000).Select(i => (byte)(i % 13 == 0 ? i : 0)).ToArray();
        var theirs = (byte[])Lz4.GetMethod("Compress", [typeof(byte[])])!.Invoke(null, [data])!;
        Assert.Equal(data, SaveDatabase.TryDecompress(theirs));
    }

    [Fact]
    public void RealSaveBlobsDecodeIdenticallyToGame()
    {
        if (Firstpass.Value == null) return;
        var db = SaveDatabase.FindOfflineDatabases().FirstOrDefault();
        if (db == null) return;
        string copy = Path.Combine(Path.GetTempPath(), "cl-save-" + Guid.NewGuid().ToString("N") + ".db");
        File.Copy(db, copy);
        try
        {
            using (var save = SaveDatabase.OpenReadOnly(copy))
            {
                using var cmd = save.Connection.CreateCommand();
                cmd.CommandText = "SELECT binaryData FROM terrain UNION ALL SELECT outlineData FROM buildings";
                using var r = cmd.ExecuteReader();
                var decompress = Lz4.GetMethod("Decompress", [typeof(byte[])])!;
                while (r.Read())
                {
                    var blob = (byte[])r[0];
                    Assert.Equal((byte[])decompress.Invoke(null, [blob])!, SaveDatabase.TryDecompress(blob));
                }
            }
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
        finally { File.Delete(copy); }
    }
}
