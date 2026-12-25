using System.Drawing;
using System.Globalization;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Backgrounds, borders, shadows and outlines follow the round corners of a box (<c>border-radius</c>), of an inline box
/// as well as of a block, and do so smoothly.
/// </summary>
/// <remarks>
/// An inline box with round corners had neither a background nor a border, which left the white text of a badge on white.
/// Nor had a pill, whose radius is larger than the box. A border was square inside.
/// </remarks>
public sealed class RoundCornerTests
{
    private const int Width = 200, Height = 100;

    private static readonly BColor Red = new(255, 0, 0), Blue = new(0, 0, 255), White = BColor.White;

    public static TheoryData<string> Styles => new(
    [
        "background:#c33;border-radius:9px",
        "background:#c33;border-radius:999px;padding:3px 9px",
        "background:#c33;border-radius:50%;padding:2px 10px",
        "background:#c33;border-radius:2em 4px 1em 0 / 1em 30%;padding:4px 12px",
        "background:#c33;border-radius:calc(1em - 2px);padding:3px 9px",
        "background:rgba(200,50,50,.4);border-radius:8px;padding:3px 9px",
        "background:linear-gradient(90deg,red,blue);border-radius:8px;padding:3px 9px",
        "border:2px solid #26a;border-radius:8px;padding:3px 9px",
        "border:4px solid #26a;border-bottom:7px solid #c33;border-radius:12px;padding:3px 9px;background:#fc0",
        "border:6px double #26a;border-radius:12px;padding:3px 9px;background:#fc0 padding-box",
        "border:6px groove #26a;border-radius:12px;padding:3px 9px",
        "border:2px dashed #26a;border-radius:12px;padding:3px 9px",
        "border:5px dotted #26a;border-radius:12px;padding:3px 9px",
        "border-radius:8px;padding:3px 9px;box-shadow:0 0 0 3px #c33",
        "border-radius:8px;padding:3px 9px;box-shadow:2px 3px 6px #c33",
        "border-radius:8px;padding:3px 9px;box-shadow:inset 0 0 0 2px #c33,inset 0 3px 5px #26a",
        "background:#fc0;border-radius:8px;padding:3px 9px;box-shadow:2px 3px 6px #c33",
    ]);

    /// <summary>An inline box on one line looks like a block of its size.</summary>
    [Theory]
    [MemberData(nameof(Styles))]
    public void An_Inline_Box_Looks_Like_A_Block(string style)
    {
        string text = $"<div style=\"padding:12px;font:20px/40px sans-serif;color:transparent\"><span style=\"{style}\">Words</span></div>";

        var part = Assert.Single(PartsOfSpan(text));
        AssertSame(Block(part, style), text);
    }

    /// <summary>
    /// One that is broken over lines has on each those of its corners that are at its ends, and no border at the break.
    /// Right-to-left text starts at the right. A percentage goes by the part on the line.
    /// </summary>
    [Theory]
    [InlineData("ltr", "9px")]
    [InlineData("rtl", "9px")]
    [InlineData("ltr", "999px")]
    [InlineData("rtl", "999px")]
    [InlineData("ltr", "50%")]
    [InlineData("rtl", "20px / 50%")]
    public void Each_Line_Has_The_Corners_At_Its_Ends(string direction, string radius)
    {
        const string Style = "background:#fc0;border:3px solid #26a;padding:0 8px";
        string text = $"<div style=\"width:150px;font:18px/30px sans-serif;color:transparent\"><span dir={direction} style=\"direction:{direction};{Style};border-radius:{radius}\">words that need some lines</span></div>";

        var parts = PartsOfSpan(text);
        Assert.InRange(parts.Count, 2, 3);
        string[] radii = radius.Split(" / ");
        string corner = $"{radii[0]} {radii[^1]}";
        var blocks = parts.Select((part, i) =>
        {
            bool isStart = i == 0, isEnd = i == parts.Count - 1;
            var (left, right) = direction == "ltr" ? (isStart, isEnd) : (isEnd, isStart);
            return Block(part, Style
                + (left ? $";border-top-left-radius:{corner};border-bottom-left-radius:{corner}" : ";border-left:0")
                + (right ? $";border-top-right-radius:{corner};border-bottom-right-radius:{corner}" : ";border-right:0"));
        });

        AssertSame(string.Concat(blocks), text);
    }

