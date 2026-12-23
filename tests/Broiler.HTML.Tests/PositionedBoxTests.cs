using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Menus, dialogs, tooltips and headers: what clips a positioned box, and what it covers. It is clipped by the boxes that
/// contain it and by no other (CSS 2.1 §11.1.1), and painted in the order of its stacking context (Appendix E).
/// </summary>
/// <remarks>
/// Every box was painted with its parent. A menu ended where the box around it did, and lay under all that came later in
/// the document, whatever its <c>z-index</c>. What these pages show is what Chromium shows.
/// </remarks>
public sealed class PositionedBoxTests
{
    private const int Width = 200, Height = 120;

    /// <summary>A menu, hanging from the box it is in.</summary>
    private const string Menu = "<div style=\"position:absolute;left:10px;top:20px;width:70px;height:50px;background:#c33\"></div>";

    internal static string Box(string size, string colour, string style = "", string content = "")
    {
        string[] sides = size.Split('x');
        return $"<div style=\"width:{sides[0]}px;height:{sides[1]}px;background:{colour};{style}\">{content}</div>";
    }

    /// <summary>Pages, and what is to be seen on each: boxes with left, top, width, height and colour, from the bottom up.</summary>
    public static TheoryData<string, string> Clips => new()
    {
        // The menu is contained by a box outside the one that clips, or by the page.
        { Box("100x25", "#ddd", "overflow:hidden", Menu), "0 0 100 25 #ddd, 10 20 70 50 #c33" },
        { Box("100x25", "#ddd", "overflow:clip", Menu), "0 0 100 25 #ddd, 10 20 70 50 #c33" },
        { Box("100x25", "#ddd", "overflow:auto", Menu), "0 0 100 25 #ddd, 10 20 70 50 #c33" },
        { "<div style=\"position:relative;top:5px\">" + Box("100x25", "#ddd", "overflow:hidden", Menu) + "</div>", "0 5 100 25 #ddd, 10 25 70 50 #c33" },
        { Box("100x25", "#ddd", "overflow:hidden;float:left", Menu), "0 0 100 25 #ddd, 10 20 70 50 #c33" },
        { Box("100x25", "#ddd", "overflow:hidden;display:flex", Menu), "0 0 100 25 #ddd, 10 20 70 50 #c33" },
        { "<table style=\"border-spacing:0\"><tr><td style=\"padding:0\">" + Box("100x25", "#ddd", "overflow:hidden", Menu) + "</td></tr></table>", "0 0 100 25 #ddd, 10 20 70 50 #c33" },

        // It is contained by the box that clips.
        { Box("100x40", "#ddd", "overflow:hidden;position:relative", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "overflow:hidden;position:absolute", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "overflow:hidden;position:sticky;top:0", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "overflow:hidden;transform:translate(0)", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "overflow:hidden;filter:invert(0)", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "overflow:hidden;will-change:transform", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "contain:paint", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "overflow:hidden;contain:layout", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "overflow:hidden", Box("80x60", "#c33", "position:relative;top:10px")), "0 0 100 40 #ddd, 0 10 80 30 #c33" },
        { Box("100x40", "#ddd", "overflow:hidden", Box("80x60", "#c33", "position:sticky;top:0")), "0 0 100 40 #ddd, 0 0 80 40 #c33" },

        // One of two boxes that clip contains it.
        { Box("130x55", "#eee", "overflow:hidden;position:relative", Box("100x25", "#ddd", "overflow:hidden", Menu)), "0 0 130 55 #eee, 0 0 100 25 #ddd, 10 20 70 35 #c33" },
        { Box("130x55", "#eee", "overflow:hidden", Box("100x25", "#ddd", "overflow:hidden", Menu)), "0 0 130 55 #eee, 0 0 100 25 #ddd, 10 20 70 50 #c33" },
        { Box("100x25", "#ddd", "overflow:hidden", "<div style=\"position:relative\">" + Menu + "</div>"), "0 0 100 25 #ddd, 10 20 70 5 #c33" },
        { Box("100x25", "#ddd", "overflow:hidden;line-height:5px;color:transparent", "<span style=\"position:relative\">a<div>" + Box("70x50", "#c33", "position:absolute;margin:15px 0 0 10px") + "</div>b</span>"), "0 0 100 25 #ddd, 10 20 70 5 #c33" },

        { Box("100x25", "#ddd", "overflow:hidden", Box("80x60", "#9cf", "opacity:.99999", Menu)), "0 0 100 25 #ddd, 0 0 80 25 #9cf, 10 20 70 50 #c33" },
        { Box("100x25", "#ddd", "overflow:hidden", Box("80x60", "#9cf", "isolation:isolate;overflow:hidden", Box("90x90", "#393") + Menu)), "0 0 100 25 #ddd, 0 0 80 25 #393, 10 20 70 50 #c33" },

        // Fixed boxes are contained by the viewport, or by a box with a transform.
        { Box("130x55", "#eee", "overflow:hidden;position:relative;z-index:1", Box("70x50", "#c33", "position:fixed;left:30px;top:40px")), "0 0 130 55 #eee, 30 40 70 50 #c33" },
        { Box("130x55", "#eee", "overflow:hidden;transform:translate(0)", Box("70x50", "#c33", "position:fixed;left:30px;top:40px")), "0 0 130 55 #eee, 30 40 70 15 #c33" },
        { "<div style=\"transform:translate(0)\">" + Box("130x55", "#eee", "overflow:hidden", Box("70x50", "#c33", "position:fixed;left:30px;top:40px")) + "</div>", "0 0 130 55 #eee, 30 40 70 50 #c33" },

        // A menu in a menu, and one that clips what is in it.
        { Box("60x25", "#ddd", "overflow:hidden", Menu.Replace("></div>", ">" + Box("60x20", "#393", "position:absolute;left:60px;top:10px") + "</div>")), "0 0 60 25 #ddd, 10 20 70 50 #c33, 70 30 60 20 #393" },
        { Box("60x25", "#ddd", "overflow:hidden", Menu.Replace("\"></div>", ";overflow:hidden\">" + Box("90x20", "#393") + "</div>")), "0 0 60 25 #ddd, 10 20 70 50 #c33, 10 20 70 20 #393" },

        // clip-path clips all that is inside, whatever contains it, and so does what clips that box.
        { Box("100x40", "#ddd", "clip-path:inset(0)", Menu), "0 0 100 40 #ddd, 10 20 70 20 #c33" },
        { Box("100x40", "#ddd", "clip-path:inset(0 0 -20px);overflow:hidden", Menu), "0 0 100 40 #ddd, 10 20 70 40 #c33" },
        { Box("100x40", "#ddd", "clip-path:inset(0 0 -20px);overflow:hidden", Menu.Replace("absolute", "fixed")), "0 0 100 40 #ddd, 10 20 70 40 #c33" },
        { Box("100x25", "#ddd", "overflow:hidden", "<div style=\"width:100px;height:60px;clip-path:inset(0 0 10px 0)\">" + Menu + "</div>"), "0 0 100 25 #ddd, 10 20 70 5 #c33" },
        { Box("100x25", "#ddd", "overflow:hidden", "<div style=\"width:100px;height:60px;clip-path:inset(0 0 10px 0)\">" + Menu.Replace("absolute", "fixed") + "</div>"), "0 0 100 25 #ddd, 10 20 70 5 #c33" },
    };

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
        { Box("60x40", "#c33", "float:left") + Box("60x30", "#9cf", "display:inline-flex;vertical-align:top;margin-left:-30px"), "0 0 60 40 #c33, 30 0 60 30 #9cf" },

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

