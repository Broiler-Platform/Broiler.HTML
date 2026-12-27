using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A box that is only as wide as what is in it has room for the whole line (CSS 2.1 §10.3.5, §10.3.7).
/// </summary>
/// <remarks>
/// Layout measures each child of such a box by itself. So a floated menu <c>Home &lt;a>Products&lt;/a></c> had one line for each of its links. The blank in
/// front of an icon was not counted either: every button with an icon behind its text had two lines.
/// </remarks>
public sealed class ShrunkBoxTests
{
    private const string Icon = "<i style=\"display:inline-block;width:12px;height:12px;background:#c33\"></i>", Float = "<i style=\"float:left;width:12px;height:12px;background:#c33\"></i>";

    private const string Picture = "<img src=\"data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2212%22 height=%2212%22%3E%3Crect width=%2212%22 height=%2212%22 fill=%22teal%22/%3E%3C/svg%3E\">";

    /// <summary>All kinds of boxes that are as wide as their content.</summary>
    private static readonly Dictionary<string, string> Boxes = new()
    {
        ["a float"] = "<div style=\"float:left;background:#fd6\">*</div>",
        ["a float on the right"] = "<div style=\"float:right;background:#fd6;padding:3px 8px;border:1px solid #393\">*</div>",
        ["a floated word"] = "<span style=\"float:left;background:#fd6\">*</span>",
        ["a positioned box"] = "<div style=\"position:absolute;left:5px;top:5px;background:#fd6\">*</div>",
        ["a fixed box"] = "<div style=\"position:fixed;right:5px;bottom:5px;background:#fd6\">*</div>",
        ["a positioned word"] = "one <b style=\"position:absolute;background:#fd6\">*</b>",
        ["an inline block"] = "<div style=\"display:inline-block;background:#fd6\">*</div>",
        ["a cell"] = "<table style=\"border-spacing:0\"><tr><td style=\"padding:0;vertical-align:top;background:#fd6\">*</table>",
        ["a flex item"] = "<div style=\"display:flex\"><div style=\"background:#fd6\">*</div></div>",
        ["a floated flex box"] = "<div style=\"display:flex;float:left\"><div style=\"background:#fd6\">*</div></div>",
        ["a float in a float"] = "<div style=\"float:left\"><div style=\"float:left;background:#fd6\">*</div></div>",
        ["a block as wide as its content"] = "<div style=\"width:fit-content;margin:auto;background:#fd6\">*</div>",
        ["a block as wide as it can be"] = "<div style=\"width:max-content;background:#fd6\">*</div>",
        ["a legend"] = "<fieldset style=\"border:0;margin:0;padding:0\"><legend style=\"padding:0;background:#fd6\">*</legend></fieldset>",
        ["a button"] = "<button style=\"border:0;padding:0;font:inherit;background:#fd6\">*</button>",
        ["a button that is a block"] = "<button style=\"display:block;border:0;padding:0;font:inherit;background:#fd6\">*</button>",
        ["text from top to bottom"] = "<div style=\"writing-mode:vertical-rl;background:#fd6\">*</div>",
        ["a cell with text from top to bottom"] = "<table style=\"border-spacing:0\"><tr><td style=\"padding:0\"><div style=\"writing-mode:vertical-rl;background:#fd6\">*</div></table>",
    };

