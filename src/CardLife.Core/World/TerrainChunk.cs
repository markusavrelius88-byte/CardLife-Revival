using System.Numerics;

namespace CardLife.Core.World;

/// <summary>Меш, не привязанный к движку: позиции и нормали в координатах мира, треугольники по индексам.</summary>
public sealed class MeshData
{
    public List<Vector3> Positions { get; } = [];
    public List<Vector3> Normals { get; } = [];
    public List<int> Indices { get; } = [];
    /// <summary>Материал вершины — индекс в TerrainGenerator.Materials.</summary>
    public List<byte> Materials { get; } = [];
    public bool IsEmpty => Indices.Count == 0;
}

/// <summary>
/// Куб ландшафта Size³ ячеек с шагом VoxelSize. Хранит плотность в узлах с полем в один узел с каждой стороны
/// (индексы −1 … Size+1), чтобы меш соседних кусков сшивался без щелей. Меш — Surface Nets: по вершине на
/// ячейку со сменой знака (среднее точек пересечения рёбер), четырёхугольник на каждое ребро сетки со сменой знака.
/// Ребро принадлежит куску, если его начальный узел в [0, Size) — поэтому каждое ребро строится ровно один раз.
/// </summary>
public sealed class TerrainChunk
{
    public const int Size = 32;
    private const int S = Size + 3; // узлы −1 … Size+1

    public int CX { get; }
    public int CY { get; }
    public int CZ { get; }
    public float VoxelSize { get; }
    private readonly float[] _d = new float[S * S * S];

    public Vector3 Origin => new Vector3(CX, CY, CZ) * Size * VoxelSize;

    public TerrainChunk(int cx, int cy, int cz, float voxelSize = 1f)
    {
        CX = cx; CY = cy; CZ = cz; VoxelSize = voxelSize;
    }

    private static int Idx(int x, int y, int z) => ((x + 1) * S + (y + 1)) * S + (z + 1);

    public float this[int x, int y, int z]
    {
        get => _d[Idx(x, y, z)];
        set => _d[Idx(x, y, z)] = value;
    }

    public void Generate(TerrainGenerator gen)
    {
        var o = Origin;
        for (int x = -1; x <= Size + 1; x++)
            for (int z = -1; z <= Size + 1; z++)
            {
                double wx = o.X + x * VoxelSize, wz = o.Z + z * VoxelSize, h = gen.Height(wx, wz);
                for (int y = -1; y <= Size + 1; y++)
                    _d[Idx(x, y, z)] = gen.Density(wx, o.Y + y * VoxelSize, wz, h);
            }
    }

    /// <summary>Заполнить кусок одной плотностью (заведомо воздух или заведомо земля).</summary>
    public void Fill(float value) => Array.Fill(_d, value);

