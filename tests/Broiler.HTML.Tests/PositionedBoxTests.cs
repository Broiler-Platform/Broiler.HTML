using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Menus, dialogs, tooltips and headers: what a positioned box covers. It is painted in the order of its stacking context
/// (CSS 2.1 Appendix E).
/// </summary>
/// <remarks>
/// Every box was painted with its parent. A menu lay under all that came later in the document, whatever its
/// <c>z-index</c>. What these pages show is what Chromium shows.
/// </remarks>
public sealed class PositionedBoxTests
{
    private const int Width = 200, Height = 120;

    /// <summary>A menu, hanging from the box it is in.</summary>
    private const string Menu = "<div style=\"position:absolute;left:10px;top:20px;width:70px;height:50px;background:#c33\"></div>";

    private static string Box(string size, string colour, string style = "", string content = "")
    {
        string[] sides = size.Split('x');
        return $"<div style=\"width:{sides[0]}px;height:{sides[1]}px;background:{colour};{style}\">{content}</div>";
    }

    /// <summary>Pages, and what is to be seen on each: boxes with left, top, width, height and colour, from the bottom up.</summary>
    public static TheoryData<string, string> Orders => new()
    {
        // A z-index counts beyond the parent, up to the next stacking context.
        { "<div style=\"position:relative\">" + Menu.Replace("top", "z-index:10;top") + "</div>" + Box("120x60", "#9cf", "position:relative"), "0 0 120 60 #9cf, 10 20 70 50 #c33" },
        { "<div style=\"position:relative\">" + Menu.Replace("top", "z-index:10;top") + "</div>" + Box("120x60", "#9cf", "position:relative;z-index:5"), "0 0 120 60 #9cf, 10 20 70 50 #c33" },
        { "<div style=\"position:absolute\">" + Menu.Replace("top", "z-index:10;top") + "</div>" + Box("120x60", "#9cf", "position:relative;z-index:5"), "0 0 120 60 #9cf, 10 20 70 50 #c33" },
        { "<div style=\"position:absolute;z-index:0\">" + Menu.Replace("top", "z-index:10;top") + "</div>" + Box("120x60", "#9cf", "position:relative;z-index:5"), "10 20 70 50 #c33, 0 0 120 60 #9cf" },
        { "<div style=\"position:relative;z-index:1\">" + Menu.Replace("top", "z-index:10;top") + "</div>" + Box("120x60", "#9cf", "position:relative;z-index:5"), "10 20 70 50 #c33, 0 0 120 60 #9cf" },
        { "<div style=\"opacity:.99999\">" + Menu.Replace("top", "z-index:10;top") + "</div>" + Box("120x60", "#9cf", "position:relative;z-index:5"), "10 20 70 50 #c33, 0 0 120 60 #9cf" },
        { "<div style=\"will-change:opacity\">" + Menu.Replace("top", "z-index:10;top") + "</div>" + Box("120x60", "#9cf", "position:relative;z-index:5"), "10 20 70 50 #c33, 0 0 120 60 #9cf" },
        { "<div><div><div>" + Menu.Replace("top", "z-index:2;top") + "</div></div></div><div>" + Box("120x60", "#9cf", "position:relative;z-index:1") + "</div>", "0 0 120 60 #9cf, 10 20 70 50 #c33" },
        { Menu.Replace("top", "z-index:99999999999;top") + Box("120x60", "#9cf", "position:relative;z-index:2147483646"), "0 0 120 60 #9cf, 10 20 70 50 #c33" },

        // On the same level, the later one is on top. A positioned box covers all that is not.
        { Menu + Box("120x60", "#9cf", "position:relative"), "10 20 70 50 #c33, 0 0 120 60 #9cf" },
        { Menu + Box("120x60", "#9cf"), "0 0 120 60 #9cf, 10 20 70 50 #c33" },
        { Menu + Box("120x60", "#9cf", "float:left"), "0 0 120 60 #9cf, 10 20 70 50 #c33" },
        { Menu + Box("120x60", "#9cf", "display:inline-block"), "0 0 120 60 #9cf, 10 20 70 50 #c33" },

        // Headers with a fixed or sticky position cover the page.
        { Box("200x30", "#c33", "position:fixed;left:0;top:0") + Box("120x60", "#9cf", "float:left"), "0 0 120 60 #9cf, 0 0 200 30 #c33" },
        { Box("200x30", "#c33", "position:fixed;left:0;top:0") + Box("120x60", "#9cf", "display:inline-block;vertical-align:top"), "0 0 120 60 #9cf, 0 0 200 30 #c33" },
        { Box("200x30", "#c33", "position:sticky;top:0") + Box("120x60", "#9cf", "margin-top:-20px"), "0 10 120 60 #9cf, 0 0 200 30 #c33" },

        // A negative z-index: below the content of the stacking context, over its own background.
        { Box("120x40", "#9cf", "position:relative", Menu.Replace("top", "z-index:-1;top")), "10 20 70 50 #c33, 0 0 120 40 #9cf" },
        { Box("120x40", "#9cf", "position:relative;z-index:0", Menu.Replace("top", "z-index:-1;top")), "0 0 120 40 #9cf, 10 20 70 50 #c33" },
        { Box("120x40", "#9cf", "isolation:isolate", Menu.Replace("top", "z-index:-1;top") + Box("50x30", "#fc0")), "0 0 120 40 #9cf, 10 20 70 50 #c33, 0 0 50 30 #fc0" },
        { Menu.Replace("top", "z-index:-1;top") + Box("90x40", "#393", "position:absolute;z-index:-2;left:0;top:0"), "0 0 90 40 #393, 10 20 70 50 #c33" },

        // A z-index applies to positioned boxes and to flex and grid items.
        { Box("120x40", "#9cf", "position:sticky;top:0;z-index:5") + Box("100x60", "#c33", "position:relative;z-index:2;margin-top:-40px"), "0 0 100 60 #c33, 0 0 120 40 #9cf" },
        { Box("100x40", "#c33", "z-index:5;margin-bottom:-20px") + Box("120x40", "#9cf"), "0 0 100 40 #c33, 0 20 120 40 #9cf" },
        { Box("100x40", "#c33", "z-index:5;opacity:.99999;margin-bottom:-20px") + Box("120x40", "#9cf", "position:relative"), "0 0 100 40 #c33, 0 20 120 40 #9cf" },
        { "<div style=\"display:flex\">" + Box("100x40", "#c33", "z-index:1;margin-right:-30px") + Box("100x60", "#9cf") + "</div>", "70 0 100 60 #9cf, 0 0 100 40 #c33" },
    };

