using System.Drawing;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Text stands on its line by the ascent that its font states, in the renderer's own raster and in the window (CSS 2.1 §10.8.1).
/// </summary>
/// <remarks>
/// Both took 0.8 of the height of the font. Vazirmatn has 0.66 of it above the baseline, so its text was 4px too low at 22px. The numbers are those of
/// Chromium.
/// </remarks>
public sealed class FontAscentTests
{
    private const int Width = 200, Height = 80;

    private static readonly BColor Red = BColor.FromArgb(255, 255, 0, 0);

    /// <summary>The foot of an "H" is on the baseline: 23px below the top of a glyph area 35px high, which is 4px above a line of 28px.</summary>
    [Theory]
    [InlineData("28px", 19)]
    [InlineData("40px", 25)]
    [InlineData("normal", 23)]
    public void A_Web_Font_Stands_On_Its_Own_Ascent(string lineHeight, int baseline)
    {
        using var container = LoadInVazirmatn($"font-size:22px;line-height:{lineHeight}",
            """H<span style="display:inline-block;width:10px;height:10px;background:red"></span>""");

        var box = Assert.Single(container.CreateDisplayList().Items.OfType<FillRectItem>(), static fill => fill.Color == Red).Bounds;
        Assert.Equal(baseline, box.Bottom, 1);

        int width = (int)box.Left - 1;
        using var image = new BBitmap(Width, Height);
        image.Erase(BColor.White);
        var clip = new RectangleF(0, 0, Width, Height);
        container.PerformLayout(image, clip);
        container.PerformPaint(image, clip);
        Assert.Equal(baseline, FootOf(image.GetPixel, width));

        using var renderer = new BImageRenderer();
        using var renderList = HtmlGraphicsRenderListBuilder.Build(renderer, container.CreateDisplayList(), clip);
        using Broiler.Graphics.Imaging.BBitmap window = renderer.RenderToImage(
            renderList.RenderList, BSurfaceDescriptor.Default(new BSize(Width, Height)), new BFrameContext(BColor.White));
        Assert.Equal(baseline, FootOf(window.GetPixel, width));
    }

    /// <summary>
    /// The ascent, the descent and the gap between lines are whole pixels each. Arial has 0.905, 0.212 and 0.033 of its size, and Liberation Sans has the same.
    /// </summary>
    [Theory]
    [InlineData(10, 9, 11, 11)]
    [InlineData(16, 14, 17, 18)]
    [InlineData(18, 16, 20, 21)]
    [InlineData(22, 20, 25, 26)]
    [InlineData(32, 29, 36, 37)]
    public void An_Installed_Font_Has_Whole_Pixels(int size, double ascent, double height, double line)
    {
        using var container = Load($"""
            <!DOCTYPE html><body style="margin:0"><div id=line style="font:{size}px Arial,'Liberation Sans'">x</div>
            """, "https://example.test/");
        var font = Assert.IsAssignableFrom<BFont>(Assert.Single(container.CreateDisplayList().Items.OfType<DrawTextItem>()).FontHandle);
        Assert.SkipUnless(font.Family.ToLowerInvariant() is "arial" or "liberation sans", $"Neither font is installed, but {font.Family}.");

        Assert.Equal((ascent, height, line), (font.Ascent, font.Height, font.LineSpacing));
        Assert.Equal(line, container.GetElementRectangle("line")!.Value.Height, 1);
    }

    /// <summary>An underline is just below the baseline, however much of the font is below that.</summary>
    [Fact]
    public void An_Underline_Is_Just_Below_The_Baseline()
    {
        using var container = Load("""<!DOCTYPE html><body style="margin:0"><u style="font:22px/28px no-such-font">H</u>""", "https://example.test/");
        var items = container.CreateDisplayList().Items;
        var text = Assert.Single(items.OfType<DrawTextItem>());
        double baseline = text.Origin.Y + Assert.IsAssignableFrom<BFont>(text.FontHandle).Ascent;

        Assert.InRange(Assert.Single(items.OfType<DrawLineItem>()).Bounds.Top, baseline, baseline + 2);
    }

    /// <summary>One that the page puts right at the baseline is there as well.</summary>
    [Fact]
    public void An_Underline_Without_An_Offset_Is_On_The_Baseline_Of_A_Web_Font()
    {
        using var container = LoadInVazirmatn("font-size:22px;line-height:28px", """<u style="text-underline-offset:0;text-decoration-thickness:2px">H</u>""");
        var line = Assert.Single(container.CreateDisplayList().Items.OfType<DrawLineItem>());

        Assert.Equal(19, line.Start.Y - (line.Width / 2), 0.5f);
    }

    /// <summary>A list is as high as its rows, which are 32px and 1px more in this font. It was 25px for each, whatever the font.</summary>
    [Fact]
    public void A_List_Is_As_High_As_Rows_In_A_Web_Font()
    {
        using var container = LoadInVazirmatn("font-size:20px", """<select id=list size=4 style="padding:0;border:0;font:inherit"><option>One</select>""");

        Assert.Equal(132, container.GetElementRectangle("list")!.Value.Height, 0.1f);
    }

    /// <summary>The areas of an annotation and of its base overlap in this font. The annotation is on top there.</summary>
    [Fact]
    public void An_Annotation_Can_Be_Selected_Over_A_Web_Font()
    {
        using var container = LoadInVazirmatn("font-size:40px;line-height:80px", "x <ruby>base<rt>an</rt></ruby> y");
        var texts = container.CreateDisplayList().Items.OfType<DrawTextItem>().ToList();
        RectangleF annotation = texts.Single(static text => text.Text == "an").Bounds, text = texts.Single(static text => text.Text == "base").Bounds;
        float y = (text.Top + annotation.Bottom) / 2;
        Assert.InRange(y, text.Top + 1, annotation.Bottom - 1);

        container.HandleMouseDown(new PointF(annotation.Left + 1, y));
        container.HandleMouseMove(new PointF(annotation.Right - 1, y), leftButton: true);
        container.HandleMouseUp(new PointF(annotation.Right - 1, y));

        Assert.Equal("an", container.GetSelectedText()?.Trim());
    }

    private static HtmlContainer LoadInVazirmatn(string style, string content)
    {
        using var server = new LoopbackHttpServer(static request => request.Path == "/font.ttf"
            ? LoopbackResponse.Ok("font/ttf", Vazirmatn()) : LoopbackResponse.NotFound());
        string family = "AscentTest" + Guid.NewGuid().ToString("N")[..8];
        return Load($"""
            <!DOCTYPE html><style>@font-face {"{"} font-family: {family}; src: url({server.Url("/font.ttf")}) {"}"}</style>
            <body style="margin:0"><div style="font-family:{family};{style}">{content}</div>
            """, server.Url("/page"));
    }

    private static HtmlContainer Load(string page, string url)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, page, url));
        return container;
    }

    /// <summary>How far down the last row is that has ink in the first columns, and its height.</summary>
    private static int FootOf(Func<int, int, BColor> pixel, int width) =>
        Enumerable.Range(0, Height).Last(y => Enumerable.Range(0, width).Any(x => pixel(x, y).G < 128)) + 1;

    /// <summary>The font that Broiler.HTML brings along.</summary>
    private static byte[] Vazirmatn()
    {
        using var font = System.Reflection.Assembly.Load("Broiler.HTML.Image.Compat").GetManifestResourceStream("Broiler.HTML.Image.Compat.Fonts.Vazirmatn-Regular.ttf")!;
        using var bytes = new MemoryStream();
        font.CopyTo(bytes);
        return bytes.ToArray();
    }
}