        // Flex items are painted one after another, each with what is in it, and each once.
        { "<div style=\"display:flex\">" + Box("60x40", "rgba(204,51,51,.5)") + Box("60x60", "rgba(0,51,255,.4)", "margin-left:-20px") + "</div>", "0 0 60 40 rgba(204,51,51,.5), 40 0 60 60 rgba(0,51,255,.4)" },
        { "<div style=\"display:flex\">" + Box("60x40", "#ddd", "", Box("90x20", "#c33")) + Box("60x60", "#9cf") + "</div>", "0 0 60 40 #ddd, 0 0 90 20 #c33, 60 0 60 60 #9cf" },
        { "<div style=\"display:flex\">" + Box("60x40", "#ddd", "", Box("90x20", "#c33", "display:inline-block;vertical-align:top")) + Box("60x60", "#9cf") + "</div>", "0 0 60 40 #ddd, 0 0 90 20 #c33, 60 0 60 60 #9cf" },
    };

    [Theory]
    [MemberData(nameof(Clips))]
    public void It_Is_Clipped_By_The_Boxes_That_Contain_It(string page, string boxes) => AssertShows(page, boxes);

    [Theory]
    [MemberData(nameof(Orders))]
    public void It_Is_Painted_In_The_Order_Of_Its_Stacking_Context(string page, string boxes) => AssertShows(page, boxes);

    [Theory]
    [MemberData(nameof(Clips))]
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
        var pages = Clips.Concat(Orders).Select(static row => $"<div style=\"transform:translate(0);height:{Height}px\">{row.Data.Item1}</div>").ToList();

        TiledPaint.AssertSeamless(string.Concat(pages), Width, Height * pages.Count);
    }

    /// <summary>An effect on a box that is not positioned holds for a menu inside, though the clip of that box does not.</summary>
    [Theory]
    [InlineData("<div style=\"opacity:.5\"><div style=\"width:100px;height:25px;overflow:hidden\">{0}</div></div>")]
    [InlineData("<div style=\"width:100px;height:25px;overflow:hidden;opacity:.5\">{0}</div>")]
    [InlineData("<div style=\"width:100px;height:25px;overflow:hidden\"><div style=\"opacity:.5\">{0}</div></div>")]
    public void It_Fades_With_The_Box_Around_It(string page)
    {
        using var expected = TestContent.Paint(Menu.Replace("top", "opacity:.5;top"), Width, Height);
        using var actual = TestContent.Paint(string.Format(page, Menu), Width, Height);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>These pages, and some on which a box with an effect follows one that is clipped.</summary>
    public static TheoryData<string> Pages => new(Clips.Concat(Orders).Select(static row => row.Data.Item1).Concat(
        new[] { "opacity:.5", "transform:translate(5px,0)", "filter:invert(1)", "mix-blend-mode:multiply", "clip-path:inset(0)", "position:fixed;top:0" }
            .Select(static effect => Box("60x25", "#ddd", "overflow:hidden", Box("80x60", "#9cf", "position:relative")) + Box("90x40", "#c33", effect))));

    /// <summary>The clips, transforms and layers of a page are ended in the opposite order in which they were begun.</summary>
    [Theory]
    [MemberData(nameof(Pages))]
    public void Clips_And_Effects_Are_Nested(string page)
    {
        using var container = TiledPaint.Lay(page, Width, Height);
        var begun = new Stack<string>();
        foreach (string item in container.CreateDisplayList().Items.Select(static item => item.GetType().Name))
        {
            if (item is "ClipItem" or "TransformItem" or "OpacityItem" or "FilterItem" or "BlendModeItem")
                begun.Push(item);
            else if (item.StartsWith("Restore", StringComparison.Ordinal))
                Assert.Equal(item == "RestoreItem" ? "ClipItem" : item["Restore".Length..], begun.Pop());
        }

        Assert.Empty(begun);
    }

    /// <summary>An outline lies under the menu that hangs from its box, and is cut off by a <c>clip-path</c>.</summary>
    [Theory]
    [InlineData("position:relative;width:100px;height:30px;background:#ddd;outline:4px solid #393", "0 0 104 34 #393, 0 0 100 30 #ddd, 10 20 70 50 #c33")]
    [InlineData("position:relative;z-index:0;width:100px;height:30px;background:#ddd;outline:4px solid #393", "0 0 104 34 #393, 0 0 100 30 #ddd, 10 20 70 50 #c33")]
    [InlineData("width:100px;height:30px;background:#ddd;outline:4px solid #393;clip-path:inset(0)", "0 0 100 30 #ddd, 10 20 70 10 #c33")]
    public void An_Outline_Lies_Under_It(string style, string boxes) => AssertShows($"<div style=\"{style}\">{Menu}</div>", boxes);

    /// <summary>What blends does so with its stacking context, and not with what lies below that.</summary>
    [Theory]
    [InlineData("position:relative;z-index:0")]
    [InlineData("position:fixed")]
    [InlineData("isolation:isolate")]
    [InlineData("transform:translate(0)")]
    [InlineData("will-change:transform")]
    public void Blending_Ends_With_The_Stacking_Context(string style) => AssertShows(
        Box("120x60", "#9cf") + $"<div style=\"position:absolute;left:0;top:0\"><div style=\"{style};left:0;top:0\">{Box("80x40", "#c33", "mix-blend-mode:multiply")}</div></div>",
        "0 0 120 60 #9cf, 0 0 80 40 #c33");

    /// <summary>
    /// A fixed box stays in the window when the page is scrolled, with all that is in it. One in a box with a transform goes
    /// with that.
    /// </summary>
    [Theory]
    [InlineData("position:fixed;left:0;top:0", "", "0 0 120 40 #ddd, 0 0 30 20 #c33")]
    [InlineData("position:fixed;left:0;top:0", "position:absolute", "0 0 120 40 #ddd, 10 10 30 20 #c33")]
    [InlineData("position:fixed;left:0;top:0", "position:fixed", "0 0 120 40 #ddd, 10 10 30 20 #c33")]
    [InlineData("position:relative;z-index:1;overflow:hidden", "position:fixed", "0 -15 120 40 #ddd, 10 10 30 20 #c33")]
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
    internal static string Boxes(string boxes) => string.Concat(boxes.Split(", ").Select(static box => box.Split(' ')).Select(static box =>
        $"<div style=\"position:absolute;left:{box[0]}px;top:{box[1]}px;width:{box[2]}px;height:{box[3]}px;background:{box[4]}\"></div>"));
}
