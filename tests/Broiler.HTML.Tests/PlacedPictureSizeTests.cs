using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Media.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A picture that is placed in a box gets its size and its place from that one (CSS 2.1 §10.3.8, §10.6.5), and not from what is around it there.
/// </summary>
/// <remarks>
/// One with <c>width: 100%</c> alone was not to be seen: it was as tall as goes with what is around it, and in a text that is nothing. In a box
/// that is not where the picture stands, or is as tall as its content, it had another height than the page says.
/// </remarks>
public sealed class PlacedPictureSizeTests
{
    /// <summary>Something else in the box.</summary>
    private const string Line = "<div style=\"width:80px;height:20px\"></div>";

    /// <summary>60 x 30 pixels of one colour.</summary>
    private static readonly string Source = SourceOf(60, 30);

    /// <summary>What a picture can be placed in, with a <c>*</c> where it stands, and the edges of that.</summary>
    private static readonly Dictionary<string, (string Page, Rectangle Edges)> Frames = new()
    {
        ["a block"] = ($"<div style=\"position:relative;margin-top:30px\">*{Line}</div>", new(0, 30, 200, 20)),
        ["one with a frame"] = ($"<div style=\"position:relative;margin:29px 0 0 9px;width:140px;padding:8px 0 0 20px;border:1px solid #fff\">*{Line}</div>", new(10, 30, 160, 28)),
        ["one further out"] = ($"<div style=\"position:relative;padding:30px 0 0 10px\"><div style=\"width:50px;padding-left:20px\">*{Line}</div></div>", new(0, 0, 200, 50)),
        ["an inline block"] = ($"<div style=\"position:relative;display:inline-block;margin-top:30px;width:120px\">*{Line}</div>", new(0, 30, 120, 20)),
        ["one as wide as its content"] = ($"<div style=\"position:relative;display:inline-block;margin-top:30px\">*{Line}</div>", new(0, 30, 80, 20)),
        ["one at the end of a line"] = ($"<div style=\"font-size:0\">{Letter("10x90", "#fff")}<div style=\"position:relative;display:inline-block;vertical-align:bottom\">*{Line}</div></div>", new(10, 70, 80, 20)),
        ["a float"] = ($"<div style=\"position:relative;float:right;margin-top:30px;width:120px\">*{Line}</div>", new(80, 30, 120, 20)),
        ["a table"] = ($"<table style=\"position:relative;border-spacing:0;margin-top:30px\"><tr><td style=\"padding:0\">*{Line}</table>", new(0, 30, 80, 20)),
        ["a flex box"] = ($"<div style=\"position:relative;display:flex;margin-top:30px\">*{Line}</div>", new(0, 30, 200, 20)),
        ["a column"] = ($"<div style=\"position:relative;display:flex;flex-direction:column;margin-top:30px\">* {Line}</div>", new(0, 30, 200, 20)),
        ["a grid"] = ($"<div style=\"position:relative;display:grid;grid-template:60px/60px 1fr;margin-top:30px\">*{Line}{Line}</div>", new(0, 30, 200, 60)),
        ["a box around a grid"] = ($"<div style=\"position:relative;margin-top:30px\"><div style=\"display:grid;grid-template-columns:40px 1fr\">*{Line}</div>{Line}</div>", new(0, 30, 200, 40)),
        ["an item in one"] = ($"<div style=\"display:grid;grid-template-columns:40px 1fr;margin-top:30px\"><b></b><div style=\"position:relative\">*{Line}</div></div>", new(40, 30, 160, 20)),
        ["something around a link"] = ($"<div style=\"position:relative;margin-top:30px\"><a href=\"#\"><b>*</b></a>{Line}</div>", new(0, 30, 200, 20)),
        ["a grid that is moved"] = ($"<div style=\"position:relative;left:10px;top:30px;display:grid;width:160px;grid-template-rows:60px\">*{Line}</div>", new(10, 30, 160, 60)),
        ["one that is moved"] = ($"<div style=\"position:relative;left:10px;top:30px;width:160px\">*{Line}</div>", new(10, 30, 160, 20)),
        ["one of a height"] = ("<div style=\"position:relative;margin-top:30px;height:80px\">*</div>", new(0, 30, 200, 80)),
        ["one without a height"] = ("<div style=\"position:relative;margin-top:30px\">*</div>", new(0, 30, 200, 0)),
        ["the window"] = ($"<div>*{Line}</div>", new(0, 0, Width, Height)),
    };

    /// <summary>What the page says of the picture, and where it is then in a box with these edges.</summary>
    private static readonly Dictionary<string, Func<Rectangle, Rectangle>> Styles = new()
    {
        ["left:0;top:0;width:100%"] = static box => new(box.X, box.Y, box.Width, box.Width / 2),
        ["inset:0;width:100%;height:100%"] = static box => box,
        ["right:0;bottom:0;width:50%"] = static box => new(box.X + box.Width / 2, box.Bottom - box.Width / 4, box.Width / 2, box.Width / 4),
        ["left:0;top:0;height:100%"] = static box => new(box.X, box.Y, 2 * box.Height, box.Height),
        ["left:0;top:0;width:100%;max-height:50%"] = static box => new(box.X, box.Y, box.Width, box.Height / 2),
        ["left:0;top:0;width:10px;min-height:100%"] = static box => new(box.X, box.Y, 10, Math.Max(5, box.Height)),
        ["left:25%;top:50%;inline-size:50%;block-size:50%"] = static box => new(box.X + box.Width / 4, box.Y + box.Height / 2, box.Width / 2, box.Height / 2),
        ["inset:0;margin:auto;width:50%"] = static box => new(box.X + box.Width / 4, box.Y + box.Height / 2 - box.Width / 8, box.Width / 2, box.Width / 4),
        ["inset:0;margin:auto"] = static box => new(box.X + box.Width / 2 - 30, box.Y + box.Height / 2 - 15, 60, 30),
        ["inset:0;margin:auto;width:20px;height:10px"] = static box => new(box.X + box.Width / 2 - 10, box.Y + box.Height / 2 - 5, 20, 10),
        ["inset:0;margin:auto 0 0 auto;width:40px"] = static box => new(box.Right - 40, box.Bottom - 20, 40, 20),
        ["left:0;right:20px;top:0;margin:auto;width:40px"] = static box => new(box.X + box.Width / 2 - 30, box.Y, 40, 20),
        ["inset:0;margin:auto;justify-self:center;align-self:end"] = static box => new(box.X + box.Width / 2 - 30, box.Y + box.Height / 2 - 15, 60, 30),
    };

    public static MatrixTheoryData<string, string> InAnyBox => new(Frames.Keys, Styles.Keys);

    [Theory]
    [MemberData(nameof(InAnyBox))]
    public void It_Goes_By_What_It_Is_Placed_In(string frame, string style)
    {
        var (page, edges) = Frames[frame];
        var box = Styles[style](edges);
        foreach (string picture in OfAnyKind(style))
            AssertShows(page.Replace("*", picture), $"{box.X} {box.Y} {box.Width} {box.Height} #36c");
    }

    /// <summary>If the page does not say where it is, it is where the text has got to, also when that is moved.</summary>
    [Theory]
    [InlineData("a block", 0, 30, 100)]
    [InlineData("one with a frame", 30, 38, 80)]
    [InlineData("one further out", 30, 30, 100)]
    [InlineData("one at the end of a line", 10, 70, 40)]
    [InlineData("one that is moved", 10, 30, 80)]
    [InlineData("a flex box", 0, 30, 100)]
    [InlineData("a grid", 0, 30, 100)]
    public void It_May_Be_Where_It_Stands(string frame, int left, int top, int width) =>
        AssertShows(Frames[frame].Page.Replace("*", Picture("position:absolute;width:50%")), $"{left} {top} {width} {width / 2} #36c");

    /// <summary>In an area of a grid, it goes by that.</summary>
    [Theory]
    [InlineData("left:0;top:0;width:100%", "40 30 160 80")]
    [InlineData("inset:0;width:100%;height:100%", "40 30 160 50")]
    [InlineData("right:0;bottom:0;width:50%", "120 40 80 40")]
    [InlineData("width:50%", "40 30 80 40")]
    [InlineData("inset:0;margin:auto;width:50%", "80 35 80 40")]
    [InlineData("inset:20px 0 0;margin:auto;width:50%", "80 45 80 40")]
    public void It_May_Be_In_An_Area(string style, string box) =>
        AssertShows(
            $"<div style=\"position:relative;display:grid;grid-template:30px 50px/40px 1fr\">{Picture($"position:absolute;grid-area:2/2;{style}")}{Line}</div>", $"{box} #36c");

    /// <summary>Its sides are the same if the lines of the page run down. The one that its lines would run along is its height then.</summary>
    [Theory]
    [InlineData("<div style=\"width:160px\">*</div>", "", "0 0 60 30")]
    [InlineData("<div style=\"width:160px\">*</div>", "width:40px", "0 0 40 20")]
    [InlineData("<div style=\"width:160px\">*</div>", "height:20px", "0 0 40 20")]
    [InlineData("<div style=\"width:160px\">*</div>", "inline-size:20px", "0 0 40 20")]
    [InlineData("<div style=\"width:160px\">*</div>", "block-size:40px", "0 0 40 20")]
    [InlineData("<div style=\"width:160px\">*</div>", "max-inline-size:10px", "0 0 20 10")]
    [InlineData("<div style=\"width:160px\">*</div>", "min-block-size:80px", "0 0 80 40")]
    [InlineData("<div style=\"width:160px\">*</div>", "display:block;width:50%", "0 0 80 40")]
    [InlineData("<div style=\"width:160px\">*</div>", "float:right;width:40px", "120 0 40 20")]
    [InlineData("<div style=\"display:flex;align-items:start\">*</div>", "width:40px", "0 0 40 20")]
    [InlineData("<div style=\"position:relative;width:160px;height:80px\">*</div>", "position:absolute;left:0;top:0;width:100%", "0 0 160 80")]
    [InlineData("<div style=\"position:relative;width:160px;height:80px\">*</div>", "position:absolute;right:0;bottom:0;height:50%", "80 40 80 40")]
    [InlineData("<div style=\"position:relative;width:160px;height:80px;writing-mode:vertical-rl\">*</div>", "position:absolute;left:0;top:0;inline-size:40px", "0 0 80 40")]
    public void It_Is_Not_Turned(string page, string style, string box) =>
        AssertShows(page.Replace("*", Picture($"writing-mode:vertical-rl;vertical-align:top;{style}")), $"{box} #36c");

    /// <summary>A page that is as high as its content ends where the picture does in the end.</summary>
    [Theory]
    [InlineData("a block", "left:0;top:0;width:100%", 130)]
    [InlineData("a block", "inset:0;width:100%;height:100%", 50)]
    [InlineData("a grid", "inset:0;width:100%;height:100%", 90)]
    [InlineData("a float", "left:0;top:0;height:100%", 50)]
    [InlineData("a block", "inset:0;margin:auto;height:40px", 60)]
    [InlineData("a column", "left:0;top:0;width:100%", 130)]
    [InlineData("a column", "inset:0;width:100%;height:100%", 50)]
    [InlineData("a grid", "left:0;top:0;width:100%", 130)]
    [InlineData("one without a height", "left:0;top:0;width:50%", 80)]
    public void The_Page_Ends_With_It(string frame, string style, int height)
    {
        foreach (string picture in OfAnyKind(style))
        {
            using var container = LaidOut(Frames[frame].Page.Replace("*", picture), height: 0);

            Assert.Equal(new SizeF(Width, height), container.ActualSize);
        }
    }

    /// <summary>In a host that scrolls boxes, it moves with what is in the one that it is placed in.</summary>
    [Theory]
    [InlineData("height:50px", "left:0;top:0;width:100%", -5, -10, 200, 100)]
    [InlineData("height:50px", "right:0;bottom:0;width:50%", 95, -10, 100, 50)]
    [InlineData("height:50px", "left:5px;bottom:0;height:50%", 0, 15, 50, 25)]
    [InlineData("", "left:0;top:0;height:100%", -5, -10, 198, 99)]
    [InlineData("", "right:0;top:0;height:100%", -3, -10, 198, 99)]
    [InlineData("", "left:0;bottom:0;height:100%", -5, -10, 198, 99)]
    [InlineData("", "left:0;top:0;width:10px;min-height:100%", -5, -10, 10, 99)]
    [InlineData("display:inline-block;width:120px", "right:0;top:0;height:100%", -83, -10, 198, 99)]
    public void It_Is_Scrolled(string frame, string style, int left, int top, int width, int height)
    {
        using var container = LaidOut(
            $"<div data-broiler-scroll-top=10 data-broiler-scroll-left=5 style=\"position:relative;overflow:auto;{frame}\">{Picture($"position:absolute;{style}\" id=\"p")}<div style=\"width:300px;height:99px\"></div></div>");

