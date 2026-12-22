using System.Drawing;
using System.Globalization;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>The border of a box with round corners (<c>border-radius</c>) is round inside as well as outside, and smooth.</summary>
/// <remarks>Its inner edge was square, with gaps in the corners.</remarks>
public sealed class RoundCornerTests
{
    private const int Width = 200, Height = 100;

    private static readonly BColor Red = new(255, 0, 0), Blue = new(0, 0, 255), White = BColor.White;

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

    /// <summary>One too thin for that is a single line, and is not painted twice.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_Thin_Double_Border_Is_One_Line(int width) => AssertSame(
        $"<div style=\"width:100px;height:40px;border:{width}px solid rgba(200,0,0,.5);border-radius:12px\"></div>",
        $"<div style=\"width:100px;height:40px;border:{width}px double rgba(200,0,0,.5);border-radius:12px\"></div>");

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

    private static string Block(RectangleF place, string style) => FormattableString.Invariant(
        $"<div style=\"{style};position:absolute;box-sizing:border-box;padding:0;font-size:20px;left:{place.X:R}px;top:{place.Y:R}px;width:{place.Width:R}px;height:{place.Height:R}px\"></div>");

    private static BBitmap Paint(string body)
    {
        using var container = TiledPaint.Lay(body, Width, Height);
        return TiledPaint.Of(container, Width, Height, tiles: 1).Image;
    }

    private static void AssertSame(string expectedBody, string actualBody, int tolerance = 0)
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
                if (WindowPaint.Difference(one, other) > tolerance)
                    Assert.Fail($"({x}, {y}) is {other} instead of {one}.\n{expectedBody}\n{actualBody}");
            }
        }

        Assert.True(colours.Count > 1, "The page is one colour, so nothing was compared.");
    }
}
