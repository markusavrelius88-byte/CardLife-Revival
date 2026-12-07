using CardLife.Core.Data;

namespace CardLife.Core.Models;

public enum CardPngFormat { Mask, OldBackground }

/// <summary>
/// Толщина картона: GameData\CardTypes.json, тип "Card", поле Thickness по ключу ModelPart.CardType
/// (CraftingToolImporter.GetCardDataForPart; нет такого ключа — "Default"). Меш строится с полутолщиной
/// Thickness × 0.5 по обе стороны от плоскости детали (CreateMesh → CreateGeometryFromData).
/// </summary>
public static class CardTypes
{
    public static double Thickness(GameDataSet data, string cardType)
    {
        var d = (cardType.Length > 0 ? data.Get("Card", cardType) : null) ?? data.Get("Card", "Default");
        return d != null && d.TryGetValue("Thickness", out var t) && t != null ? Convert.ToDouble(t, System.Globalization.CultureInfo.InvariantCulture) : 0.125;
    }

    /// <summary>
    /// Пути материалов для Resources.Load (Game.DataLoader.CardData.FaceMaterialName / EdgeMaterialName),
    /// например «Materials/Card/M_AFlute_Face». Неизвестный тип — как Default.
    /// </summary>
    public static (string? Face, string? Edge) Materials(GameDataSet data, string cardType)
    {
        var d = (cardType.Length > 0 ? data.Get("Card", cardType) : null) ?? data.Get("Card", "Default");
        string? S(string k) => d != null && d.TryGetValue(k, out var v) ? v?.ToString() : null;
        return (S("FaceMaterialName"), S("EdgeMaterialName"));
    }
}

/// <summary>
/// Форма картонной детали из PNG контура — чистая реимплементация правил импорта игры
/// (Game.Crafting.CraftingToolImporter, проверено по декомпилированному коду, NOTES.md 2026-12-07):
/// <list type="bullet">
/// <item>«старый формат» (TryConvertTexture/IsOldBackground): угловой пиксель с alpha 254 или пурпурный.
///   Снаружи — пиксели с alpha 254 и пурпурные; чистый зелёный (0,255,0) — метка опоры (снаружи, если alpha 254);
///   опора — центр рамки зелёных пикселей;</item>
/// <item>маска (FindPivot): чистый синий (0,0,255) — опора (центр рамки синих пикселей; без них — центр картинки),
///   сами синие пиксели заменяются цветом соседа; чистый красный — снаружи; иначе внутри, если яркость
///   0.3R+0.59G+0.11B &gt; 0.7;</item>
/// <item>координаты (ConvertCvPixelToVector2): x = −(px − pivotX)/pixelDensity, y = (H − py − pivotY)/pixelDensity,
///   где pivotY отсчитывается от нижнего края (Texture2D), py — от верхнего;</item>
/// <item>контур: в игре OpenCV findContours + approxPolyDP(1.5 px). Здесь — границы по краям пикселей
///   (сдвиг до 0.5 px относительно центров пикселей у OpenCV) и Дуглас — Пекер с тем же допуском.</item>
/// </list>
/// </summary>
public sealed class CardShape
{
    public int Width { get; }
    public int Height { get; }
    /// <summary>Маска «внутри детали», строки сверху вниз.</summary>
    public bool[] Inside { get; }
    public int PivotX { get; }
    /// <summary>Опора по вертикали от нижнего края (как у игры).</summary>
    public int PivotYFromBottom { get; }
    public CardPngFormat Format { get; }

    private CardShape(int w, int h, bool[] inside, int px, int py, CardPngFormat f)
    {
        Width = w; Height = h; Inside = inside; PivotX = px; PivotYFromBottom = py; Format = f;
    }

