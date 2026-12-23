using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// Text in an <c>@font-face</c> web font is drawn in that font's own glyphs, in the window's render
/// list as in the renderer's own raster, where CSS puts them.
/// </summary>
/// <remarks>
/// Layout measured a web font's advances, but the render list named only its family, and every
/// backend looked that up among installed fonts: the web font is installed nowhere, so another face
/// was drawn. Acid3's <c>map::after</c> is the plain case — a white "X" in an Ahem-like font whose
/// "X" is a full-em square, on a fuchsia box exactly one em square, so in a browser the box is solid
/// white. The window drew an installed "X" with the fuchsia round it, and both outputs laid the
/// glyph out in a 1.16em content area, which put it 2px above the box.
/// </remarks>
public sealed class WebFontDrawingTests
{
    private static readonly BColor Fuchsia = BColor.FromArgb(255, 255, 0, 255);

    private const int Width = 100;
    private const int Height = 60;

    private static string Page(string family, string fontUrl) => $$"""
        <!DOCTYPE html><html><head><style>
        @font-face { font-family: "{{family}}"; src: url({{fontUrl}}); }
        html, body { margin: 0; background: white; }
        map::after { position: absolute; top: 18px; left: 38px; content: "X"; background: fuchsia;
          color: white; font: 20px/1 {{family}}; }
        </style></head><body><map></map></body></html>
        """;

    private static LoopbackHttpServer ServeFont() => new(request => request.Path switch
    {
        "/font.ttf" => LoopbackResponse.Ok("application/x-truetype-font", SquareGlyphFont()),
        _ => LoopbackResponse.NotFound(),
    });

    private static HtmlContainer Load(LoopbackHttpServer server, string family)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, Page(family, server.Url("/font.ttf")), server.Url("/page")));
        return container;
    }

    private static string UniqueFamily() => "AcidAhemTest" + Guid.NewGuid().ToString("N")[..8];

    /// <summary>The render list's run names the web font's family and carries its program.</summary>
    [Fact]
    public void The_Render_List_Carries_The_Web_Font_It_Measured()
    {
        using var server = ServeFont();
        string family = UniqueFamily();
        using var container = Load(server, family);
        using var renderer = new BImageRenderer();
        using var renderList = HtmlGraphicsRenderListBuilder.Build(
            renderer, container.CreateDisplayList(), new RectangleF(0, 0, Width, Height));

        var runs = renderList.RenderList.Commands.OfType<BRenderCommand.DrawText>()
            .Where(static command => command.Text.Text == "X").ToList();
        Assert.NotEmpty(runs);
        Assert.All(runs, run =>
        {
            Assert.Equal(family, run.Text.Font.FamilyName);
            var face = Assert.IsType<Broiler.Graphics.Text.BFontFace>(run.Text.Font.Face);
            Assert.Equal(20, face.MeasureAdvance("X", run.Text.Font.Size), 3);
        });
    }

    /// <summary>An installed family carries no program: the backend resolves it by name as before.</summary>
    [Fact]
    public void An_Installed_Family_Carries_No_Face()
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, "<p style=\"font-family: sans-serif\">Text</p>", "https://example.test/"));
        using var renderer = new BImageRenderer();
        using var renderList = HtmlGraphicsRenderListBuilder.Build(
            renderer, container.CreateDisplayList(), new RectangleF(0, 0, Width, Height));

        var runs = renderList.RenderList.Commands.OfType<BRenderCommand.DrawText>().ToList();
        Assert.NotEmpty(runs);
        Assert.All(runs, static run => Assert.Null(run.Text.Font.Face));
    }

    /// <summary>The window's path: the render list replayed by a backend fills the fuchsia box white.</summary>
    [Fact]
    public void The_Window_Draws_The_Web_Fonts_Glyph_Over_Its_Em_Box()
    {
        using var server = ServeFont();
        using var container = Load(server, UniqueFamily());
        using var renderer = new BImageRenderer();
        using var renderList = HtmlGraphicsRenderListBuilder.Build(
            renderer, container.CreateDisplayList(), new RectangleF(0, 0, Width, Height));
        using Broiler.Graphics.Imaging.BBitmap image = renderer.RenderToImage(
            renderList.RenderList,
            BSurfaceDescriptor.Default(new BSize(Width, Height)),
            new BFrameContext(BColor.White));

        AssertSolidWhiteBox(image);
    }

    /// <summary>The renderer's own raster (an image, the command line's screenshot) agrees.</summary>
    [Fact]
    public void The_Raster_Draws_The_Web_Fonts_Glyph_Over_Its_Em_Box()
    {
        using var server = ServeFont();
        using var container = Load(server, UniqueFamily());
        using var image = new BBitmap(Width, Height);
        image.Erase(BColor.White);
        var clip = new RectangleF(0, 0, Width, Height);
        container.PerformLayout(image, clip);
        container.PerformPaint(image, clip);

        AssertSolidWhiteBox(image);
    }

    private static void AssertSolidWhiteBox(Broiler.Graphics.Imaging.BBitmap image) =>
        AssertSolidWhiteBox(image.GetPixel);

    private static void AssertSolidWhiteBox(BBitmap image) => AssertSolidWhiteBox(image.GetPixel);

    private static void AssertSolidWhiteBox(Func<int, int, BColor> getPixel)
    {
        for (int y = 18; y < 38; y++)
        {
            for (int x = 38; x < 58; x++)
            {
                BColor pixel = getPixel(x, y);
                Assert.True(
                    (pixel.R, pixel.G, pixel.B) == (255, 255, 255),
                    $"({x},{y}) in the 20x20 box at (38,18) is {pixel}, not white.");
            }
        }
    }

    /// <summary>
    /// An Ahem-like TrueType font assembled byte by byte: 1000 units per em, ascender 800,
    /// descender -200, and one glyph, "X", a full-em square from the descender to the ascender with
    /// a full-em advance. No machine has it installed, and no installed "X" fills its em box.
    /// </summary>
    /// <param name="box">
    /// Whether it has a box for the characters it lacks, half an em wide and high, as most fonts do. The space for
    /// them is a full em in any case.
    /// </param>
    internal static byte[] SquareGlyphFont(bool box = false) => RectangleFont.Build(
        box ? new('\0', 1000, 0, 0, 500, 500) : null, new RectangleFont.Glyph('X', 1000, 0, -200, 1000, 800));
}
