using System.Drawing;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The words in an inline box that is positioned, or faded, are painted with that box and not with the paragraph they
/// stand in.
/// </summary>
/// <remarks>
/// The paragraph paints all words of its lines, and it did so before the box painted its background: a marked word was
/// gone as soon as its box had <c>position: relative</c>, and one with <c>opacity</c> was not faded.
/// </remarks>
public sealed class PositionedTextTests
{
    private const int Width = 220, Height = 110;

    /// <summary>Paragraphs with a place for the style of an inline box. It is to make no difference that it is positioned.</summary>
    [Theory]
    [InlineData("one <span style=\"background:#fc0;{0}\">two</span> three")]
    [InlineData("one <span style=\"background:#fc0;{0}\">two that goes on over the end of the line</span> and more")]
    [InlineData("one <span style=\"background:#fc0;{0}\">two <b style=\"background:#9cf;{0}\">three</b> four</span> five")]
    [InlineData("one <b style=\"background:#9cf\">two <span style=\"background:#fc0;{0}\">three</span> four</b> five")]
    [InlineData("one <span style=\"background:#fc0;{0}\">two <b style=\"background:#9cf\">three</b> four</span> five")]
    [InlineData("see <a href=\"#\" style=\"{0}\">this link</a> and <u style=\"{0}\">that</u>")]
    [InlineData("one <span style=\"border:1px solid #c33;box-shadow:0 0 0 2px #393;{0}\">two</span> three")]
    [InlineData("one <span style=\"background:#fc0;text-shadow:1px 1px #c33;{0}\">two</span> three")]
    [InlineData("one <span style=\"background:#fc0;visibility:hidden;{0}\">two <b style=\"visibility:visible\">three</b></span> four")]
    [InlineData("one <span style=\"background:#fc0;overflow:hidden;{0}\">two</span> three")]
    [InlineData("one <span style=\"background:#fc0;{0}\">two<br>lines</span> three<br>and a <span style=\"background:#9cf;{0}\">third</span>")]
    [InlineData("<ul style=\"margin:0;padding-left:30px\"><li>one <span style=\"background:#fc0;{0}\">two</span></li><li>three</li></ul>")]
    [InlineData("one <img src=\"PICTURE\" style=\"{0}\"> two")]
    [InlineData("one <img src=\"PICTURE\" style=\"position:absolute;left:90px;top:50px\"> two <span style=\"background:#fc0;{0}\">three</span> four")]
    [InlineData("<div style=\"direction:rtl\">one <span style=\"background:#fc0;{0}\">two</span> three</div>")]
    [InlineData("<div style=\"background:linear-gradient(90deg,red,blue);background-clip:text;color:transparent\">one <span style=\"{0}\">two</span> three</div>")]
    [InlineData("<div style=\"background:linear-gradient(90deg,red,blue);background-clip:text;color:transparent\">one <b style=\"color:#393;{0}\">two</b> three</div>")]
    [InlineData("<div style=\"background:linear-gradient(90deg,red,blue);background-clip:text;color:transparent\">one<div style=\"{0}\">two</div></div>")]
    [InlineData("one <span style=\"background:linear-gradient(90deg,red,blue);background-clip:text;color:transparent;{0}\">two</span> three")]
    public void Words_Show_In_A_Positioned_Box(string text)
    {
        string page = $"<div style=\"font:16px/24px sans-serif\">{text.Replace("PICTURE", TestContent.Picture())}</div>";
        using var expected = TestContent.Paint(string.Format(page, ""), Width, Height);
        using var positioned = TestContent.Paint(string.Format(page, "position:relative"), Width, Height);
        using var stacked = TestContent.Paint(string.Format(page, "position:relative;z-index:2"), Width, Height);

        TestContent.AssertSame(expected, positioned);
        TestContent.AssertSame(expected, stacked);
    }

    /// <summary>A box over a paragraph covers its words, and the words of a positioned box in it if it comes later.</summary>
    [Theory]
    [InlineData("covered <span style=\"position:relative\">too</span>", "position:relative", false)]
    [InlineData("covered <span style=\"position:relative\">too</span>", "position:relative;z-index:-1", true)]
    [InlineData("<span style=\"position:relative;z-index:1\">on top</span>", "position:relative", true)]
    public void A_Box_Covers_What_Lies_Below_It(string text, string style, bool shows)
    {
        string box = $"<div style=\"height:30px;margin-top:-30px;background:#9cf;{style}\"></div>";
        using var alone = TestContent.Paint("<div style=\"height:30px\"></div>" + box, Width, Height);
        using var over = TestContent.Paint($"<div style=\"height:30px;font:16px/24px sans-serif\">{text}</div>" + box, Width, Height);

        Assert.Equal(shows, !alone.PixelBytes.SequenceEqual(over.PixelBytes));
    }

