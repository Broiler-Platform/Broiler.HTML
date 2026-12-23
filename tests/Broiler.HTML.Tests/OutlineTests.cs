using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.Windows;
using Broiler.HTML.Image;
using Broiler.Layout.IR;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// Where outlines lie, what they go around, and what they cover (CSS UI 4 §3). CSS leaves much of that open. What these pages
/// show is what Chromium shows.
/// </summary>
/// <remarks>Only blocks had an outline. Links, pictures, text and all else that stands on a line had none.</remarks>
public sealed class OutlineTests
{
    private const string Outline = "outline:4px solid #393", ThinOutline = "outline:2px solid #393", Nothing = "0 0 0 0 #fff";

    /// <summary>A line or more, away from the edge of the page. Without letters, so that nothing but the boxes takes up room.</summary>
    private static string Lines(string content) => $"<div style=\"padding:20px;font-size:0\">{content}</div>";

    private static string Span(string style, string content) => $"<span style=\"{style}\">{content}</span>";

    private static string Link(string style, string content) => $"<a href=\"x\" style=\"{style}\">{content}</a>";

    [Theory]
    [InlineData(Outline, "16 16 68 38 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:thick solid #393", "15 15 70 40 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:solid #393", "17 17 66 36 #393, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:3px", "13 13 74 44 #393, 17 17 66 36 #fff, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:-4px", "20 20 60 30 #393, 24 24 52 22 #ddd")]
    // A part of a pixel does not count, but there is at least one.
    [InlineData("outline:2.9px solid #393", "18 18 64 34 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:.4px solid #393", "19 19 62 32 #393, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:2.9px", "14 14 72 42 #393, 18 18 64 34 #fff, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:.4px", "15 15 70 40 #393, 19 19 62 32 #fff, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:-9.7px", "20 20 60 30 #ddd, 25 25 50 20 #393, 29 29 42 12 #ddd")]
    // Further in than there is room, it goes around a line or a point in the middle.
    [InlineData(Outline + ";outline-offset:-20px", "20 20 60 30 #ddd, 36 31 28 8 #393")]
    [InlineData(Outline + ";outline-offset:-99px", "20 20 60 30 #ddd, 46 31 8 8 #393")]
    [InlineData(Outline + ";outline-offset:-99px;width:61px;height:31px", "20 20 61 31 #ddd, 46 31 9 9 #393, 50 35 1 1 #ddd")]
    [InlineData(Outline + ";width:0;height:0", "16 16 8 8 #393")]
    [InlineData(Outline + ";outline-offset:3px;width:0;height:0", "13 13 14 14 #393, 17 17 6 6 #fff")]
    // Around a box without an area only if it reaches out of that, and an automatic one never.
    [InlineData(Outline + ";outline-offset:-3px;height:0", "19 16 62 8 #393")]
    [InlineData(Outline + ";outline-offset:-4px;height:0", Nothing)]
    [InlineData(Outline + ";outline-offset:-4px;width:0", Nothing)]
    [InlineData("outline:auto #393;height:0", Nothing)]
    [InlineData("outline:auto #393;outline-offset:5px;width:0", Nothing)]
    // Two lines, if there is room for a gap.
    [InlineData("outline:6px double #393", "14 14 72 42 #393, 16 16 68 38 #fff, 18 18 64 34 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:5px double #393", "15 15 70 40 #393, 17 17 66 36 #fff, 18 18 64 34 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:4px double #393", "16 16 68 38 #393, 17 17 66 36 #fff, 19 19 62 32 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:2px double #393", "18 18 64 34 #393, 20 20 60 30 #ddd")]
    // On whole pixels, so that all sides are as wide.
    [InlineData(Outline + ";margin:20.4px 0 0 20.4px", "16 16 68 38 #393, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";margin:19.6px 0 0 19.6px;width:60.6px;height:30.6px", "16 16 68 38 #393, 20 20 60 30 #ddd")]
    // None.
    [InlineData("outline:4px none #393", "20 20 60 30 #ddd")]
    [InlineData("outline:4px hidden #393", "20 20 60 30 #ddd")]
    [InlineData("outline:4px solid transparent", "20 20 60 30 #ddd")]
    [InlineData("outline:0 solid #393", "20 20 60 30 #ddd")]
    [InlineData(Outline + ";visibility:hidden", Nothing)]
    public void It_Lies_Outside_The_Box(string style, string boxes) =>
        AssertShows(Box("60x30", "#ddd", "margin:20px 0 0 20px;" + style), boxes);

    public static MatrixTheoryData<string, int> Borders => new(["dotted", "dashed", "solid", "double", "groove", "ridge", "inset", "outset"], [1, 2, 3, 5, 6]);

    /// <summary>In any style it looks like a border around the box.</summary>
    [Theory]
    [MemberData(nameof(Borders))]
    public void It_Looks_Like_A_Border(string style, int width) =>
        AssertAlike(
            Box("108x58", "none", $"margin:{16 - width}px;border:{width}px {style} #36c"),
            Box("100x50", "none", $"margin:20px;outline:{width}px {style} #36c;outline-offset:4px"));

    /// <summary>Its round corners get rounder by as much as it is away from the box, and square ones stay square.</summary>
    [Theory]
    [InlineData(20, 6, 0, 26)]
    [InlineData(4, 3, 10, 17)]
    [InlineData(1, 4, 4, 9)]
    [InlineData(20, 6, -4, 22)]
    [InlineData(3, 2, -9, 0)]
    [InlineData(0, 3, 10, 0)]
    public void Its_Corners_Are_Rounder_Than_The_Box(int radius, int width, int offset, int expected) =>
        AssertAlike(
            Box($"{100 + (2 * offset)}x{50 + (2 * offset)}", "none", $"margin:{30 - offset - width}px;border:{width}px solid #36c;border-radius:{expected}px"),
            Box("100x50", "none", $"margin:30px;outline:{width}px solid #36c;outline-offset:{offset}px;border-radius:{radius}px"));

    /// <summary>
    /// The ring around what has the focus: two pixels wide, over the edge of the box, with round corners, and with a white line
    /// around it that shows on a dark page. The width does not matter.
    /// </summary>
    [Theory]
    [InlineData("outline:auto #36c", 0)]
    [InlineData("outline:9px auto #36c", 0)]
    [InlineData("outline:auto #36c;outline-offset:5px", 5)]
    [InlineData("outline:auto #36c;outline-offset:-4px", -4)]
    public void An_Automatic_One_Is_A_Round_Ring(string style, int offset)
    {
        using var image = TestContent.Paint(Box("200x120", "#246", "", Box("80x60", "#ddd", $"position:absolute;left:20px;top:20px;{style}")), Width, Height);
        BColor page = new(0x22, 0x44, 0x66), blue = new(0x33, 0x66, 0xcc), box = new(0xdd, 0xdd, 0xdd);
        BColor outside = offset < 0 ? box : page, inside = offset > 0 ? page : box;

        int left = 20 - offset;
        Assert.Equal([outside, BColor.White, blue, blue, inside], Enumerable.Range(left - 3, 5).Select(x => image.GetPixel(x, 50)));
        Assert.Equal([inside, blue, blue, BColor.White, outside], Enumerable.Range(99 + offset - 1, 5).Select(x => image.GetPixel(x, 50)));
        Assert.Equal(outside, image.GetPixel(left - 2, left - 2));
        Assert.InRange(WindowPaint.Difference(blue, image.GetPixel(left, left)), 0, 9);
    }

    /// <summary>What stands on a line has an outline as well, and a box that goes over several lines one around all of them.</summary>
    public static TheoryData<string, string> OnLines => new()
    {
        { Lines(Letter("40x20", "#ddd", Outline)), "16 16 48 28 #393, 20 20 40 20 #ddd" },
        { Lines(Link(Outline, Letter("40x20", "#ddd"))), "16 16 48 28 #393, 20 20 40 20 #ddd" },
        { Lines(Span(Outline, Letter("40x20", "#ddd") + Letter("30x20", "#9cf"))), "16 16 78 28 #393, 20 20 40 20 #ddd, 60 20 30 20 #9cf" },
        { Lines(Span(Outline, Span("", Letter("40x20", "#ddd")))), "16 16 48 28 #393, 20 20 40 20 #ddd" },
        { Lines(Span(Outline, Letter("30x10", "#ddd") + Letter("20x30", "#ddd"))), "16 16 38 18 #393, 46 16 28 38 #393, 20 20 30 10 #ddd, 50 20 20 30 #ddd" },

        { Lines(Span(ThinOutline, Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd"))), "18 18 44 24 #393, 18 38 74 24 #393, 20 20 40 20 #ddd, 20 40 70 20 #ddd" },
        { Lines(Span(ThinOutline, Letter("70x20", "#ddd") + "<br>" + Letter("40x20", "#ddd") + "<br>" + Letter("60x20", "#ddd"))), "18 18 74 24 #393, 18 38 44 24 #393, 18 58 64 24 #393, 20 20 70 20 #ddd, 20 40 40 20 #ddd, 20 60 60 20 #ddd" },
        { Lines(Span(ThinOutline + ";outline-offset:3px", Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd"))), "15 15 50 30 #393, 15 35 80 30 #393, 17 17 46 26 #fff, 17 37 76 26 #fff, 20 20 40 20 #ddd, 20 40 70 20 #ddd" },
        { Lines(Span("outline:6px double #393", Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd"))), "14 14 52 32 #393, 14 34 82 32 #393, 16 16 48 28 #fff, 16 36 78 28 #fff, 18 18 44 24 #393, 18 38 74 24 #393, 20 20 40 20 #ddd, 20 40 70 20 #ddd" },
        { Lines(Span("outline:2px solid rgba(255,0,0,.5)", Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd"))), "18 18 44 20 #ff7f7f, 18 38 74 24 #ff7f7f, 20 20 40 20 #ddd, 20 40 70 20 #ddd" },

        // Not around what lies elsewhere.
        { Lines(Span(ThinOutline, Letter("40x20", "#ddd") + Letter("30x20", "#9cf", "position:absolute;left:100px;top:60px"))), "18 18 44 24 #393, 20 20 40 20 #ddd, 100 60 30 20 #9cf" },

        // Broken by a line break in a box in it, or by a block, which has none.
        { Lines(Span(ThinOutline, Letter("20x20", "#ddd") + Span("", Letter("20x20", "#ddd") + "<br>" + Letter("30x20", "#ddd")) + Letter("40x20", "#ddd"))), "18 18 44 24 #393, 18 38 74 24 #393, 20 20 40 20 #ddd, 20 40 70 20 #ddd" },
        { Lines(Span(ThinOutline, Span("", Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd")))), "18 18 44 24 #393, 18 38 74 24 #393, 20 20 40 20 #ddd, 20 40 70 20 #ddd" },
        { Lines(Span(ThinOutline, Letter("20x20", "#ddd") + Box("80x20", "#9cf") + Letter("40x20", "#ddd"))), "20 40 80 20 #9cf, 18 18 24 24 #393, 18 58 44 24 #393, 20 20 20 20 #ddd, 20 60 40 20 #ddd" },
        { Lines("<div style=\"display:inline-block;vertical-align:top;width:90px\">" + Box("80x10", "#9cf") + Span(ThinOutline, Box("70x10", "#fc0") + Letter("40x10", "#ddd")) + "</div>"), "20 20 80 10 #9cf, 20 30 70 10 #fc0, 18 38 44 14 #393, 20 40 40 10 #ddd" },
        { Lines(Span(ThinOutline, Box("80x20", "#9cf"))), "20 20 80 20 #9cf" },
        // Nor on a line that has nothing in it.
        { Lines(Letter("40x20", "#9cf") + Span(ThinOutline, "<br>" + Letter("40x20", "#ddd"))), "20 20 40 20 #9cf, 18 38 44 24 #393, 20 40 40 20 #ddd" },
        { Lines(Span(ThinOutline, Box("80x20", "#9cf") + Letter("40x20", "#ddd"))), "20 20 80 20 #9cf, 18 38 44 24 #393, 20 40 40 20 #ddd" },
        { Lines(Link(ThinOutline, Box("80x20", "#9cf")) + Letter("30x20", "#ddd")), "20 20 80 20 #9cf, 20 40 30 20 #ddd" },
    };

    [Theory]
    [MemberData(nameof(OnLines))]
    public void It_Goes_Around_What_Stands_On_Lines(string page, string boxes) => AssertShows(page, boxes);

    /// <summary>
    /// Around text it is as high as the letters of the box and its padding, whatever stands beside them, and not as high as
    /// larger ones in it. Lines that are apart have each their own.
    /// </summary>
    [Theory]
    [InlineData("<span>words</span>", "words")]
    [InlineData("<span style=\"padding:4px;border:1px solid #ddd\">words <b style=\"font-size:32px\">more</b></span>", "words", 5)]
    [InlineData("<span>words <b style=\"font-size:32px\">more</b></span>", "words")]
    [InlineData("<span><b>words</b></span>", "words")]
    [InlineData("<span style=\"line-height:40px\">words<br>lines</span>", "words lines")]
    [InlineData("before <span>words</span> after", "words")]
    public void Around_Text_It_Is_As_High_As_Its_Letters(string body, string lines, int room = 0)
    {
        using var container = TiledPaint.Lay(
            "<div style=\"padding:20px;font:16px/20px sans-serif\">" + body.Replace("<span", "<span class=\"it\"") + "</div><style>.it{outline:3px solid #393}</style>", Width, Height);
        var items = container.CreateDisplayList().Items;

        var frames = items.OfType<DrawBorderItem>().Where(static item => item.Widths.Top == 3).Select(static item => (item.Bounds.Top, item.Bounds.Bottom)).ToList();
        var words = lines.Split(' ').Select(line => items.OfType<DrawTextItem>().Single(item => item.Text == line).Bounds);
        Assert.Equal(words.Select(word => (MathF.Floor(word.Top - room + 0.5f) - 3, MathF.Floor(word.Bottom + room + 0.5f) + 3)), frames);
    }

    /// <summary>Beside a tall picture, too.</summary>
    [Fact]
    public void Beside_A_Picture_It_Is_As_High_As_The_Letters_Of_The_Text()
    {
        using var container = TiledPaint.Lay(
            "<div style=\"padding:20px;font:16px/20px sans-serif;color:transparent\"><span style=\"outline:3px solid #393\"><b>words</b>"
            + "<i style=\"display:inline-block;width:10px;height:50px\"></i></span></div>", Width, Height);
        var words = container.CreateDisplayList().Items.OfType<DrawTextItem>().Single().Bounds;
        using var paint = TiledPaint.Of(container, Width, Height, tiles: 1);

        int[] rows = [.. Enumerable.Range(0, Height).Where(y => paint.Image.GetPixel((int)words.Left + 9, y) != BColor.White)];
        Assert.Equal((MathF.Floor(words.Top + 0.5f) - 3, MathF.Floor(words.Bottom + 0.5f) + 2), (rows[0], rows[^1]));
    }

    /// <summary>
    /// Where the outline of several lines turns it is round on the outside and on the inside. The corner where the first line meets
    /// the longer second one has the radius of the box.
    /// </summary>
    [Theory]
    [InlineData("border-radius:8px", 8)]
    [InlineData("border-radius:8px;outline-offset:3px", 11)]
    [InlineData("border-radius:3px;outline-offset:6px", 9)]
    [InlineData("border-radius:8px", 8, "one<br>three four<div></div>")]
    [InlineData("", 0)]
    public void Joined_Lines_Have_Round_Corners(string style, int radius, string content = "one<br>three four")
    {
        using var image = TestContent.Paint(
            $"<div style=\"padding:20px;font:40px/40px sans-serif;color:transparent\"><span style=\"outline:4px solid #393;{style}\">{content}</span></div>", 300, Height);
        int[] ends = [.. Enumerable.Range(0, Height).Select(y => Enumerable.Range(0, 300).LastOrDefault(x => image.GetPixel(x, y).R < 128))];
        int middle = ends[40], step = Array.FindIndex(ends, end => end > middle + 50);

        // How far the line has moved out in the rows above the second line
        for (int row = 1; row <= 12; row++)
        {
            float height = Math.Max(0f, radius - row + 0.5f), moved = radius - MathF.Sqrt((radius * radius) - (height * height));
            Assert.InRange(ends[step - row] - middle, moved - 1.5f, moved + 1f);
        }

        int top = Array.FindIndex(ends, static end => end > 0);
        Assert.InRange(middle - ends[top], radius == 0 ? 0 : radius / 2, radius == 0 ? 0 : radius + 4);
    }

    /// <summary>From right to left it is the mirror image: the first line has the corners on the right, and the last one the others.</summary>
    [Theory]
    [InlineData("border-radius:8px")]
    [InlineData("border-radius:8px;outline-offset:3px")]
    public void Joined_Lines_Are_Mirrored_From_Right_To_Left(string style)
    {
        string page = $"<div style=\"padding:20px;font-size:0\">{Span("outline:4px solid #393;" + style, Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd"))}</div>";
        using var image = TestContent.Paint(page, Width, Height);
        using var mirrored = TestContent.Paint($"<div dir=\"rtl\">{page}</div>", Width, Height);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
                Assert.Equal(image.GetPixel(x, y), mirrored.GetPixel(Width - 1 - x, y));
        }
    }

    /// <summary>Each side is as light or dark as in a border, wherever the outline turns.</summary>
    [Fact]
    public void Joined_Lines_Have_The_Shades_Of_A_Border()
    {
        using var one = TestContent.Paint(Lines(Letter("40x20", "#ddd", "outline:4px outset #393")), Width, Height);
        using var two = TestContent.Paint(TwoLines("outline:4px outset #393"), Width, Height);
        BColor light = one.GetPixel(40, 17), dark = one.GetPixel(40, 42);

        Assert.NotEqual(light, dark);
        Assert.Equal([light, light, light], new[] { (40, 17), (17, 50), (80, 37) }.Select(place => two.GetPixel(place.Item1, place.Item2)));
        Assert.Equal([dark, dark, dark], new[] { (62, 25), (92, 50), (50, 62) }.Select(place => two.GetPixel(place.Item1, place.Item2)));
    }

    /// <summary>
    /// It lies over all that is painted with the box, and under what is painted after that at once: floats, letters, items, and
    /// positioned boxes.
    /// </summary>
    public static TheoryData<string, string> Order => new()
    {
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;" + Outline) + Box("90x40", "#9cf"), "0 50 90 40 #9cf, 16 16 68 38 #393, 20 20 60 30 #ddd" },
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;" + Outline) + Box("90x40", "#9cf", "font-size:0", Letter("80x30", "#c33")), "0 50 90 40 #9cf, 0 50 80 30 #c33, 16 16 68 38 #393, 20 20 60 30 #ddd" },
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;" + Outline) + Box("90x40", "#9cf", "float:left"), "0 50 90 40 #9cf, 16 16 68 38 #393, 20 20 60 30 #ddd" },
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;" + Outline) + Box("90x40", "#9cf", "position:relative"), "16 16 68 38 #393, 20 20 60 30 #ddd, 0 50 90 40 #9cf" },
        { Lines(Span(Outline, Letter("40x20", "#ddd")) + Letter("30x20", "#9cf")), "60 20 30 20 #9cf, 16 16 48 28 #393, 20 20 40 20 #ddd" },
        { Lines(Letter("40x20", "#ddd", Outline) + Letter("30x20", "#9cf")), "16 16 48 28 #393, 20 20 40 20 #ddd, 60 20 30 20 #9cf" },
        { "<div style=\"padding:20px;display:flex\">" + Box("40x20", "#ddd", Outline) + Box("30x20", "#9cf") + "</div>", "16 16 48 28 #393, 20 20 40 20 #ddd, 60 20 30 20 #9cf" },
        { "<div style=\"padding:20px\">" + Box("40x20", "#ddd", "float:left;" + Outline) + Box("30x20", "#9cf", "float:left") + "</div>", "16 16 48 28 #393, 20 20 40 20 #ddd, 60 20 30 20 #9cf" },

        // Of two, the outer or the later one is on top.
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;" + Outline, Box("60x30", "#9cf", "outline:6px solid #c33")), "14 14 72 42 #c33, 16 16 68 38 #393, 20 20 60 30 #9cf" },
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;" + Outline) + Box("60x30", "#9cf", "margin-left:20px;outline:4px solid #c33"), "20 20 60 30 #ddd, 20 50 60 30 #9cf, 16 16 68 4 #393, 16 50 68 4 #393, 16 16 4 38 #393, 80 16 4 38 #393, 16 46 68 4 #c33, 16 80 68 4 #c33, 16 46 4 38 #c33, 80 46 4 38 #c33" },

        // It is cut off by a box around it, and not by its own, except for a shape.
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;overflow:hidden;" + Outline, Box("90x90", "#9cf")), "16 16 68 38 #393, 20 20 60 30 #9cf" },
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;overflow:hidden", Box("40x20", "#9cf", "margin:2px;" + Outline)), "20 20 60 30 #ddd, 20 20 46 26 #393, 22 22 40 20 #9cf" },
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;overflow:hidden", "<div style=\"font-size:0;padding:2px\">" + Letter("40x20", "#9cf", Outline) + "</div>"), "20 20 60 30 #ddd, 20 20 46 26 #393, 22 22 40 20 #9cf" },
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;overflow:hidden", Box("40x20", "#9cf", "margin:2px;" + Outline)) + Box("60x30", "#fc0", "margin:14px 0 0 60px;" + Outline), "20 20 60 30 #ddd, 20 20 46 26 #393, 22 22 40 20 #9cf, 56 60 68 38 #393, 60 64 60 30 #fc0" },
        { Box("60x30", "#ddd", "margin:20px 0 0 20px;clip-path:inset(0);" + Outline), "20 20 60 30 #ddd" },

        // In a table it lies over the cells beside it. Columns have none.
        { Table("", "", Outline), "20 20 30 20 #ddd, 50 20 30 20 #9cf, 20 40 30 20 #fc0, 50 40 30 20 #c9f, 16 16 38 28 #393, 20 20 30 20 #ddd" },
        { Table("", "", Outline).Replace("#9cf;\"></td>", "#9cf;\">" + Letter("30x20", "#fc0") + "</td>"), "20 20 30 20 #ddd, 50 20 30 20 #fc0, 20 40 30 20 #fc0, 50 40 30 20 #c9f, 16 16 38 28 #393, 20 20 30 20 #ddd" },
        { Table("", Outline, ""), "20 40 30 20 #fc0, 50 40 30 20 #c9f, 16 16 68 28 #393, 20 20 30 20 #ddd, 50 20 30 20 #9cf" },
        { Table(Outline, "", ""), "16 16 68 48 #393, 20 20 30 20 #ddd, 50 20 30 20 #9cf, 20 40 30 20 #fc0, 50 40 30 20 #c9f" },
        { Table("", "", "").Replace("<tr", $"<col style=\"{Outline}\"><tr"), "20 20 30 20 #ddd, 50 20 30 20 #9cf, 20 40 30 20 #fc0, 50 40 30 20 #c9f" },
    };

    [Theory]
    [MemberData(nameof(Order))]
    public void It_Lies_Over_What_Is_Painted_With_The_Box(string page, string boxes) => AssertShows(page, boxes);

    private static string Table(string table, string row, string cell)
    {
        static string Cell(string colour, string style = "") => $"<td style=\"padding:0;width:30px;height:20px;background:{colour};{style}\"></td>";
        return $"<table style=\"margin:20px;border-spacing:0;{table}\"><tr style=\"{row}\">{Cell("#ddd", cell)}{Cell("#9cf")}</tr><tr>{Cell("#fc0")}{Cell("#c9f")}</tr></table>";
    }

    /// <summary>
    /// An automatic one also goes around the blocks in an inline box, and around what hangs out of a box, but not around what is
    /// clipped or lies elsewhere.
    /// </summary>
    public static TheoryData<string, string> Automatic => new()
    {
        { Box("80x20", "#ddd", Ring), Link(Ring, Box("80x20", "#ddd")) },
        { Box("80x20", "#ddd", Ring), Span(Ring, Span("", Box("80x20", "#ddd"))) },
        { Box("80x20", "#ddd", Ring) + Letter("30x20", "#9cf"), Link(Ring, Box("80x20", "#ddd")) + Letter("30x20", "#9cf") },
        { Box("80x20", "#ddd", "color:#393;outline:auto") + Letter("30x20", "#9cf"), Link("color:#393;outline:auto", Box("80x20", "#ddd")) + Letter("30x20", "#9cf") },
        { Box("80x20", "#ddd", "margin:5px 9px;" + Ring), Link(Ring, Box("80x20", "#ddd", "margin:5px 9px")) },
        { Span(Ring, Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd")), Link(Ring, Letter("40x20", "#ddd") + Box("70x20", "#ddd")) },
        { Span(Ring, Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd")), Span(Ring, Letter("40x20", "#ddd") + Box("70x20", "#ddd")) },
        { Span(Ring, Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd") + "<br>" + Letter("30x20", "#ddd")), Link(Ring, Letter("40x20", "#ddd") + Box("70x20", "#ddd") + Letter("30x20", "#ddd")) },
        { Box("80x40", "#ddd", Ring), Box("30x20", "#ddd", Ring, Box("80x40", "#ddd")) },
        { Box("80x40", "#ddd", Ring), Box("30x20", "#ddd", Ring, Letter("80x40", "#ddd")) },
        { Box("80x40", "#ddd", Ring), Box("30x20", "#ddd", Ring, Box("20x20", "#ddd", "", Box("80x40", "#ddd"))) },
        { Box("80x40", "#ddd", Ring), Box("80x20", "#ddd", Ring, Box("80x40", "#ddd", "float:left")) },
        { Box("50x20", "#ddd", Ring) + Box("30x20", "#ddd", "position:relative;left:20px;top:-20px"), Box("30x20", "#ddd", Ring, Box("30x20", "#ddd", "position:relative;left:20px")) },
        { Box("50x20", "#ddd", Ring) + Box("30x20", "#ddd", "position:relative;left:20px;top:-20px"), Box("30x20", "#ddd", Ring, Box("30x20", "#ddd", "transform:translateX(20px)")) },
        { Box("30x20", "#9cf", Ring), Box("30x20", "#ddd", "overflow:hidden;" + Ring, Box("80x40", "#9cf")) },
        { Box("30x20", "#ddd", Ring), Box("80x0", "#ddd", Ring, Box("30x20", "#ddd")) },
        { Box("30x20", "#ddd", Ring + ";position:relative", Box("20x20", "#9cf", "position:absolute;left:60px")), Box("30x20", "#ddd", Ring, Box("20x20", "#9cf", "position:absolute;left:80px")) },
    };

    private const string Ring = "outline:auto #36c";

    [Theory]
    [MemberData(nameof(Automatic))]
    public void An_Automatic_One_Goes_Around_All_That_Is_In_The_Box(string expected, string page) => AssertAlike(Lines(expected), Lines(page));

    /// <summary>Two parts of an inline box have one each, even if one of them has no area and the outline does not reach out of it.</summary>
    [Fact]
    public void Each_Part_Has_One_If_Any_Has_An_Area()
    {
        string first = Letter("30x12", "#9cf", "vertical-align:baseline"), thin = Letter("0x12", "none", "vertical-align:baseline");
        using var image = TestContent.Paint(
            $"<div style=\"width:40px;padding:20px;font:16px/24px sans-serif\">{first}<span style=\"outline:2px solid #393;outline-offset:-2px\">{thin}{first}</span></div>", Width, Height);
        var green = new BColor(0x33, 0x99, 0x33);

        Assert.Equal([48, 49, 50, 51], Enumerable.Range(0, Width).Where(x => image.GetPixel(x, 30) == green));
        Assert.Equal([20, 21, 48, 49], Enumerable.Range(0, Width).Where(x => image.GetPixel(x, 54) == green));
    }

    /// <summary>Two lines have one outline in common if theirs would touch. For automatic ones the lines have to touch themselves.</summary>
    [Theory]
    [InlineData("outline:3px solid #36c", "22px", 1)]
    [InlineData("outline:3px solid #36c", "28px", 2)]
    [InlineData("outline:1px solid #36c", "22px", 2)]
    [InlineData("outline:1px solid #36c;outline-offset:3px", "22px", 1)]
    [InlineData(Ring, "28px", 2)]
    [InlineData(Ring, "22px", 2)]
    [InlineData(Ring, "15px", 1)]
    public void Lines_Are_Joined_Where_Their_Outlines_Touch(string style, string height, int outlines)
    {
        using var image = TestContent.Paint($"<div style=\"padding:20px;font:16px/{height} sans-serif;color:transparent\"><span style=\"{style}\">words<br>words</span></div>", Width, Height);
        var blue = new BColor(0x33, 0x66, 0xcc);

        // Each has a line at the top and one at the bottom.
        bool[] rows = [.. Enumerable.Range(0, Height).Select(y => image.GetPixel(40, y) == blue)];
        Assert.Equal(2 * outlines, rows.Zip(rows.Skip(1)).Count(static pair => pair is (false, true)));
    }

    [Fact]
    public void An_Automatic_One_Goes_Around_Text_That_Hangs_Out()
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"margin:20px;width:30px;font:12px/20px sans-serif;white-space:nowrap;color:transparent;{Ring}\">more text than there is room</div>", Width, Height);
        float end = container.CreateDisplayList().Items.OfType<DrawTextItem>().Max(static word => word.Bounds.Right);
        using var paint = TiledPaint.Of(container, Width, Height, tiles: 1);

        Assert.Equal(MathF.Floor(end + 0.5f), Enumerable.Range(0, Width).Last(x => paint.Image.GetPixel(x, 30) != BColor.White));
    }

    private static string TwoLines(string style) => Lines(Span(style, Letter("40x20", "#ddd") + "<br>" + Letter("70x20", "#ddd")));

    /// <summary>The window shows what an image shows. A see-through one is not darker anywhere.</summary>
    [Theory]
    [InlineData("outline:4px solid rgba(50,150,50,.5)")]
    [InlineData("outline:4px solid #393;opacity:.5")]
    [InlineData("outline:2px dotted rgba(50,150,50,.5)")]
    [InlineData("outline:6px double #393;outline-offset:2px")]
    [InlineData("outline:6px ridge #393")]
    public void It_Looks_So_In_The_Window(string style)
    {
        WindowPaint.AssertLikeAnImage(Lines(Letter("90x40", "#ddd", style)));
        WindowPaint.AssertLikeAnImage(TwoLines(style));
    }

    public static TheoryData<string> Smooth => new(
        ["outline:4px solid rgba(50,150,50,.5)", "outline:3px dashed #393", "outline:5px dotted #393", "outline:4px solid #393;border-radius:9px", Ring]);

    /// <summary>So do those with smooth edges, however large the display shows the page.</summary>
    [Theory]
    [MemberData(nameof(Smooth))]
    public void It_Looks_So_On_Any_Display(string style) => AssertOnAnyDisplay(style, static () => new SmoothingRenderer());

    /// <summary>Through Direct2D, which draws the window on Windows.</summary>
    [Theory]
    [MemberData(nameof(Smooth))]
    public void Direct2D_Draws_It_Too(string style)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");
        AssertOnAnyDisplay(style, static () => new Direct2DRenderer());
    }

    private static void AssertOnAnyDisplay(string style, Func<IBroilerRenderer> renderer)
    {
        foreach (string page in new[] { Lines(Letter("90x40", "#ddd", style)), TwoLines(style) })
        {
            using var window = new WindowPaint(page, renderer());
            foreach (double scale in new[] { 1, 1.5, 2.5 })
                window.AssertNearAnImage(scale, tolerance: 40);
        }
    }

    /// <summary>A page is painted in tiles without a seam where they meet.</summary>
    [Theory]
    [InlineData("outline:4px solid #393;border-radius:9px")]
    [InlineData("outline:3px dotted #393")]
    [InlineData(Ring)]
    public void It_Is_Painted_In_Tiles(string style) => TiledPaint.AssertSeamless(
        Lines(Span(style, string.Concat(Enumerable.Range(1, 9).Select(line => Letter($"{40 + (line * 37 % 90)}x30", "#ddd") + "<br>")))), 200, 400);
}
