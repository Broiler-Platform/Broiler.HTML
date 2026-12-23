using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.Text;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>Vertical text, in a window and in an image.</summary>
/// <remarks>
/// <para>
/// An image had all of it on its side, Japanese as well as Latin, and a window nothing: there, the letters of a word stood
/// on top of each other, closer than they are high.
/// </para>
/// <para>
/// The glyphs of the font are rectangles that are off the middle of the em square, so that their place shows how they
/// stand. An em is 40px, and the first line starts at (10, 10).
/// </para>
/// </remarks>
public sealed class VerticalTextTests : IDisposable
{
    private const float Em = 40;

    private readonly LoopbackHttpServer _server = new(static request => request.Path == "/font.ttf"
        ? LoopbackResponse.Ok("application/x-truetype-font", RectangleFont.Build(
            missing: null,
            new RectangleFont.Glyph(' ', 250, 0, 0, 0, 0),
            new RectangleFont.Glyph('L', 500, 0, 0, 100, 700),
            new RectangleFont.Glyph('。', 1000, 100, -20, 300, 180),
            new RectangleFont.Glyph('「', 1000, 600, 480, 900, 780),
            new RectangleFont.Glyph('中', 1000, 100, 480, 400, 780)))
        : LoopbackResponse.NotFound());

    private readonly HtmlContainer _container = TestContent.Container();

    public void Dispose()
    {
        _container.Dispose();
        _server.Dispose();
    }

    /// <summary>The sides of the rectangle that is drawn, in em from the start of the line.</summary>
    [Theory]
    [InlineData("中", "", 0.1f, 0.1f, 0.4f, 0.4f)]                               // upright, as in a horizontal line
    [InlineData("。", "", 0.7f, 0.1f, 0.9f, 0.3f)]                               // from the bottom left to the top right
    [InlineData("「", "", 0.6f, 0.6f, 0.9f, 0.9f)]                               // turned, from the top right to the bottom right
    [InlineData("L", "", 0.2f, 0f, 0.9f, 0.1f)]                                  // on its side
    [InlineData("L", "text-orientation:upright", 0.25f, 0.18f, 0.35f, 0.88f)]    // upright in the middle of the line
    [InlineData("中", "text-orientation:sideways", 0.68f, 0.1f, 0.98f, 0.4f)]
    [InlineData("L", "writing-mode:sideways-lr", 0.1f, 0.4f, 0.8f, 0.5f)]        // on its other side, from the bottom up
    public void Characters_Stand_As_Vertical_Text_Has_Them(string text, string style, float left, float top, float right, float bottom)
    {
        Open(text, style);

        foreach (Func<int, int, BColor> picture in new[] { PaintWindow(), PaintImage() })
            AssertClose(RectangleF.FromLTRB(10 + left * Em, 10 + top * Em, 10 + right * Em, 10 + bottom * Em), Ink(picture, BColor.Black, 0, 200));
    }

    /// <summary>A run of letters is as long as it is wide, and an upright character takes an em.</summary>
    [Fact]
    public void Characters_Follow_Each_Other_Down_The_Line()
    {
        Open("中LL中");

        foreach (Func<int, int, BColor> picture in new[] { PaintWindow(), PaintImage() })
        {
            AssertClose(new RectangleF(14, 14, 12, 12), Ink(picture, BColor.Black, 10, 50));
            AssertClose(new RectangleF(18, 50, 28, 4), Ink(picture, BColor.Black, 50, 70));
            AssertClose(new RectangleF(18, 70, 28, 4), Ink(picture, BColor.Black, 70, 90));
            AssertClose(new RectangleF(14, 94, 12, 12), Ink(picture, BColor.Black, 90, 130));
        }
    }

    /// <summary>Installed fonts are higher than an em here, unlike those of a page.</summary>
    [Theory]
    [InlineData("Lp")]
    [InlineData("©")]
    [InlineData("国。「")]
    public void A_Window_And_An_Image_Agree_On_Installed_Fonts(string text)
    {
        // For a character that no font has, a window draws a question mark, and an image a box.
        BFontFace blank = BFontFace.Load(RectangleFont.Build(missing: null, new RectangleFont.Glyph(' ', 250, 0, 0, 0, 0)))!;
        Assert.SkipUnless(text.All(character => blank.GetRunOutline($"{character}", Em, default).Count > 0), "No installed font has these characters.");

        Open(text, "font-family:sans-serif");

        AssertClose(Ink(PaintWindow(), BColor.Black, 0, 200), Ink(PaintImage(), BColor.Black, 0, 200));
    }

