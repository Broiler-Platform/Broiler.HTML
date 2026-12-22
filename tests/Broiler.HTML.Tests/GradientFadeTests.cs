using Broiler.Graphics.Color;

namespace Broiler.HTML.Tests;

/// <summary>
/// The colours between two stops of a gradient: each stop counts as much as it is opaque (CSS Images 3 §3.4.2),
/// and one without a hue takes the other's (CSS Color 4 §12.2).
/// </summary>
/// <remarks>
/// <c>transparent</c> is transparent black. Mixed with no regard to that, a red glow turned grey on its way
/// out and looked half its size. In <c>oklch</c> and <c>hsl</c> a white or black stop was given a hue as well,
/// so white faded to blue through green.
/// </remarks>
public sealed class GradientFadeTests
{
    public static TheoryData<string, string> KindsAndSpaces()
    {
        var data = new TheoryData<string, string>();
        foreach (var kind in new[] { "linear-gradient(90deg", "radial-gradient(circle", "conic-gradient(from 0deg" })
        {
            foreach (var space in new[] { "", " in oklch", " in hsl" })
                data.Add(kind, space);
        }

        return data;
    }

    /// <summary>Red that fades to nothing over white is red with more and more white in it, and never grey.</summary>
    [Theory]
    [MemberData(nameof(KindsAndSpaces))]
    public void A_Fade_To_Transparent_Keeps_Its_Colour(string kind, string space)
    {
        var image = Paint($"{kind}{space}, red, transparent)");

        var greens = new HashSet<byte>();
        foreach (var pixel in image)
        {
            Assert.Equal((255, pixel.G), (pixel.R, pixel.B));
            greens.Add(pixel.G);
        }

        Assert.True(greens.Count > 90, $"Only {greens.Count} steps from red to white.");
    }

    /// <summary>It is the fade to red with an alpha of 0.</summary>
    [Theory]
    [MemberData(nameof(KindsAndSpaces))]
    public void Transparent_Is_No_Colour_Of_Its_Own(string kind, string space) =>
        Assert.Equal(Paint($"{kind}{space}, rgba(255,0,0,0), red 40%, rgba(255,0,0,0))"), Paint($"{kind}{space}, transparent, red 40%, transparent)"));

    /// <summary>Halfway from a fifth of red to all of blue there is five times as much blue as red.</summary>
    [Fact]
    public void Each_Stop_Counts_As_Much_As_It_Is_Opaque()
    {
        var pixel = Paint("linear-gradient(90deg, rgba(255,0,0,.2), blue)")[Row + 100];

        // Alpha 0.6 of (255 · 0.1 / 0.6, 0, 255 · 0.5 / 0.6), over white.
        Assert.InRange(pixel.R, 126, 129);
        Assert.InRange(pixel.G, 100, 103);
        Assert.InRange(pixel.B, 228, 231);
    }

    /// <summary>
    /// White, black or grey turns into blue without another hue between: the colours are those of
    /// <c>color-mix()</c> in Chromium. Its gradients agree in <c>hsl</c>; in <c>oklch</c> they drift off a
    /// few degrees on the way from white or grey.
    /// </summary>
    [Theory]
    [InlineData("oklch", "white", 150, 179, 233)]
    [InlineData("oklch", "black", 13, 35, 78)]
    [InlineData("oklch", "#808080", 91, 118, 168)]
    [InlineData("hsl", "white", 171, 184, 210)]
    [InlineData("hsl", "#808080", 89, 115, 166)]
    public void A_Colour_Without_A_Hue_Takes_The_Others(string space, string from, byte red, byte green, byte blue)
    {
        var pixel = Paint($"linear-gradient(90deg in {space}, {from}, #3366cc)")[Row + 100];

        Assert.InRange(pixel.R, red - 2, red + 2);
        Assert.InRange(pixel.G, green - 2, green + 2);
        Assert.InRange(pixel.B, blue - 2, blue + 2);
    }

    private const int Width = 200, Height = 100, Row = 50 * Width;

    private static BColor[] Paint(string gradient)
    {
        using var container = TiledPaint.Lay($"<div style=\"width:{Width}px;height:{Height}px;background:{gradient}\"></div>", Width, Height);
        using var paint = TiledPaint.Of(container, Width, Height, tiles: 1);
        var pixels = new BColor[Width * Height];
        for (int index = 0; index < pixels.Length; index++)
            pixels[index] = paint.Image.GetPixel(index % Width, index / Width);

        return pixels;
    }
}
