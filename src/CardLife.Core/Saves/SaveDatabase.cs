using K4os.Compression.LZ4;
using Microsoft.Data.Sqlite;

namespace CardLife.Core.Saves;

/// <summary>
/// Сохранение офлайн-мира: SQLite-база %LocalLow%\CardLife\CardLife\OffLineDB_&lt;PlayerId&gt;.db
/// (схема — docs/SAVE_FORMAT.md). Блобы terrain.binaryData и buildings.outlineData — сырой блок LZ4
/// без заголовка (LZ4Sharp.Compress; Requests.Offline.Server.OfflineSaveTerrainRequest,
/// OfflineSaveStructuresRequest); колонки size / outlineDataSize — длина СЖАТЫХ данных, исходная длина
/// нигде не хранится (игра распаковывает с растущим буфером, LZ4Decompressor*.Decompress(byte[])).
/// Содержимое распакованной ячейки terrain формирует voxelfarm.dll — формат не разобран.
/// </summary>
public sealed class SaveDatabase : IDisposable
{
    private readonly SqliteConnection _conn;

    private SaveDatabase(SqliteConnection conn) => _conn = conn;

    public static string DataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "CardLife", "CardLife");

    public static IEnumerable<string> FindOfflineDatabases(string? dir = null)
    {
        dir ??= DataDirectory;
        return Directory.Exists(dir)
            ? Directory.GetFiles(dir, "OffLineDB_*.db").OrderByDescending(File.GetLastWriteTimeUtc)
            : [];
    }

    /// <summary>Только чтение, без изменений файла (игра может держать его открытым).</summary>
    public static SaveDatabase OpenReadOnly(string path)
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        conn.Open();
        return new SaveDatabase(conn);
    }

    /// <summary>Открыть на запись. Только для SaveEditor: игра должна быть закрыта.</summary>
    public static SaveDatabase OpenReadWrite(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException(path);
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
        conn.Open();
        return new SaveDatabase(conn);
    }

    public SqliteConnection Connection => _conn;

    public List<string> Tables()
    {
        var list = new List<string>();
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' ORDER BY name";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    public List<(string Table, long Count)> TableCounts()
    {
        var result = new List<(string, long)>();
        foreach (var t in Tables())
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM \"{t.Replace("\"", "\"\"")}\"";
            result.Add((t, (long)cmd.ExecuteScalar()!));
        }
        return result;
    }

    public sealed record TerrainSummary(int Cells, int DecompressedOk, int SizeMatches, long CompressedBytes, long RawBytes);

    public TerrainSummary TerrainStats()
    {
        int cells = 0, ok = 0, sizeOk = 0; long comp = 0, raw = 0;
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "SELECT binaryData, size FROM terrain";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            cells++;
            var blob = (byte[])r[0];
            comp += blob.Length;
            if (r.GetInt64(1) == blob.Length) sizeOk++;
            var data = TryDecompress(blob);
            if (data != null) { ok++; raw += data.Length; }
        }
        return new TerrainSummary(cells, ok, sizeOk, comp, raw);
    }

    /// <summary>Распаковка сырого блока LZ4 неизвестного размера (как игра: буфер ×4, пока не хватит).</summary>
    public static byte[]? TryDecompress(byte[] compressed, int maxSize = 256 * 1024 * 1024)
    {
        for (long size = Math.Max(64, (long)compressed.Length * 4); size <= maxSize; size *= 4)
        {
            var buffer = new byte[size];
            int n = LZ4Codec.Decode(compressed, 0, compressed.Length, buffer, 0, buffer.Length);
            if (n >= 0) return buffer.AsSpan(0, n).ToArray();
        }
        return null;
    }

    /// <summary>Сжатие в тот же формат, что пишет игра (сырой блок LZ4).</summary>
    public static byte[] Compress(byte[] data)
    {
        var buffer = new byte[LZ4Codec.MaximumOutputSize(data.Length)];
        int n = LZ4Codec.Encode(data, 0, data.Length, buffer, 0, buffer.Length);
        return buffer.AsSpan(0, n).ToArray();
    }

    public void Dispose() => _conn.Dispose();
}