    /// <summary>An image skipped a run whose first letters were above it, however far it went down.</summary>
    [Fact]
    public void The_Rest_Of_A_Long_Word_Stays_When_Its_Start_Is_Scrolled_Away()
    {
        Open("LLLLLLLL");
        _container.ScrollOffset = new PointF(0, -110);

        // Eight letters of 20px each, from 10px down.
        foreach (Func<int, int, BColor> picture in new[] { PaintWindow(), PaintImage() })
            AssertClose(new RectangleF(18, 0, 28, 44), Ink(picture, BColor.Black, 0, 200));
    }

    [Theory]
    [InlineData("中")]
    [InlineData("L")]
    public void A_Shadow_Stands_As_Its_Text_And_Goes_Where_The_Page_Says(string text)
    {
        Open(text, "text-shadow:50px 20px red");

        foreach (Func<int, int, BColor> picture in new[] { PaintWindow(), PaintImage() })
        {
            RectangleF ink = Ink(picture, BColor.Black, 0, 200);
            ink.Offset(50, 20);
            AssertClose(ink, Ink(picture, BColor.Red, 0, 200));
        }
    }

    /// <summary>It crossed the line of text, below its first character.</summary>
    [Fact]
    public void An_Underline_Runs_Along_The_Left_Of_The_Characters()
    {
        Open("中<u>中L</u>中", "height:180px");

        DrawLineItem line = Assert.Single(_container.CreateDisplayList().Items.OfType<DrawLineItem>());
        Assert.Equal((50, 110), (line.Start.Y, line.End.Y));
        Assert.Equal(line.Start.X, line.End.X);
        Assert.InRange(line.Start.X, 5, 10);
    }

    [Theory]
    [InlineData("中中中中中", "", 1, 140, "中中中", 10, 130)]
    [InlineData("LLLLLL", "", 1, 45, "LL", 10, 50)]
    [InlineData("中LLL中", "", 45, 85, "LL", 50, 90)]
    [InlineData("LLLLLL", "writing-mode:sideways-lr", 119, 75, "LL", 90, 130)]
    [InlineData("LLLLLL", "writing-mode:sideways-lr;height:140px;text-indent:20px", 125, 75, "LL", 90, 130)]
    [InlineData("LLLLLL", "", 1, 108, "LLLLL", 10, 110)]
    [InlineData("LLLLLL", "height:140px", 1, 125, "LLLLLL", 10, 130)]
    [InlineData("LLL", "text-orientation:upright", 22, 62, "L", 50, 90)]
    [InlineData("LLLL", "", 9, 13, "L", 10, 30)]
    public void A_Selection_Follows_The_Line(string text, string style, float from, float to, string expected, float top, float bottom)
    {
        RectangleF place = Open(text, style);
        Select(new PointF(place.Left + 20, place.Top + from), new PointF(place.Left + 20, place.Top + to));

        Assert.Equal(expected, _container.GetSelectedText());
        RectangleF[] highlights = [.. _container.CreateDisplayList().Items.OfType<FillRectItem>().Where(static item => item.Color.A == 0x69).Select(static item => item.Bounds)];
        Assert.Equal(RectangleF.FromLTRB(10, top, 50, bottom), highlights.Aggregate(RectangleF.Union));
    }

    /// <summary>Between two lines, the closer one counts. The first is on the right, 40px from the second.</summary>
    [Theory]
    [InlineData("中中中L中中", "line-height:2", 100, 95, "中中")]
    [InlineData("中中中L中中", "line-height:2", 100, 65, "中中中L中")]
    [InlineData("<p>中中中</p><p>L中中</p>", "width:160px", 120, 115, "中中")]
    [InlineData("<p>中中中</p><p>L中中</p>", "width:160px", 120, 85, "中中中L中")]
    public void A_Selection_Goes_On_Beside_The_Characters(string text, string style, float firstLine, float x, string expected)
    {
        RectangleF place = Open(text, "height:120px;" + style);
        Assert.Equal(place.Left + firstLine, _container.CreateDisplayList().Items.OfType<DrawTextItem>().First().Bounds.Left);
        Select(new PointF(place.Left + firstLine + 20, place.Top + 1), new PointF(place.Left + x, place.Top + 75));

        Assert.Equal(expected, _container.GetSelectedText()?.ReplaceLineEndings(""));
    }

