namespace CardLife.Core.World;

/// <summary>
/// Процедурный ландшафт нового клиента (своя система вместо voxelfarm.dll). Поле плотности: &gt; 0 — земля,
/// &lt; 0 — воздух, поверхность — ноль. Координаты в метрах, ось Y вверх. Детерминирован по зерну: сервер и
/// клиенты получают один и тот же мир, а в сохранение пишутся только изменения (как таблица terrain у оригинала).
/// </summary>
public sealed class TerrainGenerator
{
    public int Seed { get; }
    public double SeaLevel { get; } = 12;
    private readonly Noise _hills, _detail, _mountains, _caves;

    public TerrainGenerator(int seed)
    {
        Seed = seed;
        _hills = new Noise(seed);
        _detail = new Noise(seed + 1);
        _mountains = new Noise(seed + 2);
        _caves = new Noise(seed + 3);
    }

    /// <summary>Высота поверхности без пещер.</summary>
    public double Height(double x, double z)
    {
        double h = 20 + _hills.Fbm(x / 160, z / 160, 4) * 14;
        double m = _mountains.Fbm(x / 420 + 100, z / 420, 3);
        if (m > 0.15) h += Math.Pow((m - 0.15) / 0.85, 1.6) * 60; // горы на части карты
        h += _detail.Fbm(x / 24, z / 24, 2) * 1.5;
        return h;
    }

    /// <summary>Плотность в точке: расстояние до поверхности по вертикали, минус пещеры под землёй.</summary>
    public float Density(double x, double y, double z) => Density(x, y, z, Height(x, z));

    /// <summary>То же с уже посчитанной высотой столбца (генерация куска считает её один раз на столбец).</summary>
    public float Density(double x, double y, double z, double height)
    {
        double d = height - y;
        if (d > 4) // пещеры не выходят к самой поверхности
        {
            double c = Math.Abs(_caves.Sample(x / 28, y / 18, z / 28));
            if (c < 0.06) d = Math.Min(d, (c - 0.06) * 60);
        }
        return (float)Math.Clamp(d, -8, 8);
    }
}
