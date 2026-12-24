using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A picture that is absolutely positioned, as one behind the text of a hero, does not make a page any larger by a percentage of a
/// width or a height that nobody knows. What else there is of its size counts.
/// </summary>
/// <remarks>
/// <para>
/// A page of unknown width is laid out 99,999 pixels wide first. Since Broiler.Layout preview.28, a picture with
/// <c>width: 100%</c> counted for as wide as that beside a block, and an image that follows its content was 4,096 pixels wide.
/// </para>
/// <para>
/// In a box that is as tall as its content, a picture with <c>height: 100%</c> is as tall as goes with its width at first. The page
/// stayed as tall as that, also in a window: 400 pixels for a line of text with a picture behind it that is 800 wide.
/// </para>
/// </remarks>
public sealed class PlacedPictureTests
{
    /// <summary>120 x 60 pixels. Its quarters are red, green, blue and yellow, so that it can be seen how large it is painted.</summary>
    internal const string Source =
        "data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%22120%22 height=%2260%22%3E"
        + "%3Crect width=%2260%22 height=%2230%22 fill=%22red%22/%3E%3Crect x=%2260%22 width=%2260%22 height=%2230%22 fill=%22lime%22/%3E"
        + "%3Crect y=%2230%22 width=%2260%22 height=%2230%22 fill=%22blue%22/%3E%3Crect x=%2260%22 y=%2230%22 width=%2260%22 height=%2230%22 fill=%22yellow%22/%3E%3C/svg%3E";

    private const string Whole = "inset:0;width:100%;height:100%";

    /// <summary>Something 60 x 40 pixels large, as wide in any font.</summary>
    private const string Content = "<div style=\"width:60px;height:40px\"></div>";

    /// <summary>The same, but only 20 pixels tall. The picture is taller than that if it is as wide.</summary>
    internal const string Line = "<div style=\"width:60px;height:20px\"></div>";

    private static string Picture(string style) => $"<img id=p style=\"position:absolute;{style}\" src=\"{Source}\">";

    internal static string Page(string body) => $"<!DOCTYPE html><html><body style=\"margin:0\">{body}</body></html>";

    internal static Size ImageOf(string body, int maxWidth = 0)
    {
        using var image = HtmlRender.RenderToImageAutoSizedWithStyleSet(Page(body), maxWidth: maxWidth);
        return new Size(image.Width, image.Height);
    }

