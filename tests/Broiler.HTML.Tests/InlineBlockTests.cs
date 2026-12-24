using System.Drawing;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// An inline block is as wide as its widest line (CSS 2.1 §10.3.9).
/// </summary>
/// <remarks>
/// Layout measures the text around it over the first of its lines only as long as there are no blocks in it. All sizes are those in Chromium.
/// </remarks>
public sealed class InlineBlockTests
{
    private const int Width = 200, Height = 120;

    private const string A = "abcd", B = "abc";

    /// <summary>The width of the first word. It is that of the font, which is one for all letters.</summary>
    private const float Widest = 38.5f;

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

    private static string Filled(string content) => content.Replace("A", A).Replace("B", B);

    private static string Word(int width, int height = 10) => $"<i style=\"display:inline-block;width:{width}px;height:{height}px\"></i>";

    private static HtmlContainer LaidOut(string body)
    {
        var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(Width, Height) };
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><html><body style=\"margin:0;font:16px/20px monospace\">{body}</body></html>");
        container.PerformLayout();
        return container;
    }
}
