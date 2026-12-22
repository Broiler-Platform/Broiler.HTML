using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The box a gradient lies in is the one that <c>background-origin</c> names, and the padding box without it (CSS
/// Backgrounds 3, <c>background-origin</c>). Its size and position are measured there, and around it, under the
/// border, the next tiles begin. How much of that is painted is up to <c>background-clip</c>.
/// </summary>
/// <remarks>
/// Pictures always did so. A gradient lay in all that was painted, so that it ran on under the border, and a list of
/// boxes to clip its layers to clipped none of them.
/// </remarks>
public sealed class BackgroundOriginTests
{
    private const int Width = 240, Height = 120;

    /// <summary>A box with four different borders, which show what is under them, and four different paddings.</summary>
    private const string Frame =
        "box-sizing:border-box;width:200px;height:100px;border:solid transparent;border-width:6px 24px 14px 10px;padding:9px 5px 3px 17px;";

    /// <summary>Its boxes on the page.</summary>
    private static readonly Dictionary<string, Rectangle> Boxes = new()
    {
        ["border-box"] = new Rectangle(10, 8, 200, 100),
        ["padding-box"] = new Rectangle(20, 14, 166, 80),
        ["content-box"] = new Rectangle(37, 23, 144, 68),
    };

    private static readonly string[] Images =
    [
        "linear-gradient(90deg,red,blue)",
        "linear-gradient(30deg,red,lime,blue)",
        "radial-gradient(gold,#246)",
        "conic-gradient(from 45deg at 30% 60%,red,lime,blue,red)",
    ];

    public static TheoryData<string> Gradients => new(Images);

    public static TheoryData<string> GradientsAndAPicture => new([.. Images, $"url({TestContent.Picture()})"]);

    /// <summary>A gradient is the size of the box it lies in, and looks there as in a box of that size without a border.</summary>
    [Theory]
    [MemberData(nameof(Gradients))]
    public void A_Gradient_Lies_In_The_Box_That_Is_Named(string gradient)
    {
        foreach (var (origin, area) in Boxes)
        {
            using var actual = Paint(Framed($"background-image:{gradient};background-origin:{origin}"));
            AssertTiled(gradient, area, actual, Boxes["border-box"]);
        }

        using var unnamed = Paint(Framed($"background-image:{gradient}"));
        AssertTiled(gradient, Boxes["padding-box"], unnamed, Boxes["border-box"]);
    }

    /// <summary>So it does with a size and a position of its own, percentages and distances from the far sides included.</summary>
    [Theory]
    [InlineData("50% 25%", "0 0")]
    [InlineData("50% 25%", "100% 100%")]
    [InlineData("40px 30px", "center")]
    [InlineData("40px 30px", "right 10px bottom 5px")]
    [InlineData("calc(100% - 40px) auto", "15px 5px")]
    [InlineData("contain", "0 0")]
    public void Size_And_Position_Are_Measured_There(string size, string position)
    {
        string background = $"background:linear-gradient(30deg,red,lime,blue) no-repeat;background-size:{size};background-position:{position};";
        foreach (var (origin, area) in Boxes)
        {
            using var expected = Paint(Alone(area, background));
            using var actual = Paint(Framed($"{background}background-origin:{origin}"));
            AssertSame(expected, actual, area);
        }
    }

    /// <summary>
    /// Every layer has an origin of its own. When there are fewer of them than layers they start again, and those
    /// that are left over count for nothing.
    /// </summary>
    [Theory]
    [InlineData("padding-box,border-box", "padding-box", "border-box")]
    [InlineData("content-box,padding-box", "content-box", "padding-box")]
    [InlineData("border-box,content-box", "border-box", "content-box")]
    [InlineData("content-box", "content-box", "content-box")]
    [InlineData("border-box,content-box", "border-box", "content-box", "border-box")]
    [InlineData("padding-box,content-box,border-box", "padding-box", "content-box", "border-box")]
    [InlineData("content-box,border-box,padding-box", "content-box", "border-box")]
    [InlineData("CONTENT-BOX , Border-Box", "content-box", "border-box")]
    public void Every_Layer_Has_Its_Own(string origins, params string[] each)
    {
        string[] layers =
            ["linear-gradient(90deg,rgba(255,0,0,.7),transparent)", "radial-gradient(gold,rgba(0,40,90,.5))", "conic-gradient(red,lime,blue,red)"];

        using var actual = Paint(Framed($"background-image:{string.Join(",", layers.Take(each.Length))};background-origin:{origins}"));

        // Boxes without a border on top of each other, each with one layer that is told where to lie. The first is the topmost.
        var all = Boxes["border-box"];
        using var expected = Paint(string.Concat(each.Zip(layers, (origin, layer) =>
        {
            var area = Boxes[origin];
            return Alone(all, $"background:{layer} {area.X - all.X}px {area.Y - all.Y}px / {area.Width}px {area.Height}px");
        }).Reverse()));
        AssertSame(expected, actual, new Rectangle(0, 0, Width, Height));
    }

    /// <summary>
    /// Every layer is clipped on its own, too. The shorthand names one box for both the origin and the clip of a
    /// layer, or first the one and then the other.
    /// </summary>
    [Theory]
    [InlineData("background-image:{0},{1};background-clip:padding-box,border-box", "padding-box", "padding-box", "padding-box", "border-box")]
    [InlineData("background-image:{0},{1};background-clip:content-box", "padding-box", "content-box", "padding-box", "content-box")]
    [InlineData("background-image:{0},{1};background-origin:border-box;background-clip:content-box,padding-box", "border-box", "content-box", "border-box", "padding-box")]
    [InlineData("background:{0} padding-box,{1} border-box", "padding-box", "padding-box", "border-box", "border-box")]
    [InlineData("background:{0} content-box,{1} padding-box border-box", "content-box", "content-box", "padding-box", "border-box")]
    public void Every_Layer_Is_Clipped_On_Its_Own(string background, string upperOrigin, string upperClip, string lowerOrigin, string lowerClip)
    {
        const string upper = "linear-gradient(90deg,red,rgba(0,0,255,.3))", lower = "conic-gradient(red,lime,blue,red)";

        using var actual = Paint(Framed(string.Format(background, upper, lower)));

        using var expected = Paint(Layer(lower, lowerOrigin, lowerClip) + Layer(upper, upperOrigin, upperClip));
        AssertSame(expected, actual, new Rectangle(0, 0, Width, Height));

        // A box without a border where the layer is painted, which is told where in it to lie.
        static string Layer(string gradient, string origin, string clip)
        {
            var (area, all) = (Boxes[origin], Boxes[clip]);
            return Alone(all, $"background:{gradient} {area.X - all.X}px {area.Y - all.Y}px / {area.Width}px {area.Height}px");
        }
    }

    /// <summary>
    /// A background fixed to the viewport lies in that, wherever its origin is. Within a transform it is not fixed,
    /// and goes by its origin again.
    /// </summary>
    [Theory]
    [MemberData(nameof(Gradients))]
    public void One_Fixed_To_The_Viewport_Has_No_Origin(string gradient)
    {
        var viewport = new Rectangle(0, 0, Width, Height);
        foreach (var (origin, area) in Boxes)
        {
            string box = Framed($"background-image:{gradient};background-attachment:fixed;background-origin:{origin}");
            using var isFixed = Paint(box);
            using var transformed = Paint($"<div style=\"transform:translate(0,0)\">{box}</div>");

            AssertTiled(gradient, viewport, isFixed, Boxes["border-box"]);
            AssertTiled(gradient, area, transformed, Boxes["border-box"]);
        }
    }

    /// <summary>
    /// The background of an inline box broken over several lines lies between the border at its one end and that at
    /// its other, in one piece of which each line shows its part.
    /// </summary>
    [Theory]
    [MemberData(nameof(Gradients))]
    public void In_A_Broken_Box_It_Lies_Between_Both_Ends(string gradient)
    {
        // Three pieces of 60 by 30 pixels between borders of 4 and paddings of 6, on one line or on three.
        var areas = new Dictionary<string, Rectangle>
        {
            ["border-box"] = new Rectangle(0, 0, 200, 30),
            ["padding-box"] = new Rectangle(4, 0, 192, 30),
            ["content-box"] = new Rectangle(10, 0, 180, 30),
        };

        foreach (var (origin, area) in areas)
        {
            using var whole = Paint(Lines(200, "ltr", origin));
            AssertTiled(gradient, area, whole, areas["border-box"]);

            foreach (string direction in new[] { "ltr", "rtl" })
            {
                using var container = TiledPaint.Lay(Lines(70, direction, origin), Width, Height);
                using var broken = Paint(container);
                var lines = FindBroken(container.LatestFragmentTree!)!.InlineRects!;
                Assert.Equal(3, lines.Count);

                // From left to right the first line has the left end of the box, from right to left it has the right.
                float from = direction == "ltr" ? 0 : 200 - lines[0].Width;
                for (int line = 0; line < 3; line++)
                {
                    for (int y = 0; y < 30; y++)
                    {
                        for (int x = 0; x < lines[line].Width; x++)
                        {
                            BColor expected = whole.GetPixel((int)from + x, y), actual = broken.GetPixel((int)lines[line].X + x, (int)lines[line].Y + y);
                            Assert.True(expected == actual, $"{origin}, {direction}, line {line}: ({x}, {y}) is {actual} instead of {expected}.");
                        }
                    }

                    if (line < 2)
                        from += direction == "ltr" ? lines[line].Width : -lines[line + 1].Width;
                }
            }
        }

        string Lines(int width, string direction, string origin) =>
            $"<div style=\"width:{width}px;direction:{direction};font-size:0;line-height:0\">" +
            $"<span style=\"border:solid transparent;border-width:0 4px;padding:0 6px;background-image:{gradient};background-origin:{origin}\">" +
            string.Join("<wbr>", Enumerable.Repeat("<i style=\"display:inline-block;width:60px;height:30px;vertical-align:top\"></i>", 3)) + "</span></div>";

        static Fragment? FindBroken(Fragment fragment) => fragment.InlineRects is { Count: > 1 }
            ? fragment
            : fragment.Children.Select(FindBroken).FirstOrDefault(static found => found is not null);
    }

    /// <summary>
    /// Nothing is seen of what lies under an opaque border. A gradient goes on there, as its next tile would shine
    /// through along the edge wherever that lies within a pixel. What the border leaves free stays as it is.
    /// </summary>
    [Theory]
    [MemberData(nameof(Gradients))]
    public void Under_An_Opaque_Border_It_Goes_On(string gradient)
    {
        string box = Framed($"border-color:#888;background-image:{gradient}");
        using var container = TiledPaint.Lay(box, Width, Height);
        Assert.Equal((RectangleF)Boxes["border-box"], Tile(container));

        using var opaque = Paint(box);
        using var clear = Paint(Framed($"background-image:{gradient}"));
        var free = Boxes["padding-box"];
        for (int y = free.Top; y < free.Bottom; y++)
        {
            for (int x = free.Left; x < free.Right; x++)
                Assert.True(WindowPaint.Difference(clear.GetPixel(x, y), opaque.GetPixel(x, y)) <= 1, $"({x}, {y}) is {opaque.GetPixel(x, y)} instead of {clear.GetPixel(x, y)}.");
        }
    }

    /// <summary>
    /// On a zoomed page the edge of a border may lie right in the middle of a pixel, which the border then leaves out
    /// or not. No such pixel shows how the next tile begins: from red to blue none is redder than the one before.
    /// </summary>
    [Theory]
    [InlineData("width:33.33%;height:70.8px;margin:3.4px 0 0 5.6px;border:3px solid lime")]
    [InlineData("width:85.8px;height:37.6px;margin:1.8px 0 0 0.8px;border:1px solid lime")]
    [InlineData("width:65.2px;height:42.7px;margin:2.9px 0 0 3.3px;border:2px solid lime")]
    public void Its_Edge_Never_Shows_The_Next_Tile(string box)
    {
        foreach (float zoom in new[] { 0.8f, 1f, 1.1f, 1.25f, 1.5f })
        {
            using var across = Paint($"<div style=\"{box};background:linear-gradient(90deg,red,blue)\"></div>", zoom);
            using var down = Paint($"<div style=\"{box};background:linear-gradient(red,blue)\"></div>", zoom);

            // The border and the page have green in them, the gradient has none.
            int[] row = [.. Enumerable.Range(0, Width).Select(x => across.GetPixel(x, 20)).Where(static color => color.G == 0).Select(static color => (int)color.R)];
            int[] column = [.. Enumerable.Range(0, Height).Select(y => down.GetPixel(30, y)).Where(static color => color.G == 0).Select(static color => (int)color.R)];
            Assert.All([row, column], reds =>
            {
                Assert.True(reds.Length > 20, "Hardly any of the gradient shows.");
                Assert.True(reds.SequenceEqual(reds.OrderDescending()), $"At {zoom}: {string.Join(' ', reds)}");
            });
        }
    }

    /// <summary>It does not where anything of that can be seen, nor where it takes more than one tile to fill the rest.</summary>
    [Theory]
    [InlineData("border-color:rgba(136,136,136,.9)", 20, 14, 166, 80)]
    [InlineData("border-left-color:transparent", 20, 14, 166, 80)]
    [InlineData("border-style:dashed", 20, 14, 166, 80)]
    [InlineData("border-top-style:dotted", 20, 14, 166, 80)]
    [InlineData("border-bottom-style:double", 20, 14, 166, 80)]
    [InlineData("background-origin:content-box", 37, 23, 144, 68)]
    [InlineData("background-size:50% 100%", 20, 14, 83, 80)]
    [InlineData("background-position:10px 0", 30, 14, 166, 80)]
    [InlineData("background-clip:text;color:transparent", 20, 14, 166, 80)]
    public void Elsewhere_The_Next_Tile_Begins(string style, float x, float y, float width, float height)
    {
        using var container = TiledPaint.Lay(Framed($"border-color:#888;background-image:radial-gradient(gold,#246);{style}", "Text"), Width, Height);

        Assert.Equal(new RectangleF(x, y, width, height), Tile(container));
    }

    /// <summary>The border of a fieldset has a gap where its legend is.</summary>
    [Theory]
    [InlineData("<legend style=\"padding:0;width:50px;height:20px\"></legend>", 10)]
    [InlineData("", 0)]
    public void So_It_Does_Behind_A_Legend(string legend, float border)
    {
        using var container = TiledPaint.Lay(
            $"<fieldset style=\"margin:0;padding:0;border:10px solid #888;width:100px;height:60px;background-image:radial-gradient(gold,#246)\">{legend}</fieldset>", Width, Height);

        Assert.Equal((border, 120 - (2 * border)), (Tile(container).X, Tile(container).Width));
    }

    /// <summary>The border of a table row is not drawn. Its background lies inside of it all the same, as in Chromium.</summary>
    [Theory]
    [InlineData("tr", 4, 4, 172, 32)]
    [InlineData("tbody", 4, 4, 172, 72)]
    public void So_It_Does_In_The_Rows_Of_A_Table(string part, float x, float y, float width, float height)
    {
        const string Cell = "<td style=\"width:90px;height:40px;padding:0\"></td>";
        using var container = TiledPaint.Lay(
            $"<style>{part}.own {{ border:4px solid #888; background-image:radial-gradient(gold,#246) }}</style>" +
            $"<table style=\"border-spacing:0\"><tbody class=\"own\"><tr class=\"own\">{Cell}{Cell}</tr><tr>{Cell}{Cell}</tr></tbody></table>", Width, Height);

        Assert.Equal(new RectangleF(x, y, width, height), Tile(container));
    }

    /// <summary>A text through which it shows says where it lies, for who fills a text with one gradient and no more.</summary>
    [Fact]
    public void A_Text_Knows_The_Box_As_Well()
    {
        foreach (var (origin, area) in Boxes)
        {
            using var container = TiledPaint.Lay(
                Framed($"background:linear-gradient(red,blue);background-origin:{origin};background-clip:text;color:transparent", "Text"), Width, Height);

            var text = Assert.Single(container.CreateDisplayList().Items.OfType<DrawTextItem>());
            Assert.Equal((RectangleF)area, text.GradientBounds);
        }
    }

    /// <summary>
    /// The background of the page lies in the root element, and is repeated all over the canvas. One that
    /// <c>&lt;body&gt;</c> has counts as one of the root element (CSS Backgrounds 3 §2.11.2).
    /// </summary>
    [Theory]
    [MemberData(nameof(Gradients))]
    public void That_Of_The_Page_Lies_In_The_Root_Element(string gradient)
    {
        const string root = $"margin:8px 0 0 10px;{Frame}";
        const string body = "margin:3px 11px 0 7px;border:2px solid transparent;padding:5px;height:20px;";
        foreach (var (origin, area) in Boxes)
        {
            string background = $"background-image:{gradient};background-origin:{origin}";
            using var ofRoot = PaintPage($"<html style=\"{root}{background}\"><body style=\"{body}\"></body></html>");
            using var ofBody = PaintPage($"<html style=\"{root}\"><body style=\"{body}{background}\"></body></html>");

            AssertTiled(gradient, area, ofRoot, new Rectangle(0, 0, Width, Height));
            AssertSame(ofRoot, ofBody, new Rectangle(0, 0, Width, Height));
        }
    }

    /// <summary>
    /// Layout does not count a floated <c>&lt;body&gt;</c> into the height of the root element. It is not to lose its
    /// background over that.
    /// </summary>
    [Fact]
    public void That_Of_A_Floated_Body_Stays()
    {
        const string gradient = "linear-gradient(red,blue)";
        using var actual = PaintPage($"<html><body style=\"float:left;margin:0;width:100%;height:50px;background:{gradient}\"></body></html>");

        AssertTiled(gradient, new Rectangle(0, 0, Width, 50), actual, new Rectangle(0, 0, Width, Height));
    }

    /// <summary>
    /// A hidden border has no width, whatever is declared for it, so that the padding box begins where the border box
    /// does. A picture was placed as if it had one.
    /// </summary>
    [Theory]
    [MemberData(nameof(GradientsAndAPicture))]
    public void A_Hidden_Border_Takes_No_Room(string image)
    {
        foreach (string origin in Boxes.Keys)
        {
            using var hidden = Paint(Framed($"border-style:hidden;background-image:{image};background-origin:{origin}"));
            using var none = Paint(Framed($"border-style:none;background-image:{image};background-origin:{origin}"));
            AssertSame(none, hidden, new Rectangle(0, 0, Width, Height));
        }
    }

    /// <summary>The first tile of the one gradient on a page, be it behind a text or in it.</summary>
    private static RectangleF Tile(HtmlContainer container)
    {
        var items = container.CreateDisplayList().Items;
        var gradient = items.OfType<DrawTiledGradientItem>().SingleOrDefault()
            ?? Assert.Single(items.OfType<DrawTextItem>().Select(static text => text.GradientStops).OfType<TextBackground>()).Gradient!;
        return new RectangleF(gradient.TileOrigin, new SizeF(gradient.TileWidth, gradient.TileHeight));
    }

    private static string Framed(string style, string text = "") => $"<div style=\"position:absolute;left:10px;top:8px;{Frame}{style}\">{text}</div>";

    private static string Alone(Rectangle area, string background) =>
        $"<div style=\"position:absolute;left:{area.X}px;top:{area.Y}px;width:{area.Width}px;height:{area.Height}px;{background}\"></div>";

    /// <summary>
    /// Within <paramref name="painted"/>, <paramref name="actual"/> shows the gradient in <paramref name="area"/> as
    /// it is in a box of that size, and the same again next to it.
    /// </summary>
    private static void AssertTiled(string gradient, Rectangle area, BBitmap actual, Rectangle painted)
    {
        using var tile = Paint(Alone(area, $"background:{gradient}"));
        for (int y = painted.Top; y < painted.Bottom; y++)
        {
            for (int x = painted.Left; x < painted.Right; x++)
            {
                BColor expected = tile.GetPixel(Within(x, area.X, area.Width), Within(y, area.Y, area.Height));
                if (actual.GetPixel(x, y) != expected)
                    Assert.Fail($"({x}, {y}) is {actual.GetPixel(x, y)} instead of {expected}: {gradient} in {area}");
            }
        }

        static int Within(int at, int from, int size) => from + ((((at - from) % size) + size) % size);
    }

    private static void AssertSame(BBitmap expected, BBitmap actual, Rectangle area)
    {
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                if (actual.GetPixel(x, y) != expected.GetPixel(x, y))
                    Assert.Fail($"({x}, {y}) is {actual.GetPixel(x, y)} instead of {expected.GetPixel(x, y)}.");
            }
        }
    }

    private static BBitmap Paint(string body, float zoom = 1f) => PaintPage($"<body style=\"margin:0\">{body}</body>", zoom);

    private static BBitmap PaintPage(string page, float zoom = 1f)
    {
        using var container = TestContent.Container();
        container.ViewportZoom = zoom;
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html>{page}", "https://example.test/"));
        return Paint(container);
    }

    private static BBitmap Paint(HtmlContainer container)
    {
        var bitmap = new BBitmap(Width, Height);
        bitmap.Clear(BColor.White);
        container.PerformPaint(bitmap, new RectangleF(0, 0, Width, Height));
        return bitmap;
    }
}
