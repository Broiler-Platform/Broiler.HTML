using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A character that the font of a text does not have is shown in an installed font that has it. Layout reserves the
/// space it takes there, and an image shows it as the window does.
/// </summary>
/// <remarks>
/// Layout reserved the width of the font's box for missing characters, and an image showed that box. The window
/// already showed the characters themselves, and they are wider as a rule: Chinese text overlapped. Which fonts there
/// are depends on the machine, so the tests compare the two instead of expecting a certain width. The text is in a web
/// font that has one character, an "X" as large as the em box.
/// </remarks>
public sealed class MissingCharacterTests : IDisposable
{
    private const int Width = 300;
    private const int Height = 60;
    private const float Size = 20;

    private readonly LoopbackHttpServer _server = new(static request => request.Path switch
    {
        "/font.ttf" => LoopbackResponse.Ok("application/x-truetype-font", WebFontDrawingTests.SquareGlyphFont()),
        "/font-with-box.ttf" => LoopbackResponse.Ok("application/x-truetype-font", WebFontDrawingTests.SquareGlyphFont(box: true)),
        _ => LoopbackResponse.NotFound(),
    });

    private readonly HtmlContainer _container = TestContent.Container();

    public void Dispose()
    {
        _container.Dispose();
        _server.Dispose();
    }

    [Theory]
    [InlineData("XX")]
    [InlineData("é")]
    [InlineData("XéX")]
    [InlineData("→✓")]
    [InlineData("中文")]
    [InlineData("שלום")]
    [InlineData("Xسلام")]
    [InlineData("X\uE001X")]
    [InlineData("X\u200BX")]
    public void Layout_Reserves_The_Space_A_Backend_Takes(string text)
    {
        foreach (string style in new[] { "", "font-feature-settings:'ss01'" })
        {
            RectangleF place = Open(text, style);
            double drawn = DrawTextRuns().Sum(static run => run.Text.Font.Face!.MeasureAdvance(run.Text.Text, run.Text.Font.Size));

            Assert.Equal(drawn, place.Width, 0.1);
        }
    }

    [Theory]
    [InlineData("XX")]
    [InlineData("é")]
    [InlineData("XéX")]
    [InlineData("→✓")]
    [InlineData("中文")]
    [InlineData("שלום")]
    [InlineData("Xسلام")]
    [InlineData("X\uE001X")]
    [InlineData("X\u2003X")]
    public void An_Image_Shows_What_The_Window_Shows(string text)
    {
        foreach (string style in new[] { "", "font-feature-settings:'ss01'" })
        {
            Open(text, style);
            double[] window = Ink(PaintWindow().GetPixel);
            double[] image = Ink(PaintImage().GetPixel);

            // The two rasterizers differ at the edges of a glyph, so a column may be off by a pixel or two.
            for (int x = 1; x < Width - 1; x++)
                Assert.InRange(image[x], window[(x - 1)..(x + 2)].Min() - 2, window[(x - 1)..(x + 2)].Max() + 2);
        }
    }

    /// <summary>
    /// In a vertical writing mode an image shows each character turned to the right, whatever font it is from. The
    /// characters of a word are spaced evenly there, so only equal ones make the same line.
    /// </summary>
    [Theory]
    [InlineData("XX")]
    [InlineData("éé")]
    [InlineData("→→")]
    [InlineData("中中")]
    [InlineData("س")]
    public void A_Turned_Character_Is_The_Same_Character(string text)
    {
        RectangleF place = Open(text);
        double[] columns = Ink(PaintImage().GetPixel)[(int)place.Left..];
        RectangleF turned = Open(text, "writing-mode:vertical-rl");
        BBitmap image = PaintImage();
        double[] rows = Ink((y, x) => x < Width && y < Height ? image.GetPixel(x, y) : BColor.White)[(int)turned.Top..];

        for (int i = 1; i < Height - (int)turned.Top - 1; i++)
            Assert.InRange(rows[i], columns[(i - 1)..(i + 2)].Min() - 2, columns[(i - 1)..(i + 2)].Max() + 2);
    }

