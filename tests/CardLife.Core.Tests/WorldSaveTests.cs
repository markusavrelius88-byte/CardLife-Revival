using CardLife.Core.Saves;
using Xunit;

namespace CardLife.Core.Tests;

public class WorldSaveTests
{
    [Fact]
    public void RoundTripAndBackupRotation()
    {
        string dir = Path.Combine(Path.GetTempPath(), "cl-worldsave-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "w.json");
        try
        {
            var s = new WorldSave { Seed = 77 };
            s.Edits.Add([1, 2, 3, 1.4f, -3]);
            s.FloraGone.Add(42);
            s.Structures.Add(new StructureSave(5, "Forge", 1, 2, 3, 90));
            s.Players["Friend"] = new PlayerSave { X = 1, Y = 2, Z = 3, Items = ["OakWoodResource", null], Counts = [12, 0] };
            for (int i = 0; i < 4; i++) s.Save(path, keepBackups: 2);

            var l = WorldSave.Load(path)!;
            Assert.Equal(77, l.Seed);
            Assert.Equal(-3, l.Edits[0][4]);
            Assert.Equal(42, l.FloraGone[0]);
            Assert.Equal("Forge", l.Structures[0].Item);
            Assert.Equal(12, l.Players["Friend"].Counts[0]);
            Assert.Null(l.Players["Friend"].Items[1]);
            Assert.True(File.Exists(path + ".bak1") && File.Exists(path + ".bak2"));
            Assert.False(File.Exists(path + ".bak3"));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
