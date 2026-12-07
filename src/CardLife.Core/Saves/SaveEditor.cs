using CardLife.Core.Data;
using Microsoft.Data.Sqlite;

namespace CardLife.Core.Saves;

public sealed record InventoryRow(string PublicId, long GameId, string ItemHashId, long Count, long UniqueId, long SlotIndex, string? ResourcesUsed, long? VersionId);

/// <summary>
/// Правка инвентаря в OffLineDB_*.db так же, как это делает сервер игры (всё ниже — из декомпилированного сервера):
/// <list type="bullet">
/// <item>запись — Requests.Offline.Server.OfflineSaveInventoryRequest: INSERT (PublicID, itemHashId, uniqueId,
///   itemCount, gameId, resourcesUsedHashId, slotIndex, versionId); удаление — OfflineDeleteInventoryRequest по uniqueId+gameId;</item>
/// <item>uniqueId — GameServer.UniqueIds.UniqueIdUtility.GetNewInventoryUniqueId: счётчик globaldata 'inventoryuid' + 1,
///   общий для инвентаря, сундуков (storagechests.resourceId), крафта, подбора;</item>
/// <item>слоты (Utilities.GameConstants): 0–9 панель быстрого доступа, 10–49 рюкзак, 50–60 экипировка;</item>
/// <item>стопка (InventoryUtility.GetStackCapTotalAmount): для классов с IStackableResourceData
///   ItemsPerUnit × CharacterBaseStats.InventoryResourceCountCap (99), для остальных 1; количество в базе — во фрагментах;</item>
/// <item>при загрузке (ServerInventoryLoadingEngine) предмет в занятом слоте переносится в первый свободный, а если его нет —
///   удаляется из базы. Поэтому редактор кладёт предметы только в свободные слоты 0–49 и отказывается, если места не хватает.</item>
/// </list>
/// Перед любой правкой делается снимок «before-edit» (как у плагина), игра должна быть закрыта.
/// </summary>
public sealed class SaveEditor : IDisposable
{
    public const int StorageSlots = 50;

    /// <summary>Типы с IStackableResourceData (проверено по классам *Data в Assembly-CSharp).</summary>
    public static readonly HashSet<string> StackableTypes =
        ["Structure", "TerrainResource", "FloraResource", "CreatureResource", "CraftingMat", "UsableResource", "Projectile"];

    private readonly SaveDatabase _db;
    private readonly ItemCatalog _catalog;
    private readonly int _countCap;
    public string DbPath { get; }
    public string? SnapshotPath { get; private set; }

    private SaveEditor(string dbPath, SaveDatabase db, ItemCatalog catalog, int countCap)
    {
        DbPath = dbPath; _db = db; _catalog = catalog; _countCap = countCap;
    }

    public static SaveEditor Open(string dbPath, ItemCatalog catalog, GameDataSet data, bool snapshot = true)
    {
        if (SaveBackups.GameIsRunning()) throw new InvalidOperationException("Закройте игру (Cardlife.exe и CardlifeGameServer.exe) перед правкой сохранения.");
        string? snap = null;
        if (snapshot)
        {
            string dir = SaveBackups.BackupDir(dbPath);
            Directory.CreateDirectory(dir);
            snap = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-before-edit.db");
            File.Copy(dbPath, snap, false);
        }
        var stats = data.Get("CharacterBaseStats", "Default");
        int cap = stats != null && stats.TryGetValue("InventoryResourceCountCap", out var c) ? Convert.ToInt32(c) : 99;
        return new SaveEditor(dbPath, SaveDatabase.OpenReadWrite(dbPath), catalog, cap) { SnapshotPath = snap };
    }

    public static string HostId(string dbPath) => Path.GetFileNameWithoutExtension(dbPath).Replace("OffLineDB_", "");

    public long StackCap(ItemInfo item) => StackableTypes.Contains(item.Type) ? (long)item.ItemsPerUnit * _countCap : 1;

    /// <summary>Номер мира: единственный gameId в базе (иначе нужно указать явно).</summary>
    public long ResolveGameId(long? requested)
    {
        if (requested != null) return requested.Value;
        var ids = new SortedSet<long>();
        foreach (var table in new[] { "userlogin", "inventory", "globaldata" })
            using (var q = Cmd($"SELECT DISTINCT gameId FROM {table}"))
            using (var r = q.ExecuteReader())
                while (r.Read()) ids.Add(r.GetInt64(0));
        return ids.Count == 1 ? ids.Min : throw new InvalidOperationException(
            ids.Count == 0 ? "В базе нет ни одного мира" : $"В базе несколько миров ({string.Join(", ", ids)}): укажите --game N");
    }

