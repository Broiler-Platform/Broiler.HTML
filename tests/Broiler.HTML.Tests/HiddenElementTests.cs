using System.Drawing;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// An element that is not displayed, such as a script, has no box (CSS 2.1 §9.2.4). The text around it stands where it
/// does without the element, beside a block or a line break as well.
/// </summary>
/// <remarks>
/// Such an element between two words put them on two lines if there was a block or a line break beside them. And a space
/// between it and another element was lost, which joined the words. Chromium has the two pages of each case alike, too.
/// </remarks>
public sealed class HiddenElementTests
{
    [Theory]
    [InlineData("<b>a</b> _ <b>b</b>", "<b>a</b> <b>b</b>")]
    [InlineData("<b>a</b> _<b>b</b>", "<b>a</b> <b>b</b>")]
    [InlineData("<b>a</b>_ <b>b</b>", "<b>a</b> <b>b</b>")]
    [InlineData("<b>a</b>\n_\t<b>b</b>", "<b>a</b> <b>b</b>")]
    [InlineData("<b>a</b>__ <b>b</b>", "<b>a</b> <b>b</b>")]
    [InlineData("<b>a</b>_<b>b</b>", "<b>a</b><b>b</b>")]
    [InlineData("<b>a</b> _&nbsp;<b>b</b>", "<b>a</b> &nbsp;<b>b</b>")]
    [InlineData("<b>a</b> _&emsp;<b>b</b>", "<b>a</b> &emsp;<b>b</b>")]
    [InlineData("a _ <b>b</b>", "a <b>b</b>")]
    [InlineData("<b>a</b> _ b", "<b>a</b> b")]
    [InlineData("<i>a_ </i>b", "<i>a </i>b")]
    [InlineData("a_b<br>c", "a<span>b</span><br>c")]
    [InlineData("<b>a</b> _ <b>b</b><br>c", "<b>a</b> <b>b</b><br>c")]
    [InlineData("a_<i>b</i><div>c</div>", "a<i>b</i><div>c</div>")]
    [InlineData("<div>c</div>_a_ <i>b</i>_", "<div>c</div>a <i>b</i>")]
    public void It_Leaves_The_Text_Around_It_Where_It_Is(string body, string without)
    {
        var expected = Words(without);
        foreach (string hidden in (string[])["<script>1</script>", "<span style=\"display:none\">x</span>", "<style></style><input type=\"hidden\">"])
        {
            var words = Words(body.Replace("_", hidden));
            Assert.Equal((expected("a"), expected("b")), (words("a"), words("b")));
        }
    }

    private static Func<string, RectangleF> Words(string body)
    {
        using var container = TiledPaint.Lay($"<div style=\"font:20px/30px sans-serif\">{body}</div>", 300, 400);
        var words = container.CreateDisplayList().Items.OfType<DrawTextItem>().ToList();
        return text => Assert.Single(words, word => word.Text == text).Bounds;
    }
}
