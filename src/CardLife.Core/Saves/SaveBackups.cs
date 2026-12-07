using System.Diagnostics;

namespace CardLife.Core.Saves;

public sealed record BackupEntry(string Path, DateTime Time, string Label, long Size);

/// <summary>
/// Снимки, которые делает плагин (src/CardLife.Revival/SaveBackups.cs):
/// &lt;папка данных&gt;\Backups\OffLineDB_&lt;id&gt;\yyyyMMdd-HHmmss-&lt;метка&gt;.db (+ .data — файл учётной записи на тот момент).
/// Восстановление: только при закрытой игре; текущая база сначала сохраняется как снимок «before-restore».
/// </summary>
public static class SaveBackups
{
    public static string BackupDir(string dbPath) =>
        Path.Combine(Path.GetDirectoryName(dbPath)!, "Backups", Path.GetFileNameWithoutExtension(dbPath));

    public static List<BackupEntry> List(string dbPath)
    {
        string dir = BackupDir(dbPath);
        if (!Directory.Exists(dir)) return [];
        var result = new List<BackupEntry>();
        foreach (var f in Directory.GetFiles(dir, "*.db"))
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(f); // 20261207-173125-manual
            var parts = name.Split('-', 3);
            if (parts.Length < 2 || !DateTime.TryParseExact(parts[0] + parts[1], "yyyyMMddHHmmss",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t))
                t = File.GetLastWriteTime(f);
            result.Add(new BackupEntry(f, t, parts.Length > 2 ? parts[2] : "", new FileInfo(f).Length));
        }
        return result.OrderByDescending(b => b.Time).ToList();
    }

    public static bool GameIsRunning() =>
        Process.GetProcessesByName("Cardlife").Length > 0 || Process.GetProcessesByName("CardlifeGameServer").Length > 0;

    /// <returns>Путь снимка текущей базы, сделанного перед восстановлением.</returns>
    public static string Restore(string dbPath, string backupPath)
    {
        if (GameIsRunning()) throw new InvalidOperationException("Закройте игру (Cardlife.exe и CardlifeGameServer.exe) перед восстановлением.");
        if (!File.Exists(backupPath)) throw new FileNotFoundException(backupPath);
        string dir = BackupDir(dbPath);
        Directory.CreateDirectory(dir);
        string safety = System.IO.Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-before-restore.db");
        if (File.Exists(dbPath)) File.Copy(dbPath, safety, false);
        foreach (var side in new[] { "-journal", "-wal", "-shm" }) // остатки журнала от аварийного выхода не должны примениться к снимку
            if (File.Exists(dbPath + side)) File.Move(dbPath + side, safety + side);
        File.Copy(backupPath, dbPath, true);
        return safety;
    }
}
