using System.Drawing;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Tests;

/// <summary>The shape of a box with round corners, and the dashes of a border along it.</summary>
public sealed class RoundBoxTests
{
    private static RoundBox Box(float width, float height, float radius) => Box(width, height, new SizeF(radius, radius));

    private static RoundBox Box(float width, float height, SizeF radii) => new(new RectangleF(10, 10, width, height), radii, radii, radii, radii);

    private static float Area(RoundBox box)
    {
        float area = 0f;
        for (int y = 0; y < 100; y++)
        {
            for (int x = 0; x < 100; x++)
                area += box.CoverageAt(x + 0.5f, y + 0.5f);
        }

        return area;
    }

    /// <summary>What the pixels are covered by adds up to the area of the shape, down to a tenth of a pixel or two.</summary>
    [Theory]
    [InlineData(60, 60, 30, 30)]
    [InlineData(60, 60, 10, 10)]
    [InlineData(60, 40, 30, 20)]
    [InlineData(61, 43, 30.5, 8)]
    [InlineData(12, 12, 6, 6)]
    [InlineData(40, 20, 5, 0)]
    public void The_Pixels_Cover_Its_Area(float width, float height, float across, float down)
    {
        float expected = (width * height) - ((4f - MathF.PI) * across * down);

        Assert.Equal(expected, Area(Box(width, height, new SizeF(across, down))), expected * 0.003f);
    }

    /// <summary>In a leaf two opposite corners reach over all of the box, and both cut it.</summary>
    [Fact]
    public void Opposite_Corners_Overlap()
    {
        var leaf = new RoundBox(new RectangleF(10, 10, 40, 40), TopRight: new SizeF(40, 40), BottomLeft: new SizeF(40, 40));

        Assert.Equal(1f, leaf.CoverageAt(30.5f, 30.5f));
        Assert.Equal(0f, leaf.CoverageAt(47.5f, 12.5f));
        Assert.Equal(0f, leaf.CoverageAt(12.5f, 47.5f));
        Assert.Equal(1600f * ((MathF.PI / 2f) - 1f), Area(leaf), 5f);
    }

    /// <summary>
    /// A row tells which pixels the box covers at all and which whole, without a look at each. It may be asked for a part
    /// of them only.
    /// </summary>
    [Fact]
    public void A_Row_Knows_What_Is_Covered()
    {
        RoundBox[] boxes =
        [
            new(new RectangleF(10, 10, 60, 30), new SizeF(20, 10), new SizeF(5, 25), new SizeF(30, 5), default),
            Box(40, 40, new SizeF(20, 20)), Box(61, 27, new SizeF(13.5f, 13.5f)), Box(33, 48, new SizeF(0.4f, 24)), Box(50, 6, new SizeF(25, 3)),
            new(new RectangleF(10.3f, 9.8f, 41.5f, 40.2f), new SizeF(30, 12), new SizeF(11.5f, 28), new SizeF(9, 9), new SizeF(32, 12)),
            new(new RectangleF(10, 10, 40, 40), TopRight: new SizeF(40, 40), BottomLeft: new SizeF(40, 40)),
            new(new RectangleF(10, 10, 30, 20)),
        ];
        foreach (var box in boxes)
        {
            for (int y = 0; y < 70; y++)
            {
                foreach (var (from, to) in new[] { (0, 89), (0, 14), (12, 30), (35, 89), (60, 60) })
                {
                    var (first, firstWhole, lastWhole, last) = box.RowAt(y, from, to);
                    for (int x = from; x <= to; x++)
                    {
                        float covered = box.CoverageAt(x + 0.5f, y + 0.5f);
                        Assert.Equal(covered > 0f, x >= first && x <= last);
                        Assert.Equal(covered >= 1f, x >= firstWhole && x <= lastWhole);
                    }
                }
            }
        }
    }