    internal static HtmlContainer LaidOut(string body, SizeF most = default)
    {
        var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = most };
        container.SetHtmlWithStyleSet(Page(body));
        container.PerformLayout();
        return container;
    }

    /// <summary>The image is as large as it is without the picture, whether it may only get so wide or not.</summary>
    [Theory]
    [InlineData("inset:0;width:100%;height:100%")]
    [InlineData("inset:0;width:100%;height:100%;display:block;object-fit:cover")]
    [InlineData("inset:0;width:100%;height:100%;margin:auto")]
    [InlineData("inset:0;inline-size:100%;height:100%")]
    [InlineData("inset:0;width:stretch;height:100%")]
    [InlineData("inset:0;width:-webkit-fill-available;height:100%")]
    [InlineData("inset:0;width:calc(100% - 20px);height:100%")]
    [InlineData("inset:0;width:50%;height:100%")]
    [InlineData("inset:0;width:100%;max-width:100%;height:100%")]
    [InlineData("inset:0;width:100%;max-width:100vw;height:100%")]
    [InlineData("inset:0;width:100%;max-width:50%;height:100%")]
    [InlineData("width:100%")]
    [InlineData("left:0;bottom:0;width:100%")]
    [InlineData("right:0;top:0;width:100%;height:100%")]
    [InlineData("right:0;top:0;width:50%;height:100%")]
    [InlineData("left:50%;top:0;width:50%;height:100%")]
    public void An_Image_Is_As_Wide_As_The_Text(string style)
    {
        const string Hero = "<div style=\"height:20px;position:relative\">PICTURE<div>Hero</div></div>";
        var text = ImageOf(Hero.Replace("PICTURE", string.Empty));

        Assert.InRange(text.Width, 10, 100);
        Assert.Equal(text, ImageOf(Hero.Replace("PICTURE", Picture(style))));
        Assert.Equal(text, ImageOf(Hero.Replace("PICTURE", Picture(style)), maxWidth: 800));
    }

    /// <summary>It does not matter where the picture is in the box, nor what else is.</summary>
    [Theory]
    [InlineData("<div class=h>PICTURE Hero</div>")]
    [InlineData("<div class=h>PICTURE<b>Hero</b></div>")]
    [InlineData("<div class=h><div>Hero</div>PICTURE</div>")]
    [InlineData("<div class=h>PICTURE<h1>Hero</h1><p>and more</p></div>")]
    [InlineData("<div class=h>PICTURE<table><tr><td>Hero</td></tr></table></div>")]
    [InlineData("<div class=h><a href=\"#\">PICTURE</a><div>Hero</div></div>")]
    [InlineData("<div class=h><picture>PICTURE</picture><div>Hero</div></div>")]
    [InlineData("<div class=h><div>PICTURE</div><div>Hero</div></div>")]
    [InlineData("<div class=h><div>PICTURE Hero</div></div>")]
    [InlineData("<div class=h dir=rtl>PICTURE<div>Hero</div></div>")]
    [InlineData("<div class=h style=\"display:flex\">PICTURE<div>Hero</div></div>")]
    [InlineData("<div class=h style=\"display:grid\">PICTURE<div>Hero</div></div>")]
    [InlineData("<div class=h style=\"overflow:hidden\">PICTURE<div>Hero</div></div>")]
    [InlineData("<div class=h>PICTURE<div>Hero</div></div><div class=h>PICTURE<div>One that is wider</div></div>")]
    [InlineData("<div>PICTURE<div>Hero</div></div>")]
    public void The_Picture_May_Be_Anywhere(string page)
    {
        page = "<style>.h{position:relative}</style>" + page;
        int text = ImageOf(page.Replace("PICTURE", string.Empty)).Width;

        Assert.InRange(text, 10, 200);
        Assert.Equal(text, ImageOf(page.Replace("PICTURE", Picture("left:0;top:0;width:100%;height:20px"))).Width);
    }

    /// <summary>One that stretches is as wide as one with 100%, also in a box with nothing but a float in it.</summary>
    [Theory]
    [InlineData("width:100%;height:40px")]
    [InlineData("width:stretch;height:40px")]
    [InlineData("width:-webkit-fill-available;height:50%")]
    public void A_Float_Is_Content_As_Well(string style) =>
        Assert.Equal(60, ImageOf($"<div style=\"position:relative\"><a href=\"#\">{Picture("left:0;top:0;" + style)}</a><div style=\"float:left\">{Content}</div></div>").Width);

    /// <summary>All of the picture shows, as wide as the page is in the end, also if it is placed in the window.</summary>
    [Theory]
    [InlineData("position:relative", 0)]
    [InlineData("position:relative", 800)]
    [InlineData("position:relative;display:flex", 0)]
    [InlineData("", 0)]
    [InlineData("", 800)]
    public void The_Picture_Fills_The_Page(string style, int maxWidth)
    {
        using var image = HtmlRender.RenderToImageAutoSizedWithStyleSet(
            Page($"<div style=\"{style}\">{Picture("left:0;top:0;width:100%;height:40px")}{Content}</div>"), maxWidth: maxWidth);

        Assert.Equal((60, 40), (image.Width, image.Height));
        Assert.Equal(
            [new BColor(255, 0, 0), new BColor(0, 255, 0), new BColor(0, 0, 255), new BColor(255, 255, 0)],
            [image.GetPixel(2, 2), image.GetPixel(57, 2), image.GetPixel(2, 37), image.GetPixel(57, 37)]);
    }

    /// <summary>A width in pixels counts, and so does a limit in pixels and the width that the picture has itself.</summary>
    [Theory]
    [InlineData("", 120)]
    [InlineData("width:200px", 200)]
    [InlineData("width:5em", 80)]
    [InlineData("max-width:100%", 120)]
    [InlineData("width:100%;max-width:90px", 90)]
    [InlineData("width:min(100%, 90px)", 90)]
    [InlineData("width:100%;min-width:90px", 90)]
    [InlineData("width:max(100%, 90px)", 90)]
    [InlineData("width:50%;min-width:90px;max-width:100%", 90)]
    [InlineData("min-width:100%", 120)]
    [InlineData("min-width:100%;height:50px", 100)]
    [InlineData("inset:0;margin:auto;min-width:50%", 120)]
    [InlineData("width:100%;min-width:90px;border:5px solid;box-sizing:border-box", 90)]
    public void A_Width_Of_Its_Own_Counts(string style, int width)
    {
        string hero = $"<div style=\"position:relative\">{Picture("left:0;top:0;" + style)}{Content}</div>";

        Assert.Equal(width, ImageOf(hero).Width);
        Assert.Equal(width, ImageOf(hero, maxWidth: 800).Width);
    }

    /// <summary>It counts as much as one that is given in pixels alone, so that everything else on the page gets as wide, too.</summary>
    [Theory]
    [InlineData("width:100%;min-width:300px")]
    [InlineData("width:max(100%, 300px)")]
    public void The_Page_Is_Laid_Out_As_For_Pixels(string style)
    {
        const string Rest = "<h1 id=t style=\"text-align:center\">Title</h1><div id=h style=\"position:relative;margin:0 9px\">PICTURE<div>Hero</div></div>";
        using var expected = LaidOut(Rest.Replace("PICTURE", Picture("left:0;top:0;width:300px;height:20px")));
        using var actual = LaidOut(Rest.Replace("PICTURE", Picture("left:0;top:0;height:20px;" + style)));

        Assert.Equal(309, expected.ActualSize.Width);
        Assert.Equal(expected.ActualSize, actual.ActualSize);
        Assert.Equal(expected.GetElementRectangle("t"), actual.GetElementRectangle("t"));
        Assert.Equal(expected.GetElementRectangle("h"), actual.GetElementRectangle("h"));

        actual.Location = new PointF(20, 50);
        actual.PerformLayout();
        Assert.Equal(expected.ActualSize, actual.ActualSize);
    }

    /// <summary>
    /// Where the width around the picture is known, a percentage of it is a width. The picture may reach out of its box, and
    /// everything else on the page gets as wide.
    /// </summary>
    [Theory]
    [InlineData("width:300px", "left:0;width:100%", 300)]
    [InlineData("width:300px", "left:10px;width:100%", 310)]
    [InlineData("width:300px", "left:0;width:200%", 600)]
    [InlineData("max-width:300px", "left:10px;width:100%", 310)]
    [InlineData("display:inline-block", "left:10px;width:100%", 70)]
    [InlineData("display:inline-block", "left:0;width:100%;height:100%;border:3px solid", 66)]
    [InlineData("float:left", "left:0;width:200%", 120)]
    public void A_Part_Of_A_Known_Width_Counts(string box, string style, int width)
    {
        using var container = LaidOut(
            $"<div id=t style=\"height:9px\"></div><div style=\"position:relative;{box}\">{Picture($"top:0;height:40px;{style}")}{Content}</div>");

        Assert.Equal(width, container.ActualSize.Width);
        Assert.Equal(new RectangleF(0, 0, width, 9), container.GetElementRectangle("t"));
    }

    /// <summary>The page goes on as far as the picture, however wide layout makes one that stretches in a box with a width of 0.</summary>
    [Fact]
    public void A_Picture_In_A_Box_Without_A_Width_Is_Not_Cut_Off()
    {
        using var container = LaidOut($"<div style=\"position:relative;float:left;width:0\">{Picture("left:0;top:0;width:stretch;height:40px")}{Content}</div>");

        Assert.Equal(Math.Max(60, container.GetElementRectangle("p")!.Value.Right), container.ActualSize.Width);
    }

    /// <summary>
    /// A box that is as tall as its content is not made any taller by a picture that is a part of that, and neither is the image, nor
    /// the page in a window.
    /// </summary>
    [Theory]
    [InlineData("inset:0;width:100%;height:100%")]
    [InlineData("inset:0;width:100%;height:100%;display:block;object-fit:cover")]
    [InlineData("left:0;top:0;width:100%;height:50%")]
    [InlineData("left:0;top:0;width:100%;height:calc(100% - 4px)")]
    [InlineData("left:0;top:0;width:100%;height:stretch")]
    [InlineData("left:0;bottom:0;width:100%;height:50%")]
    [InlineData("left:0;top:0;width:100%;max-height:100%")]
    [InlineData("left:0;top:0;width:100%;height:90px;max-height:100%")]
    [InlineData("left:0;top:0;height:100%")]
    [InlineData("right:0;top:0;height:100%")]
    [InlineData("left:0;top:0;height:100%;min-width:100%")]
    public void An_Image_Is_As_Tall_As_The_Content(string style)
    {
        string hero = $"<div style=\"position:relative\">{Picture(style)}{Line}</div>";
        using var window = LaidOut(hero, new SizeF(800, 0));

        Assert.Equal(new Size(60, 20), ImageOf(hero));
        Assert.Equal(new Size(60, 20), ImageOf(hero, maxWidth: 800));
        Assert.Equal(new SizeF(800, 20), window.ActualSize);
    }

    /// <summary>It does not matter what gives the box its height, nor where the picture is in it.</summary>
    [Theory]
    [InlineData("<div class=h>LINE PICTURE</div>")]
    [InlineData("<div class=h><div>PICTURE</div>LINE</div>")]
    [InlineData("<div class=h><picture style=\"display:block\">PICTURE</picture>LINE</div>")]
    [InlineData("<div class=h><div style=\"position:absolute;inset:0\">PICTURE</div>LINE</div>")]
    [InlineData("<div class=h style=\"padding:9px 5px\">PICTURE LINE</div>")]
    [InlineData("<div class=h style=\"border:3px solid\">PICTURE LINE</div>")]
    [InlineData("<div class=h style=\"min-height:25px\">PICTURE LINE</div>")]
    [InlineData("<div class=h style=\"max-height:15px\">PICTURE LINE</div>")]
    [InlineData("<div class=h style=\"overflow:hidden\">PICTURE LINE</div>")]
    [InlineData("<div class=h style=\"display:flex\">PICTURE LINE</div>")]
    [InlineData("<div class=h style=\"display:flex;flex-direction:column\">PICTURE LINE</div>")]
    [InlineData("<div class=h style=\"display:inline-block;vertical-align:top\">PICTURE LINE</div>")]
    [InlineData("<div class=h style=\"float:left\">PICTURE LINE</div>")]
    [InlineData("<div style=\"position:absolute;left:0;top:0\">PICTURE LINE</div>")]
    [InlineData("<div class=h>PICTURE LINE</div><div class=h>PICTURE LINE LINE</div>")]
    [InlineData("LINE<div class=h>PICTURE</div>LINE")]
    public void The_Box_May_Be_Any_That_Is_As_Tall_As_Its_Content(string page)
    {
        page = "<style>.h{position:relative}</style>" + page.Replace("LINE", Line);

        Assert.Equal(ImageOf(page.Replace("PICTURE", string.Empty)), ImageOf(page.Replace("PICTURE", Picture(Whole))));
    }

    /// <summary>
    /// The same for a picture in an inline element, which most are that come in a <c>picture</c>, and for one in a grid, which is
    /// laid out on lines at first.
    /// </summary>
    [Theory]
    [InlineData("<div class=h><picture>PICTURE</picture>LINE</div>")]
    [InlineData("<div class=h><a href=\"#\">PICTURE</a>LINE</div>")]
    [InlineData("<div class=h style=\"display:grid\">PICTURE LINE</div>")]
    public void The_Picture_Takes_No_Room_On_A_Line(string page)
    {
        using var probe = LaidOut($"<div id=h style=\"position:relative\"><a>{Picture("height:90px")}</a>{Line}</div>");
        Assert.SkipUnless(
            probe.GetElementRectangle("h")!.Value.Height == 20, "This Broiler.Layout gives a placed picture room on a line, as 0.1.0-preview.28 does.");

        Assert.Equal(new Size(60, 20), ImageOf("<style>.h{position:relative}</style>" + page.Replace("LINE", Line).Replace("PICTURE", Picture(Whole))));
    }

    /// <summary>What reaches out of the box counts, and so does a width in pixels while the height is not known.</summary>
    [Theory]
    [InlineData("width:200px;height:100%", 200, 20)]
    [InlineData("width:200px;max-height:100%", 200, 20)]
    [InlineData("width:200px", 200, 100)]
    [InlineData("width:100%", 60, 30)]
    [InlineData("width:100%;height:90px", 60, 90)]
    [InlineData("width:100%;height:200%", 60, 40)]
    [InlineData("width:100%;height:10px;min-height:200%", 60, 40)]
    [InlineData("height:200%", 80, 40)]
    [InlineData("width:100%;height:100%;top:auto;bottom:-10px", 60, 30)]
    public void A_Height_Of_Its_Own_Counts(string style, int width, int height) =>
        Assert.Equal(new Size(width, height), ImageOf($"<div style=\"position:relative\">{Picture("left:0;top:0;" + style)}{Line}</div>"));

    /// <summary>Layout does not lay a picture in an inline block out again when that has its height. Its width counts all the same.</summary>
    [Fact]
    public void A_Width_In_Pixels_Counts_In_An_Inline_Block() =>
        Assert.Equal(new Size(200, 20), ImageOf($"<div style=\"position:relative;display:inline-block;vertical-align:top\">{Picture("left:0;top:0;width:200px;height:100%")}{Line}</div>"));

    /// <summary>Everything that has a shape of its own is laid out like that.</summary>
    [Theory]
    [InlineData("<canvas width=120 height=60 style=\"STYLE\"></canvas>")]
    [InlineData("<object data=\"SOURCE\" style=\"STYLE\"></object>")]
    [InlineData("<video style=\"STYLE\"></video>")]
    [InlineData("<svg viewBox=\"0 0 2 1\" style=\"STYLE\"></svg>")]
    public void Not_Only_Pictures(string element)
    {
        element = element.Replace("STYLE", "position:absolute;" + Whole).Replace("SOURCE", Source);

        Assert.Equal(new Size(60, 20), ImageOf($"<div style=\"position:relative\">{element}{Line}</div>"));
    }

    /// <summary>All of the picture shows in a box that is as tall as its content.</summary>
    [Fact]
    public void The_Picture_Fills_The_Box()
    {
        using var image = HtmlRender.RenderToImageAutoSizedWithStyleSet(Page($"<div style=\"position:relative\">{Picture(Whole)}{Line}</div>"));

        Assert.Equal((60, 20), (image.Width, image.Height));
        Assert.Equal(
            [new BColor(255, 0, 0), new BColor(0, 255, 0), new BColor(0, 0, 255), new BColor(255, 255, 0)],
            [image.GetPixel(2, 2), image.GetPixel(57, 2), image.GetPixel(2, 17), image.GetPixel(57, 17)]);
    }

    /// <summary>A picture in the flow makes the page as wide as it is, and the one that is placed gets as wide as that.</summary>
    [Theory]
    [InlineData("", 120)]
    [InlineData("width:200px", 200)]
    [InlineData("width:200px;float:left", 200)]
    [InlineData("width:200px;position:relative", 200)]
    public void A_Picture_In_The_Flow_Counts(string style, int width)
    {
        using var container = LaidOut($"<div style=\"position:relative\">{Picture(Whole)}{Content}</div><img style=\"{style}\" src=\"{Source}\">");

        Assert.Equal(width, container.ActualSize.Width);
        Assert.Equal(new RectangleF(0, 0, width, 40), container.GetElementRectangle("p"));
    }

    /// <summary>
    /// A picture whose lines run down does not make the page wider either, and keeps its size. Layout takes its width for its height.
    /// </summary>
    [Fact]
    public void A_Vertical_Picture_Keeps_Its_Size()
    {
        var window = new SizeF(800, 600);
        string hero = $"<div style=\"position:relative;height:40px\">{Picture("left:0;top:0;width:50px;height:100%;writing-mode:vertical-rl")}{Content}</div>";
        using var expected = LaidOut(hero, window);
        using var container = LaidOut(hero);
        Assert.Equal(60, container.ActualSize.Width);

        container.MaxSize = window;
        container.PerformLayout();
        Assert.Equal(expected.GetElementRectangle("p"), container.GetElementRectangle("p"));
    }

    /// <summary>Its height counts, though layout takes its width for that, which is a percentage.</summary>
    [Fact]
    public void A_Vertical_Picture_Counts_With_Its_Height()
    {
        using var window = LaidOut($"<div style=\"position:relative\">{Picture("left:0;top:0;width:100%;writing-mode:vertical-rl")}{Line}</div>", new SizeF(120, 0));

        Assert.Equal(60, window.ActualSize.Height);
    }

    /// <summary>
    /// A container without a greatest size is as wide as the text as well, wherever its page lies, and also after the same page
    /// has been laid out in a window.
    /// </summary>
    [Fact]
    public void A_Container_Is_As_Wide_As_The_Text()
    {
        using var container = LaidOut($"<div style=\"position:relative;height:40px\">{Picture(Whole)}{Content}</div>");
        Assert.Equal(new SizeF(60, 40), container.ActualSize);

        container.MaxSize = new SizeF(800, 600);
        container.PerformLayout();
        Assert.Equal(new SizeF(800, 40), container.ActualSize);
        Assert.Equal(new RectangleF(0, 0, 800, 40), container.GetElementRectangle("p"));

        container.MaxSize = SizeF.Empty;
        container.Location = new PointF(20, 50);
        container.PerformLayout();
        Assert.Equal(new SizeF(60, 40), container.ActualSize);
        Assert.Equal(new RectangleF(20, 50, 60, 40), container.GetElementRectangle("p"));
    }
}