    public List<string> Players(long gameId)
    {
        var list = new List<string>();
        using var q = Cmd("SELECT publicId FROM userlogin WHERE gameId=$g ORDER BY loginTime", ("$g", gameId));
        using var r = q.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    public List<InventoryRow> Inventory(string publicId, long gameId)
    {
        var rows = new List<InventoryRow>();
        using var q = Cmd("SELECT PublicID, gameId, itemHashId, itemCount, uniqueId, slotIndex, resourcesUsedHashId, versionId " +
                          "FROM inventory WHERE PublicID=$p AND gameId=$g ORDER BY slotIndex", ("$p", publicId), ("$g", gameId));
        using var r = q.ExecuteReader();
        while (r.Read())
            rows.Add(new InventoryRow(r.GetString(0), r.GetInt64(1), r.GetString(2), r.GetInt64(3), r.GetInt64(4), r.GetInt64(5),
                r.IsDBNull(6) ? null : r.GetString(6), r.IsDBNull(7) ? null : r.GetInt64(7)));
        return rows;
    }

    /// <summary>Выдать <paramref name="units"/> единиц предмета (как в интерфейсе игры) в свободные слоты.</summary>
    /// <returns>Занятые слоты.</returns>
    public List<int> Give(string publicId, long gameId, ItemInfo item, long units)
    {
        if (units <= 0) throw new ArgumentOutOfRangeException(nameof(units));
        bool stackable = StackableTypes.Contains(item.Type);
        long cap = StackCap(item);
        long fragments = stackable ? units * item.ItemsPerUnit : units; // нескладываемые: units отдельных предметов по 1
        var used = Inventory(publicId, gameId).Where(r => r.SlotIndex is >= 0 and < StorageSlots).Select(r => (int)r.SlotIndex).ToHashSet();
        var free = Enumerable.Range(0, StorageSlots).Where(s => !used.Contains(s)).ToList();
        int need = (int)((fragments + cap - 1) / cap);
        if (need > free.Count)
            throw new InvalidOperationException($"Не хватает свободных слотов: нужно {need}, свободно {free.Count}. Игра удалила бы лишнее при загрузке.");

        using var tx = _db.Connection.BeginTransaction();
        long uid = NextUniqueIdBase(gameId);
        var slots = new List<int>();
        for (int i = 0; fragments > 0; i++)
        {
            long amount = Math.Min(cap, fragments);
            fragments -= amount;
            uid++;
            using (var ins = Cmd("INSERT INTO inventory (PublicID, itemHashId, uniqueId, itemCount, gameId, resourcesUsedHashId, slotIndex, versionId) " +
                                 "VALUES ($p, $h, $u, $c, $g, NULL, $s, NULL)",
                       ("$p", publicId), ("$h", item.HashId), ("$u", uid), ("$c", amount), ("$g", gameId), ("$s", free[i])))
            {
                ins.Transaction = tx;
                ins.ExecuteNonQuery();
            }
            slots.Add(free[i]);
        }
        SaveCounter(gameId, uid, tx);
        tx.Commit();
        return slots;
    }

    /// <summary>Удалить предмет из слота (как OfflineDeleteInventoryRequest — по uniqueId).</summary>
    public InventoryRow? Remove(string publicId, long gameId, int slot)
    {
        var row = Inventory(publicId, gameId).FirstOrDefault(r => r.SlotIndex == slot);
        if (row == null) return null;
        using var tx = _db.Connection.BeginTransaction();
        // Как сервер: OfflineDeleteInventoryRequest + OfflineDeleteDurabilityItemRequest (durability.itemId = uniqueId).
        // enchantments игра при удалении не трогает — здесь тоже.
        foreach (var sql in new[] { "DELETE FROM inventory WHERE uniqueId=$u AND gameId=$g", "DELETE FROM durability WHERE itemId=$u AND gameId=$g" })
        {
            using var del = Cmd(sql, ("$u", row.UniqueId), ("$g", gameId));
            del.Transaction = tx;
            del.ExecuteNonQuery();
        }
        tx.Commit();
        return row;
    }

    /// <summary>Текущий максимум: счётчик игры, но не меньше уже занятых id (на случай рассинхрона).</summary>
    private long NextUniqueIdBase(long gameId)
    {
        long counter = Scalar("SELECT inventoryCountValue FROM globaldata WHERE inventoryCountKey='inventoryuid' AND gameId=$g", gameId);
        long inv = Scalar("SELECT MAX(uniqueId) FROM inventory WHERE gameId=$g", gameId);
        long chest = Scalar("SELECT MAX(resourceId) FROM storagechests WHERE gameId=$g", gameId);
        return Math.Max(counter, Math.Max(inv, chest));
    }

    private void SaveCounter(long gameId, long value, SqliteTransaction tx)
    {
        using var up = Cmd("UPDATE globaldata SET inventoryCountValue=$v WHERE inventoryCountKey='inventoryuid' AND gameId=$g", ("$v", value), ("$g", gameId));
        up.Transaction = tx;
        if (up.ExecuteNonQuery() > 0) return;
        using var ins = Cmd("INSERT INTO globaldata (inventoryCountKey, inventoryCountValue, gameId) VALUES ('inventoryuid', $v, $g)", ("$v", value), ("$g", gameId));
        ins.Transaction = tx;
        ins.ExecuteNonQuery();
    }

    private long Scalar(string sql, long gameId)
    {
        using var q = Cmd(sql, ("$g", gameId));
        var v = q.ExecuteScalar();
        return v is null or DBNull ? 0 : Convert.ToInt64(v);
    }

    private SqliteCommand Cmd(string sql, params (string Name, object Value)[] ps)
    {
        var c = _db.Connection.CreateCommand();
        c.CommandText = sql;
        foreach (var (n, v) in ps) c.Parameters.AddWithValue(n, v);
        return c;
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
    }
}
