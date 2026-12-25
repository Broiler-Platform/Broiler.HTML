using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// Glyph outlines are filled by the non-zero winding rule, a pixel's alpha being the part of it the
/// outline covers along four sample lines (<see cref="BCanvas.FillGlyphContours"/>). The canvas follows
/// only the edges that reach a line; the result is that of testing every edge against every line.
/// </summary>
public sealed class GlyphFillTests
{
    [Theory]
    [InlineData(1, 12, 40, 30)]
    [InlineData(2, 60, 90, 70)]
    [InlineData(3, 400, 120, 90)] // more edges than the fill keeps on the stack
    public void An_Outline_Is_Covered_As_Its_Definition_Says(int seed, int pointsPerContour, int width, int height)
    {
        var random = new Random(seed);
        for (int round = 0; round < 20; round++)
        {
            var contours = Enumerable.Range(0, 1 + random.Next(3))
                .Select(_ => Enumerable.Range(0, 3 + random.Next(pointsPerContour))
                    .Select(_ => new PointF(random.NextSingle() * width * 1.2f - 4f, random.NextSingle() * height * 1.2f - 4f))
                    .ToArray())
                .ToList();

            using var bitmap = new BBitmap(width, height);
            using (var canvas = new BCanvas(bitmap))
                canvas.FillGlyphContours(contours, BColor.Black);

            AssertAlpha(Definition(contours, width, height), bitmap);
        }
    }

    /// <summary>Two bands of a large glyph, filled on two threads, join without a seam.</summary>
    [Fact]
    public void A_Glyph_Split_Into_Bands_Is_Filled_As_In_One()
    {
        const int width = 700, height = 500;
        var random = new Random(5);
        var contours = new List<PointF[]>
        {
            Enumerable.Range(0, 40).Select(_ => new PointF(random.NextSingle() * width, random.NextSingle() * height)).ToArray(),
        };

        int before = BRasterParallelism.MaxDegreeOfParallelism;
        try
        {
            BRasterParallelism.MaxDegreeOfParallelism = 4;
            Assert.False(BRasterParallelism.StaysInline(0, height - 1, width, concurrentWritesAllowed: true));

            using var bitmap = new BBitmap(width, height);
            using (var canvas = new BCanvas(bitmap))
                canvas.FillGlyphContours(contours, BColor.Black);

            AssertAlpha(Definition(contours, width, height), bitmap);
        }
        finally
        {
            BRasterParallelism.MaxDegreeOfParallelism = before;
        }
    }