    /// <summary>
    /// CSS Backgrounds 3 §5.5: where two corners are too large for their side, all shrink by one factor. The box, of 100 by
    /// 40 pixels, looks as with the radii it comes to.
    /// </summary>
    [Theory]
    [InlineData("999px", "20px")]
    [InlineData("1e9px", "20px")]
    [InlineData("3.40282e38px", "20px")]
    [InlineData("calc(infinity * 1px)", "20px")]
    [InlineData("50%", "50px / 20px")]
    [InlineData("100%", "50px / 20px")]
    [InlineData("40px 80px", "13.3333px 26.6667px")]
    [InlineData("0 100%", "0 100px / 0 40px")]
    [InlineData("60px 60px 0 0", "40px 40px 0 0")]
    [InlineData("10px / 50%", "10px / 20px")]
    [InlineData("10px / 100%", "5px / 20px")]
    [InlineData("1.25em", "20px")]
    [InlineData("calc(1em - 2px)", "14px")]
    [InlineData("calc(1em - 2px) 0", "14px 0")]
    [InlineData("min(10px, 50%)", "10px")]
    [InlineData("max(4px,1em) 2px", "16px 2px")]
    [InlineData("180px 20px 0 0 / 0 20px 0 0", "0 10px 0 0")]
    public void Large_Corners_Are_Made_To_Fit(string radius, string fitting) => AssertSame(
        $"<div style=\"margin:20px;width:100px;height:40px;background:#26a;border-radius:{fitting}\"></div>",
        $"<div style=\"margin:20px;width:100px;height:40px;background:#26a;border-radius:{radius}\"></div>");

    /// <summary>A corner with a radius of 0 in one direction is square, and so is its border.</summary>
    [Theory]
    [InlineData("50% 1em 50% 0 / 0")]
    [InlineData("0 / 20px")]
    [InlineData("0")]
    [InlineData("0 0 0 0 / 9px 99px")]
    public void A_Flat_Corner_Is_Square(string radius) => AssertSame(
        "<div style=\"margin:20px;width:100px;height:40px;border:4px solid #c33;background:#26a;box-shadow:0 0 0 3px #000\"></div>",
        $"<div style=\"margin:20px;width:100px;height:40px;border:4px solid #c33;background:#26a;box-shadow:0 0 0 3px #000;border-radius:{radius}\"></div>");

    [Fact]
    public void A_Function_In_One_Corner_Is_Worked_Out() => AssertSame(
        "<div style=\"margin:20px;width:100px;height:40px;background:#26a;border-radius:28px 0 0 0\"></div><div style=\"margin:10px 20px;width:100px;height:20px;background:#26a;border-radius:0 0 20px 0\"></div>",
        "<div style=\"margin:20px;width:100px;height:40px;background:#26a;border-top-left-radius:calc(2em - 4px)\"></div>"
        + "<div style=\"margin:10px 20px;width:100px;height:20px;background:#26a;border-bottom-right-radius:calc(infinity * 1px)\"></div>");

