using System.Drawing;
using System.Text;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// An SVG file as a picture: a background or an <c>img</c>. It keeps the shape that its box gives it (SVG 2 §8.2), and is drawn in the
/// size in which it is shown.
/// </summary>
/// <remarks>
/// A file without a size was drawn once, with 300 by 150 pixels, and then squeezed into its place. So nearly all icons in the style
/// sheets of web frameworks were half as wide as they should be, and their lines had gaps.
/// </remarks>
public sealed class SvgFileTests
{
    /// <summary>The left half of a square is blue, and the right one yellow.</summary>
    private const string Halves = "<path d=\"M0 0H12V24H0Z\" fill=\"#3366cc\"/><path d=\"M12 0H24V24H12Z\" fill=\"#ffcc00\"/>";

    private const string Box = "viewBox=\"0 0 24 24\"";

    private static string File(string attributes, string content = Halves) => $"<svg xmlns=\"http://www.w3.org/2000/svg\" {attributes}>{content}</svg>";

    private static string Address(string file) => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(file));

    private static string Shown(string attributes, string style) =>
        $"<div style=\"width:100px;height:60px;background:url({Address(File(attributes))}) no-repeat;{style}\"></div>";

    /// <summary>In a box of 100 by 60 pixels.</summary>
    [Theory]
    // It has a shape and no size.
    [InlineData(Box, "auto", "0 0 30 60 #36c, 30 0 30 60 #fc0")]
    [InlineData(Box, "contain", "0 0 30 60 #36c, 30 0 30 60 #fc0")]
    [InlineData(Box, "cover", "0 0 50 60 #36c, 50 0 50 60 #fc0")]
    [InlineData(Box, "16px", "0 0 8 16 #36c, 8 0 8 16 #fc0")]
    [InlineData(Box, "auto 40px", "0 0 20 40 #36c, 20 0 20 40 #fc0")]
    [InlineData(Box, "24px 24px", "0 0 12 24 #36c, 12 0 12 24 #fc0")]
    // In a place of another shape it is as large as fits, and in the middle, unless it says something else.
    [InlineData(Box, "100% 100%", "20 0 30 60 #36c, 50 0 30 60 #fc0")]
    [InlineData(Box, "20px 40px", "0 10 10 20 #36c, 10 10 10 20 #fc0")]
    [InlineData(Box + " preserveAspectRatio=\"xMinYMin\"", "100% 100%", "0 0 30 60 #36c, 30 0 30 60 #fc0")]
    [InlineData(Box + " preserveAspectRatio=\"none\"", "100% 100%", "0 0 50 60 #36c, 50 0 50 60 #fc0")]
    [InlineData(Box + " preserveAspectRatio=\"none\"", "auto", "0 0 30 60 #36c, 30 0 30 60 #fc0")]
    // It has a size.
    [InlineData(Box + " width=\"24\" height=\"24\"", "auto", "0 0 12 24 #36c, 12 0 12 24 #fc0")]
    [InlineData(Box + " width=\"40px\" height=\"40px\"", "auto", "0 0 20 40 #36c, 20 0 20 40 #fc0")]
    [InlineData(Box + " width=\"1.5em\" height=\"18pt\"", "auto", "0 0 12 24 #36c, 12 0 12 24 #fc0")]
    [InlineData(Box + " width=\"24\" height=\"24\"", "contain", "0 0 30 60 #36c, 30 0 30 60 #fc0")]
    [InlineData(Box + " width=\"24\" height=\"24\"", "100% 100%", "20 0 30 60 #36c, 50 0 30 60 #fc0")]
    [InlineData(Box + " width=\"32\"", "auto", "0 0 16 32 #36c, 16 0 16 32 #fc0")]
    [InlineData(Box + " height=\"16\"", "auto", "0 0 8 16 #36c, 8 0 8 16 #fc0")]
    [InlineData(Box + " width=\"100%\" height=\"100%\"", "auto", "0 0 30 60 #36c, 30 0 30 60 #fc0")]
    // Without a box, the drawing is scaled with its size, or not at all.
    [InlineData("width=\"24\" height=\"24\"", "auto", "0 0 12 24 #36c, 12 0 12 24 #fc0")]
    [InlineData("width=\"24\" height=\"24\"", "48px 48px", "0 0 24 48 #36c, 24 0 24 48 #fc0")]
    [InlineData("width=\"24\" height=\"24\" preserveAspectRatio=\"xMidYMid meet\"", "100% 100%", "0 0 50 60 #36c, 50 0 50 60 #fc0")]
    [InlineData("height=\"12\"", "auto", "0 0 12 12 #36c, 12 0 12 12 #fc0")]
    [InlineData("height=\"12\"", "50px 36px", "0 0 12 36 #36c, 12 0 12 36 #fc0")]
    [InlineData("width=\"12\"", "36px 20px", "0 0 36 20 #36c")]
    [InlineData("width=\"48\"", "24px 20px", "0 0 6 20 #36c, 6 0 6 20 #fc0")]
    [InlineData("width=\"50%\" height=\"100%\"", "auto", "0 0 24 24 #36c, 24 0 24 24 #fc0")]
    [InlineData("", "auto", "0 0 12 24 #36c, 12 0 12 24 #fc0")]
    [InlineData("", "20px 20px", "0 0 12 20 #36c, 12 0 8 20 #fc0")]
    // Nothing is in a box without an extent.
    [InlineData("viewBox=\"0 0 0 24\" width=\"24\" height=\"24\"", "auto", "0 0 0 0 #fff")]
    public void It_Has_The_Shape_That_It_Asks_For(string attributes, string size, string boxes) =>
        AssertShows(Shown(attributes, "background-size:" + size), boxes);

    [Theory]
    [InlineData(Box, "width:60px;height:60px", "0 0 30 60 #36c, 30 0 30 60 #fc0")]
    [InlineData(Box, "width:100px;height:60px", "20 0 30 60 #36c, 50 0 30 60 #fc0")]
    [InlineData(Box, "width:100px;height:60px;object-fit:cover", "0 0 50 60 #36c, 50 0 50 60 #fc0")]
    [InlineData(Box, "width:20px;height:20px", "0 0 10 20 #36c, 10 0 10 20 #fc0")]
    [InlineData("width=\"24\" height=\"24\"", "", "0 0 12 24 #36c, 12 0 12 24 #fc0")]
    [InlineData("width=\"24\" height=\"24\"", "width:60px;height:60px", "0 0 30 60 #36c, 30 0 30 60 #fc0")]
    public void As_An_Image_It_Does_As_Well(string attributes, string style, string boxes) =>
        AssertShows($"<img src=\"{Address(File(attributes))}\" style=\"display:block;{style}\">", boxes);

    /// <summary>What stands before the drawing, and in comments, does not matter.</summary>
    [Theory]
    [InlineData("<?xml version=\"1.0\" encoding=\"UTF-8\"?><!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\">", "")]
    [InlineData("<!-- the shop's icon -->\n", "<!-- <path d=\"M0 0H24V24H0Z\"/> -->")]
    [InlineData("<!-- <svg width=\"9\" height=\"9\"> -->", "")]
    public void It_Is_Found_In_Its_File(string before, string after) => AssertShows(
        $"<div style=\"width:60px;height:60px;background:url({Address(before + File(Box, Halves + after))})\"></div>", "0 0 30 60 #36c, 30 0 30 60 #fc0");

    /// <summary>In any size, its lines are as smooth and as thin as they are to be.</summary>
    [Theory]
    [InlineData(12)]
    [InlineData(24)]
    [InlineData(48)]
    [InlineData(96)]
    public void Its_Edges_Are_Smooth(int size)
    {
        // Half of the square is black, up to a line from corner to corner.
        string file = Address(File(Box, "<path d=\"M0 0H24L0 24Z\"/>"));
        using var image = TestContent.Paint($"<div style=\"width:{size}px;height:{size}px;background:url({file})\"></div>", Width, Height);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                byte grey = image.GetPixel(x, y).R;
                if (x + y < size - 2)
                    Assert.Equal(0, grey);
                else if (x + y > size)
                    Assert.Equal(255, grey);
                else if (x + y == size - 1)
                    Assert.InRange(grey, 90, 165);
            }
        }
    }

    /// <summary>On a display that enlarges the page, a window gets a larger drawing, and not a larger picture of it.</summary>
    [Fact]
    public void A_Window_Shows_It_In_The_Size_That_It_Needs()
    {
        string page = $"<div style=\"width:40px;height:40px;background:url({Address(File(Box))}) center / 24px no-repeat\"></div>";

        using var software = new WindowPaint(page);
        Assert.Equal((24, 24), ((int)software.Images.Single().Image.PixelSize.Width, (int)software.Images.Single().Image.PixelSize.Height));
        WindowPaint.AssertLikeAnImage(page);

        using var hardware = new WindowPaint(page, new SmoothingRenderer());
        Assert.Equal((48, 48), ((int)hardware.Images.Single().Image.PixelSize.Width, (int)hardware.Images.Single().Image.PixelSize.Height));
    }

    /// <summary>One that has neither a size nor a box is in pixels of the page, however many of the window these are.</summary>
    [Fact]
    public void Without_Any_Size_It_Is_In_Pixels_Of_The_Page()
    {
        using var window = new WindowPaint(Shown("", ""), new SmoothingRenderer());
        using var picture = window.Paint();

        Assert.Equal([new BColor(51, 102, 204), new BColor(255, 204, 0), BColor.White], new[] { 6, 18, 30 }.Select(x => picture.GetPixel(x, 12)));
    }

    /// <summary>A file is drawn once for each size, whoever shows it, as long as it is the same one.</summary>
    [Fact]
    public void A_Drawing_Is_Kept_For_Its_Size()
    {
        byte[] data = Encoding.UTF8.GetBytes(File(Box));
        var file = SvgFile.Read(data, isRemembered: true)!;

        Assert.Same(file, SvgFile.Read(data, isRemembered: true));
        Assert.NotSame(file, SvgFile.Read(data, isRemembered: false));

        var drawing = file.Draw(new SizeF(24, 24), 1);
        Assert.Same(drawing, file.Draw(new SizeF(24.2f, 23.9f), 1));
        Assert.Equal((24d, 24d), (drawing.Width, drawing.Height));

        // One that grows is not kept in all sizes.
        for (int size = 1; size < 40; size++)
        {
            Assert.Equal((double)size, file.Draw(new SizeF(size, size), 1).Width);
            Assert.Same(file.Draw(new SizeF(size, size), 1), file.Draw(new SizeF(size, size), 1));
        }
    }

    /// <summary>A picture can be asked to be larger than anyone has the memory for. It is drawn smaller, and scaled.</summary>
    [Fact]
    public void A_Drawing_Is_Not_Larger_Than_It_May_Be()
    {
        var drawing = SvgFile.Read(Encoding.UTF8.GetBytes(File(Box)), isRemembered: false)!.Draw(new SizeF(80_000, 20_000), 1);

        Assert.InRange(drawing.Width * drawing.Height, 1, (4096 * 4096) + 10_000);
        Assert.Equal(4, drawing.Width / drawing.Height, 0.01);
    }

    [Theory]
    [InlineData(Box + " width=\"30\" height=\"20\"", 30, 20)]
    [InlineData("viewBox=\"0 0 50 40\"", 50, 40)]
    [InlineData("viewBox=\"0 0 50 40\" width=\"10\"", 10, 40)]
    [InlineData("", 300, 150)]
    public void Alone_It_Has_Its_Own_Size(string attributes, int width, int height)
    {
        using var bitmap = BSvgRasterizer.RasterizeToBitmap(Encoding.UTF8.GetBytes(File(attributes)))!;

        Assert.Equal((width, height), (bitmap.Width, bitmap.Height));
        Assert.Contains(Enumerable.Range(0, width * height), pixel => bitmap.GetPixel(pixel % width, pixel / width).A == 255);
        Assert.Null(BSvgRasterizer.RasterizeToBitmap("<html></html>"u8.ToArray()));
    }
}
