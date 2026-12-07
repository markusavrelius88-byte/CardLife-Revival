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
