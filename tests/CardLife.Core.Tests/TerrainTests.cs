using System.Numerics;
using CardLife.Core.World;
using Xunit;

namespace CardLife.Core.Tests;

public class TerrainTests
{
    [Fact]
    public void GenerationIsDeterministic()
    {
        var a = new TerrainGenerator(42); var b = new TerrainGenerator(42); var c = new TerrainGenerator(43);
        Assert.Equal(a.Height(100.5, -37.25), b.Height(100.5, -37.25));
        Assert.NotEqual(a.Height(100.5, -37.25), c.Height(100.5, -37.25));
    }

    [Fact]
    public void SurfaceChunkHasMeshAndDiggingMakesAir()
    {
        var gen = new TerrainGenerator(1);
        int cy = (int)Math.Floor(gen.Height(16, 16) / TerrainChunk.Size);
        var chunk = new TerrainChunk(0, cy, 0);
        chunk.Generate(gen);
        Assert.True(chunk.HasSurface());
        var mesh = chunk.BuildMesh();
        Assert.False(mesh.IsEmpty);
        Assert.Equal(mesh.Positions.Count, mesh.Normals.Count);
        Assert.All(mesh.Indices, i => Assert.InRange(i, 0, mesh.Positions.Count - 1));

        // Нормали у поверхности (не в пещерах) смотрят в небо.
        var top = Enumerable.Range(0, mesh.Positions.Count)
            .Where(i => Math.Abs(mesh.Positions[i].Y - gen.Height(mesh.Positions[i].X, mesh.Positions[i].Z)) < 1).ToList();
        Assert.NotEmpty(top);
        Assert.True(top.Average(i => mesh.Normals[i].Y) > 0.5, $"avg normal.y = {top.Average(i => mesh.Normals[i].Y)}");

        var p = new Vector3(16, (float)gen.Height(16, 16) - 1, 16);
        var local = p - chunk.Origin;
        Assert.True(chunk.SampleLocal(local) > 0);
        Assert.True(chunk.ApplySphere(p, 2, -10));
        Assert.True(chunk.SampleLocal(local) < 0);
    }

    [Fact]
    public void NeighbourChunksShareBorderVertices()
    {
        // Сшивка: вершины на общей грани двух соседних кусков совпадают (без щелей).
        var gen = new TerrainGenerator(7);
        int cy = (int)Math.Floor(gen.Height(32, 16) / TerrainChunk.Size);
        var a = new TerrainChunk(0, cy, 0); a.Generate(gen);
        var b = new TerrainChunk(1, cy, 0); b.Generate(gen);
        var ma = a.BuildMesh(); var mb = b.BuildMesh();
        // Вершины ячеек x = 31 у куска A (они же ячейки x = −1 у B) строятся в обоих.
        var edgeA = ma.Positions.Where(v => v.X > 31 && v.X < 32).Select(Round).ToHashSet();
        var edgeB = mb.Positions.Where(v => v.X > 31 && v.X < 32).Select(Round).ToHashSet();
        Assert.NotEmpty(edgeA);
        Assert.True(edgeA.SetEquals(edgeB));
        static (int, int, int) Round(Vector3 v) => ((int)MathF.Round(v.X * 1000), (int)MathF.Round(v.Y * 1000), (int)MathF.Round(v.Z * 1000));
    }
}
