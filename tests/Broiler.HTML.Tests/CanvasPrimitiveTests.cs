using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// What the canvas settles once for a primitive or a layer — which pixels a rectangular clip admits, how
/// a layer blends — gives each pixel what deciding it per pixel gave.
/// </summary>
public sealed class CanvasPrimitiveTests
{
    private const int Size = 10;

    /// <summary>
    /// A pixel is inside a clip when its centre is: the one centred on the right or bottom edge is drawn, the
    /// one centred on the left or top edge is not. So an edge in the middle of a pixel moves on, as in browsers.
    /// </summary>
    [Theory]
    [InlineData(2.5f, 6.5f, 3, 6)]
    [InlineData(2.4f, 6.4f, 2, 5)]
    [InlineData(2.6f, 6.6f, 3, 6)]
    [InlineData(-3f, 1f, 0, 0)]
    [InlineData(8f, 40f, 8, 9)]
    public void A_Rectangular_Clip_Admits_Pixels_By_Their_Centres(float from, float to, int first, int last)
    {
        using var bitmap = Blank();
        using var canvas = new BCanvas(bitmap);

        canvas.PushClip(RectangleF.FromLTRB(from, from, to, to));
        canvas.FillRect(new RectangleF(0, 0, Size, Size), BColor.Black);

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                bool inside = x >= first && x <= last && y >= first && y <= last;
                Assert.Equal(inside ? BColor.Black : BColor.White, bitmap.GetPixel(x, y));
            }
        }
    }

    /// <summary>A clip that excludes a rectangle still leaves it out of an opaque fill.</summary>
    [Fact]
    public void An_Excluding_Clip_Is_Asked_About_Every_Pixel()
    {
        using var bitmap = Blank();
        using var canvas = new BCanvas(bitmap);

        canvas.PushClipExclude(new RectangleF(3, 3, 2, 2));
        canvas.FillRect(new RectangleF(0, 0, Size, Size), BColor.Black);

        Assert.Equal(BColor.White, bitmap.GetPixel(4, 4));
        Assert.Equal(BColor.Black, bitmap.GetPixel(5, 4));
    }

    /// <summary>
    /// A translucent fill takes rows in runs of the same colour. It gives each pixel what it gets by itself, whatever lies
    /// beside it, also in a layer that is transparent in places.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(77)]
    [InlineData(128)]
    [InlineData(254)]
    [InlineData(255)]
    public void A_Fill_Gives_Each_Pixel_What_It_Gets_By_Itself(byte alpha)
    {
        using var expected = Backdrop();
        using var actual = Backdrop();
        using var byPixel = new BCanvas(expected);
        using var byRow = new BCanvas(actual);

        // Under a clip that leaves something out every pixel is looked at.
        byPixel.PushClipExclude(new RectangleF(-5, -5, 1, 1));
        byPixel.FillRect(new RectangleF(1, 0, 8, Size), new BColor(200, 90, 10, alpha));
        byRow.FillRect(new RectangleF(1, 0, 8, Size), new BColor(200, 90, 10, alpha));

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
        }

        static BBitmap Backdrop()
        {
            var bitmap = new BBitmap(Size, Size);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                    bitmap.SetPixel(x, y, new BColor((byte)(x / (y + 1) * 60), (byte)(y * 20), (byte)(x == y ? 250 : 40), (byte)(x > 7 ? 0 : y % 3 == 0 ? 130 : 255)));
            }

            return bitmap;
        }
    }

    /// <summary>
    /// A clip with round corners takes the same share of a pixel from all that is drawn. What lies between the corners is
    /// drawn whole.
    /// </summary>
    [Theory]
    [InlineData("rectangle")]
    [InlineData("polygon")]
    [InlineData("line")]
    [InlineData("letter")]
    [InlineData("bitmap")]
    [InlineData("tiles")]
    [InlineData("linear")]
    [InlineData("radial")]
    [InlineData("conic")]
    [InlineData("layer")]
    [InlineData("turned layer")]
    public void A_Round_Clip_Smooths_Whatever_Is_Drawn(string what)
    {
        var box = new RoundBox(new RectangleF(1, 1, 8, 8), new SizeF(4, 4), new SizeF(3, 6), default, new SizeF(2, 2));
        using var bitmap = Blank();
        using var canvas = new BCanvas(bitmap);
        using var black = new BBitmap(1, 1);
        black.Clear(BColor.Black);
        var all = new RectangleF(0, 0, Size, Size);

        canvas.PushClip(box);
        PointF[] outline = [new(-1, -1), new(Size + 1, -1), new(Size + 1, Size + 1), new(-1, Size + 1)];
        switch (what)
        {
            case "rectangle": canvas.FillRect(all, BColor.Black); break;
            case "polygon": canvas.FillPolygon(outline, BColor.Black); break;
            case "line": canvas.DrawLine(new PointF(0, 5), new PointF(Size, 5), BColor.Black, 30f); break;
            case "letter": canvas.FillGlyphContours([outline], BColor.Black); break;
            case "bitmap": canvas.DrawBitmap(black, all, new RectangleF(0, 0, 1, 1)); break;
            case "tiles": canvas.FillRectTiled(black, all, new RectangleF(0, 0, 1, 1), PointF.Empty); break;
            case "linear": canvas.FillLinearGradientRect(all, [BColor.Black, BColor.Black], null, 0f); break;
            case "radial": canvas.FillRadialGradientRect(all, [BColor.Black, BColor.Black], null, 0.5f, 0.5f); break;
            case "conic": canvas.FillConicGradientRect(all, [BColor.Black, BColor.Black], null, 0.5f, 0.5f, 0f); break;
            case "layer":
                canvas.SaveOpacityLayer(1f);
                canvas.FillRect(all, BColor.Black);
                canvas.RestoreOpacityLayer();
                break;
            case "turned layer":
                Assert.True(canvas.TrySaveWarpLayer([0f, 1f, -1f, 0f, 0f, 0f], 5f, 5f));
                canvas.FillRect(all, BColor.Black);
                canvas.RestoreWarpLayer();
                break;
        }

        canvas.PopClip();
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
                Assert.InRange(bitmap.GetPixel(x, y).R - (255f * (1f - box.CoverageAt(x + 0.5f, y + 0.5f))), -1f, 1f);
        }
    }

    /// <summary>
    /// A ring takes what its own clip has taken from a pixel at the edge into account, and that of any other clip not. So it
    /// looks the same in either case.
    /// </summary>
    [Fact]
    public void A_Ring_Is_Not_Thinner_In_A_Clip_Of_Its_Shape()
    {
        var box = new RoundBox(new RectangleF(1, 1, 8, 8), new SizeF(4, 4), new SizeF(4, 4), new SizeF(4, 4), new SizeF(4, 4));
        using var free = Blank();
        using var clipped = Blank();
        using var canvas = new BCanvas(free);
        using var clippedCanvas = new BCanvas(clipped);

        var inner = box.Inset(2, 2, 2, 2);
        var border = new RoundBorder(box.Rect, inner.Rect, BColor.Black, BColor.Black, BColor.Black, BColor.Black);
        canvas.FillRing(box, inner, border);
        clippedCanvas.PushClip(box);
        clippedCanvas.FillRing(box, inner, border);

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
                Assert.InRange(clipped.GetPixel(x, y).R, free.GetPixel(x, y).R - 1, free.GetPixel(x, y).R + 1);
        }

        Assert.InRange(free.GetPixel(2, 2).R, 1, 254);
    }

    /// <summary>Each mode mixes (200, 100, 50) into (100, 150, 250) by its formula in Compositing and Blending 1.</summary>
    [Theory]
    [InlineData("multiply", 78, 59, 49)]
    [InlineData("MULTIPLY", 78, 59, 49)]
    [InlineData("screen", 222, 191, 251)]
    [InlineData("darken", 100, 100, 50)]
    [InlineData("lighten", 200, 150, 250)]
    [InlineData("overlay", 157, 127, 247)]
    [InlineData("difference", 100, 50, 200)]
    [InlineData("plus-lighter", 255, 250, 255)]
    [InlineData("normal", 200, 100, 50)]
    [InlineData("no-such-mode", 200, 100, 50)]
    public void A_Blend_Layer_Mixes_By_Its_Modes_Formula(string mode, byte red, byte green, byte blue)
    {
        using var bitmap = new BBitmap(Size, Size);
        bitmap.Clear(BColor.FromArgb(255, 100, 150, 250));
        using var canvas = new BCanvas(bitmap);

        canvas.SaveBlendLayer(mode);
        canvas.FillRect(new RectangleF(0, 0, Size, Size), BColor.FromArgb(255, 200, 100, 50));
        canvas.RestoreBlendLayer();

        Assert.Equal(BColor.FromArgb(255, red, green, blue), bitmap.GetPixel(5, 5));
    }

    /// <summary>
    /// Every mode makes of two colours what Chromium does, which rounds more often and so ends up to two steps away.
    /// The pairs reach each branch of the formulas: light and dark on either side, a channel at either end, and a
    /// colour that has to be drawn back into range.
    /// </summary>
    [Theory]
    [InlineData("multiply", 0x4F3B2B, 0x361613, 0x1E1302, 0x00FF14, 0x000020)]
    [InlineData("screen", 0xDEBFE3, 0xECBDF1, 0xFBF130, 0x00FF94, 0xFFFFA0)]
    [InlineData("overlay", 0x9D7FC6, 0xD82B26, 0xF6E304, 0x00FF28, 0x00FF40)]
    [InlineData("darken", 0x646432, 0x3C1E14, 0x1E140A, 0x00FF28, 0x000040)]
    [InlineData("lighten", 0xC896DC, 0xE6B4F0, 0xFAF028, 0x00FF80, 0xFFFF80)]
    [InlineData("color-dodge", 0xFFF7FF, 0xFF66FF, 0xFFFF2A, 0x00FF50, 0x00FF81)]
    [InlineData("color-burn", 0x39004C, 0x950005, 0xD44000, 0x00FF00, 0x00FF00)]
    [InlineData("hard-light", 0xBC7656, 0x6C7BE3, 0x3B2604, 0x00FF29, 0xFF0041)]
    [InlineData("soft-light", 0x8689CA, 0xDA343A, 0xF6E409, 0x00FF28, 0x00FF40)]
    [InlineData("difference", 0x6432AA, 0xAA96DC, 0xDCDC1E, 0x000058, 0xFFFF40)]
    [InlineData("exclusion", 0x8E84B8, 0xB6A6DE, 0xDCDE2E, 0x000080, 0xFFFF80)]
    [InlineData("hue", 0xCB7B53, 0x0076B1, 0xFFD5AB, 0x00F078, 0xFF68B4)]
    [InlineData("saturation", 0x5998EF, 0xD2261E, 0xE0DFCC, 0x00FF28, 0x00FF40)]
    [InlineData("color", 0xDA7644, 0x0076B1, 0xE5DBD1, 0x00F078, 0xFF68B4)]
    [InlineData("luminosity", 0x5284CA, 0xFF6B64, 0x191800, 0x19FF3D, 0x009325)]
    public void A_Blend_Layer_Mixes_Like_Chromium(string mode, params int[] expected)
    {
        (int Source, int Backdrop)[] pairs =
            [(0xC86432, 0x6496DC), (0x3CB4F0, 0xE61E14), (0x1E140A, 0xFAF028), (0x00FF80, 0x00FF28), (0xFF0080, 0x00FF40)];
        for (int i = 0; i < pairs.Length; i++)
        {
            using var bitmap = new BBitmap(Size, Size);
            bitmap.Clear(Opaque(pairs[i].Backdrop));
            using var canvas = new BCanvas(bitmap);

            canvas.SaveBlendLayer(mode);
            canvas.FillRect(new RectangleF(0, 0, Size, Size), Opaque(pairs[i].Source));
            canvas.RestoreBlendLayer();

            var (actual, wanted) = (bitmap.GetPixel(5, 5), Opaque(expected[i]));
            int off = Math.Max(Math.Abs(actual.R - wanted.R), Math.Max(Math.Abs(actual.G - wanted.G), Math.Abs(actual.B - wanted.B)));
            Assert.True(off <= 2 && actual.A == 255, $"pair {i}: {actual} instead of {wanted}");
        }

        static BColor Opaque(int rgb) => BColor.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
    }

    /// <summary>A blend counts only as far as there is a backdrop: over nothing, the colour stays what it is.</summary>
    [Theory]
    [InlineData("multiply")]
    [InlineData("color-burn")]
    [InlineData("soft-light")]
    [InlineData("luminosity")]
    public void A_Blend_Layer_Over_Nothing_Keeps_Its_Colour(string mode)
    {
        using var bitmap = new BBitmap(Size, Size);
        using var canvas = new BCanvas(bitmap);

        canvas.SaveBlendLayer(mode);
        canvas.FillRect(new RectangleF(0, 0, Size, Size), BColor.FromArgb(128, 200, 100, 50));
        canvas.RestoreBlendLayer();

        Assert.Equal(BColor.FromArgb(128, 200, 100, 50), bitmap.GetPixel(5, 5));
    }

    /// <summary>
    /// A radial fill given radii ends on that ellipse, which the canvas's scale enlarges with the rest; one
    /// without ends in the farthest corner.
    /// </summary>
    [Theory]
    [InlineData(1f, 4f, 2f, 4f, 2f)]
    [InlineData(0.5f, 8f, 4f, 4f, 2f)]
    [InlineData(-1f, 4f, 2f, 4f, 2f)]
    [InlineData(1f, null, null, 7.0711f, 7.0711f)]
    public void A_Radial_Fill_Ends_On_Its_Ellipse(float scale, float? radiusX, float? radiusY, float endX, float endY)
    {
        using var bitmap = Blank();
        using var canvas = new BCanvas(bitmap);
        canvas.Translate(scale < 0 ? Size : 0, scale < 0 ? Size : 0);
        canvas.Scale(scale);

        canvas.FillRadialGradientRect(
            new RectangleF(0, 0, Size / MathF.Abs(scale), Size / MathF.Abs(scale)), [BColor.Black, BColor.White], [1f, 1f], 0.5f, 0.5f,
            radiusX is { } x && radiusY is { } y ? new SizeF(x, y) : null);

        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                float across = (column + 0.5f - Size / 2f) / endX, down = (row + 0.5f - Size / 2f) / endY;
                Assert.Equal(across * across + down * down < 1f ? BColor.Black : BColor.White, bitmap.GetPixel(column, row));
            }
        }
    }

    /// <summary>
    /// A polygon fills the pixels that have an odd number of its sides to the right of their centre. Here are some hundred of all
    /// kinds: with sides that cross each other or a centre, with points on top of each other, and beyond the canvas.
    /// </summary>
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(9)]
    [InlineData(1200)]
    public void A_Polygon_Fills_What_Is_In_It(int points)
    {
        var random = new Random(points);
        for (int round = 0; round < 60; round++)
        {
            // Every other one has its points on a grid through the centres of the pixels.
            PointF[] polygon = [.. Enumerable.Range(0, points).Select(_ => round % 2 == 0
                ? new PointF(random.Next(-6, 32) / 2f, random.Next(-6, 32) / 2f)
                : new PointF((random.NextSingle() * 16) - 3, (random.NextSingle() * 16) - 3))];
            using var bitmap = Blank();
            using var canvas = new BCanvas(bitmap);
            canvas.PushClip(new RectangleF(1, 0, Size, Size - 1));

            canvas.FillPolygon(polygon, BColor.Black);

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                    Assert.Equal(x >= 1 && y < Size - 1 && IsIn(polygon, x + 0.5f, y + 0.5f) ? BColor.Black : BColor.White, bitmap.GetPixel(x, y));
            }
        }

        static bool IsIn(PointF[] polygon, float x, float y) => polygon.Zip([.. polygon.Skip(1), polygon[0]]).Count(side =>
            (side.First.Y > y) != (side.Second.Y > y)
            && x < ((side.First.X - side.Second.X) * (y - side.Second.Y) / (side.First.Y - side.Second.Y)) + side.Second.X) % 2 != 0;
    }

    private static BBitmap Blank()
    {
        var bitmap = new BBitmap(Size, Size);
        bitmap.Clear(BColor.White);
        return bitmap;
    }
}