    /// <summary>Быстрая проверка до генерации: весь кусок заведомо выше или ниже поверхности (без пещер у поверхности).</summary>
    public static bool MayHaveSurface(TerrainGenerator gen, int cx, int cy, int cz, float voxelSize = 1f)
    {
        float span = Size * voxelSize, x0 = cx * span, y0 = cy * span, z0 = cz * span;
        double min = double.MaxValue, max = double.MinValue;
        for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 4; j++)
            {
                double h = gen.Height(x0 + span * i / 4, z0 + span * j / 4);
                min = Math.Min(min, h); max = Math.Max(max, h);
            }
        // Запас: рельеф между точками выборки и пещеры (они только под землёй, но могут подходить к границе куска).
        return y0 <= max + 4 && y0 + span >= min - 40;
    }

    /// <summary>Весь кусок — сплошная земля (нужен для решения, строить ли его соседа); проверка по плотности.</summary>
    public bool IsSolid() { foreach (var v in _d) if (v <= 0) return false; return true; }

    /// <summary>Есть ли поверхность (смена знака) в этом куске — пустые куски не строятся.</summary>
    public bool HasSurface()
    {
        bool pos = false, neg = false;
        foreach (var v in _d) { if (v > 0) pos = true; else neg = true; if (pos && neg) return true; }
        return false;
    }

    /// <summary>
    /// Изменить плотность в шаре (мировые координаты). amount &lt; 0 — копать, &gt; 0 — насыпать.
    /// Возвращает true, если что-то изменилось (тогда меш нужно перестроить; соседи — тоже, если шар задел поле).
    /// </summary>
    public bool ApplySphere(Vector3 center, float radius, float amount)
    {
        var local = (center - Origin) / VoxelSize;
        float r = radius / VoxelSize;
        int x0 = Math.Max(-1, (int)MathF.Floor(local.X - r)), x1 = Math.Min(Size + 1, (int)MathF.Ceiling(local.X + r));
        int y0 = Math.Max(-1, (int)MathF.Floor(local.Y - r)), y1 = Math.Min(Size + 1, (int)MathF.Ceiling(local.Y + r));
        int z0 = Math.Max(-1, (int)MathF.Floor(local.Z - r)), z1 = Math.Min(Size + 1, (int)MathF.Ceiling(local.Z + r));
        bool changed = false;
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                {
                    float dist = Vector3.Distance(new Vector3(x, y, z), local);
                    if (dist > r) continue;
                    float k = 1 - dist / r; // мягкий край
                    int i = Idx(x, y, z);
                    float nv = Math.Clamp(_d[i] + amount * k, -8, 8);
                    if (nv != _d[i]) { _d[i] = nv; changed = true; }
                }
        return changed;
    }

    /// <summary>Плотность в произвольной точке куска (трилинейно; за полем — по краю).</summary>
    public float SampleLocal(Vector3 p)
    {
        p = Vector3.Clamp(p, new Vector3(-1), new Vector3(Size + 1 - 1e-4f));
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        float fx = p.X - x, fy = p.Y - y, fz = p.Z - z;
        float L(float a, float b, float t) => a + (b - a) * t;
        return L(L(L(this[x, y, z], this[x + 1, y, z], fx), L(this[x, y + 1, z], this[x + 1, y + 1, z], fx), fy),
                 L(L(this[x, y, z + 1], this[x + 1, y, z + 1], fx), L(this[x, y + 1, z + 1], this[x + 1, y + 1, z + 1], fx), fy), fz);
    }

    private static readonly (int A, int B)[] CubeEdges =
    [
        (0, 1), (2, 3), (4, 5), (6, 7), (0, 2), (1, 3), (4, 6), (5, 7), (0, 4), (1, 5), (2, 6), (3, 7),
    ];

    private static Vector3 Corner(int i) => new(i & 1, (i >> 1) & 1, (i >> 2) & 1);

    public MeshData BuildMesh(TerrainGenerator? gen = null)
    {
        var mesh = new MeshData();
        const int C = Size + 2; // ячейки −1 … Size
        var vertexOf = new int[C * C * C];
        Array.Fill(vertexOf, -1);
        int CellIdx(int x, int y, int z) => ((x + 1) * C + (y + 1)) * C + (z + 1);
        var o = Origin;

        Span<float> v = stackalloc float[8];
        for (int x = -1; x <= Size; x++)
            for (int y = -1; y <= Size; y++)
                for (int z = -1; z <= Size; z++)
                {
                    int mask = 0;
                    for (int i = 0; i < 8; i++)
                    {
                        v[i] = this[x + (i & 1), y + ((i >> 1) & 1), z + ((i >> 2) & 1)];
                        if (v[i] > 0) mask |= 1 << i;
                    }
                    if (mask == 0 || mask == 255) continue;
                    var sum = Vector3.Zero; int n = 0;
                    foreach (var (a, b) in CubeEdges)
                    {
                        if ((v[a] > 0) == (v[b] > 0)) continue;
                        float t = v[a] / (v[a] - v[b]);
                        sum += Vector3.Lerp(Corner(a), Corner(b), t);
                        n++;
                    }
                    var local = new Vector3(x, y, z) + sum / n;
                    vertexOf[CellIdx(x, y, z)] = mesh.Positions.Count;
                    mesh.Positions.Add(o + local * VoxelSize);
                    // Нормаль — минус градиент плотности (земля внутри, наружу — к воздуху).
                    const float e = 0.5f;
                    var g = new Vector3(
                        SampleLocal(local + new Vector3(e, 0, 0)) - SampleLocal(local - new Vector3(e, 0, 0)),
                        SampleLocal(local + new Vector3(0, e, 0)) - SampleLocal(local - new Vector3(0, e, 0)),
                        SampleLocal(local + new Vector3(0, 0, e)) - SampleLocal(local - new Vector3(0, 0, e)));
                    var nrm = g.LengthSquared() > 1e-12f ? Vector3.Normalize(-g) : Vector3.UnitY;
                    mesh.Normals.Add(nrm);
                    // Материал — чуть внутри земли (против нормали): у стенки ямы видно, что под грунтом камень.
                    var inside = o + (local - nrm * 0.5f) * VoxelSize;
                    mesh.Materials.Add(gen?.MaterialAt(inside.X, inside.Y, inside.Z) ?? 0);
                }

        // Четырёхугольники: ребро из узла p вдоль оси a; его делят 4 ячейки со смещением −1 по двум другим осям.
        for (int x = 0; x < Size; x++)
            for (int y = 0; y < Size; y++)
                for (int z = 0; z < Size; z++)
                {
                    bool inside = this[x, y, z] > 0;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        int ex = axis == 0 ? 1 : 0, ey = axis == 1 ? 1 : 0, ez = axis == 2 ? 1 : 0;
                        if ((this[x + ex, y + ey, z + ez] > 0) == inside) continue;
                        // две другие оси
                        int ux = axis == 1 ? 1 : 0, uy = axis == 2 ? 1 : 0, uz = axis == 0 ? 1 : 0; // u = следующая ось
                        int wx = axis == 2 ? 1 : 0, wy = axis == 0 ? 1 : 0, wz = axis == 1 ? 1 : 0; // w = через одну
                        int c0 = vertexOf[CellIdx(x, y, z)];
                        int c1 = vertexOf[CellIdx(x - ux, y - uy, z - uz)];
                        int c2 = vertexOf[CellIdx(x - ux - wx, y - uy - wy, z - uz - wz)];
                        int c3 = vertexOf[CellIdx(x - wx, y - wy, z - wz)];
                        if (c0 < 0 || c1 < 0 || c2 < 0 || c3 < 0) continue;
                        // Порядок обхода: лицевая сторона — к воздуху. Направление ребра от земли к воздуху задаёт
                        // нормаль; выбираем обход так, чтобы cross(b−a, c−a) смотрел против неё (лицевой считается
                        // сторона с обходом по часовой стрелке, если смотреть на неё).
                        var normal = new Vector3(ex, ey, ez) * (inside ? 1 : -1);
                        var p0 = mesh.Positions[c0]; var p1 = mesh.Positions[c1]; var p2 = mesh.Positions[c2];
                        bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) > 0;
                        if (flip) mesh.Indices.AddRange([c0, c2, c1, c0, c3, c2]);
                        else mesh.Indices.AddRange([c0, c1, c2, c0, c2, c3]);
                    }
                }
        return mesh;
    }
}
