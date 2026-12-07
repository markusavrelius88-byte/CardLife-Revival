namespace CardLife.Core.World;

/// <summary>
/// Градиентный шум Перлина (улучшенный вариант, 2002) с перестановкой от зерна. Своя реализация: ландшафт
/// нового клиента не зависит от закрытой voxelfarm.dll оригинала. Значения примерно в [-1, 1].
/// </summary>
public sealed class Noise
{
    private readonly int[] _p = new int[512];

    public Noise(int seed)
    {
        var perm = Enumerable.Range(0, 256).ToArray();
        var rng = new Random(seed);
        for (int i = 255; i > 0; i--) { int j = rng.Next(i + 1); (perm[i], perm[j]) = (perm[j], perm[i]); }
        for (int i = 0; i < 512; i++) _p[i] = perm[i & 255];
    }

    private static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);
    private static double Lerp(double a, double b, double t) => a + t * (b - a);

    private static double Grad(int hash, double x, double y, double z)
    {
        int h = hash & 15;
        double u = h < 8 ? x : y, v = h < 4 ? y : h is 12 or 14 ? x : z;
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }

    public double Sample(double x, double y, double z)
    {
        int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y), zi = (int)Math.Floor(z);
        x -= xi; y -= yi; z -= zi;
        xi &= 255; yi &= 255; zi &= 255;
        double u = Fade(x), v = Fade(y), w = Fade(z);
        int a = _p[xi] + yi, aa = _p[a] + zi, ab = _p[a + 1] + zi;
        int b = _p[xi + 1] + yi, ba = _p[b] + zi, bb = _p[b + 1] + zi;
        return Lerp(
            Lerp(Lerp(Grad(_p[aa], x, y, z), Grad(_p[ba], x - 1, y, z), u),
                 Lerp(Grad(_p[ab], x, y - 1, z), Grad(_p[bb], x - 1, y - 1, z), u), v),
            Lerp(Lerp(Grad(_p[aa + 1], x, y, z - 1), Grad(_p[ba + 1], x - 1, y, z - 1), u),
                 Lerp(Grad(_p[ab + 1], x, y - 1, z - 1), Grad(_p[bb + 1], x - 1, y - 1, z - 1), u), v), w);
    }

    public double Sample(double x, double z) => Sample(x, 0.5, z);

    /// <summary>Фрактальная сумма октав (fBm), нормированная к [-1, 1].</summary>
    public double Fbm(double x, double z, int octaves, double lacunarity = 2, double gain = 0.5)
    {
        double sum = 0, amp = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            sum += Sample(x, z) * amp;
            norm += amp;
            amp *= gain;
            x *= lacunarity; z *= lacunarity;
        }
        return sum / norm;
    }
}
