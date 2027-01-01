using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A background that is clipped to the text (<c>background-clip: text</c>, CSS Backgrounds 4 §3.7) shows in the
/// letters, just as it lies behind them, and nowhere else.
/// </summary>
/// <remarks>
/// Text in an element with such a gradient was not drawn at all, whatever its colour: the raster backend asked the
/// text shaper to fill it, and that had never been written. An inline box's background was left out as well.
/// </remarks>
public sealed class GradientTextTests
{
    private const int Width = 240, Height = 100;
    private const string Clip = "background-clip:text;color:transparent";
    private const string Rainbow = "background:linear-gradient(90deg,red,lime,blue)";
    private const string Letters = "font:bold 40px/44px sans-serif;";
    private const string Picture = "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHdpZHRoPSIyMCIgaGVpZ2h0PSIxMCI+PHJlY3Qgd2lkdGg9IjEwIiBoZWlnaHQ9IjEwIiBmaWxsPSIjYzAwIi8+PHJlY3QgeD0iMTAiIHdpZHRoPSIxMCIgaGVpZ2h0PSIxMCIgZmlsbD0iIzA2YyIvPjwvc3ZnPg==";

    [Theory]
    [InlineData(Rainbow)]
    [InlineData("background:linear-gradient(30deg,red,blue)")]
    [InlineData("background:radial-gradient(circle at 60px 20px,gold,#246 70px)")]
    [InlineData("background:conic-gradient(from 45deg at 60px 25px,red,lime,blue,red)")]
    [InlineData("background:linear-gradient(90deg in oklch,red,blue)")]
    [InlineData("background:linear-gradient(90deg,#c00 50%,#06c 50%) 0 0 / 10px 10px")]
    [InlineData("background:linear-gradient(red,red) 0 0 / 60px 25px no-repeat")]
    [InlineData("background:linear-gradient(90deg,transparent 40%,red 40%),linear-gradient(lime,blue)")]
    [InlineData("background:linear-gradient(90deg,transparent 40%,red 40%) #06c")]
    [InlineData("background:linear-gradient(90deg,rgba(255,0,0,.5),rgba(0,0,255,.5))")]
    [InlineData("background:url(" + Picture + ")")]
    [InlineData("background:#06c")]
    [InlineData("background:rgba(0,0,200,.4)")]
    public void Letters_Show_What_Lies_Behind_Them(string background) =>
        AssertFilled(style => $"<div style=\"{Letters}{style}\">Hello</div>", background);

    /// <summary>Whatever box has the background, and wherever in it the text is.</summary>
    [Theory]
    [InlineData("<div style=\"{0}\">He<em>ll</em>o</div>")]
    [InlineData("<div style=\"{0}\"><p style=\"margin:0\">Hello</p></div>")]
    [InlineData("<div style=\"width:130px;{0}\">one two</div>")]
    [InlineData("<div style=\"padding:10px 30px;border:4px solid #ccc;{0}\">Hello</div>")]
    [InlineData("<div style=\"text-align:center;{0}\">Hello</div>")]
    [InlineData("<div>a <span style=\"{0}\">grad</span> b</div>")]
    [InlineData("<div>a <span style=\"padding:0 20px;{0}\">gr<b><i>a</i>d</b></span></div>")]
    [InlineData("<div style=\"width:130px\"><span style=\"{0}\">one two</span></div>")]
    [InlineData("<div>a <span style=\"position:relative;top:9px;{0}\">grad</span></div>")]
    [InlineData("<div>a <span style=\"display:inline-block;{0}\">grad</span></div>")]
    [InlineData("<div>a <span style=\"{0}\"><span style=\"display:inline-block\">grad</span></span></div>")]
    [InlineData("<div style=\"transform:translate(-20px,20px);{0}\">Hello</div>")]
    [InlineData("<div style=\"transform:scale(1.5);transform-origin:0 0;width:140px;{0}\">Hello</div>")]
    [InlineData("<div style=\"transform:rotate(12deg);{0}\">Hello</div>")]
    [InlineData("<div style=\"overflow:hidden;width:60px;height:30px;{0}\">Hello</div>")]
    [InlineData("<div style=\"writing-mode:vertical-rl;font-size:20px;{0}\">Hello</div>")]
    [InlineData("<div style=\"visibility:hidden;{0}\"><b style=\"visibility:visible\">Hello</b></div>")] // nothing lies behind
    public void In_Any_Box(string page) =>
        AssertFilled(style => $"<div style=\"{Letters}\">{string.Format(page, style)}</div>", Rainbow);