    /// <summary>A black circle makes the page darker by its area: its edge is neither ragged nor blurred.</summary>
    [Theory]
    [InlineData(10, 60, 0)]
    [InlineData(10, 60, 15)]
    [InlineData(20.3, 9, 0)]
    public void Corners_Are_Smooth(double place, int size, int border)
    {
        using var image = Paint(FormattableString.Invariant(
            $"<div style=\"position:absolute;box-sizing:border-box;left:{place}px;top:10px;width:{size}px;height:{size}px;border-radius:50%;background:#000;border:{border}px solid #000\"></div>"));

        double dark = 0;
        int mixed = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int value = image.GetPixel(x, y).R;
                dark += 1 - (value / 255.0);
                mixed += value is > 0 and < 255 ? 1 : 0;
            }
        }

        double area = Math.PI * size * size / 4;
        Assert.InRange(dark, area * 0.985, area * 1.015);
        Assert.InRange(mixed, 2 * size, 5 * size);
    }

    /// <summary>
    /// The inner edge of a border has corners as well, each smaller by the widths of its two sides. So a border looks like
    /// a box in its colour with a smaller one on it.
    /// </summary>
    [Theory]
    [InlineData("10px", "30px", "margin:10px;border-radius:20px")]
    [InlineData("1px", "8px", "margin:1px;border-radius:7px")]
    [InlineData("12px", "8px", "margin:12px")]
    [InlineData("4px 10px 8px 20px", "30px", "margin:4px 10px 8px 20px;border-radius:10px 20px 20px 10px / 26px 26px 22px 22px")]
    [InlineData("5px", "50%", "margin:5px;border-radius:75px / 35px")]
    [InlineData("5px", "30px 0 10px", "margin:5px;border-radius:25px 0 5px 0")]
    public void A_Border_Is_Round_Inside_Too(string width, string radius, string inner) => AssertSame(
        $"<div style=\"width:160px;height:80px;display:flow-root;background:#26a;border-radius:{radius}\"><div style=\"box-sizing:border-box;height:0;{inner};{InnerHeight(inner)}background:#fff\"></div></div>",
        $"<div style=\"box-sizing:border-box;width:160px;height:80px;border:solid #26a;border-width:{width};border-radius:{radius}\"></div>",
        tolerance: 1);

    private static string InnerHeight(string inner)
    {
        double[] margins = [.. inner.Split(';')[0]["margin:".Length..].Split(' ').Select(part => double.Parse(part[..^2], CultureInfo.InvariantCulture))];
        return FormattableString.Invariant($"height:{80 - margins[0] - (margins.Length > 1 ? margins[2] : margins[0])}px;");
    }

    /// <summary>A double border is two lines, each as wide as a third of it, that run side by side around the corners.</summary>
    [Fact]
    public void Both_Lines_Of_A_Double_Border_Are_Round() => AssertSame(
        "<div style=\"box-sizing:border-box;width:160px;height:80px;border:3px solid #26a;border-radius:30px;padding:3px\">" +
        "<div style=\"box-sizing:border-box;height:68px;border:3px solid #26a;border-radius:24px\"></div></div>",
        "<div style=\"box-sizing:border-box;width:160px;height:80px;border:9px double #26a;border-radius:30px\"></div>");

    /// <summary>The lines are as wide as in browsers, which round a third of the border. The one inside starts where the gap ends.</summary>
    [Theory]
    [InlineData(3, "#.#.")]
    [InlineData(4, "#..#.")]
    [InlineData(5, "##.##.")]
    [InlineData(7, "##...##.")]
    [InlineData(8, "###..###.")]
    [InlineData(25, "########.........########.")]
    public void The_Lines_Of_A_Double_Border_Are_Those_Of_Browsers(int width, string expected)
    {
        foreach (string radius in new[] { "0", "30px" })
        {
            using var image = Paint($"<div style=\"box-sizing:border-box;width:160px;height:90px;border:{width}px double #000;border-radius:{radius}\"></div>");
            Assert.Equal(expected, string.Concat(Enumerable.Range(0, width + 1).Select(x => image.GetPixel(x, 45).R < 128 ? '#' : '.')));
        }
    }

    /// <summary>A groove is two borders, one in the other, and the inner one has smaller corners.</summary>
    [Fact]
    public void Both_Halves_Of_A_Groove_Have_Their_Corners()
    {
        using var container = TiledPaint.Lay("<div style=\"width:100px;height:40px;border:8px groove #26a;border-radius:20px 3px 20px 20px\"></div>", Width, Height);

        var halves = container.CreateDisplayList().Items.OfType<DrawBorderItem>().ToList();
        Assert.Equal([(20d, 3d, new RectangleF(0, 0, 116, 56)), (16d, 0d, new RectangleF(4, 4, 108, 48))], halves.Select(static half => (half.CornerNw, half.CornerNe, half.Bounds)));
    }

    /// <summary>The sides that have no border have no lines either.</summary>
    [Fact]
    public void A_Double_Border_On_One_Side_Stays_There()
    {
        using var image = Paint("<div style=\"position:absolute;box-sizing:border-box;left:20px;top:10px;width:160px;height:80px;border-top:9px double red;border-radius:16px 16px 0 0\"></div>");

        for (int y = 30; y < Height; y++)
            Assert.All(Enumerable.Range(0, Width), x => Assert.Equal(White, image.GetPixel(x, y)));
        Assert.Equal([Red, Red, Red, White, White, White, Red, Red, Red, White], Enumerable.Range(10, 10).Select(y => image.GetPixel(100, y)));
    }

    /// <summary>One too thin for that is a single line, and is not painted twice.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_Thin_Double_Border_Is_One_Line(int width) => AssertSame(
        $"<div style=\"width:100px;height:40px;border:{width}px solid rgba(200,0,0,.5);border-radius:12px\"></div>",
        $"<div style=\"width:100px;height:40px;border:{width}px double rgba(200,0,0,.5);border-radius:12px\"></div>");

    /// <summary>A border that is not in a clip of its shape, as in a list from elsewhere, goes by its own radii.</summary>
    [Fact]
    public void A_Border_Without_A_Clip_Is_Round_Too()
    {
        using var bitmap = new BBitmap(Width, Height);
        bitmap.Clear(White);
        using (var graphics = bitmap.OpenGraphics(new RectangleF(0, 0, Width, Height)))
        {
            RGraphicsRasterBackend.Instance.Render(
                new DisplayList
                {
                    Items =
                    [
                        new RoundBox(new RectangleF(0, 0, 100, 60), new SizeF(5, 50)).ToClip(),
                        new RestoreItem(),
                        new DrawBorderItem { Bounds = new RectangleF(0, 0, 100, 60), Widths = new BoxEdges(6, 6, 6, 6), TopColor = Red, RightColor = Red, BottomColor = Red, LeftColor = Red, CornerNw = 20, CornerSe = 99 },
                    ],
                },
                graphics);
        }

        using var expected = Paint("<div style=\"box-sizing:border-box;width:100px;height:60px;border:6px solid red;border-radius:20px 0 99px 0\"></div>");
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
                Assert.InRange(WindowPaint.Difference(expected.GetPixel(x, y), bitmap.GetPixel(x, y)), 0, 1);
        }
    }

    /// <summary>With a border on one side only, it gets thinner around the corners and ends where the next side would start.</summary>
    [Fact]
    public void A_Border_On_One_Side_Runs_Out_In_The_Corners()
    {
        using var image = Paint("<div style=\"box-sizing:border-box;width:100px;height:80px;border-bottom:8px solid red;border-radius:30px\"></div>");

        Assert.Equal(Red, image.GetPixel(50, 75));
        Assert.Equal(Red, image.GetPixel(12, 72));
        for (int y = 0; y < 50; y++)
        {
            for (int x = 0; x < 100; x++)
                Assert.Equal(White, image.GetPixel(x, y));
        }
    }

    /// <summary>
    /// Two sides of different colours meet in the line from the outer to the inner corner. The pixels on it have something
    /// of both and let nothing else through.
    /// </summary>
    [Fact]
    public void Two_Colours_Meet_In_The_Corner()
    {
        using var image = Paint("<div style=\"box-sizing:border-box;width:160px;height:90px;border:20px solid blue;border-left-color:red;border-radius:40px;background:#0f0\"></div>");

        Assert.Equal(Red, image.GetPixel(14, 20));
        Assert.Equal(Blue, image.GetPixel(20, 14));
        Assert.Equal(Blue, image.GetPixel(159 - 14, 20));
        for (int i = 14; i < 24; i++)
        {
            var pixel = image.GetPixel(i, i);
            Assert.InRange(pixel.R, 100, 155);
            Assert.InRange(pixel.B, 100, 155);
            Assert.Equal(0, pixel.G);
        }
    }

    /// <summary>The two lines of a double side end where the next side begins, as the whole border does.</summary>
    [Fact]
    public void A_Double_Side_Meets_The_Next_One_In_The_Corner()
    {
        using var image = Paint("<div style=\"box-sizing:border-box;width:160px;height:90px;border:10px solid blue;border-left:30px double red;border-radius:60px\"></div>");

        for (int y = 0; y < 90; y++)
        {
            for (int x = 0; x < 80; x++)
            {
                // Of the ring, what is less deep in the left side is red or white, and the rest is blue.
                float left = (x + 0.5f) / 30f, top = Math.Min(y + 0.5f, 89.5f - y) / 10f;
                var pixel = image.GetPixel(x, y);
                if (top < left - 0.15f)
                    Assert.Equal(pixel.R, pixel.G);
                else if (left < top - 0.15f)
                    Assert.Equal(pixel.G, pixel.B);
            }
        }

        Assert.Equal(Red, image.GetPixel(4, 45));
        Assert.Equal(White, image.GetPixel(15, 45));
        Assert.Equal(Red, image.GetPixel(25, 45));
    }

    /// <summary>A background that is clipped to the padding or the content box has the corners of that one.</summary>
    [Theory]
    [InlineData("padding-box", "margin:8px 10px;width:140px;height:64px;border-radius:20px / 22px")]
    [InlineData("content-box", "margin:12px 25px;width:110px;height:56px;border-radius:5px / 18px")]
    [InlineData("border-box", "width:160px;height:80px;border-radius:30px")]
    public void A_Background_Has_The_Corners_Of_Its_Box(string clip, string same) => AssertSame(
        $"<div style=\"display:flow-root\"><div style=\"background:red;{same}\"></div></div>",
        $"<div style=\"display:flow-root\"><div style=\"box-sizing:border-box;width:160px;height:80px;border:solid transparent;border-width:8px 10px;padding:4px 15px;border-radius:30px;background:red {clip}\"></div></div>");

    /// <summary>Like browsers, a box with round corners that starts in the middle of a pixel starts with the next one, and ends so.</summary>
    [Theory]
    [InlineData("background:#000")]
    [InlineData("border:3px solid #000")]
    public void Half_A_Pixel_Is_Rounded_Up(string style)
    {
        using var image = Paint($"<div style=\"position:absolute;box-sizing:border-box;left:20.5px;top:10.5px;width:40px;height:30px;border-radius:5px;{style}\"></div>");

        Assert.Equal([White, BColor.Black, BColor.Black, White], new[] { 20, 21, 60, 61 }.Select(x => image.GetPixel(x, 25)));
        Assert.Equal([White, BColor.Black, BColor.Black, White], new[] { 10, 11, 40, 41 }.Select(y => image.GetPixel(40, y)));
    }

    /// <summary>Where a round edge covers a part of a pixel only, an opaque border still hides the background under it.</summary>
    [Theory]
    [InlineData("background:#ff0")]
    [InlineData("background:linear-gradient(#ff0,#ff0)")]
    public void The_Background_Does_Not_Shine_Through_The_Border(string background)
    {
        const string Box = "box-sizing:border-box;margin:5px;width:150px;height:80px;border:6px solid #26a;border-radius:30px";
        using var actual = Paint($"<div style=\"{Box};{background}\"></div>");
        using var expected = Paint($"<div style=\"{Box};background:#26a\"></div>");

        for (int x = 5; x < 155; x++)
        {
            int edge = Enumerable.Range(0, Height).First(y => expected.GetPixel(x, y) != White);
            for (int y = 0; y < edge + 3; y++)
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
        }

        Assert.Equal(new BColor(255, 255, 0), actual.GetPixel(80, 45));
    }

    /// <summary>A side that is hidden takes nothing from the background, which goes on to the edge of the box.</summary>
    [Fact]
    public void The_Background_Reaches_The_Edge_At_A_Hidden_Side()
    {
        using var image = Paint("<div style=\"width:100px;height:60px;border:8px solid blue;border-left-style:hidden;border-radius:12px;background:red\"></div>");

        Assert.Equal(Red, image.GetPixel(0, 38));
        Assert.Equal(Blue, image.GetPixel(50, 2));
    }

    /// <summary>
    /// A shadow without blur and offset is a ring, like the border of a larger box. It shows through no box that is not
    /// there, and leaves no gap at the corners.
    /// </summary>
    [Theory]
    [InlineData("0 0 0 5px red", "margin:15px;border:5px solid red;border-radius:17px")]
    [InlineData("inset 0 0 0 5px red", "margin:20px;box-sizing:border-box;border:5px solid red;border-radius:12px")]
    [InlineData("0 0 0 5px rgba(255,0,0,.5)", "margin:15px;border:5px solid rgba(255,0,0,.5);border-radius:17px")]
    public void An_Even_Shadow_Is_A_Ring(string shadow, string ring) => AssertSame(
        $"<div style=\"display:flow-root\"><div style=\"width:100px;height:40px;{ring}\"></div></div>",
        $"<div style=\"display:flow-root\"><div style=\"margin:20px;width:100px;height:40px;border-radius:12px;box-shadow:{shadow}\"></div></div>");

    /// <summary>One that is not to be seen yet leaves no line around the box.</summary>
    [Theory]
    [InlineData("0 0 0 0 red")]
    [InlineData("0 0 0 -3px red")]
    [InlineData("inset 0 0 0 0 red")]
    [InlineData("inset 0 0 #000")]
    public void A_Shadow_That_Has_Not_Grown_Yet_Does_Not_Show(string shadow)
    {
        foreach (string background in new[] { "rgba(0,0,255,.2)", "#fc0" })
        {
            using var container = TiledPaint.Lay($"<div style=\"margin:20px;width:100px;height:40px;border-radius:14px;background:{background};box-shadow:{shadow}\"></div>", Width, Height);
            Assert.Single(container.CreateDisplayList().Items, static item => item is FillRectItem or DrawBorderItem);
        }
    }

    /// <summary>
    /// The shadow around a box that shows what is under it ends at the round edge of the box. On a white page it looks like
    /// that of a white box, which is painted under the box as well. Only the pixels that the edge runs through may show a
    /// little more of one that is painted in several layers.
    /// </summary>
    [Theory]
    [InlineData("6px 4px 0 #26a", "14px")]
    [InlineData("0 0 0 6px #26a", "14px")]
    [InlineData("0 3px 10px #26a", "14px")]
    [InlineData("0 0 8px 4px rgba(200,0,0,.6),-9px 0 0 #fc0", "14px")]
    [InlineData("0 3px 10px #26a", "14px 14px 0 0")]
    [InlineData("0 30px 5px -12px #26a", "14px")]
    [InlineData("3px 3px 6px #26a", "50px / 20px")]
    public void A_Shadow_Ends_At_The_Round_Edge(string shadow, string radius)
    {
        var corner = radius.StartsWith("50px") ? new SizeF(50, 20) : new SizeF(14, 14);
        var below = radius.EndsWith("0") ? default : corner;
        var box = new RoundBox(new RectangleF(25, 25, 100, 40), corner, corner, below, below);

        AssertSame(
            $"<div style=\"display:flow-root\"><div style=\"margin:25px;width:100px;height:40px;border-radius:{radius};box-shadow:{shadow};background:#fff\"></div></div>",
            $"<div style=\"display:flow-root\"><div style=\"margin:25px;width:100px;height:40px;border-radius:{radius};box-shadow:{shadow}\"></div></div>",
            tolerance: 1,
            isLeftOut: (x, y) => box.CoverageAt(x + 0.5f, y + 0.5f) is > 0f and < 1f);
    }

    /// <summary>Between the round edge of a box and the shadow around it nothing is left out.</summary>
    [Theory]
    [InlineData("0 0 10px 4px #26a", "")]
    [InlineData("0 0 10px 4px #26a", "background:#fff")]
    [InlineData("0 0 0 9px #26a", "")]
    [InlineData("0 0 0 9px #26a,0 0 9px #c33", "background:rgba(255,255,255,.5)")]
    public void A_Shadow_Fills_The_Corners(string shadow, string background)
    {
        using var image = Paint($"<div style=\"display:flow-root\"><div style=\"margin:25px;width:100px;height:40px;border-radius:14px;box-shadow:{shadow};{background}\"></div></div>");

        foreach (var (x, y) in new[] { (26, 26), (123, 26), (123, 63), (26, 63) })
            Assert.InRange(image.GetPixel(x, y).R, 0, 170);
    }

    /// <summary>The shadow of a circle has no corners: at the same distance from its middle it has the same strength.</summary>
    [Theory]
    [InlineData("0 0 14px #000", 45)]
    [InlineData("inset 0 0 14px #000", 35)]
    [InlineData("inset 0 0 14px #000", 30)]
    public void The_Shadow_Of_A_Circle_Is_Round(string shadow, int distance)
    {
        using var image = Paint($"<div style=\"position:absolute;left:10px;top:10px;width:80px;height:80px;border-radius:50%;box-shadow:{shadow}\"></div>");

        int across = image.GetPixel(50 + distance, 50).R, diagonal = image.GetPixel(50 + (int)(distance * 0.7071f), 50 + (int)(distance * 0.7071f)).R;
        Assert.InRange(across, 20, 240);
        Assert.InRange(diagonal, across - 25, across + 25);
    }

    /// <summary>An inset shadow falls on the padding box, so it starts where the border ends (CSS Backgrounds 3 §7.1).</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("16px")]
    public void An_Inset_Shadow_Starts_Inside_The_Border(string radius)
    {
        using var image = Paint($"<div style=\"width:100px;height:60px;border:8px solid rgba(0,0,255,.5);border-radius:{radius};box-shadow:inset 0 0 0 4px red\"></div>");

        Assert.Equal(new BColor(127, 127, 255), image.GetPixel(50, 4));
        Assert.Equal(Red, image.GetPixel(50, 9));
        Assert.Equal(Red, image.GetPixel(50, 11));
        Assert.Equal(White, image.GetPixel(50, 12));
        Assert.Equal(Red, image.GetPixel(9, 38));
    }

    /// <summary>What of an inline box is on one line casts no shadow over the break, where the box goes on.</summary>
    [Theory]
    [InlineData("border-radius:8px;box-shadow:0 0 0 6px red")]
    [InlineData("border-radius:8px;background:#fff;box-shadow:0 0 0 6px red")]
    [InlineData("border-radius:8px;box-shadow:0 0 6px 4px red")]
    [InlineData("box-shadow:0 0 0 6px red")]
    public void A_Shadow_Is_Open_At_A_Break(string style)
    {
        string text = $"<div style=\"padding:20px 40px;width:90px;font:18px/40px sans-serif;color:transparent\"><span style=\"{style}\">words words</span></div>";
        var parts = PartsOfSpan(text);
        using var image = Paint(text);

        Assert.Equal(2, parts.Count);
        AssertReddish(true, parts[0], fromLeft: true);
        AssertReddish(false, parts[0], fromLeft: false);
        AssertReddish(false, parts[1], fromLeft: true);
        AssertReddish(true, parts[1], fromLeft: false);

        void AssertReddish(bool expected, RectangleF part, bool fromLeft)
        {
            var pixel = image.GetPixel((int)(fromLeft ? part.Left - 3 : part.Right + 3), (int)(part.Top + (part.Height / 2)));
            Assert.True(expected == (pixel.G < 200), $"There is {pixel} {(fromLeft ? "left" : "right")} of {part}.");
        }
    }

    /// <summary>An outline has the corners of the box, rounder by as much as it is away from it.</summary>
    [Theory]
    [InlineData("outline:4px solid red", "margin:16px;border-radius:14px")]
    [InlineData("outline:4px solid red;outline-offset:6px", "margin:10px;border-radius:20px")]
    [InlineData("outline:4px solid red;outline-offset:-4px", "margin:20px;box-sizing:border-box;border-radius:10px")]
    [InlineData("border-radius:10px 0 0 1px;outline:4px solid red", "margin:16px;border-radius:14px 0 0 5px")]
    public void An_Outline_Is_Round(string outline, string ring) => AssertSame(
        $"<div style=\"display:flow-root\"><div style=\"width:{(outline.Contains("6px") ? 112 : 100)}px;height:{(outline.Contains("6px") ? 52 : 40)}px;border:4px solid red;{ring}\"></div></div>",
        $"<div style=\"display:flow-root\"><div style=\"margin:20px;width:100px;height:40px;border-radius:10px;{outline}\"></div></div>");

    /// <summary>The dashes of a round border do not stop at the corners.</summary>
    [Theory]
    [InlineData("dashed")]
    [InlineData("dotted")]
    public void Dashes_Go_Around_The_Corners(string style)
    {
        using var image = Paint($"<div style=\"box-sizing:border-box;width:180px;height:90px;border:4px {style} red;border-radius:45px\"></div>");

        int changes = 0;
        bool wasRed = false;
        for (float angle = 90; angle <= 270; angle += 0.5f)
        {
            var (sin, cos) = MathF.SinCos(angle * MathF.PI / 180);
            bool isRed = image.GetPixel((int)(45 + (43 * cos)), (int)(45 - (43 * sin))).G < 128;
            changes += isRed != wasRed ? 1 : 0;
            wasRed = isRed;
        }

        // A half circle of 135 pixels, with one every 12 or every 8.
        Assert.InRange(changes / 2, style == "dashed" ? 10 : 15, style == "dashed" ? 13 : 19);
        Assert.Equal(White, image.GetPixel(45, 45));
    }

    /// <summary>How long the dashes of a side are depends on its own width.</summary>
    [Fact]
    public void Each_Side_Has_The_Dashes_Of_Its_Width()
    {
        using var image = Paint("<div style=\"position:absolute;box-sizing:border-box;left:0;top:0;width:180px;height:100px;border:2px dashed red;border-left:8px dashed red;border-right:8px solid blue;border-radius:12px\"></div>");
        var middle = new RoundBox(new RectangleF(4, 1, 172, 98), new SizeF(8, 11), new SizeF(8, 11), new SizeF(8, 11), new SizeF(8, 11));
        var (thick, thin) = (new DashedOutline(middle, 8, isDotted: false), new DashedOutline(middle, 2, isDotted: false));

        for (int i = 15; i < 85; i++)
        {
            Assert.InRange(image.GetPixel(4, i).G - (255 * (1 - thick.CoverageAt(4.5f, i + 0.5f))), -2, 2);
            Assert.InRange(image.GetPixel(i, 0).G - (255 * (1 - thin.CoverageAt(i + 0.5f, 0.5f))), -2, 2);
            Assert.Equal(Blue, image.GetPixel(176, i));
        }
    }

    /// <summary>Mirrored, a box with corners and sides that all differ is the mirror image.</summary>
    [Theory]
    [InlineData("-1,1")]
    [InlineData("1,-1")]
    [InlineData("-1,-1")]
    public void A_Mirrored_Box_Is_Mirrored(string scale)
    {
        const string Box = "position:absolute;box-sizing:border-box;left:0;top:0;width:200px;height:100px;border:4px solid #26a;border-left:12px solid #c33;border-top-width:8px;" +
            "border-radius:20px 4px 0 35px / 40px 4px 0 25px;background:#fc0;box-shadow:inset 5px 9px 0 #3a3";
        using var plain = Paint($"<div style=\"{Box}\"></div>");
        using var mirrored = Paint($"<div style=\"{Box};transform:scale({scale})\"></div>");

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                var expected = plain.GetPixel(scale.StartsWith('-') ? Width - 1 - x : x, scale.EndsWith("-1") ? Height - 1 - y : y);
                Assert.True(WindowPaint.Difference(expected, mirrored.GetPixel(x, y)) <= 1, $"({x}, {y}) is {mirrored.GetPixel(x, y)} instead of {expected}.");
            }
        }
    }

    /// <summary>Made smaller, a thin border still has all its sides.</summary>
    [Fact]
    public void A_Border_Does_Not_Vanish_On_A_Small_Scale()
    {
        using var image = Paint("<div style=\"position:absolute;box-sizing:border-box;left:0;top:0;width:200px;height:100px;border:1px solid #000;border-radius:20px;transform:scale(.4)\"></div>");

        foreach (var (x, y) in new[] { (60, 50), (139, 50), (100, 30), (100, 69) })
            Assert.Equal(BColor.Black, image.GetPixel(x, y));
    }

    /// <summary>The border of a fieldset is round, and leaves room for the legend.</summary>
    [Fact]
    public void A_Fieldset_Keeps_The_Gap_For_Its_Legend()
    {
        using var image = Paint("<fieldset style=\"margin:0;border:4px solid red;border-radius:20px;padding:20px;height:20px\"><legend style=\"margin-left:20px;width:60px;height:4px;padding:0\"></legend></fieldset>");

        Assert.Equal(White, image.GetPixel(1, 1));
        Assert.Equal(Red, image.GetPixel(25, 2));
        Assert.Equal(White, image.GetPixel(60, 2));
        Assert.Equal(Red, image.GetPixel(130, 2));
    }

    [Fact]
    public void Tiles_Do_Not_Show()
    {
        TiledPaint.AssertSeamless(
            string.Concat(Styles.Select(row => $"<p style=\"margin:0;padding:9px;font:16px/22px sans-serif\"><span style=\"{row.Data}\">Words that go on for more than one line</span> <span style=\"display:inline-block;outline:3px dashed #3a3;{row.Data}\">Box</span></p>")),
            300, 1000);
    }

    /// <summary>Where the parts of the one inline element on a page lie.</summary>
    private static List<RectangleF> PartsOfSpan(string body)
    {
        using var container = TiledPaint.Lay(body, Width, Height);
        container.CreateDisplayList();
        return [.. All(container.LatestFragmentTree!).Single(static box => box.Style.TagName == "span").InlineRects!];

        static IEnumerable<Fragment> All(Fragment box) => box.Children.SelectMany(All).Prepend(box);
    }

    private static string Block(RectangleF place, string style) => FormattableString.Invariant(
        $"<div style=\"{style};position:absolute;box-sizing:border-box;padding:0;font-size:20px;left:{place.X:R}px;top:{place.Y:R}px;width:{place.Width:R}px;height:{place.Height:R}px\"></div>");

    internal static BBitmap Paint(string body)
    {
        using var container = TiledPaint.Lay(body, Width, Height);
        return TiledPaint.Of(container, Width, Height, tiles: 1).Image;
    }

    internal static void AssertSame(string expectedBody, string actualBody, int tolerance = 0, Func<int, int, bool>? isLeftOut = null)
    {
        using var expected = Paint(expectedBody);
        using var actual = Paint(actualBody);

        var colours = new HashSet<BColor>();
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                BColor one = expected.GetPixel(x, y), other = actual.GetPixel(x, y);
                colours.Add(one);
                if (WindowPaint.Difference(one, other) > tolerance && isLeftOut?.Invoke(x, y) != true)
                    Assert.Fail($"({x}, {y}) is {other} instead of {one}.\n{expectedBody}\n{actualBody}");
            }
        }

        Assert.True(colours.Count > 1, "The page is one colour, so nothing was compared.");
    }
}