    public bool At(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && Inside[y * Width + x];

    /// <param name="pixels">RGBA, строки сверху вниз (как в PNG).</param>
    public static CardShape FromPixels(Rgba[] pixels, int w, int h)
    {
        if (pixels.Length != w * h) throw new ArgumentException("pixels.Length != w*h");
        var inside = new bool[w * h];
        // Угол (0,0) у игры — нижний левый пиксель Texture2D, т.е. первый пиксель последней строки PNG.
        var corner = pixels[(h - 1) * w];
        bool old = IsOldBackground(corner);
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1; // y — от нижнего края
        var markers = new List<int>();
        for (int row = 0; row < h; row++)
            for (int x = 0; x < w; x++)
            {
                int i = row * w + x;
                var c = pixels[i];
                bool isMarker = old ? c is { R: 0, G: 255, B: 0 } : c is { R: 0, G: 0, B: 255 };
                if (isMarker)
                {
                    int yb = h - 1 - row;
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, yb); maxY = Math.Max(maxY, yb);
                    if (old) inside[i] = c.A != 254;
                    else markers.Add(i);
                }
                else if (old) inside[i] = !IsOldBackground(c);
                else if (c is { R: 255, G: 0, B: 0 }) inside[i] = false;
                else inside[i] = 0.3 * c.R / 255 + 0.59 * c.G / 255 + 0.11 * c.B / 255 > 0.7;
            }
        // Синие метки: цвет соседа (FindPivotReplacementColor — упрощённо: большинство из 4 соседей-не-меток).
        var markerSet = markers.ToHashSet();
        foreach (int i in markers)
        {
            int x = i % w, row = i / w, inCount = 0, total = 0;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = x + dx, ny = row + dy;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h || markerSet.Contains(ny * w + nx)) continue;
                total++;
                if (inside[ny * w + nx]) inCount++;
            }
            inside[i] = total > 0 && inCount * 2 >= total;
        }
        bool found = maxX >= 0;
        return new CardShape(w, h, inside,
            found ? (minX + maxX) / 2 : w / 2, found ? (minY + maxY) / 2 : h / 2,
            old ? CardPngFormat.OldBackground : CardPngFormat.Mask);
    }

    private static bool IsOldBackground(Rgba c) => c.A == 254 || (c.R == 255 && c.G == 0 && c.B == 255);

    /// <summary>Точка в пикселях (углы пикселей, y сверху) → координаты детали игры (Unity, до verticesZOffset).</summary>
    public Vec2 ToModel(double px, double py, double pixelDensity) =>
        new(-(px - PivotX) / pixelDensity, (Height - py - PivotYFromBottom) / pixelDensity);

    /// <summary>
    /// Рамка вершин в пространстве UV, как CraftedPartData.minVertex/maxVertex: вершина детали → x *= −1 →
    /// поворот на −uvAngleOffset градусов вокруг Z (CraftingToolImporterThreadSafe.CreateUvsFromCraftedPart).
    /// Вершины — точки внешних контуров (углы пикселей). <paramref name="mirrorX"/> = false — проверка гипотезы без зеркала.
    /// </summary>
    public (Vec2 Min, Vec2 Max)? UvBounds(double pixelDensity, double uvAngleOffsetDeg, bool mirrorX = true, bool largestOuterOnly = false)
    {
        double t = -uvAngleOffsetDeg * Math.PI / 180, cos = Math.Cos(t), sin = Math.Sin(t);
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        bool any = false;
        var outers = TraceLoops().Where(l => SignedArea(l) >= 4).ToList(); // дыры и шум не меняют рамку
        if (largestOuterOnly && outers.Count > 1) outers = [outers.MaxBy(l => SignedArea(l))!];
        foreach (var loop in outers)
        {
            foreach (var (px, py) in loop)
            {
                var m = ToModel(px, py, pixelDensity);
                double x = mirrorX ? -m.X : m.X, y = m.Y;
                double rx = x * cos - y * sin, ry = x * sin + y * cos;
                minX = Math.Min(minX, rx); maxX = Math.Max(maxX, rx); minY = Math.Min(minY, ry); maxY = Math.Max(maxY, ry);
                any = true;
            }
        }
        return any ? (new Vec2(minX, minY), new Vec2(maxX, maxY)) : null;
    }

    /// <summary>
    /// Замкнутые границы по краям пикселей. Обход: внутренность справа (в координатах картинки, y вниз);
    /// внешние контуры идут по часовой стрелке на экране, дыры — против. Точки — углы пикселей.
    /// </summary>
    public List<List<(int X, int Y)>> TraceLoops()
    {
        var outgoing = new Dictionary<(int, int), List<(int, int)>>();
        void Edge((int, int) a, (int, int) b)
        {
            if (!outgoing.TryGetValue(a, out var l)) outgoing[a] = l = new List<(int, int)>(1);
            l.Add(b);
        }
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (!At(x, y)) continue;
                if (!At(x, y - 1)) Edge((x, y), (x + 1, y));             // верх → восток
                if (!At(x + 1, y)) Edge((x + 1, y), (x + 1, y + 1));     // право → юг
                if (!At(x, y + 1)) Edge((x + 1, y + 1), (x, y + 1));     // низ → запад
                if (!At(x - 1, y)) Edge((x, y + 1), (x, y));             // лево → север
            }

        var loops = new List<List<(int, int)>>();
        foreach (var start in outgoing.Keys.OrderBy(k => k.Item2).ThenBy(k => k.Item1).ToList())
        {
            while (outgoing.TryGetValue(start, out var first) && first.Count > 0)
            {
                var loop = new List<(int, int)> { start };
                var prev = start;
                var cur = first[0];
                first.RemoveAt(0);
                while (cur != start)
                {
                    loop.Add(cur);
                    var outs = outgoing[cur];
                    // В углу-«седле» два выхода: берём правый поворот (диагональные пиксели — отдельные контуры).
                    int dx = cur.Item1 - prev.Item1, dy = cur.Item2 - prev.Item2;
                    int pick = 0;
                    if (outs.Count > 1)
                    {
                        var right = (cur.Item1 - dy, cur.Item2 + dx);
                        int r = outs.IndexOf(right);
                        if (r >= 0) pick = r;
                    }
                    var next = outs[pick];
                    outs.RemoveAt(pick);
                    prev = cur;
                    cur = next;
                }
                loops.Add(loop);
            }
        }
        return loops;
    }

    /// <summary>Площадь со знаком в координатах картинки: &gt; 0 — внешний контур (по часовой на экране), &lt; 0 — дыра.</summary>
    public static double SignedArea(IReadOnlyList<(int X, int Y)> loop)
    {
        double s = 0;
        for (int i = 0; i < loop.Count; i++)
        {
            var a = loop[i]; var b = loop[(i + 1) % loop.Count];
            s += (double)a.X * b.Y - (double)b.X * a.Y;
        }
        return s / 2;
    }

    /// <summary>Дуглас — Пекер для замкнутой ломаной (как approxPolyDP(closed: true)).</summary>
    public static List<(int X, int Y)> Simplify(IReadOnlyList<(int X, int Y)> loop, double epsilon = 1.5)
    {
        if (loop.Count < 4) return loop.ToList();
        // Разрезать по самой дальней от первой точке.
        int far = 0; double best = -1;
        for (int i = 1; i < loop.Count; i++)
        {
            double d = Sq(loop[i].X - loop[0].X) + Sq(loop[i].Y - loop[0].Y);
            if (d > best) { best = d; far = i; }
        }
        var keep = new bool[loop.Count];
        keep[0] = keep[far] = true;
        Dp(loop, 0, far, epsilon, keep);
        Dp(loop, far, loop.Count, epsilon, keep);
        var result = new List<(int, int)>();
        for (int i = 0; i < loop.Count; i++) if (keep[i]) result.Add(loop[i]);
        return result;
    }

    private static void Dp(IReadOnlyList<(int X, int Y)> pts, int a, int b, double eps, bool[] keep)
    {
        if (b - a < 2) return;
        var p = pts[a]; var q = pts[b % pts.Count];
        double dx = q.X - p.X, dy = q.Y - p.Y, len = Math.Sqrt(dx * dx + dy * dy);
        int idx = -1; double max = 0;
        for (int i = a + 1; i < b; i++)
        {
            var r = pts[i];
            double d = len == 0 ? Math.Sqrt(Sq(r.X - p.X) + Sq(r.Y - p.Y)) : Math.Abs(dy * (r.X - p.X) - dx * (r.Y - p.Y)) / len;
            if (d > max) { max = d; idx = i; }
        }
        if (idx < 0 || max <= eps) return;
        keep[idx] = true;
        Dp(pts, a, idx, eps, keep);
        Dp(pts, idx, b, eps, keep);
    }

    private static double Sq(double v) => v * v;
}
