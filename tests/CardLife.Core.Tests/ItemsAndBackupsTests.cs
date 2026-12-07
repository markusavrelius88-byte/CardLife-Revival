using CardLife.Core.Data;
using CardLife.Core.Saves;

namespace CardLife.Core.Tests;

public class ItemCatalogTests
{
    [Fact]
    public void CatalogResolvesKnownItemsWithoutDuplicateIds()
    {
        if (GameFiles.Root == null) return;
        var cat = ItemCatalog.Build(GameDataSet.Load(GameFiles.Root), Localization.Load(GameFiles.Root, "English"));
        Assert.Empty(cat.DuplicateIds);
        Assert.True(cat.Count > 300);
        var sand = cat.Find("00483d2f")!; // из TerrainResources.json
        Assert.Equal("SandResource", sand.Key);
        Assert.Equal("Sand", sand.Name);
        Assert.Equal(10, sand.ItemsPerUnit);
        Assert.Equal("Tool", cat.Find("0b78740e")!.Type);
    }

    [Fact]
    public void RealSaveItemsAreAllKnown()
    {
        if (GameFiles.Root == null) return;
        var db = SaveDatabase.FindOfflineDatabases().FirstOrDefault();
        if (db == null) return;
        var cat = ItemCatalog.Build(GameDataSet.Load(GameFiles.Root), Localization.Load(GameFiles.Root));
        string copy = Path.Combine(Path.GetTempPath(), "cl-save-" + Guid.NewGuid().ToString("N") + ".db");
        File.Copy(db, copy);
        try
        {
            using (var save = SaveDatabase.OpenReadOnly(copy))
            {
                using var q = save.Connection.CreateCommand();
                q.CommandText = "SELECT DISTINCT itemHashId FROM inventory";
                using var r = q.ExecuteReader();
                while (r.Read()) Assert.True(cat.Find(r.GetString(0)) != null, "unknown item " + r.GetString(0));
            }
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
        finally { File.Delete(copy); }
    }
}

public class SaveEditorTests
{
    [Fact]
    public void GiveAndRemoveOnCopyOfRealSave()
    {
        if (GameFiles.Root == null || SaveBackups.GameIsRunning()) return;
        var src = SaveDatabase.FindOfflineDatabases().FirstOrDefault();
        if (src == null) return;
        var data = GameDataSet.Load(GameFiles.Root);
        var cat = ItemCatalog.Build(data, Localization.Load(GameFiles.Root, "English"));
        string dir = Path.Combine(Path.GetTempPath(), "cl-ed-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string db = Path.Combine(dir, Path.GetFileName(src));
        File.Copy(src, db);
        try
        {
            using (var ed = SaveEditor.Open(db, cat, data))
            {
                Assert.True(File.Exists(ed.SnapshotPath));
                long gameId = ed.ResolveGameId(null);
                string host = SaveEditor.HostId(db);
                var before = ed.Inventory(host, gameId);
                long maxUid = before.Max(r => r.UniqueId);
                using (var ro = SaveDatabase.OpenReadOnly(db)) // чтение без правки (окно CardLife.Manager)
                {
                    Assert.Contains(gameId, SaveEditor.Worlds(ro));
                    Assert.Equal(ed.Players(gameId), SaveEditor.Players(ro, gameId));
                    Assert.Equal(before, SaveEditor.Inventory(ro, host, gameId));
                }

                var sand = cat.Find("00483d2f")!;
                Assert.Equal(990, ed.StackCap(sand)); // 10 фрагментов × 99
                var sandSlots = ed.Give(host, gameId, sand, 150); // 1500 фрагментов → 990 + 510
                Assert.Equal(2, sandSlots.Count);
                var tool = cat.Find("0b78740e")!;
                Assert.Equal(1, ed.StackCap(tool));
                var toolSlots = ed.Give(host, gameId, tool, 2);
                Assert.Equal(2, toolSlots.Count);

                var after = ed.Inventory(host, gameId);
                Assert.Equal(before.Count + 4, after.Count);
                var added = after.Where(r => r.UniqueId > maxUid).OrderBy(r => r.UniqueId).ToList();
                Assert.Equal([990L, 510L, 1L, 1L], added.Select(r => r.Count));
                Assert.Equal(after.Count, after.Select(r => r.SlotIndex).Distinct().Count()); // слоты не пересекаются
                Assert.All(added, r => Assert.InRange(r.SlotIndex, 0, 49));

                // Счётчик игры сдвинут на последний выданный id
                using (var ro = SaveDatabase.OpenReadOnly(db))
                using (var q = ro.Connection.CreateCommand())
                {
                    q.CommandText = $"SELECT inventoryCountValue FROM globaldata WHERE inventoryCountKey='inventoryuid' AND gameId={gameId}";
                    Assert.Equal(added[^1].UniqueId, Convert.ToInt64(q.ExecuteScalar()));
                }

                Assert.NotNull(ed.Remove(host, gameId, toolSlots[0]));
                Assert.Null(ed.Remove(host, gameId, toolSlots[0]));
                Assert.Equal(before.Count + 3, ed.Inventory(host, gameId).Count);

                // Больше 50 слотов не выдаётся: игра удалила бы лишнее при загрузке
                Assert.Throws<InvalidOperationException>(() => ed.Give(host, gameId, tool, 60));
                Assert.Equal(before.Count + 3, ed.Inventory(host, gameId).Count);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }
}

public class TransferTests
{
    [Fact]
    public void HostInventoryCopiesToAnotherPlayerWithLinkedRows()
    {
        if (GameFiles.Root == null || SaveBackups.GameIsRunning()) return;
        var real = SaveDatabase.FindOfflineDatabases().FirstOrDefault();
        if (real == null) return;
        var data = GameDataSet.Load(GameFiles.Root);
        var cat = ItemCatalog.Build(data, Localization.Load(GameFiles.Root, "English"));
        string dir = Path.Combine(Path.GetTempPath(), "cl-tr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string srcPath = Path.Combine(dir, "src.db"), dst = Path.Combine(dir, Path.GetFileName(real));
        File.Copy(real, srcPath); File.Copy(real, dst);
        try
        {
            using var src = SaveDatabase.OpenReadOnly(srcPath);
            string host = SaveEditor.HostId(real);
            long game = SaveEditor.ResolveGameId(src, null);
            using var ed = SaveEditor.Open(dst, cat, data, snapshot: false);
            string? other = ed.Players(game).FirstOrDefault(p => !p.Equals(host, StringComparison.OrdinalIgnoreCase));
            if (other == null) return; // в сохранении нет второго игрока
            var srcItems = ed.Inventory(host, game);
            var before = ed.Inventory(other, game);
            if (srcItems.Count + before.Count > 61) return;

            long Count(SaveDatabase db, string sql)
            {
                using var q = db.Connection.CreateCommand();
                q.CommandText = sql;
                return Convert.ToInt64(q.ExecuteScalar());
            }
            long versionsBefore = Count(src, "SELECT COUNT(*) FROM itemVersions");
            long srcDurability = Count(src, $"SELECT COUNT(*) FROM durability d JOIN inventory i ON i.uniqueId=d.itemId AND i.gameId=d.gameId WHERE i.PublicID='{host}' AND i.gameId={game}");
            long srcVersions = srcItems.Where(i => i.VersionId != null).Select(i => i.VersionId).Distinct().Count();

            var res = ed.ImportInventory(src, host, game, other, game);

            var after = ed.Inventory(other, game);
            Assert.Equal(srcItems.Count, res.Items);
            Assert.Equal(before.Count + srcItems.Count, after.Count);
            Assert.Equal(after.Count, after.Select(r => r.SlotIndex).Distinct().Count());        // слоты не пересекаются
            Assert.Equal(srcDurability, res.Durability);
            Assert.Equal(srcVersions, res.Versions);
            var added = after.Where(r => !before.Any(b => b.UniqueId == r.UniqueId)).ToList();
            Assert.Equal(srcItems.Select(i => (i.ItemHashId, i.Count)).Order(), added.Select(i => (i.ItemHashId, i.Count)).Order());
            Assert.All(added, a => Assert.True(a.UniqueId > srcItems.Max(s => s.UniqueId)));       // новые id из счётчика
            if (srcVersions > 0)
                Assert.All(added.Where(a => a.VersionId != null), a => Assert.True(a.VersionId > versionsBefore)); // новые строки itemVersions
            Assert.Equal(srcItems.Count, ed.Inventory(host, game).Count);                         // у хоста ничего не пропало
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }
}

public class BackupTests
{
    [Fact]
    public void ListAndRestoreKeepSafetyCopy()
    {
        if (SaveBackups.GameIsRunning()) return; // восстановление при запущенной игре запрещено
        string dir = Path.Combine(Path.GetTempPath(), "cl-bk-" + Guid.NewGuid().ToString("N"));
        try
        {
            string db = Path.Combine(dir, "OffLineDB_test.db");
            Directory.CreateDirectory(SaveBackups.BackupDir(db));
            File.WriteAllText(db, "current");
            File.WriteAllText(db + "-journal", "hot journal");
            File.WriteAllText(Path.Combine(SaveBackups.BackupDir(db), "20261207-100000-start.db"), "old");
            File.WriteAllText(Path.Combine(SaveBackups.BackupDir(db), "20261207-110000-manual.db"), "snapshot");

            var list = SaveBackups.List(db);
            Assert.Equal(2, list.Count);
            Assert.Equal("manual", list[0].Label); // новые сверху
            Assert.Equal(new DateTime(2026, 12, 7, 11, 0, 0), list[0].Time);

            string safety = SaveBackups.Restore(db, list[0].Path);
            Assert.Equal("snapshot", File.ReadAllText(db));
            Assert.Equal("current", File.ReadAllText(safety));
            Assert.False(File.Exists(db + "-journal")); // журнал старой базы не должен примениться к снимку
            Assert.Equal(3, SaveBackups.List(db).Count);
        }
        finally { Directory.Delete(dir, true); }
    }
}