    /// <summary>
    /// What does not apply to an inline box of text, and what does: a <c>clip-path</c>, which goes by the part of the box
    /// on its first line. As the words are painted with their box, they would turn with it, or be cut off.
    /// </summary>
    [Theory]
    [InlineData("one <span style=\"background:#fc0;transform:rotate(20deg)\">two</span> three", "one <span style=\"background:#fc0\">two</span> three")]
    [InlineData("one <span style=\"position:relative;top:4px;transform:translate(0,14px)\">two</span> three", "one <span style=\"position:relative;top:4px\">two</span> three")]
    [InlineData("one <img src=\"PICTURE\" style=\"transform:translate(0,14px)\"> two", "one <img src=\"PICTURE\" style=\"position:relative;top:14px\"> two")]
    [InlineData("one <IMG width=20 height=10 style=\"background:#c33;transform:translate(0,14px)\"> two", "one <img width=20 height=10 style=\"background:#c33;position:relative;top:14px\"> two")]
    [InlineData("one <object data=\"PICTURE\" type=\"image/png\" style=\"display:inline;transform:translate(0,14px)\"></object> two", "one <object data=\"PICTURE\" type=\"image/png\" style=\"display:inline;position:relative;top:14px\"></object> two")]
    [InlineData("one <svg width=20 height=10 style=\"transform:translate(0,14px)\"><rect width=20 height=10 /></svg> two", "one <svg width=20 height=10 style=\"position:relative;top:14px\"><rect width=20 height=10 /></svg> two")]
    [InlineData("one <iframe srcdoc=x width=20 height=10 style=\"display:inline;transform:translate(0,14px)\"></iframe> two", "one <iframe srcdoc=x width=20 height=10 style=\"display:inline;position:relative;top:14px\"></iframe> two")]
    [InlineData("one <span style=\"position:absolute;left:60px;top:30px;transform:translate(0,14px)\">two</span>", "one <span style=\"position:absolute;left:60px;top:44px\">two</span>")]
    [InlineData("one <span style=\"background:#fc0;clip-path:inset(-1px)\">two</span> three", "one <span style=\"background:#fc0\">two</span> three")]
    [InlineData("one <span style=\"background:#fc0;clip-path:inset(0 0 0 100%)\">two</span> three", "one <span style=\"visibility:hidden\">two</span> three")]
    [InlineData("<div style=\"width:70px\">one <span style=\"background:#fc0;clip-path:inset(-1px)\">two three</span> four</div>", "<div style=\"width:70px\">one <span style=\"background:#fc0\">two</span> <span style=\"visibility:hidden\">three</span> four</div>")]
    public void Effects_On_A_Box_Of_Text(string text, string shows)
    {
        const string Page = "<div style=\"font:16px/24px sans-serif\">{0}</div>";
        using var expected = TestContent.Paint(string.Format(Page, shows.Replace("PICTURE", TestContent.Picture())), Width, Height);
        using var actual = TestContent.Paint(string.Format(Page, text.Replace("PICTURE", TestContent.Picture())), Width, Height);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>
    /// What shows through words without a colour of their own is the background of a box around them. An effect on the
    /// words has nothing to work on.
    /// </summary>
    [Theory]
    [InlineData("opacity:.5")]
    [InlineData("position:relative;opacity:.2")]
    [InlineData("filter:invert(1)")]
    public void A_Gradient_Shines_Through_Faded_Words(string style)
    {
        const string Page = "<div style=\"font:bold 24px/32px sans-serif;background:linear-gradient(90deg,red,blue);background-clip:text;color:transparent\">one <span style=\"{0}\">two</span> three</div>";
        using var expected = TestContent.Paint(string.Format(Page, ""), Width, Height);
        using var actual = TestContent.Paint(string.Format(Page, style), Width, Height);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>A word that shows a gradient, moved over another one, does not give its gradient to that.</summary>
    [Fact]
    public void A_Moved_Gradient_Word_Fills_No_Other()
    {
        using var container = TiledPaint.Lay(
            "<div style=\"font:16px/24px sans-serif\">one <span style=\"position:relative;left:-30px;background:linear-gradient(90deg,red,blue);background-clip:text;color:transparent\">two</span> three</div>", Width, Height);

        var words = container.CreateDisplayList().Items.OfType<DrawTextItem>().Where(static item => item.Text.Trim().Length > 0);

        Assert.Equal(["one", "three", "two in a gradient"], words.Select(static word => word.Text.Trim() + (word.GradientStops is TextBackground ? " in a gradient" : "")));
    }

    /// <summary>Opacity fades the words of a box as it does their colour.</summary>
    [Fact]
    public void Words_Fade_With_Their_Box()
    {
        const string Page = "<div style=\"font:16px/24px sans-serif\">one <span style=\"{0}\">two</span> three</div>";
        using var expected = TestContent.Paint(string.Format(Page, "color:rgba(0,0,0,.5)"), Width, Height);
        using var actual = TestContent.Paint(string.Format(Page, "opacity:.5"), Width, Height);

        TestContent.AssertSame(expected, actual, tolerance: 3);
    }

    /// <summary>Selected words are marked behind them, wherever they are painted.</summary>
    [Fact]
    public void Selected_Words_Are_Marked()
    {
        using var container = TiledPaint.Lay("<div style=\"font:16px/24px sans-serif\">one <span style=\"position:relative;background:#fc0\">two</span> three</div>", Width, Height);

        container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);

        var items = container.CreateDisplayList().Items.ToList();
        var words = items.OfType<DrawTextItem>().Where(static item => item.Text.Trim().Length > 0).ToList();
        Assert.Equal(["one", "three", "two"], words.Select(static word => word.Text.Trim()));
        var marks = items.OfType<FillRectItem>().Where(static fill => fill.Color.A < 255).ToList();
        Assert.Equal(3, marks.Count);
        foreach (var word in words)
        {
            var mark = Assert.Single(marks, mark => mark.Bounds.Contains(word.Bounds.Left + 1, word.Bounds.Top + 1));
            Assert.True(items.IndexOf(mark) < items.IndexOf(word));
        }

        // The last one lies over the background of its box.
        Assert.True(items.FindIndex(static item => item is FillRectItem { Color.A: 255 }) < items.IndexOf(marks[^1]));
    }
}