    /// <summary>What can be in it, and the same as one text.</summary>
    private static readonly Dictionary<string, string> Contents = new()
    {
        ["one <span>two</span> three"] = "one two three",
        ["<span>one</span> two three"] = "one two three",
        ["one <span>two <span>three</span></span>"] = "one two three",
        ["<span>one</span> <span>two</span> <span>three</span>"] = "one two three",
        ["one <script>x</script>two <i hidden>x</i> three"] = "one two three",
        ["one <span style=\"position:absolute\"></span> two three"] = "one two three",
        ["one <div style=\"position:absolute\"></div> two three"] = "one two three",
        [$"one {Picture.Replace("<img", "<img style=\"position:absolute;left:0;top:99px\"")} two three"] = $"one two three{Picture.Replace("<img", "<img style=\"position:absolute;left:0;top:99px\"")}",
        ["one <span>two</span><br>three"] = "one two<br>three",
        ["one <span>two</span><div>three</div>"] = "one two<br>three",
        [$"one <span>two</span> {Float} three"] = $"{Float}one two three",
        [$"{Float}{Float}one <span>two</span>"] = $"<i style=\"float:left;width:24px;height:12px;background:#c33\"></i>one two",
    };

    public static MatrixTheoryData<string, string> All => new(Boxes.Keys, Contents.Keys);

    [Theory]
    [MemberData(nameof(All))]
    public void The_Line_Is_Whole(string box, string content)
    {
        // The float is beside the text only from left to right.
        if (box.Contains("text from") && content.Contains("float"))
            return;

        AssertAlike(Page(Boxes[box], Contents[content]), Page(Boxes[box], content));
    }

    /// <summary>There is room for the blank in front of what has no words, as there is if text and icon may not part.</summary>
    [Theory]
    [InlineData(Icon)]
    [InlineData(Picture)]
    [InlineData("<svg width=\"12\" height=\"12\" style=\"background:#c33\"></svg>")]
    [InlineData("<canvas width=\"12\" height=\"12\" style=\"background:#c33\"></canvas>")]
    [InlineData("<span><svg width=\"12\" height=\"12\" style=\"background:#c33\"></svg></span>")]
    [InlineData("<i style=\"display:inline-flex;width:12px;height:12px;background:#c33\"></i>")]
    [InlineData("<i style=\"display:inline-block;border-top:4px solid;border-left:4px solid transparent;border-right:4px solid transparent\"></i>")]
    public void An_Icon_Is_Beside_The_Text(string icon)
    {
        foreach (string box in Boxes.Values)
        {
            foreach (string content in (string[])["Save *", "<b>Save</b> *", "* Save", "* Save *", "Save * *", "<span>Save </span>*", "Save as *"])
            {
                string page = Page(box, content.Replace("*", icon));

                AssertAlike(Page(box, $"<span style=\"white-space:nowrap\">{content.Replace("*", icon)}</span>"), page);
                AssertAlike(Page(box, content.Replace(" *", "&nbsp;*").Replace("* ", "*&nbsp;").Replace(" </span>", "&nbsp;</span>").Replace("*", icon)), page);
            }
        }
    }

    /// <summary>A narrow box still has as many lines as its text needs.</summary>
    [Fact]
    public void Text_Goes_On_New_Lines_Where_There_Is_No_Room()
    {
        AssertAlike(Page("<div style=\"float:left;width:55px;background:#fd6\">*</div>", "one two<br>three<br>four five"), Page("<div style=\"float:left;width:55px;background:#fd6\">*</div>", "one <span>two</span> three <span>four</span> five"));
        AssertAlike(Page("<div style=\"float:left;max-width:55px;background:#fd6\">*</div>", "one two three four five"), Page("<div style=\"float:left;max-width:55px;background:#fd6\">*</div>", "one <span>two</span> three <span>four</span> five"));
        AssertAlike(Page("<div style=\"width:min-content;background:#fd6\">*</div>", "one<br>two<br>three"), Page("<div style=\"width:min-content;background:#fd6\">*</div>", "one <span>two</span> three"));
    }

    /// <summary>A float between two blocks is beside the second one, and does not make the box wider.</summary>
    [Fact]
    public void A_Float_Between_Blocks_Takes_No_Room()
    {
        const string Block = "<div style=\"width:60px;height:10px\"></div>", Size = "width:12px;height:10px";
        foreach (string box in Boxes.Values.Where(static box => !box.Contains("vertical")))
        {
            string expected = Page(box, $"<div style=\"position:relative;width:60px;height:20px\"><div style=\"position:absolute;top:10px;left:0;{Size};background:teal\"></div></div>");

            AssertAlike(expected, Page(box, $"{Block}<i style=\"float:left;{Size};background:teal\"></i>{Block}"));
            AssertAlike(expected, Page(box, $"{Block}{Picture.Replace("<img", $"<img style=\"float:left;{Size}\"")}{Block}"));
        }
    }

    /// <summary>An item in a column of a flex box is as high as the floats in it, wherever those are.</summary>
    [Theory]
    [InlineData("#*", 10)]
    [InlineData("#*#", 10)]
    [InlineData("#<div>*</div>#", 10)]
    [InlineData("*#", 0)]
    public void A_Column_Item_Is_As_High_As_The_Floats_In_It(string content, int top)
    {
        string inside = content.Replace("#", "<div style=\"width:60px;height:10px\"></div>").Replace("*", "<i style=\"float:left;width:12px;height:30px;background:teal\"></i>");
        foreach (string column in (string[])["display:flex;flex-direction:column;align-items:start", "display:inline-flex;vertical-align:top;flex-direction:column-reverse;align-items:center"])
        {
            foreach (string display in (string[])["block", "inline-block"])
                AssertShows($"<div style=\"{column}\"><div style=\"display:{display};background:#fd6\">{inside}</div></div>", $"0 0 60 {top + 30} #fd6, 0 {top} 12 30 teal");
        }
    }

    /// <summary>Inline blocks next to each other have room, too, and are as far down in the box as they are to be.</summary>
    [Theory]
    [InlineData("float:left")]
    [InlineData("position:absolute")]
    [InlineData("width:max-content")]
    [InlineData("display:inline-block;vertical-align:top")]
    public void Inline_Blocks_Are_Beside_Each_Other(string style)
    {
        string box = $"<div style=\"{style};height:40px;font-size:0\">{Letter("30x10", "#c33", "position:relative;top:50%")}{Letter("40x10", "#36c", "height:50%")}{Letter("50x10", "#393")}</div>";

        AssertShows(box, "0 20 30 10 #c33, 30 0 40 20 #36c, 70 0 50 10 #393");
    }

    /// <summary>A part of a height that is not known is none. Such a float is on the line, and has its room there, like any other.</summary>
    [Theory]
    [InlineData("a float")]
    [InlineData("a positioned box")]
    [InlineData("an inline block")]
    [InlineData("a block as wide as its content")]
    public void A_Part_Of_No_Height_Changes_Nothing(string box)
    {
        foreach (string content in (string[])["one * two", "one <b>two</b> * three", "one * two<br>three", "one<div>two * three</div>four * five"])
            AssertAlike(PageWith(content, ""), PageWith(content, "height:50%"));

        string PageWith(string content, string style) =>
            Page(Boxes[box], content.Replace("*", $"<i style=\"float:right;width:12px;background:#c33;{style}\">&nbsp;</i>"));
    }

    private static string Page(string box, string content) =>
        $"<div style=\"position:relative;width:180px;height:115px;font:14px/20px sans-serif\">{box.Replace("*", content)}</div>";
}
