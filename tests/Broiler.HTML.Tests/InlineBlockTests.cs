using System.Diagnostics;
using System.Drawing;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// An inline block is as wide as its widest line, and stands on the baseline of the line that it is on (CSS 2.1 §10.3.9 and §10.8.1). What is positioned in
/// it goes by where it is in the end.
/// </summary>
/// <remarks>
/// Layout puts an inline block on its line when it is through with all in it, and measures the text around it over the first of its lines only as long as
/// there are no blocks in it. All sizes and places are those in Chromium.
/// </remarks>
public sealed class InlineBlockTests
{
    private const int Width = 200, Height = 120;

    /// <summary>A badge in a corner, in the opposite one, in the middle, with a place across, and with none.</summary>
    private static readonly string[] Places = ["left:0;top:0", "right:0;bottom:0", "left:50%;top:50%", "left:0", ""];

    /// <summary>Two words, and a card.</summary>
    private const string A = "abcd", B = "abc", C = "<div style=\"width:50px;height:30px\"></div>";

    /// <summary>The width of the first word. It is that of the font, which is one for all letters.</summary>
    private const float Widest = 38.5f;

    /// <param name="content">What is in the inline block, with a <c>*</c> for the badge. Something higher stands beside it.</param>
    /// <param name="inBlock">The five places of the badge if the inline block is its frame.</param>
    /// <param name="inPage">The same if the page is.</param>
    [Theory]
    [InlineData("*A", "9 45, 27 57, 28 55, 9 45, 9 45", "0 0, 180 112, 100 60, 0 45, 9 45")]
    [InlineData("A*", "9 45, 27 57, 28 55, 9 65, 9 65", "0 0, 180 112, 100 60, 0 65, 9 65")]
    [InlineData("*C", "9 30, 39 52, 34 45, 9 30, 9 30", "0 0, 180 112, 100 60, 0 30, 9 30")]
    [InlineData("A*C", "9 45, 39 87, 34 70, 9 65, 9 65", "0 0, 180 112, 100 60, 0 65, 9 65")]
    [InlineData("*CA", "9 15, 39 57, 34 40, 9 15, 9 15", "0 0, 180 112, 100 60, 0 15, 9 15")]
    [InlineData("C*A", "9 15, 39 57, 34 40, 9 45, 9 45", "0 0, 180 112, 100 60, 0 45, 9 45")]
    [InlineData("A<br>*B", "9 25, 27 57, 28 45, 9 45, 9 45", "0 0, 180 112, 100 60, 0 45, 9 45")]
    [InlineData("<div>*A</div>C", "9 45, 39 87, 34 70, 9 45, 9 45", "0 0, 180 112, 100 60, 0 45, 9 45")]
    [InlineData("*<b style=\"float:right;width:20px;height:36px\"></b>", "9 24, 9 52, 19 42, 9 24, 9 24", "0 0, 180 112, 100 60, 0 24, 9 24")]
    [InlineData("A*<b style=\"float:right;width:20px;height:36px\"></b>", "9 45, 47 73, 38 63, 9 65, 9 65", "0 0, 180 112, 100 60, 0 65, 9 65")]
    public void A_Badge_Goes_By_Where_It_Is(string content, string inBlock, string inPage)
    {
        foreach (var (style, places) in ((string, string)[])[("position:relative", inBlock), ("", inPage)])
        {
            foreach (var (place, expected) in Places.Zip(places.Split(", ")))
            {
                string inside = Filled(content).Replace("*", $"<div id=p style=\"position:absolute;width:20px;height:8px;{place}\"></div>");
                using var container = LaidOut($"{Word(9, 60)}<div style=\"display:inline-block;{style}\">{inside}</div>");
                var found = container.GetElementRectangle("p")!.Value;
                int[] wanted = [.. expected.Split(' ').Select(int.Parse)];

                Assert.True(
                    Math.Abs(found.X - wanted[0]) <= 1.1 && Math.Abs(found.Y - wanted[1]) <= 1.1, $"With \"{place}\", the badge is at {found.X} {found.Y} instead of {expected}.");
            }
        }
    }

