using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// What the canvas settles once for a primitive or a layer — which pixels a rectangular clip admits, how
/// a layer blends — gives each pixel what deciding it per pixel gave.
/// </summary>
public sealed class CanvasPrimitiveTests
{
    private const int Size = 10;

    /// <summary>
    /// A pixel is inside a clip when its centre is: the one centred on the left or top edge is drawn, the
    /// one centred on the right or bottom edge is not.
    /// </summary>
    [Theory]
    [InlineData(2.5f, 6.5f, 2, 5)]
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
    [InlineData("hue", 200, 100, 50)]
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

    private static BBitmap Blank()
    {
        var bitmap = new BBitmap(Size, Size);
        bitmap.Clear(BColor.White);
        return bitmap;
    }
}
