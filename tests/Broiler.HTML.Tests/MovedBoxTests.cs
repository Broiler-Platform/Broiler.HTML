using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// Boxes that a <c>transform</c> moves, as many scripts do to put a menu into its place, show where browsers have them, and
/// the page goes on as far as they do.
/// </summary>
/// <remarks>
/// The end of a menu was cut off in an image that is as large as its content, and could not be scrolled to in a window.
/// <c>translateY(-50%)</c> took the half of the width.
/// </remarks>
public sealed class MovedBoxTests
{
    private const string Menu = "position:absolute;left:0;top:0;width:100px;height:60px;background:#c33";

    private static SizeF SizeOf(string body, SizeF most)
    {
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = most };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><body style=\"margin:0\">" + body, null, "https://example.test/");
        container.PerformLayout();
        return container.ActualSize;
    }

    /// <summary>The page is as high as browsers can scroll it.</summary>
    [Theory]
    [InlineData("<div style=\"MENU\"></div>", 60)]
    [InlineData("<div style=\"MENU;transform:translate(0,30px)\"></div>", 90)]
    [InlineData("<div style=\"MENU;transform:translate3d(0,30px,0)\"></div>", 90)]
    [InlineData("<div style=\"MENU;transform:translateY(100%)\"></div>", 120)]
    [InlineData("<div style=\"MENU;transform:translateY(-30px)\"></div>", 30)]
    [InlineData("<div style=\"MENU;transform:translate(0,30px);box-shadow:0 20px 20px #000\"></div>", 90)]
    [InlineData("<div style=\"MENU;transform:translate(0,30px);visibility:hidden\"></div>", 90)]
    [InlineData("<div style=\"MENU;transform:translate(0,30px);display:none\"></div>", 0)]
    [InlineData("<div style=\"MENU;transform:scale(2);transform-origin:0 0\"></div>", 120)]
    [InlineData("<div style=\"MENU;transform:rotate(-90deg);transform-origin:0 100%\"></div>", 0)]
    [InlineData("<div style=\"MENU;transform:rotate(90deg);transform-origin:0 100%\"></div>", 160)]
    [InlineData("<div style=\"MENU;transform:translate(-100px,30px)\">x<div style=\"MENU;transform:translate(0,90px)\"></div></div>", 0)]
    [InlineData("<div style=\"transform:translate(0,10px)\"><div style=\"MENU;transform:translate(0,30px)\"></div></div>", 100)]
    [InlineData("<div style=\"MENU;transform:skewY(-45deg);transform-origin:100% 0\"></div>", 160)]
    [InlineData("<div style=\"height:100px\"></div><div style=\"width:100px;height:20px;transform:rotate(180deg)\"><b>x</b><i style=\"display:none\">x</i></div>", 120)]
    [InlineData("<div style=\"transform:scale(2);transform-origin:0 0\"><div style=\"MENU;transform:translate(0,30px)\"></div></div>", 180)]
    [InlineData("<div style=\"height:20px;transform:translate(0,10px)\"><div style=\"MENU;transform:translate(0,-300px)\"></div></div>", 30)]
    [InlineData("<div style=\"transform:translate(0,10px)\"><div style=\"MENU\"></div></div>", 70)]
    [InlineData("<div style=\"transform:translate(0,10px)\"><p style=\"margin:0;height:60px\"></p></div>", 70)]
    [InlineData("<div style=\"transform:translate(0,10px);height:20px\"><p style=\"margin:0;height:60px\"></p></div>", 70)]
    [InlineData("<div style=\"transform:translate(0,10px);height:80px;overflow:hidden\"><div style=\"MENU;transform:translate(0,300px)\"></div></div>", 90)]
    [InlineData("<div style=\"transform:translate(0,50px);height:20px;overflow:hidden\"><p style=\"margin:0;height:60px\"></p></div>", 70)]
    [InlineData("<div style=\"position:relative;height:80px;overflow:hidden\"><div style=\"MENU;transform:translate(0,30px)\"></div></div>", 80)]
    [InlineData("<div style=\"height:80px;overflow:hidden\"><div style=\"MENU;transform:translate(0,30px)\"></div></div>", 90)]
    [InlineData("<div style=\"height:20px\"><div style=\"MENU;position:fixed;transform:translate(0,30px)\"></div></div>", 20)]
    [InlineData("<div style=\"height:20px;transform:translate(0,10px)\"><div style=\"MENU;position:fixed;top:30px\"></div></div>", 100)]
    [InlineData("<div style=\"height:20px\"><div data-broiler-top-layer=1 style=\"MENU;transform:translate(0,30px)\"></div></div>", 90)]
    public void The_Page_Goes_On_As_Far_As_They_Do(string body, float height) =>
        Assert.Equal(height, SizeOf(body.Replace("MENU", Menu), new SizeF(400, 0)).Height);

    /// <summary>The size does not depend on where the page itself is drawn.</summary>
    [Fact]
    public void A_Page_That_Lies_Elsewhere_Has_The_Same_Size()
    {
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, Location = new PointF(20, 50) };
        container.SetHtmlWithStyleSet(
            "<!DOCTYPE html><body style=\"margin:0\"><div style=\"width:100px;height:20px;transform:translate(9px,90px)\"></div><div style=\"width:100px;height:20px;transform:translate(-100px,200px)\"></div>");
        container.PerformLayout();

        Assert.Equal(new SizeF(109, 110), container.ActualSize);
    }

    /// <summary>It gets wider for them only as far as it may, so that a window need not scroll sideways for one that is hidden there.</summary>
    [Fact]
    public void The_Page_Gets_No_Wider_Than_It_May()
    {
        const string Body = $"<div style=\"{Menu};transform:translateX(350px)\"></div>";

        Assert.Equal(new SizeF(400, 60), SizeOf(Body, new SizeF(400, 0)));
        Assert.Equal(new SizeF(450, 60), SizeOf(Body, new SizeF(0, 0)));

        // One that is wider than the window without the transform, too, can still be seen to its end.
        Assert.Equal(new SizeF(500, 60), SizeOf($"<div style=\"{Menu};width:500px;transform:translateX(20px)\"></div>", new SizeF(400, 0)));
    }

    [Fact]
    public void An_Image_As_Large_As_Its_Content_Shows_All_Of_A_Menu()
    {
        using var image = HtmlRender.RenderToImageAutoSizedWithStyleSet(
            $"<!DOCTYPE html><body style=\"margin:0\">x<div style=\"{Menu};transform:translate(0,40px)\">x<div style=\"{Menu};background:#26a;transform:translate(100px,50%)\"></div></div>");

        Assert.Equal((200, 130), (image.Width, image.Height));
        Assert.Equal(new BColor(0xcc, 0x33, 0x33), image.GetPixel(99, 99));
        Assert.Equal(new BColor(0x22, 0x66, 0xaa), image.GetPixel(199, 129));
    }

    /// <summary>
    /// Without a window, layout makes a dialog that would fill it nearly as tall as can be. It counts for nothing, and neither does
    /// one that is closed.
    /// </summary>
    [Theory]
    [InlineData("position:fixed;inset:0")]
    [InlineData("display:none;position:fixed;inset:0")]
    [InlineData("display:none;position:fixed;top:0;left:0;width:100%;height:100%")]
    public void A_Dialog_As_Large_As_The_Window_Makes_No_Image_Larger(string dialog)
    {
        using var image = HtmlRender.RenderToImageAutoSizedWithStyleSet(
            $"<!DOCTYPE html><body style=\"margin:0\"><div style=\"width:60px;height:90px\"></div><div style=\"{dialog}\"><p>Dialog</p></div>", maxWidth: 800);

        Assert.Equal((60, 90), (image.Width, image.Height));
    }

    /// <summary>
    /// A percentage goes by the size of the box in the direction that it is moved in, and lengths of any kind can be given.
    /// </summary>
    [Theory]
    [InlineData("translateY(100%)", 0, 20)]
    [InlineData("translateY(-50%)", 0, -10)]
    [InlineData("translateX(-50%)", -30, 0)]
    [InlineData("translate(50%)", 30, 0)]
    [InlineData("translate(-50%, -50%)", -30, -10)]
    [InlineData("translate3d(50%, 100%, 0)", 30, 20)]
    [InlineData("translateY(calc(100% + 4px))", 0, 24)]
    [InlineData("translate(calc(50% - 10px), calc(-1 * 5px))", 20, -5)]
    [InlineData("translate(1em, 0.5em)", 20, 10)]
    [InlineData("translateY(1rem)", 0, 16)]
    [InlineData("translateX(10vw)", 20, 0)]
    [InlineData("translate(7px, 3px) translateY(100%)", 7, 23)]
    [InlineData("matrix(1, 0, 0, 1, 7, 3)", 7, 3)]
    [InlineData("matrix(1,0,0,1,7,3)", 7, 3)]
    [InlineData("matrix(1 0 0 1 7 3)", 0, 0)] // It needs commas.
    public void A_Box_Is_Moved_As_In_Browsers(string transform, int x, int y)
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"position:absolute;left:70px;top:40px;width:60px;height:20px;font-size:20px;background:#c33;transform:{transform}\"></div>", 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        var red = new BColor(0xcc, 0x33, 0x33);
        for (int row = 0; row < 100; row++)
        {
            for (int column = 0; column < 200; column++)
                Assert.Equal(new Rectangle(70 + x, 40 + y, 60, 20).Contains(column, row), paint.Image.GetPixel(column, row) == red);
        }
    }

    /// <summary>
    /// <c>translate</c>, <c>rotate</c> and <c>scale</c> as properties do the same as the functions of that name, before
    /// those in <c>transform</c>.
    /// </summary>
    [Theory]
    [InlineData("translate:20px", "translate(20px)")]
    [InlineData("translate:-50% -50%", "translate(-50%, -50%)")]
    [InlineData("translate:50% calc(100% + 5px)", "translate(50%, calc(100% + 5px))")]
    [InlineData("--x:-50%;--y:10px;translate:var(--x) var(--y)", "translate(-50%, 10px)")]
    [InlineData("translate:20px 10px 5px", "translate(20px, 10px)")]
    [InlineData("rotate:45deg", "rotate(45deg)")]
    [InlineData("rotate:z .125turn", "rotate(45deg)")]
    [InlineData("rotate:0 0 1 45deg", "rotate(45deg)")]
    [InlineData("rotate:45deg z", "rotate(45deg)")]
    [InlineData("rotate:x 45deg", "translate(0)")]
    [InlineData("rotate:0 1 0 45deg", "translate(0)")]
    [InlineData("scale:1.5", "scale(1.5)")]
    [InlineData("scale:150% .5", "scale(1.5, .5)")]
    [InlineData("translate:20px 10px;rotate:30deg;scale:1.5;transform:translate(10px,0)", "translate(20px, 10px) rotate(30deg) scale(1.5) translate(10px, 0)")]
    [InlineData("scale:2;translate:9px;transform:none", "translate(9px) scale(2)")]
    [InlineData("translate:none;rotate:none;scale:NONE", "translate(0)")]
    public void Properties_Of_Their_Own_Move_A_Box_As_Well(string properties, string transform)
    {
        const string Box = "position:absolute;left:70px;top:40px;width:60px;height:20px;background:linear-gradient(90deg,#c33,#26a)";
        foreach (string page in new[] { "<div style=\"{0};{1}\"></div>", "<style>p::before {{ content: \"\"; {0}; {1} }}</style><p></p>" })
        {
            using var expected = TiledPaint.Lay(string.Format(page, Box, "transform:" + transform), 200, 100);
            using var actual = TiledPaint.Lay(string.Format(page, Box, properties), 200, 100);
            using var one = TiledPaint.Of(expected, 200, 100, tiles: 1);
            using var other = TiledPaint.Of(actual, 200, 100, tiles: 1);

            byte[] pixels = one.Image.ToPixelBuffer().Rgba;
            Assert.Equal(pixels, other.Image.ToPixelBuffer().Rgba);
            Assert.Contains(pixels, static value => value < 255);
        }
    }

    /// <summary>They also make the box contain what is fixed in it, and lie above what comes after it.</summary>
    [Theory]
    [InlineData("translate:10px 5px")]
    [InlineData("transform:translate(10px,5px)")]
    public void Properties_Of_Their_Own_Make_A_Stacking_Context(string property)
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"{property};height:40px\"><div style=\"position:fixed;left:20px;top:20px;width:60px;height:20px;background:#c33;z-index:-1\"></div></div>"
            + "<div style=\"margin-top:-40px;height:50px;background:#26a\"></div>", 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        Assert.Equal(new BColor(0xcc, 0x33, 0x33), paint.Image.GetPixel(89, 44));
        Assert.Equal(new BColor(0x22, 0x66, 0xaa), paint.Image.GetPixel(25, 22));
    }
}