    [Theory]
    [MemberData(nameof(Orders))]
    public void It_Is_Painted_In_The_Order_Of_Its_Stacking_Context(string page, string boxes) => AssertShows(page, boxes);

    [Theory]
    [MemberData(nameof(Orders))]
    public void The_Window_Shows_The_Same(string page, string boxes)
    {
        Assert.NotEmpty(boxes);
        WindowPaint.AssertLikeAnImage(page);
    }

    /// <summary>All of them below each other, on a page long enough to be painted in tiles.</summary>
    [Fact]
    public void Tiles_Show_The_Same()
    {
        var pages = Orders.Select(static row => $"<div style=\"transform:translate(0);height:{Height}px\">{row.Data.Item1}</div>").ToList();

        TiledPaint.AssertSeamless(string.Concat(pages), Width, Height * pages.Count);
    }

    /// <summary>An outline lies under the menu that hangs from its box, and is cut off by a <c>clip-path</c>.</summary>
    [Theory]
    [InlineData("position:relative;width:100px;height:30px;background:#ddd;outline:4px solid #393", "0 0 104 34 #393, 0 0 100 30 #ddd, 10 20 70 50 #c33")]
    [InlineData("position:relative;z-index:0;width:100px;height:30px;background:#ddd;outline:4px solid #393", "0 0 104 34 #393, 0 0 100 30 #ddd, 10 20 70 50 #c33")]
    [InlineData("width:100px;height:30px;background:#ddd;outline:4px solid #393;clip-path:inset(0)", "0 0 100 30 #ddd, 10 20 70 10 #c33")]
    public void An_Outline_Lies_Under_It(string style, string boxes) => AssertShows($"<div style=\"{style}\">{Menu}</div>", boxes);

