using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Orchestration.IR;
using Broiler.Media.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A picture that is shown much smaller than it is shows a mean of its pixels. It is halved as long as it stays as large as what
/// is shown, as browsers do.
/// </summary>
/// <remarks>
/// Each pixel was a mix of four, however many there are for it. A photo of a brick wall had a pattern that is not there, and the
/// lines of a drawing had gaps. And a window got all of the pixels for each frame.
/// </remarks>
public sealed class SmallPictureTests
{
    /// <summary>A picture of any colours, some of them transparent.</summary>
    private static BBitmap Any(int width, int height)
    {
        var random = new Random(width * height);
        var picture = new BBitmap(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte alpha = random.Next(3) switch { 0 => (byte)random.Next(256), 1 => 0, _ => 255 };
                picture.SetPixel(x, y, new BColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), x < width / 2 ? (byte)255 : alpha));
            }
        }

        return picture;
    }

    /// <summary>
    /// Each pixel is the mean of two by two. Where a side has an odd number of them, it is one of three, of which the one in the
    /// middle counts twice. They count as much as they are opaque.
    /// </summary>
    [Theory]
    [InlineData(8, 6)]
    [InlineData(7, 6)]
    [InlineData(8, 5)]
    [InlineData(9, 7)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(1, 6)]
    [InlineData(5, 1)]
    [InlineData(1, 1)]
    [InlineData(700, 501)]
    public void Half_Of_It_Is_The_Mean_Of_Its_Pixels(int width, int height)
    {
        using var picture = Any(width, height);
        using var half = HalfSize.Of(picture);

        Assert.Equal((Math.Max(1, width / 2), Math.Max(1, height / 2)), (half.Width, half.Height));
        for (int y = 0; y < half.Height; y++)
        {
            for (int x = 0; x < half.Width; x++)
            {
                double[] sum = new double[4];
                double all = 0;
                foreach (var (row, tall) in Taken(y, height))
                {
                    foreach (var (column, wide) in Taken(x, width))
                    {
                        var pixel = picture.GetPixel(column, row);
                        double share = tall * wide, opaque = share * pixel.A;
                        (sum[0], sum[1], sum[2], sum[3], all) = (sum[0] + (pixel.R * opaque), sum[1] + (pixel.G * opaque), sum[2] + (pixel.B * opaque), sum[3] + opaque, all + share);
                    }
                }

                var actual = half.GetPixel(x, y);
                Assert.InRange(actual.A - (sum[3] / all), -1, 1);

                // The less opaque it is, the less exact its colour can be, and the less that matters.
                double tolerance = actual.A == 0 ? 255 : 1 + (255.0 / actual.A);
                Assert.InRange(actual.R - (sum[0] / Math.Max(1, sum[3])), -tolerance, tolerance);
                Assert.InRange(actual.G - (sum[1] / Math.Max(1, sum[3])), -tolerance, tolerance);
                Assert.InRange(actual.B - (sum[2] / Math.Max(1, sum[3])), -tolerance, tolerance);
            }
        }

        static (int Pixel, int Share)[] Taken(int pixel, int size) => size == 1 ? [(0, 1)]
            : size % 2 == 0 ? [(2 * pixel, 1), ((2 * pixel) + 1, 1)]
            : [(2 * pixel, 1), ((2 * pixel) + 1, 2), ((2 * pixel) + 2, 1)];
    }

    /// <summary>For a picture of 240 by 160 pixels.</summary>
    [Theory]
    [InlineData(500, 400, 240, 160)]
    [InlineData(240, 160, 240, 160)]
    [InlineData(121, 80, 240, 160)]
    [InlineData(120, 81, 240, 160)]
    [InlineData(120, 80, 120, 80)]
    [InlineData(120.3f, 80.4f, 120, 80)]
    [InlineData(61, 40, 120, 80)]
    [InlineData(60, 40, 60, 40)]
    [InlineData(9, 7, 15, 10)]
    [InlineData(7, 5, 7, 5)]
    [InlineData(240, 5, 240, 160)]
    [InlineData(0.2f, 0.2f, 1, 1)]
    public void It_Is_Never_Smaller_Than_What_Is_Shown(float width, float height, int pixelsAcross, int pixelsDown)
    {
        using var picture = new ImageAdapter(new BBitmap(240, 160));

        var drawn = picture.ForSize(new SizeF(width, height), 1);

        Assert.Equal((pixelsAcross, pixelsDown), ((int)drawn.Width, (int)drawn.Height));
        Assert.Same(drawn, picture.ForSize(new SizeF(width, height), 1));

        // A part of it is the same part of that.
        var (same, part) = ISizedPicture.ForSize(picture, new RectangleF(24, 40, 120, 80), new SizeF(width / 4, height / 6), new SizeF(2, 3));
        Assert.Same(drawn, same);
        Assert.Equal(pixelsAcross * 0.1f, part.X, 0.001f);
        Assert.Equal(pixelsDown * 0.25f, part.Y, 0.001f);
        Assert.Equal(new SizeF(pixelsAcross * 0.5f, pixelsDown * 0.5f), part.Size);
    }

    /// <summary>A picture with black and white pixels by turns is grey, wherever it is shown in an eighth of its size.</summary>
    [Theory]
    [InlineData("<div style=\"width:20px;height:16px;background:url(PICTURE) 0 0 / 20px 16px\"></div>")]
    [InlineData("<div style=\"width:20px;height:16px;background:url(PICTURE) center / contain no-repeat\"></div>")]
    [InlineData("<div style=\"width:20px;height:16px;background:url(PICTURE) 0 0 / 10px 8px\"></div>")]
    [InlineData("<img src=\"PICTURE\" style=\"display:block\" width=20 height=16>")]
    [InlineData("<img src=\"PICTURE\" style=\"display:block;object-fit:cover\" width=20 height=16>")]
    [InlineData("<div style=\"width:20px;height:16px;overflow:hidden;border-radius:1px\"><img src=\"PICTURE\" style=\"display:block\" width=20 height=16></div>")]
    public void All_Of_Its_Pixels_Count(string page)
    {
        page = page.Replace("PICTURE", Chessboard(160, 128));

        using var image = TestContent.Paint(page, WindowPaint.Width, WindowPaint.Height);
        using var window = new WindowPaint(page);
        using var inWindow = window.Paint();
        foreach (var pixelAt in new Func<int, int, BColor>[] { image.GetPixel, inWindow.GetPixel })
        {
            for (int y = 1; y < 15; y++)
            {
                for (int x = 1; x < 19; x++)
                    Assert.True(WindowPaint.Difference(pixelAt(x, y), new BColor(128, 128, 128)) <= 1, $"({x}, {y}) is {pixelAt(x, y)}.");
            }
        }
    }

    /// <summary>In a box that is drawn smaller, that is the size that counts.</summary>
    [Fact]
    public void So_They_Do_In_A_Box_That_Is_Scaled()
    {
        using var image = TestContent.Paint($"<img src=\"{Chessboard(160, 128)}\" style=\"display:block;transform:scale(.125);transform-origin:0 0\">", 100, 60);

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 20; x++)
                Assert.True(WindowPaint.Difference(image.GetPixel(x, y), new BColor(128, 128, 128)) <= 1, $"({x}, {y}) is {image.GetPixel(x, y)}.");
        }
    }

    /// <summary>A window gets no more pixels than it can show. On a display that enlarges it, these are twice as many each way.</summary>
    [Fact]
    public void A_Window_Gets_As_Many_As_It_Shows()
    {
        string page = $"<img src=\"{Chessboard(160, 128)}\" width=20 height=16><div style=\"width:40px;height:32px;background:url({Chessboard(160, 128)}) 0 0 / cover\"></div>";

        using var software = new WindowPaint(page);
        Assert.Equal([(20, 16), (40, 32)], software.Images.Select(static image => ((int)image.Image.PixelSize.Width, (int)image.Image.PixelSize.Height)).Order());

        using var hardware = new WindowPaint(page, new SmoothingRenderer());
        Assert.Equal([(40, 32), (80, 64)], hardware.Images.Select(static image => ((int)image.Image.PixelSize.Width, (int)image.Image.PixelSize.Height)).Order());
    }

    /// <summary>Boxes that show the same file share its smaller versions. The first one has read the file for itself.</summary>
    [Fact]
    public void Boxes_With_The_Same_Picture_Share_It()
    {
        string picture = Chessboard(160, 128);
        using var window = new WindowPaint(string.Concat(Enumerable.Repeat($"<img src=\"{picture}\" width=20 height=16>", 6)));

        Assert.Equal(6, window.Images.Count());
        Assert.Equal(2, window.Images.Select(static image => image.Image).Distinct().Count());
    }

    private static string Chessboard(int width, int height)
    {
        using var bitmap = new BBitmap(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                bitmap.SetPixel(x, y, (x + y) % 2 == 0 ? BColor.Black : BColor.White);
        }

        return "data:image/png;base64," + Convert.ToBase64String(bitmap.Encode(ImageEncodeFormat.Png));
    }
}