    /// <summary>A box inside, clipped to its text as well, shows its background over that of the box around it.</summary>
    [Theory]
    [InlineData("<div style=\"{0}\">He<span style=\"{1}\">llo</span></div>")]
    [InlineData("<div>a <span style=\"{0}\">He<span style=\"{1}\">llo</span></span></div>")]
    public void Backgrounds_Lie_On_Each_Other_As_Their_Boxes_Do(string page)
    {
        const string inner = "background:linear-gradient(90deg,transparent,#000)";

        AssertFilled(Page, Rainbow);

        string Page(string style)
        {
            string own = style.Contains("clip", StringComparison.Ordinal) ? $"{inner};{Clip}"
                : style.Contains("background", StringComparison.Ordinal) ? inner
                : "";
            return $"<div style=\"{Letters}\">{string.Format(page, style, own)}</div>";
        }
    }

    /// <summary>The text's own colour, and its shadow, lie on top of what shows through it.</summary>
    [Theory]
    [InlineData("background-clip:text;color:rgba(0,0,0,.4)", 0.6)]
    [InlineData("background-clip:text;color:black", 0)]
    [InlineData("background-clip:text;color:transparent;text-shadow:0 0 0 #000,1px 0 0 rgba(0,0,0,.4)", 1)]
    [InlineData("-webkit-background-clip:text;-webkit-text-fill-color:transparent", 1)]
    public void Its_Own_Colour_Lies_On_Top(string style, double share)
    {
        const string background = "background:linear-gradient(90deg,#fc0,#0cf)";
        using var actual = Paint($"<div style=\"{Letters}{background};{style}\">HHHH</div>");
        using var letters = Paint($"<div style=\"{Letters}\">HHHH</div>");
        using var behind = Paint($"<div style=\"{Letters}{background};color:transparent\">HHHH</div>");

        int compared = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                // Nothing shows beside the letters, unless they have a shadow.
                BColor pixel = actual.GetPixel(x, y);
                if (letters.GetPixel(x, y) == BColor.White && !style.Contains("shadow"))
                    Assert.Equal(BColor.White, pixel);
                if (letters.GetPixel(x, y).R != 0)
                    continue;

                compared++;
                BColor color = behind.GetPixel(x, y);
                Assert.InRange(pixel.R, (color.R * share) - 1.5, (color.R * share) + 1.5);
                Assert.InRange(pixel.G, (color.G * share) - 1.5, (color.G * share) + 1.5);
                Assert.InRange(pixel.B, (color.B * share) - 1.5, (color.B * share) + 1.5);
            }
        }

        Assert.True(compared > 200, "There are hardly any letters.");
    }

    /// <summary>Most pages have it by the name from before it was a standard, and many by no other.</summary>
    [Theory]
    [InlineData("-webkit-background-clip:text;color:transparent")]
    [InlineData("-webkit-background-clip:text;-webkit-text-fill-color:transparent")]
    [InlineData("-webkit-background-clip:text;background-clip:text;color:transparent")]
    public void It_Has_An_Old_Name(string clip)
    {
        foreach (string background in (string[])[Rainbow, Rainbow.Replace("background:", "background-image:")])
        {
            using var expected = Paint($"<h1 style=\"{Letters}{Rainbow};{Clip}\">Hello</h1>");
            using var attribute = Paint($"<h1 style=\"{Letters}{background};{clip}\">Hello</h1>");
            using var rule = Paint($"<style>.a{{{background};{clip}}}</style><h1 class=\"a\" style=\"{Letters}\">Hello</h1>");

            AssertSame(expected, attribute);
            AssertSame(expected, rule);
        }
    }

    /// <summary>
    /// The gradient can be one from before the standard, too, as in the lines that most pages have copied. The letters are transparent, and without it there
    /// was nothing to see.
    /// </summary>
    [Fact]
    public void The_Gradient_Can_Be_An_Old_One()
    {
        using var expected = Paint($"<h1 style=\"{Letters}{Rainbow};{Clip}\">Hello</h1>");
        using var actual = Paint(
            $"<style>h1{{background:-webkit-linear-gradient(left,red,lime,blue);-webkit-background-clip:text;-webkit-text-fill-color:transparent}}</style><h1 style=\"{Letters}\">Hello</h1>");

        AssertSame(expected, actual);
    }

    /// <summary>A line under, over or through the text shows the background too, unless it has a colour of its own.</summary>
    [Theory]
    [InlineData("<div style=\"width:120px;padding-top:9px;text-decoration:{0}\">Hello</div>", "underline", false)]
    [InlineData("<div style=\"width:120px;padding-top:9px;text-decoration:{0}\">Hello</div>", "overline", false)]
    [InlineData("<div style=\"width:120px;padding-top:9px;text-decoration:{0}\">Hello</div>", "line-through", false)]
    [InlineData("<div style=\"width:120px;padding-top:9px;text-decoration:{0}\">Hello</div>", "underline #808", true)]
    [InlineData("<div>a <span style=\"text-decoration:{0}\">grad</span></div>", "underline", false)]
    [InlineData("<div>a <span style=\"text-decoration:{0}\">gr<b>ad</b></span></div>", "line-through", false)]
    [InlineData("<style>b::before{{{{content:'grad';text-decoration:{0}}}}}</style><b></b>", "underline", false)]
    public void Its_Lines_Show_The_Background(string page, string decoration, bool hasColour)
    {
        string box = $"<div style=\"{Letters}\">{string.Format(page, decoration + ";{0}")}</div>";
        using var actual = Paint(string.Format(box, $"{Rainbow};{Clip}"));
        using var behind = Paint(string.Format(box, $"{Rainbow};color:transparent"));
        using var black = Paint(string.Format(box, $"text-decoration-color:black;color:transparent"));

        var line = Enumerable.Range(0, Height).SelectMany(y => Enumerable.Range(0, Width).Select(x => (X: x, Y: y)))
            .Where(pixel => black.GetPixel(pixel.X, pixel.Y).R == 0).ToList();
        Assert.True(line.Count > 150, "There is no line.");

        // An ordinary line is drawn a pixel longer than its text.
        int last = line.Max(pixel => pixel.X);
        Assert.All(line.Where(pixel => pixel.X < last), pixel =>
        {
            var expected = hasColour ? new BColor(136, 0, 136) : behind.GetPixel(pixel.X, pixel.Y);
            Assert.Equal(expected, actual.GetPixel(pixel.X, pixel.Y));
        });
    }

    /// <summary>A word in a colour of its own inside the box keeps it.</summary>
    [Fact]
    public void A_Coloured_Word_Inside_Keeps_Its_Colour()
    {
        using var actual = Paint($"<div style=\"{Letters}{Rainbow};{Clip}\"><span style=\"color:#808\">H</span></div>");
        using var plain = Paint($"<div style=\"{Letters}\"><span style=\"color:#808\">H</span></div>");

        AssertSame(plain, actual);
    }

    [Theory]
    [InlineData("visibility:hidden")]
    [InlineData("background-size:0 0")]
    public void Without_A_Background_There_Is_No_Text(string style)
    {
        using var actual = Paint($"<div style=\"{Letters}{Rainbow};{Clip};{style}\">Hello</div>");
        using var empty = Paint("<div></div>");

        AssertSame(empty, actual);
    }

    /// <summary>
    /// The background of the page's root or body goes to the canvas, all of it and whatever it is clipped to. The
    /// letters do not show it a second time.
    /// </summary>
    [Theory]
    [InlineData("html")]
    [InlineData("body")]
    [InlineData("body", "position:relative")]
    public void What_Is_On_The_Canvas_Is_Not_In_The_Letters(string element, string style = "")
    {
        using var actual = Paint(Page("Hello"));
        using var canvas = Paint(Page(""));

        AssertSame(canvas, actual);

        string Page(string text) =>
            $"<style>{element}{{{Letters}{style};background:linear-gradient(90deg,rgba(255,0,0,.5),rgba(0,0,255,.5));{Clip}}}</style><div style=\"height:44px\">{text}</div>";
    }

    /// <summary>The letters and what fills them are drawn tile by tile without a seam.</summary>
    [Fact]
    public void Tiles_Meet_Without_A_Seam() => TiledPaint.AssertSeamless(
        string.Concat(Enumerable.Range(0, 12).Select(i =>
            $"<div style=\"font:bold {30 + i}px sans-serif;margin-left:{i * 7}px;{(i % 3 == 0 ? "transform:rotate(4deg);" : "")}{Rainbow};{Clip};text-decoration:underline\">Hello gradient {i}</div>")),
        500, 700);

    /// <summary>The background goes where the text goes when the walker moves an item.</summary>
    [Fact]
    public void A_Moved_Text_Takes_Its_Background_Along()
    {
        var text = Texts($"<div style=\"{Letters}{Rainbow};{Clip}\">Hello</div>").Single();

        var moved = (DrawTextItem)PaintWalker.OffsetItem(text, 30, 20);

        var before = Assert.IsType<TextBackground>(text.GradientStops).Gradient!;
        var after = Assert.IsType<TextBackground>(moved.GradientStops).Gradient!;
        Assert.Equal(new RectangleF(before.FillRect.X + 30, before.FillRect.Y + 20, before.FillRect.Width, before.FillRect.Height), after.FillRect);
        Assert.Equal(new PointF(before.TileOrigin.X + 30, before.TileOrigin.Y + 20), after.TileOrigin);
    }

    /// <summary>
    /// Who reads a display list without knowing of <see cref="TextBackground"/> finds the topmost gradient, and a
    /// list that says no more than that is drawn as well.
    /// </summary>
    [Fact]
    public void A_Text_Item_Names_Its_Topmost_Gradient()
    {
        var text = Texts($"<div style=\"{Letters}background:linear-gradient(90deg,red,blue),linear-gradient(lime,lime);{Clip}\">Hello</div>").Single();

        Assert.Equal([new BColor(255, 0, 0), new BColor(0, 0, 255)], text.GradientStops!.Select(stop => stop.Color));
        Assert.Equal(90f, text.GradientAngle);
        Assert.Equal(new RectangleF(0, 0, Width, 44), text.GradientBounds);

        using var full = Draw(text);
        using var plain = Draw(new DrawTextItem
        {
            Bounds = text.Bounds, Text = text.Text, Origin = text.Origin, FontHandle = text.FontHandle,
            GradientStops = [.. text.GradientStops!], GradientAngle = text.GradientAngle, GradientBounds = text.GradientBounds,
        });
        AssertSame(full, plain);

        static BBitmap Draw(DrawTextItem item)
        {
            var bitmap = new BBitmap(Width, Height);
            bitmap.Clear(BColor.White);
            using var g = bitmap.OpenGraphics(new RectangleF(0, 0, Width, Height));
            new RGraphicsRasterBackend().Render(new DisplayList { Items = [item] }, g);
            return bitmap;
        }
    }

    /// <summary>Other text has nothing to do with all this.</summary>
    [Theory]
    [InlineData("<div>plain</div>")]
    [InlineData("<div style=\"" + Rainbow + "\">on a gradient</div>")]
    [InlineData("<div style=\"background:#06c;background-clip:text\">over one colour</div>")]
    [InlineData("<div style=\"" + Rainbow + ";background-clip:text\">opaque</div>")]
    public void Other_Text_Has_No_Background(string page) => Assert.All(Texts(page), text => Assert.Null(text.GradientStops));

    private static IEnumerable<DrawTextItem> Texts(string body)
    {
        using var container = TiledPaint.Lay(body, Width, Height);
        return [.. container.CreateDisplayList().Items.OfType<DrawTextItem>()];
    }

    /// <summary>
    /// Black letters say how much of each pixel they cover, and the box without letters what lies behind them: the
    /// letters filled with it have to be the one through the other.
    /// </summary>
    private static void AssertFilled(Func<string, string> page, string background)
    {
        using var actual = Paint(page($"{background};{Clip}"));
        using var letters = Paint(page("color:black"));
        using var behind = Paint(page($"{background};color:transparent"));
        using var empty = Paint(page("color:transparent"));

        int covered = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                BColor bare = empty.GetPixel(x, y), color = behind.GetPixel(x, y), pixel = actual.GetPixel(x, y);
                double cover = bare.R == 0 ? 0 : 1 - (letters.GetPixel(x, y).R / (double)bare.R);
                covered += cover > 0.9 ? 1 : 0;
                double red = bare.R + ((color.R - bare.R) * cover), green = bare.G + ((color.G - bare.G) * cover), blue = bare.B + ((color.B - bare.B) * cover);
                if (Math.Abs(pixel.R - red) > 3 || Math.Abs(pixel.G - green) > 3 || Math.Abs(pixel.B - blue) > 3)
                    Assert.Fail($"({x}, {y}) is {pixel} instead of ({red:0}, {green:0}, {blue:0}): {cover:P0} of {color}.");
            }
        }

        Assert.True(covered > 100, "There are hardly any letters.");
    }

    private static void AssertSame(BBitmap expected, BBitmap actual)
    {
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
        }
    }

    private static BBitmap Paint(string body)
    {
        using var container = TiledPaint.Lay(body, Width, Height);
        var bitmap = new BBitmap(Width, Height);
        bitmap.Clear(BColor.White);
        container.PerformPaint(bitmap, new RectangleF(0, 0, Width, Height));
        return bitmap;
    }
}
