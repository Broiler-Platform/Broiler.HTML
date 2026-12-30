using Broiler.HTML.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// Of several blanks in a row only the first one shows, whichever elements they are in and whatever is between them that is not on the line.
/// None shows at the beginning and at the end of a line (CSS Text 3 §4.1).
/// </summary>
/// <remarks>
/// There were two blanks between the words of <c>one &lt;b> two&lt;/b></c>, and none beside a hidden element that had one on one side only.
/// </remarks>
public sealed class BlankTests
{
    private const string Letter = "<i style=\"display:inline-block;width:20px;height:9px;background:#c33\"></i>";

    /// <summary>What is on no line, or has nothing on it.</summary>
    private static readonly string[] Nothings =
    [
        "<script>x</script>", "<style>x{}</style>", "<!-- x -->", "<span></span>", "<span><span></span></span>", "<span hidden> </span>", "<div style=\"display:none\">x</div>", "<input type=\"hidden\">",
        "<template>x</template>", "<audio></audio>", "<svg style=\"display:none\"><text>x</text></svg>", "<img style=\"display:none\">", "<video style=\"display:none\" controls></video>",
        "<span style=\"position:absolute\"></span>", "<div style=\"position:absolute\"></div>", "<div style=\"position:fixed\"> </div>", "<svg style=\"position:absolute\" width=\"9\" height=\"9\"></svg>", "<span style=\"float:left\"></span>", "<div style=\"float:right\"></div>",
    ];

    /// <summary>What stands on a line like a letter, so that there can be a blank on either side.</summary>
    private static readonly string[] Letters =
    [
        Letter, "<i style=\"display:inline-block\"></i>", "<i style=\"display:inline-flex;width:9px;height:9px;background:#c33\"></i>", "<i style=\"display:inline-block;width:20px;height:9px;background:#c33\"> </i>",
        "<svg width=\"20\" height=\"9\" style=\"background:#c33\"><text> x </text></svg>", "<canvas width=\"20\" height=\"9\" style=\"background:#c33\"></canvas>", "<iframe style=\"width:20px;height:9px;border:0;background:#c33\"></iframe>",
        "<video style=\"width:20px;height:9px;background:#c33\"> x </video>", "<progress style=\"width:20px;height:9px\" value=\"0.5\"> x </progress>", "<meter style=\"width:20px;height:9px\" value=\"0.5\"> x </meter>",
        "<img width=\"20\" height=\"9\" src=\"data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2220%22 height=%229%22%3E%3Crect width=%2220%22 height=%229%22 fill=%22teal%22/%3E%3C/svg%3E\">",
    ];

    public static TheoryData<string, string> Texts
    {
        get
        {
            var texts = new TheoryData<string, string>();
            foreach (string nothing in Nothings)
            {
                foreach (string page in (string[])["one * two", "one *two", "one* two", "<span>one</span> *<span>two</span>", "<span>one</span>* <span>two</span>", "<span>one *</span> two", "one <span>* two</span>", " * one * two * "])
                    texts.Add("one two", page.Replace("*", nothing));
                texts.Add("onetwo", $"one{nothing}two");
                texts.Add("one<br>two", $" {nothing} one {nothing} <br> {nothing} two {nothing} ");
            }

            foreach (string letter in Letters)
            {
                texts.Add($"one&nbsp;{letter}&nbsp;two", $"one {letter} two");
                texts.Add($"one&nbsp;{letter}&nbsp;two", $"<span>one </span>{letter}<span> two</span>");
                texts.Add($"one&nbsp;{letter}two", $"<span>one </span> {letter}two");
                texts.Add($"one{letter}&nbsp;two", $"one{letter} <span> two</span>");
                texts.Add($"{letter}&nbsp;two", $" <span> </span>{letter} two");
            }

            return texts;
        }
    }

    [Theory]
    [MemberData(nameof(Texts))]
    [InlineData("one two", "one <span> two</span>")]
    [InlineData("one two", "<span>one </span> two")]
    [InlineData("one two", "<span>one </span><span> two</span>")]
    [InlineData("one two", "<span><span>one </span></span> <span> two</span>")]
    [InlineData("one two three", "one\n<span>\n two\n</span>\n three")]
    [InlineData("one two", "\n\t one \t\r\n two\n")]
    [InlineData("one two", "one<span> </span>two")]
    [InlineData("one two", "one <span><span></span> </span> two")]
    [InlineData("one two", "<span style=\"white-space:nowrap\">one </span> two")]
    [InlineData("one two", "<span style=\"white-space:pre-line\">one </span> two")]
    [InlineData("one two", "one <span style=\"white-space:pre-line\"> two</span>")]
    [InlineData("one<br>two", "<span style=\"white-space:pre-line\">one \n </span> two")]
    [InlineData("one<br>two", "one <span style=\"white-space:pre-line\"> \n two</span>")]
    [InlineData("one<br>two", "<span style=\"white-space:pre-line\">one\n</span> two")]
    [InlineData("one<br>two", "<span style=\"white-space:pre\">one\n</span> two")]
    [InlineData("one&nbsp;&nbsp;two", "one <span style=\"white-space:pre\"> two</span>")]
    [InlineData("one&nbsp;&nbsp;two", "<span style=\"white-space:pre\">one </span> two")]
    [InlineData("one&nbsp;&nbsp;two", "one <span style=\"white-space:pre-wrap\"> two</span>")]
    [InlineData("one&nbsp;&nbsp;two", "one&nbsp; two")]
    [InlineData("one<div>two</div>three", " one <div> two </div> <span> </span> three ")]
    [InlineData("<b>one</b>&nbsp;two", "<b>one</b><b hidden> </b> two")]
    [InlineData("<u>one</u>&nbsp;<u>two</u>", "<u>one</u> <u></u> <u>two</u>")]
    [InlineData("one <svg width=\"20\" height=\"9\" style=\"background:#c33\"></svg> two", "one <svg width=\"20\" height=\"9\" style=\"background:#c33\"> x </svg> two")]
    public void One_Blank_Shows_Where_There_Are_Several(string expected, string page) => AssertAlike(Lines(expected), Lines(page));