    /// <summary>If the font has one. This one is half an em wide and high, on the baseline.</summary>
    [Fact]
    public void What_No_Font_Has_Is_A_Box_In_An_Image()
    {
        RectangleF place = Open("X\uE001", font: "/font-with-box.ttf");
        double[] ink = Ink(PaintImage().GetPixel);

        Assert.Equal(20, ink[(int)place.Left + 10], 1.0);
        Assert.Equal(10, ink[(int)place.Left + 25], 1.0);
        Assert.Equal(0, ink[(int)place.Left + 35], 1.0);
    }

    /// <summary>A right-to-left word is drawn as a whole, so all it lacks is boxes as soon as one character is nowhere to be found.</summary>
    [Fact]
    public void Nor_Does_It_Leave_A_Gap_In_A_Right_To_Left_Word()
    {
        RectangleF place = Open("א\uE001", font: "/font-with-box.ttf");
        double[] ink = Ink(PaintImage().GetPixel);

        Assert.Equal(40, place.Width, 0.1);
        Assert.Equal(10, ink[(int)place.Left + 5], 1.0);
        Assert.Equal(10, ink[(int)place.Left + 25], 1.0);
    }

    [Theory]
    [InlineData("X\u2003X")]
    [InlineData("X\u3000X")]
    public void A_Missing_Space_Is_No_Box(string text)
    {
        RectangleF place = Open(text, font: "/font-with-box.ttf");
        double[] ink = Ink(PaintImage().GetPixel);

        Assert.All(Enumerable.Range((int)place.Left + 21, (int)place.Width - 42), x => Assert.Equal(0, ink[x]));
    }

    [Fact]
    public void A_Selection_Ends_At_The_Character_Under_The_Pointer()
    {
        RectangleF place = Open("ééééé");
        float each = place.Width / 5;
        float y = place.Top + (place.Height / 2);

        _container.HandleMouseDown(new PointF(place.Left + 1, y));
        _container.HandleMouseMove(new PointF(place.Left + (3.5f * each), y), leftButton: true);
        _container.HandleMouseUp(new PointF(place.Left + (3.5f * each), y));

        Assert.Equal("ééé", _container.GetSelectedText());
    }

    /// <summary>Lays out a text in the web font, and gives the place of its box.</summary>
    private RectangleF Open(string text, string style = "", string font = "/font.ttf")
    {
        string family = "Square" + Guid.NewGuid().ToString("N")[..8];
        _container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(_container, $$"""
            <!DOCTYPE html><html><head><style>
            @font-face { font-family: "{{family}}"; src: url({{_server.Url(font)}}); }
            body { margin: 10px; background: white; color: black; font: {{Size}}px/1 {{family}}; }
            </style></head><body><span id="text" style="display:inline-block;{{style}}">{{text}}</span></body></html>
            """, _server.Url("/page")));
        return _container.GetElementRectangle("text") ?? throw new InvalidOperationException("The text has no place.");
    }

    private List<BRenderCommand.DrawText> DrawTextRuns()
    {
        using var renderer = new BImageRenderer();
        using var list = HtmlGraphicsRenderListBuilder.Build(renderer, _container.CreateDisplayList(), new RectangleF(0, 0, Width, Height));
        return [.. list.RenderList.Commands.OfType<BRenderCommand.DrawText>()];
    }

    private Broiler.Graphics.Imaging.BBitmap PaintWindow()
    {
        using var renderer = new BImageRenderer();
        using var list = HtmlGraphicsRenderListBuilder.Build(renderer, _container.CreateDisplayList(), new RectangleF(0, 0, Width, Height));
        return renderer.RenderToImage(list.RenderList, BSurfaceDescriptor.Default(new BSize(Width, Height)), new BFrameContext(BColor.White));
    }

    private BBitmap PaintImage()
    {
        var image = new BBitmap(Width, Height);
        image.Erase(BColor.White);
        var clip = new RectangleF(0, 0, Width, Height);
        _container.PerformLayout(image, clip);
        _container.PerformPaint(image, clip);
        return image;
    }

    /// <summary>How much is black in each column, in pixels.</summary>
    private static double[] Ink(Func<int, int, BColor> getPixel) =>
        [.. Enumerable.Range(0, Width).Select(x => Enumerable.Range(0, Height).Sum(y => (255 - getPixel(x, y).R) / 255.0))];
}
