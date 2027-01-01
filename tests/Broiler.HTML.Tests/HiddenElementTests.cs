using System.Drawing;
using Broiler.Dom.Html;
using Broiler.HTML.Image;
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

    /// <summary>A hidden button was shown, and so was the frame of a hidden picture that could not be loaded.</summary>
    /// <param name="element">How it is hidden is at _.</param>
    [Theory]
    [InlineData("<button _>Go</button>")]
    [InlineData("<button type=\"button\" _><div style=\"position:relative\">Go</div></button>")]
    [InlineData("<button _></button>")]
    [InlineData("<div _><button>One</button><button>Two</button></div>")]
    [InlineData("<input type=\"submit\" _>")]
    [InlineData("<input type=\"checkbox\" checked _>")]
    [InlineData("<input value=\"text\" _>")]
    [InlineData("<select _><option>One</option></select>")]
    [InlineData("<textarea _>text</textarea>")]
    [InlineData("<img src=\"data:image/png;base64,AAAA\" alt=\"text\" _>")]
    [InlineData("<img src=\"data:image/png;base64,AAAA\" width=\"60\" height=\"40\" _>")]
    [InlineData("<a href=\"/next\" _>text</a>")]
    public void Nothing_Of_It_Is_Shown(string element)
    {
        foreach (string place in (string[])[
            "<p>a</p>_<p>b</p>",
            "<b>a</b> _ <b>b</b>",
            "<b style=\"display:inline-block\"><i>a</i> _ <i>b</i></b>",
            "<div style=\"display:flex\"><b>a</b>_<b>b</b></div>",
            "<div style=\"display:grid\"><b>a</b>_<b>b</b></div>",
            "<table><tr><td><b>a</b> _ <b>b</b></td></tr></table>"])
        {
            string without = Look(place.Replace("_", ""));
            foreach (string hidden in (string[])[
                "hidden", "class=\"off\"", "style=\"display:none\"", "style=\"display:none;float:left\"", "style=\"display:none;position:absolute;left:5px;top:5px\""])
            {
                Assert.Equal(without, Look(place.Replace("_", element.Replace("_", hidden))));
            }
        }
    }

    /// <summary>With <c>display: contents</c> there is no box either, but what is in the button is shown (CSS Display 3 §2.5).</summary>
    [Fact]
    public void A_Button_With_Display_Contents_Shows_What_Is_In_It()
    {
        const string Page = "<style>button{font:inherit;color:inherit}</style><div style=\"display:flex\"><b>a</b>_<b>b</b></div>", Content = "<i>one</i><i>two</i>";

        Assert.Equal(Look(Page.Replace("_", Content)), Look(Page.Replace("_", $"<button style=\"display:contents\">{Content}</button>"), links: 0));
    }

    [Fact]
    public void A_Script_Can_Show_A_Hidden_Button()
    {
        using var page = FieldPage.Of("<button id=\"b\" hidden>Go</button>");
        Assert.Empty(page.Texts);

        page.Document.GetElementById("b")!.RemoveAttribute("hidden");
        page.Container.PerformLayout();
        Assert.Equal("Go", Assert.Single(page.Texts).Text);
        Assert.Single(page.Container.GetLinks());
    }

    /// <summary>The page in a frame is hidden only until it is laid out. Its links are listed with the others.</summary>
    [Fact]
    public void The_Links_In_A_Frame_Are_Listed()
    {
        var document = HtmlDocumentParser.ParseDocument("<!DOCTYPE html><a href=\"/1\">a</a><iframe></iframe><iframe hidden></iframe>").Document;
        var inner = HtmlDocumentParser.ParseDocument("<!DOCTYPE html><a href=\"/2\">b</a><a href=\"/3\" hidden>c</a>").Document;
        using var container = new HtmlContainer { MaxSize = new SizeF(400, 300), ContentDocumentResolver = element => element.LocalName == "iframe" ? inner : null };
        container.SetDocumentWithStyleSet(document, null, "about:blank");
        container.PerformLayout();

        Assert.Equal(["/1", "/2"], container.GetLinks().Select(static link => link.Href));
    }

    /// <summary>All that is painted, with its place, and how many links and buttons there are.</summary>
    private static string Look(string body, int? links = null)
    {
        using var page = FieldPage.Of("<style>.off{display:none}</style>" + body);
        var painted = page.Container.CreateDisplayList().Items.Select(static item =>
            $"{item.GetType().Name} {(item as DrawTextItem)?.Text} {item.Bounds.X:0.##} {item.Bounds.Y:0.##} {item.Bounds.Width:0.##} {item.Bounds.Height:0.##}");
        return string.Join('\n', painted.Append($"{links ?? page.Container.GetLinks().Count} links"));
    }

    private static Func<string, RectangleF> Words(string body)
    {
        using var container = TiledPaint.Lay($"<div style=\"font:20px/30px sans-serif\">{body}</div>", 300, 400);
        var words = container.CreateDisplayList().Items.OfType<DrawTextItem>().ToList();
        return text => Assert.Single(words, word => word.Text == text).Bounds;
    }
}