    /// <summary>What is positioned is no line beside a float. In blocks, both would not count to the width of what is around.</summary>
    [Fact]
    public void A_Badge_And_A_Float_Are_No_Line() => AssertSizes(
        $"<div id=around style=\"display:inline-block\">{Word(5)}<div id=box style=\"display:inline-block\"><div style=\"position:absolute\">x</div><b style=\"float:right;width:20px;height:36px\"></b></div>{Word(5)}</div>",
        new SizeF(20, 36), new SizeF(30, 41));

    /// <summary>Layout comes back to what is positioned in one from each line around that. If they lie in each other, it must not come twice as often with each.</summary>
    [Fact]
    public void Many_In_Each_Other_Do_Not_Take_Long()
    {
        const int depth = 18;
        string page = string.Concat(Enumerable.Repeat("<div style=\"display:inline-block\">a<div>b</div><b style=\"position:absolute;bottom:0\">c</b>", depth)) + string.Concat(Enumerable.Repeat("</div>", depth));
        LaidOut(page).Dispose();

        var watch = Stopwatch.StartNew();
        LaidOut(page).Dispose();

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"It took {watch.ElapsedMilliseconds} ms.");
    }

    /// <summary>It is as wide as its lines, and what is around it is as wide as all beside each other.</summary>
    [Theory]
    [InlineData("A<br>B", 40)]
    [InlineData("A<br>", 20)]
    [InlineData("A<br><br>B", 60)]
    [InlineData("<b>A</b><br><i>B</i>", 40)]
    [InlineData("A<b style=\"display:none\">x</b><br>B", 40)]
    [InlineData("A<br><b style=\"position:absolute;width:9px;height:9px\"></b>B", 40)]
    [InlineData("A <br> B <br> A", 60)]
    public void One_With_Line_Breaks_Has_The_Width_Of_Its_Lines(string content, int height)
    {
        string box = $"<div id=box style=\"display:inline-block\">{Filled(content)}</div>";
        AssertSizes(box, new SizeF(Widest, height));
        foreach (string around in (string[])["display:inline-block", "float:left", "position:absolute", "width:max-content", "display:table-cell"])
            AssertSizes($"<div id=around style=\"{around}\">{Word(11)}{box}{Word(13)}</div>", new SizeF(Widest, height), new SizeF(Widest + 24, height));
    }

    /// <summary>The last line counts, even if there is nothing on it.</summary>
    [Theory]
    [InlineData("A<br><br>", 40)]
    [InlineData("A<br><br><b></b>", 40)]
    [InlineData("A<br><br><br>", 60)]
    [InlineData("A<br>B<br><br>", 60)]
    public void An_Empty_Line_At_Its_End_Counts(string content, int height) =>
        AssertSizes($"<div id=box style=\"display:inline-block\">{Filled(content)}</div>", new SizeF(Widest, height));

    private static void AssertSizes(string body, SizeF box, SizeF? around = null)
    {
        using var container = LaidOut(body);
        foreach (var (id, expected) in ((string, SizeF?)[])[("box", box), ("around", around)])
        {
            if (expected is not { } size)
                continue;

            var found = container.GetElementRectangle(id)!.Value;
            Assert.True(Math.Abs(found.Width - size.Width) <= 1 && Math.Abs(found.Height - size.Height) <= 1, $"The {id} is {found.Width} x {found.Height} instead of {size.Width} x {size.Height}, in {body}");
        }
    }

    private static string Filled(string content) => content.Replace("A", A).Replace("B", B).Replace("C", C);

    private static string Word(int width, int height = 10) => $"<i style=\"display:inline-block;width:{width}px;height:{height}px\"></i>";

    private static HtmlContainer LaidOut(string body)
    {
        var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(Width, Height) };
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><html><body style=\"margin:0;font:16px/20px monospace\">{body}</body></html>");
        container.PerformLayout();
        return container;
    }
}