    [Fact]
    public void Overlapping_Corners_Shrink_By_One_Factor()
    {
        var box = new RoundBox(new RectangleF(0, 0, 100, 40), new SizeF(40, 40), new SizeF(80, 80), new SizeF(40, 40), new SizeF(80, 80)).Fit();

        Assert.Equal(40f / 3f, box.TopLeft.Width, 3);
        Assert.Equal(80f / 3f, box.TopRight.Height, 3);
        Assert.Equal(box, box.Fit());
        Assert.Equal(new SizeF(20, 20), Box(100, 40, 999).Fit().BottomLeft);
        Assert.Equal(new SizeF(20, 30), Box(100, 80, new SizeF(20, 30)).Fit().TopLeft);

        // Each of the four sides counts.
        var (wide, high) = (new SizeF(75, 10), new SizeF(10, 30));
        var place = new RectangleF(0, 0, 100, 40);
        Assert.All(
            [new RoundBox(place, wide, wide), new RoundBox(place, BottomRight: wide, BottomLeft: wide), new RoundBox(place, high, BottomLeft: high), new RoundBox(place, TopRight: high, BottomRight: high)],
            static large => Assert.Equal(20f / 3f, Math.Min(Least(large.Fit().TopLeft, large.Fit().TopRight), Least(large.Fit().BottomRight, large.Fit().BottomLeft)), 3));

        // A corner that is flat in one direction is square, but its radius in the other counts.
        var flat = new RoundBox(new RectangleF(0, 0, 100, 40), new SizeF(180, 0), new SizeF(20, 20)).Fit();
        Assert.Equal((new SizeF(0, 0), new SizeF(10, 10)), (flat.TopLeft, flat.TopRight));

        static float Least(SizeF one, SizeF other) => new[] { one.Width, one.Height, other.Width, other.Height }.Where(static radius => radius > 0f).DefaultIfEmpty(float.PositiveInfinity).Min();
    }

    /// <summary>The middle that a wide shadow leaves free may have shrunk to less than nothing.</summary>
    [Fact]
    public void A_Box_Without_Extent_Has_No_Corners()
    {
        var gone = Box(60, 20, 8).Grow(-12);

        Assert.Equal(new RectangleF(22, 22, 36, -4), gone.Rect);
        Assert.False(gone.IsRound);
        Assert.Equal(default, gone.TopLeft);
        Assert.Equal(new RectangleF(7, 7, 66, 26), gone.Grow(15).Rect);

        // One corner was larger than the others, and is gone as well.
        var uneven = new RoundBox(new RectangleF(10, 10, 60, 20), new SizeF(20, 20)).Grow(-12);
        Assert.Equal((default, default, default, default), (uneven.TopLeft, uneven.TopRight, uneven.BottomRight, uneven.BottomLeft));
    }

    [Fact]
    public void The_Corners_Inside_A_Border_Are_Smaller_By_Its_Width()
    {
        var inner = Box(60, 40, 12).Inset(left: 20, top: 4, right: 2, bottom: 12);

        Assert.Equal(new RectangleF(30, 14, 38, 24), inner.Rect);
        Assert.Equal((0f, 8f), (inner.TopLeft.Width, inner.TopLeft.Height));
        Assert.Equal((10f, 8f), (inner.TopRight.Width, inner.TopRight.Height));
        Assert.Equal((10f, 0f), (inner.BottomRight.Width, inner.BottomRight.Height));
    }

    /// <summary>
    /// CSS Backgrounds 4, "outset-adjusted border radius": a shadow keeps square corners square, and rounds those with a
    /// small radius less, but for a circle, which stays one.
    /// </summary>
    [Theory]
    [InlineData(40, 0, 8, 0)]
    [InlineData(40, 10, 8, 18)]
    [InlineData(40, 8, 8, 16)]
    [InlineData(4000, 4, 8, 11)]
    [InlineData(40, 4, 8, 11.008)]
    [InlineData(8, 4, 16, 20)]
    [InlineData(40, 10, -4, 6)]
    [InlineData(40, 3, -4, 0)]
    public void A_Spread_Shadow_Has_The_Corners_Of_The_Specification(float size, float radius, float spread, float expected) =>
        Assert.Equal(expected, Box(size, size, radius).Outset(spread).TopLeft.Width, 3);