    /// <summary>
    /// A counter — the hole in an O — runs against the outline and stays empty; a contour that runs with
    /// it is filled.
    /// </summary>
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 255)]
    public void An_Inner_Contour_Is_A_Hole_When_It_Runs_The_Other_Way(bool reversed, byte alpha)
    {
        PointF[] outer = [new(2, 2), new(18, 2), new(18, 18), new(2, 18)];
        PointF[] inner = [new(6, 6), new(14, 6), new(14, 14), new(6, 14)];
        if (reversed)
            Array.Reverse(inner);

        using var bitmap = new BBitmap(20, 20);
        using (var canvas = new BCanvas(bitmap))
            canvas.FillGlyphContours([outer, inner], BColor.Black);

        Assert.Equal(255, bitmap.GetPixel(4, 10).A);
        Assert.Equal(alpha, bitmap.GetPixel(10, 10).A);
        Assert.Equal(0, bitmap.GetPixel(0, 10).A);
    }

    /// <summary>By the other rule, every second line on the way in is the edge of a hole, whichever way it runs.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_Outline_Can_Be_Filled_By_Turns(bool reversed)
    {
        PointF[][] squares = [.. Enumerable.Range(0, 4).Select(i => i * 4f).Select(PointF[] (inset) => [new(inset, inset), new(40 - inset, inset), new(40 - inset, 40 - inset), new(inset, 40 - inset)])];
        if (reversed)
            Array.Reverse(squares[1]);

        using var bitmap = new BBitmap(40, 40);
        using (var canvas = new BCanvas(bitmap))
            canvas.FillContours(squares, new ContourFill(BColor.Black, IsEvenOdd: true));

        Assert.Equal([255, 0, 255, 0], new[] { 2, 6, 10, 20 }.Select(x => (int)bitmap.GetPixel(x, 20).A));
    }

    /// <summary>What fills it may be another colour in each pixel, and that may be a clear one.</summary>
    [Fact]
    public void Each_Pixel_Can_Have_A_Colour_Of_Its_Own()
    {
        using var bitmap = new BBitmap(20, 20);
        using (var canvas = new BCanvas(bitmap))
            canvas.FillContours([[new(2, 2), new(18, 2), new(18, 18), new(2, 18)]], new ContourFill(BColor.Black, ColorAt: (x, y) => new BColor((byte)x, (byte)y, 7, (byte)(x < 10 ? 255 : 0))));

        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
                Assert.Equal(x is >= 2 and < 10 && y is >= 2 and < 18 ? new BColor((byte)x, (byte)y, 7) : new BColor(0, 0, 0, 0), bitmap.GetPixel(x, y));
        }
    }

    /// <summary>
    /// An outline in font units, y upwards, lands scaled at the pen above the baseline; turned a quarter
    /// clockwise about a pivot, what was above the pivot is to its right.
    /// </summary>
    [Fact]
    public void A_Placement_Puts_Font_Units_On_The_Canvas()
    {
        Assert.Equal(new PointF(15f, 10f), new GlyphPlacement(10f, 20f, 0.01f).Map(new PointF(500f, 1000f)));

        var turned = new GlyphPlacement(10f, 20f, 0.01f, rotationDeg: 90f, pivotX: 15f, pivotY: 20f).Map(new PointF(500f, 1000f));
        Assert.Equal(25f, turned.X, 4);
        Assert.Equal(20f, turned.Y, 4);
    }

    /// <summary>A glyph is counted among the fills that stay on one thread, as every other small fill is.</summary>
    [Fact]
    public void A_Glyph_Counts_As_One_Inline_Fill()
    {
        bool before = BRasterParallelism.CollectDiagnostics;
        try
        {
            BRasterParallelism.CollectDiagnostics = true;
            BRasterParallelism.ResetDiagnostics();
            using var bitmap = new BBitmap(20, 20);
            using (var canvas = new BCanvas(bitmap))
                canvas.FillGlyphContours([[new(2, 2), new(18, 2), new(10, 18)]], BColor.Black);

            Assert.Equal((1L, 0L), (BRasterParallelism.Diagnostics.InlineFills, BRasterParallelism.Diagnostics.SplitFills));
        }
        finally
        {
            BRasterParallelism.ResetDiagnostics();
            BRasterParallelism.CollectDiagnostics = before;
        }
    }

    private static void AssertAlpha(byte[,] expected, BBitmap actual)
    {
        int covered = 0;
        for (int y = 0; y < actual.Height; y++)
        {
            for (int x = 0; x < actual.Width; x++)
            {
                byte alpha = actual.GetPixel(x, y).A;
                if (expected[x, y] > 0)
                    covered++;
                if (Math.Abs(alpha - expected[x, y]) > 1)
                    Assert.Fail($"({x}, {y}): alpha {alpha}, expected {expected[x, y]}");
            }
        }

        Assert.True(covered > 0, "The outline covers nothing, so nothing was compared.");
    }

    private static byte[,] Definition(IReadOnlyList<PointF[]> contours, int width, int height)
    {
        const int lines = 4;
        var alpha = new byte[width, height];
        for (int y = 0; y < height; y++)
        {
            var coverage = new float[width];
            for (int line = 0; line < lines; line++)
            {
                float at = y + (line + 0.5f) / lines;
                var crossings = new List<(float X, int Direction)>();
                foreach (var contour in contours)
                {
                    for (int i = 0; i < contour.Length; i++)
                    {
                        PointF from = contour[i], to = contour[(i + 1) % contour.Length];
                        if (at >= Math.Min(from.Y, to.Y) && at < Math.Max(from.Y, to.Y))
                            crossings.Add((from.X + (at - from.Y) / (to.Y - from.Y) * (to.X - from.X), to.Y > from.Y ? 1 : -1));
                    }
                }

                crossings.Sort((left, right) => left.X.CompareTo(right.X));
                int winding = 0;
                for (int i = 0; i + 1 < crossings.Count; i++)
                {
                    winding += crossings[i].Direction;
                    for (int x = 0; winding != 0 && x < width; x++)
                        coverage[x] += Math.Max(0f, Math.Min(crossings[i + 1].X, x + 1) - Math.Max(crossings[i].X, x)) / lines;
                }
            }

            for (int x = 0; x < width; x++)
                alpha[x, y] = (byte)Math.Round(255 * Math.Min(1f, coverage[x]));
        }

        return alpha;
    }
}