    /// <summary>A pointer that only trembles does not select.</summary>
    [Fact]
    public void A_Few_Pixels_Across_The_Line_Are_No_Selection()
    {
        RectangleF place = Open("LLLL");
        Select(new PointF(place.Left + 20, place.Top + 19), new PointF(place.Left + 24, place.Top + 20));

        Assert.True(string.IsNullOrEmpty(_container.GetSelectedText()));
    }

    /// <summary>Words fell apart when the page was laid out again, as when its window is resized.</summary>
    [Fact]
    public void A_Second_Layout_Changes_Nothing()
    {
        Open("LLL 中中 LLLL", "height:100px");
        (string, PointF)[] first = Runs();
        _container.PerformLayout();

        Assert.Equal(["LLL", "中", "中", "LLLL"], first.Select(static run => run.Item1));
        Assert.Equal(first, Runs());

        (string, PointF)[] Runs() => [.. _container.CreateDisplayList().Items.OfType<DrawTextItem>().Select(static item => (item.Text, item.Origin))];
    }

    /// <summary>Lays out a text in a vertical block, and gives the place of the block.</summary>
    private RectangleF Open(string text, string style = "")
    {
        string family = "Rectangles" + Guid.NewGuid().ToString("N")[..8];
        _container.MaxSize = new SizeF(200, 200);
        Assert.Empty(TestContent.Render(_container, $$"""
            <!DOCTYPE html><html><head><style>
            @font-face { font-family: "{{family}}"; src: url({{_server.Url("/font.ttf")}}); }
            body { margin: 10px; background: white; color: black; font: {{Em}}px/1 {{family}}; }
            </style></head><body><div id="text" style="writing-mode:vertical-rl;{{style}}">{{text}}</div></body></html>
            """, _server.Url("/page")));
        return _container.GetElementRectangle("text") ?? throw new InvalidOperationException("The text has no place.");
    }

    private void Select(PointF from, PointF to)
    {
        _container.HandleMouseDown(from);
        _container.HandleMouseMove(to, leftButton: true);
        _container.HandleMouseUp(to);
    }

    private Func<int, int, BColor> PaintWindow()
    {
        using var renderer = new BImageRenderer();
        using var list = HtmlGraphicsRenderListBuilder.Build(renderer, _container.CreateDisplayList(), new RectangleF(0, 0, 200, 200));
        return renderer.RenderToImage(list.RenderList, BSurfaceDescriptor.Default(new BSize(200, 200)), new BFrameContext(BColor.White)).GetPixel;
    }

    private Func<int, int, BColor> PaintImage()
    {
        var image = new BBitmap(200, 200);
        image.Erase(BColor.White);
        var clip = new RectangleF(0, 0, 200, 200);
        _container.PerformLayout(image, clip);
        _container.PerformPaint(image, clip);
        return image.GetPixel;
    }

    /// <summary>The box around what is at least half in one colour, in the rows from <paramref name="top"/> to <paramref name="bottom"/>.</summary>
    private static RectangleF Ink(Func<int, int, BColor> getPixel, BColor color, int top, int bottom)
    {
        Point[] pixels = [.. from y in Enumerable.Range(top, bottom - top) from x in Enumerable.Range(0, 200)
                             where getPixel(x, y) is var pixel && Math.Abs(pixel.R - color.R) < 128 && pixel.G < 128 && pixel.B < 128
                             select new Point(x, y)];
        Assert.NotEmpty(pixels);
        return RectangleF.FromLTRB(pixels.Min(static p => p.X), pixels.Min(static p => p.Y), pixels.Max(static p => p.X) + 1, pixels.Max(static p => p.Y) + 1);
    }

    private static void AssertClose(RectangleF expected, RectangleF actual) => Assert.True(
        Math.Abs(expected.Left - actual.Left) <= 1 && Math.Abs(expected.Top - actual.Top) <= 1
            && Math.Abs(expected.Right - actual.Right) <= 1 && Math.Abs(expected.Bottom - actual.Bottom) <= 1,
        $"Expected {expected}, but got {actual}.");
}