    /// <summary>
    /// The dashes have one length, the last ends a gap before the first, and there are as many as fit best. They go on
    /// around the corners.
    /// </summary>
    [Theory]
    [InlineData(80, 50, 15, 2, false, 6, 4)]
    [InlineData(80, 50, 15, 4, false, 8, 4)]
    [InlineData(80, 50, 25, 3, false, 6, 3)]
    [InlineData(80, 50, 0, 3, false, 6, 3)]
    [InlineData(80, 50, 15, 2, true, 2, 2)]
    [InlineData(80, 50, 15, 3, true, 3, 3)]
    public void Dashes_Run_Evenly_Around_The_Box(float width, float height, float radius, float line, bool isDotted, float dash, float gap)
    {
        var box = Box(width, height, radius);
        var dashes = new DashedOutline(box, line, isDotted);
        var path = Along(box).ToList();
        float step = Length(box) / path.Count;

        var lengths = new List<float>();
        float covered = 0f;
        foreach (var point in path)
        {
            float coverage = dashes.CoverageAt(point.X, point.Y);
            covered += coverage * step;
            if (coverage < 0.5f && covered > 0f && lengths.Count % 2 == 0)
                lengths.Add(covered);
            else if (coverage >= 0.5f && lengths.Count % 2 == 1)
                lengths.Add(covered = 0f);
        }

        var drawn = lengths.Where((_, i) => i % 2 == 0).ToList();
        Assert.Equal(MathF.Round(Length(box) / (dash + gap)), drawn.Count);
        Assert.All(drawn.Skip(1).SkipLast(1), length => Assert.Equal(dash, length, 1f));
        Assert.True(dashes.CoverageAt(10 + radius + (dash / 2), 10) > 0.99f, "The first does not start where the top side does.");
        Assert.True(dashes.CoverageAt(10 + radius - (gap / 2), 10 + (radius == 0 ? gap / 2 : 0)) < 0.6f, "Nothing is left between the last and the first.");
    }

    /// <summary>In an image with twice the pixels of the page the dashes are twice as large, and not those of a wider line.</summary>
    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(6, true)]
    public void Dashes_Go_By_The_Width_On_The_Page(float line, bool isDotted)
    {
        var box = Box(80, 50, 15);
        var large = new RoundBox(new RectangleF(box.Rect.X * 2, box.Rect.Y * 2, 160, 100), new SizeF(30, 30), new SizeF(30, 30), new SizeF(30, 30), new SizeF(30, 30));
        var (dashes, largeDashes) = (new DashedOutline(box, line, isDotted), new DashedOutline(large, line, isDotted, scale: 2));

        Assert.All(Along(box), point => Assert.Equal(dashes.CoverageAt(point.X, point.Y), largeDashes.CoverageAt(point.X * 2, point.Y * 2), 0.26f));
    }

    /// <summary>
    /// The dots of a wide border are round, and the first has its middle where the top side starts, also if that is a
    /// square corner.
    /// </summary>
    [Theory]
    [InlineData(15)]
    [InlineData(0)]
    public void Wide_Dots_Are_Round(int radius)
    {
        var dots = new DashedOutline(Box(80, 50, radius), 6, isDotted: true);

        float area = 0f;
        for (float y = 5.5f; y < 15; y++)
        {
            for (float x = radius + 5.5f; x < radius + 15; x++)
                area += dots.CoverageAt(x, y);
        }

        Assert.Equal(MathF.PI * 9f, area, 1f);
        Assert.Equal(1f, dots.CoverageAt(radius + 10, 10));
        Assert.Equal(0f, dots.CoverageAt(radius + 16, 10));
    }

    private static float Length(RoundBox box) => (2 * (box.Rect.Width + box.Rect.Height)) - ((8 - (2 * MathF.PI)) * box.TopLeft.Width);

    /// <summary>Points along a box with circles for corners, clockwise from the start of its top side.</summary>
    private static IEnumerable<PointF> Along(RoundBox box)
    {
        const float Step = 0.1f;
        var rect = box.Rect;
        float radius = box.TopLeft.Width, arc = radius * MathF.PI / 2f;
        for (float s = Step / 2; s < Length(box); s += Step)
        {
            float rest = s;
            for (int side = 0; ; side++)
            {
                float straight = (side % 2 == 0 ? rect.Width : rect.Height) - (2 * radius);
                if (rest < straight + arc)
                {
                    var (sin, cos) = MathF.SinCos(rest < straight ? 0f : (rest - straight) / radius);
                    float ahead = radius + Math.Min(rest, straight) + (radius * sin), aside = radius * (1 - cos);
                    yield return side switch
                    {
                        0 => new PointF(rect.Left + ahead, rect.Top + aside),
                        1 => new PointF(rect.Right - aside, rect.Top + ahead),
                        2 => new PointF(rect.Right - ahead, rect.Bottom - aside),
                        _ => new PointF(rect.Left + aside, rect.Bottom - ahead),
                    };
                    break;
                }

                rest -= straight + arc;
            }
        }
    }
}
