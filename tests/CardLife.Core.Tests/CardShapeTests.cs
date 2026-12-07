using CardLife.Core.Data;
using CardLife.Core.Models;

namespace CardLife.Core.Tests;

public class CardShapeTests
{
    private static readonly Rgba Black = new(0, 0, 0, 255), White = new(255, 255, 255, 255), Blue = new(0, 0, 255, 255);

    /// <summary>Картинка из строк: '#' — белый (внутри), '.' — чёрный, 'B' — синяя метка опоры.</summary>
    private static CardShape Mask(params string[] rows)
    {
        int w = rows[0].Length, h = rows.Length;
        var px = new Rgba[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = rows[y][x] switch { '#' => White, 'B' => Blue, _ => Black };
        return CardShape.FromPixels(px, w, h);
    }

    [Fact]
    public void SquareGivesOneClockwiseLoopWithFourCorners()
    {
        var s = Mask("......", ".####.", ".####.", ".####.", "......");
        var loops = s.TraceLoops();
        Assert.Single(loops);
        Assert.True(CardShape.SignedArea(loops[0]) > 0);
        Assert.Equal(12, CardShape.SignedArea(loops[0]));
        Assert.Equal(4, CardShape.Simplify(loops[0]).Count);
    }

    [Fact]
    public void RingHasOuterLoopAndHole()
    {
        var s = Mask(".......", ".#####.", ".#...#.", ".#...#.", ".#####.", ".......");
        var areas = s.TraceLoops().Select(l => CardShape.SignedArea(l)).OrderBy(a => a).ToList();
        Assert.Equal([-6.0, 20.0], areas); // дыра 3×2 (против часовой), внешний 5×4
    }

    [Fact]
    public void DiagonalPixelsAreSeparateLoops()
    {
        var s = Mask("....", ".#..", "..#.", "....");
        var loops = s.TraceLoops();
        Assert.Equal(2, loops.Count);
        Assert.All(loops, l => Assert.Equal(1, CardShape.SignedArea(l)));
    }

    [Fact]
    public void MaskPivotIsCentreOfBlueBoxFromBottomAndMarkerTakesNeighbourColour()
    {
        var s = Mask(".....", ".###.", ".#B#.", ".###.", ".....");
        Assert.Equal(CardPngFormat.Mask, s.Format);
        Assert.Equal(2, s.PivotX);
        Assert.Equal(2, s.PivotYFromBottom);
        Assert.True(s.At(2, 2));
        var t = Mask("B....", ".....", "....."); // строка 0 сверху = 2 снизу
        Assert.Equal(0, t.PivotX);
        Assert.Equal(2, t.PivotYFromBottom);
        Assert.Equal(2, Mask("....", "....", "....", "....", "....").PivotYFromBottom); // без метки — центр
    }

    [Fact]
    public void OldBackgroundFormatUsesAlpha254AndGreenPivot()
    {
        var bg = new Rgba(255, 255, 255, 254);
        var card = new Rgba(160, 120, 80, 255);
        var green = new Rgba(0, 255, 0, 255);
        var px = new[] { bg, bg, bg, bg, card, green, bg, card, card };
        var s = CardShape.FromPixels(px, 3, 3);
        Assert.Equal(CardPngFormat.OldBackground, s.Format);
        Assert.False(s.At(0, 0));
        Assert.True(s.At(1, 1));
        Assert.True(s.At(2, 1)); // зелёный с alpha 255 — внутри
        Assert.Equal((2, 1), (s.PivotX, s.PivotYFromBottom));
    }

    [Fact]
    public void ModelCoordinatesMirrorXLikeTheGame()
    {
        var s = Mask(".....", ".....", "..B..", ".....", "....."); // опора (2, 2 снизу)
        var right = s.ToModel(4, 2, 100);  // правее опоры в картинке → отрицательный x
        Assert.True(right.X < 0);
        var top = s.ToModel(2, 0, 100);    // выше опоры → положительный y
        Assert.Equal(0.03, top.Y, 6);
    }

    [Fact]
    public void ThicknessComesFromCardTypes()
    {
        if (GameFiles.Root == null) return;
        var data = GameDataSet.Load(GameFiles.Root);
        Assert.Equal(0.125, CardTypes.Thickness(data, "Card_Full"));
        Assert.Equal(0.03125, CardTypes.Thickness(data, "Card_Quarter"));
        Assert.Equal(0.125, CardTypes.Thickness(data, "NoSuchType")); // как GetCardDataForPart → Default
    }
}
