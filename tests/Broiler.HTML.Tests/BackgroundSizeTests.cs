using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Media.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// <c>background-size</c> takes any CSS length, and <c>auto</c>, <c>cover</c> and <c>contain</c>, for a gradient
/// as for an image. A gradient has no size and no ratio of its own, so all three give it the whole box
/// (CSS Backgrounds 3 §3.9).
/// </summary>
/// <remarks>
/// Gradients had a reader of their own, which knew only <c>px</c> and <c>%</c>. Any other value came out as 0
/// and was painted as a tile of one pixel. The box here is 200 by 100 pixels, an em 20.
/// </remarks>
public sealed class BackgroundSizeTests
{
    private const string Gradient = "linear-gradient(60deg,red,lime,blue)";

    [Theory]
    [InlineData("2em 1em", "40px 20px")]
    [InlineData("2rem 1in", "32px 96px")]
    [InlineData("calc(50% - 20px) 50%", "80px 50px")]
    [InlineData("cover", "200px 100px")]
    [InlineData("contain", "200px 100px")]
    [InlineData("auto", "200px 100px")]
    [InlineData("auto auto", "200px 100px")]
    [InlineData("40px", "40px 100px")]
    [InlineData("2em auto", "40px 100px")]
    [InlineData("auto 1em", "200px 20px")]
    [InlineData("25%", "50px 100px")]
    public void A_Gradient_Is_Sized_By_Any_Value(string size, string inPixels) =>
        Assert.Equal(Paint(Gradient, inPixels), Paint(Gradient, size));

    /// <summary>
    /// The image is 30 by 10 pixels, so a width alone gives a third of it as the height. What fits into the box ends with a whole
    /// pixel, as in browsers.
    /// </summary>
    [Theory]
    [InlineData("3em", "60px 20px")]
    [InlineData("auto 1em", "60px 20px")]
    [InlineData("3em 2em", "60px 40px")]
    [InlineData("calc(50% - 40px)", "60px 20px")]
    [InlineData("auto", "30px 10px")]
    [InlineData("contain", "200px 67px")]
    [InlineData("cover", "300px 100px")]
    public void An_Image_Is_Sized_By_Any_Value(string size, string inPixels) =>
        Assert.Equal(Paint(Image, inPixels), Paint(Image, size));

    /// <summary>What is sized to nothing in either direction is not painted.</summary>
    [Theory]
    [InlineData("0 20px")]
    [InlineData("2em 0")]
    [InlineData("0")]
    public void Nothing_Is_Painted_At_No_Size(string size)
    {
        var bare = Paint("none", "auto");

        Assert.Equal(bare, Paint(Gradient, size));
        Assert.Equal(bare, Paint(Image, size));
    }

    private static string Image { get; } = MakeImage();

    private static string MakeImage()
    {
        using var bitmap = new BBitmap(30, 10);
        for (int y = 0; y < 10; y++)
        {
            for (int x = 0; x < 30; x++)
                bitmap.SetPixel(x, y, BColor.FromArgb(255, (byte)(x * 8), (byte)(y * 25), 90));
        }

        return $"url(data:image/png;base64,{Convert.ToBase64String(bitmap.Encode(ImageEncodeFormat.Png))})";
    }

    private static byte[] Paint(string background, string size)
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"width:200px;height:100px;font-size:20px;background-image:{background};background-size:{size}\"></div>", 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);
        return paint.Image.PixelBytes.ToArray();
    }
}