    /// <summary>
    /// A fixed box stays in the window when the page is scrolled, with all that is in it. One in a box with a transform goes
    /// with that.
    /// </summary>
    [Theory]
    [InlineData("position:fixed;left:0;top:0", "", "0 0 120 40 #ddd, 0 0 30 20 #c33")]
    [InlineData("position:fixed;left:0;top:0", "position:absolute", "0 0 120 40 #ddd, 10 10 30 20 #c33")]
    [InlineData("position:fixed;left:0;top:0", "position:fixed", "0 0 120 40 #ddd, 10 10 30 20 #c33")]
    [InlineData("transform:translate(0)", "position:fixed", "0 -15 120 40 #ddd, 10 -5 30 20 #c33")]
    public void A_Fixed_Box_Stays_In_The_Window(string outer, string inner, string boxes)
    {
        string page = Box("120x40", "#ddd", outer, Box("30x20", "#c33", inner + ";left:10px;top:10px")) + "<div style=\"height:900px\"></div>";
        using var expected = TestContent.Paint(Boxes(boxes), Width, Height);
        using var actual = TestContent.Paint(page, Width, Height, scroll: 15);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>
    /// Open dialogs and popovers lie over everything else, the one opened last on top. Nothing around them clips them,
    /// moves them or scrolls them.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden", 0)]
    [InlineData("overflow:hidden;position:relative;z-index:0", 0)]
    [InlineData("overflow:hidden;transform:translate(0)", 15)]
    [InlineData("overflow:hidden;clip-path:inset(0)", 15)]
    [InlineData("position:fixed;left:0;top:0;overflow:hidden;contain:paint", 15)]
    public void A_Dialog_Lies_Over_Everything(string around, int scrolled)
    {
        string Dialog(int order, string colour, int left) =>
            $"<div data-broiler-top-layer=\"{order}\" style=\"position:fixed;left:{left}px;top:20px;width:70px;height:50px;background:{colour}\"></div>";
        string page = Box("60x25", "#ddd", around, Dialog(2, "#c33", 10) + Dialog(1, "#393", 40)) +
            Box("120x60", "#9cf", "position:absolute;left:0;top:30px;z-index:99") + "<div style=\"height:900px\"></div>";
        int top = around.Contains("fixed") ? 0 : -scrolled;
        using var expected = TestContent.Paint(Boxes($"0 {top} 60 25 #ddd, 0 {30 - scrolled} 120 60 #9cf, 40 20 70 50 #393, 10 20 70 50 #c33"), Width, Height);
        using var actual = TestContent.Paint(page, Width, Height, scrolled);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>The clip of the last box on a page does not hold for a dialog, which is painted after the page.</summary>
    [Fact]
    public void A_Dialog_Is_Not_Clipped_With_The_End_Of_The_Page() => AssertShows(
        Box("60x25", "#ddd", "overflow:hidden", Box("50x90", "#9cf", "position:relative") +
            "<div data-broiler-top-layer=\"1\" style=\"position:fixed;left:10px;top:20px;width:70px;height:50px;background:#c33\"></div>"),
        "0 0 60 25 #ddd, 0 0 50 25 #9cf, 10 20 70 50 #c33");

    /// <summary>
    /// A clip is entered once for all boxes that follow each other in it, the one that clips included. If that is not
    /// positioned, it has entered it twice before, for the backgrounds of what is in it, and for the content. An outline
    /// lies between a box and those that hang from it, and outside of the clip.
    /// </summary>
    [Theory]
    [InlineData("", 3)]
    [InlineData("position:relative", 1)]
    [InlineData("position:relative;outline:2px solid #393", 2)]
    [InlineData("position:absolute;z-index:1", 1)]
    [InlineData("isolation:isolate", 1)]
    [InlineData("opacity:.5", 1)]
    public void A_Clip_Holds_For_All_That_Follow_In_It(string style, int clips)
    {
        using var container = TiledPaint.Lay(
            Box("100x40", "#ddd", "overflow:hidden;" + style, string.Concat(Enumerable.Repeat(Box("10x10", "#c33", "position:relative"), 9))), Width, Height);

        var items = container.CreateDisplayList().Items;

        Assert.Equal(clips, items.OfType<ClipItem>().Count());
        Assert.Equal(clips, items.OfType<RestoreItem>().Count());
    }

    private static void AssertShows(string page, string boxes)
    {
        using var expected = TestContent.Paint(Boxes(boxes), Width, Height);
        using var actual = TestContent.Paint(page, Width, Height);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>The same boxes in one stacking context, each on top of those before it.</summary>
    private static string Boxes(string boxes) => string.Concat(boxes.Split(", ").Select(static box => box.Split(' ')).Select(static box =>
        $"<div style=\"position:absolute;left:{box[0]}px;top:{box[1]}px;width:{box[2]}px;height:{box[3]}px;background:{box[4]}\"></div>"));
}