    /// <summary>A blank at the end takes no room, so that what is on the right or in the middle does not move for it.</summary>
    [Theory]
    [InlineData("one <span> </span>")]
    [InlineData("<span> one </span> <script>x</script> ")]
    [InlineData("<span> </span> one <span hidden>x</span> ")]
    public void The_End_Of_A_Line_Is_Where_Its_Last_Word_Ends(string text)
    {
        AssertAlike(Lines("one", "text-align:right"), Lines(text, "text-align:right"));
        AssertAlike(Lines("one", "text-align:center"), Lines(text, "text-align:center"));
        AssertAlike(Lines("one", "float:left;background:#fd6"), Lines(text, "float:left;background:#fd6"));
    }

    /// <summary>The blank belongs to the element that it is in. Another one that begins with a blank as well begins behind it.</summary>
    [Theory]
    [InlineData("one&nbsp;<b style=\"background:#fd6\">two</b>", "one <b style=\"background:#fd6\"> two</b>")]
    [InlineData("one&nbsp;<u>two</u>", "one <u> two</u>")]
    public void The_First_Blank_Is_The_One_That_Stays(string expected, string page) => AssertAlike(Lines(expected), Lines(page));

    /// <summary>Between the cells of a table and the items of a flex box or a grid no blank shows, even if the page keeps all others.</summary>
    [Theory]
    [InlineData("normal")]
    [InlineData("pre")]
    [InlineData("pre-wrap")]
    [InlineData("pre-line")]
    [InlineData("break-spaces")]
    public void Between_Cells_And_Items_There_Is_None(string whiteSpace)
    {
        string box = Box("30x14", "#c33"), other = Box("40x14", "#36c");
        foreach (string page in (string[])
        [
            $"<table style=\"border-spacing:0\">*<thead>*<tr>*<td style=\"padding:0\">{box}</td>*<td style=\"padding:0\">{other}</td>*</tr>*</thead>*<tbody>*<tr>*<td style=\"padding:0\">{other}</td>*</tr>*</tbody>*<tfoot>*<tr><td>{box}</td>*</tr>*</tfoot>*</table>",
            $"<div style=\"display:table\">*<div style=\"display:table-row\">*<div style=\"display:table-cell\">{box}</div>*<div style=\"display:table-cell\">{other}</div>*</div>*</div>",
            $"<div style=\"display:inline-table;vertical-align:top\">*<div style=\"display:table-row\">*<div style=\"display:table-cell\">{box}</div>*</div>*</div>",
            $"<div style=\"display:flex\">*{box}*{other}*</div>",
            $"<div style=\"display:flex;flex-direction:column\">*{box}*{other}*</div>",
            $"<div style=\"display:inline-flex;vertical-align:top\">*{box}*{other}*</div>",
            $"<div style=\"display:grid;grid-template-columns:50px 50px\">*{box}*{other}*{box}*</div>",
        ])
        {
            AssertAlike(Lines(page.Replace("*", ""), $"white-space:{whiteSpace}"), Lines(page.Replace("*", "\n \t"), $"white-space:{whiteSpace}"));
        }
    }

    /// <summary>The page in a frame is one of its own.</summary>
    [Fact]
    public void A_Frame_Has_Lines_Of_Its_Own()
    {
        Assert.Equal(["one 0", "two 1"], WordsInFrame("one<br>two"));
        Assert.Equal(["one 0", "two 0"], WordsInFrame("<b>one</b> <script>x</script><b>two</b>"));
        Assert.Equal(["one 0", "two 0", "three 1"], WordsInFrame("one <i style=\"float:right\"></i> two<div>three</div>"));
    }

    private static string Lines(string text, string style = "") =>
        $"<div style=\"width:150px;font:14px/20px sans-serif\"><div style=\"{style}\">{text}</div></div>";

    /// <summary>The words that a frame shows of a page, each with the number of its line.</summary>
    private static IEnumerable<string> WordsInFrame(string body)
    {
        var outer = Broiler.Dom.Html.HtmlDocumentParser.ParseDocument("<!DOCTYPE html><body style=\"margin:0\"><iframe style=\"border:0;width:180px;height:90px\"></iframe>").Document;
        var inner = Broiler.Dom.Html.HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><body style=\"margin:0;font:14px/20px sans-serif\">{body}").Document;
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new(Width, Height), ContentDocumentResolver = element => element.LocalName == "iframe" ? inner : null };
        TestContent.SetDocument(container, outer, null, "about:blank");
        container.PerformLayout();
        return [.. container.CreateDisplayList().Items.OfType<Broiler.Layout.IR.DrawTextItem>().Where(static item => !string.IsNullOrWhiteSpace(item.Text)).Select(static item => $"{item.Text.Trim()} {(int)(item.Bounds.Y / 20)}")];
    }
}