        Assert.Equal(new RectangleF(left, top, width, height), container.GetElementRectangle("p"));
    }

    /// <summary>One beside an anchor stays there.</summary>
    [Fact]
    public void It_Stays_At_Its_Anchor()
    {
        using var container = LaidOut(
            $"<div style=\"position:relative\"><div style=\"anchor-name:--a;height:20px\"></div>{Picture("position:absolute;position-anchor:--a;top:anchor(bottom);left:0;width:50%;height:30px\" id=\"p")}</div>");

        Assert.Equal(new RectangleF(0, 20, 100, 30), container.GetElementRectangle("p"));
    }

    private static string[] OfAnyKind(string style) =>
    [
        Picture($"position:absolute;{style}"),
        $"<canvas width=60 height=30 style=\"position:absolute;background:#36c;{style}\"></canvas>",
        $"<object data=\"{Source}\" style=\"position:absolute;{style}\"></object>",
    ];

    private static string Picture(string style) => $"<img src=\"{Source}\" style=\"{style}\">";

    /// <summary>The page in a host that has layout scroll boxes and place those that go by an anchor.</summary>
    private static HtmlContainer LaidOut(string body, int height = Height)
    {
        var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(Width, height), PlacesAnchoredBoxes = true };
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><html><body style=\"margin:0\">{body}</body></html>");
        container.PerformLayout();
        return container;
    }

    private static string SourceOf(int width, int height)
    {
        using var picture = new BBitmap(width, height);
        for (int i = 0; i < width * height; i++)
            picture.SetPixel(i % width, i / width, new BColor(0x33, 0x66, 0xcc));
        return "data:image/png;base64," + Convert.ToBase64String(picture.Encode(ImageEncodeFormat.Png));
    }
}
