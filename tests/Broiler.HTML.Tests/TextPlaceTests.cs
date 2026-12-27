using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A positioned box that the page gives no place is where it would be without its position (CSS 2.1 §10.3.7, §10.6.4): a block below the line
/// that it comes after, where the lines begin, and what is inline where the text has got to.
/// </summary>
/// <remarks>Such a block broke the line before. In an inline element it was where the text had got to, and a picture moved the text.</remarks>
public sealed class TextPlaceTests
{
    private const string Look = "width:30px;height:12px;background:#36c";

    private const string Picture = "src=\"data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2230%22 height=%2212%22%3E%3Crect width=%2230%22 height=%2212%22 fill=%22%2336c%22/%3E%3C/svg%3E\"";

    /// <summary>What such a block can be.</summary>
    private static readonly Dictionary<string, string> Blocks = new()
    {
        ["a block"] = $"<div style=\"position:absolute;{Look}\"></div>",
        ["a block with text"] = $"<div style=\"position:absolute;{Look}\"><div>&nbsp;</div></div>",
        ["an element made a block"] = $"<b style=\"position:absolute;display:block;{Look}\"></b>",
        ["a fixed one"] = $"<b style=\"position:fixed;display:block;{Look}\"></b>",
        ["a flex box"] = $"<b style=\"position:absolute;display:flex;{Look}\"></b>",
        ["a table"] = $"<table style=\"position:absolute;{Look}\"></table>",
        ["a picture"] = $"<img style=\"position:absolute;display:block\" {Picture}>",
        ["a video"] = $"<video style=\"position:absolute;display:block;{Look}\"></video>",
    };

    /// <summary>What such a box in the text can be.</summary>
    private static readonly string[] Inlines =
    [
        $"<b style=\"position:absolute;{Look}\"></b>", $"<b style=\"position:absolute;{Look}\"><i>&nbsp;</i></b>", $"<b style=\"position:absolute;display:inline-block;{Look}\"></b>",
        $"<img style=\"position:absolute;\" {Picture}>", $"<object style=\"position:absolute;\" {Picture.Replace("src=", "data=")}></object>", $"<video style=\"position:absolute;{Look}\"></video>",
    ];

    /// <summary>Lines of 20 pixels in a box 150 pixels wide, with the place of the block, and how far down it is.</summary>
    private static readonly Dictionary<string, int> Texts = new()
    {
        ["one * two"] = 20,
        ["one two*"] = 20,
        ["*one two"] = 0,
        ["<script>x</script> *one two"] = 0,
        ["one two three * four five six seven eight nine"] = 20,
        ["one two three four five six seven * eight nine"] = 40,
        ["one two three four five six seven eight nine ten eleven *"] = 60,
        ["one<br>two * three"] = 40,
        ["one *<br>two"] = 20,
        ["one<br>*two"] = 20,
        ["one<br><br>*"] = 40,
        ["<div>one</div>* two"] = 20,
        ["<div>one</div>two * three"] = 40,
        ["one *<div>two</div>three"] = 20,
        ["<div>one</div>*<div>two</div>three"] = 20,
        ["one <b>two * three</b> four"] = 20,
        ["one <b><i>*</i> two</b>"] = 20,
        ["<b>*one</b>"] = 0,
        ["one <b>two<div>three</div>four * five</b>"] = 60,
        ["<a href=\"x\">one two three four five six *</a>"] = 40,
        ["one <i style=\"display:inline-block;vertical-align:top;height:40px\"></i> * two"] = 40,
        ["one * <i style=\"display:inline-block;vertical-align:top;height:40px\"></i> two"] = 40,
        ["one <i style=\"vertical-align:10px\">two</i> * three four five six seven"] = 30,
        ["<i style=\"float:left;width:20px;height:50px\"></i>one * two"] = 20,
        ["one <i style=\"float:left;width:20px;height:50px\"></i> * two"] = 20,
        ["<i style=\"float:right;width:20px;height:50px\"></i>one two three four five six * seven"] = 40,
    };

    /// <summary>What can be around the lines, and where they begin.</summary>
    private static readonly Dictionary<string, (int Left, int Top)> Boxes = new()
    {
        ["<div>*</div>"] = (0, 0),
        ["<div style=\"width:150px;padding:7px 11px;border:2px solid #fff\">*</div>"] = (13, 9),
        ["<div style=\"text-align:center\">*</div>"] = (0, 0),
        ["<div style=\"text-align:right\">*</div>"] = (0, 0),
        ["<div style=\"text-indent:9px\">*</div>"] = (0, 0),
        ["<div style=\"height:85px\">*</div>"] = (0, 0),
        ["<div style=\"position:relative;left:9px;top:4px\">*</div>"] = (9, 4),
        ["<div style=\"position:absolute;left:9px;top:4px;width:150px\">*</div>"] = (9, 4),
        ["<div style=\"float:left;width:150px\">*</div>"] = (0, 0),
        ["<div style=\"display:inline-block;vertical-align:top;width:150px\">*</div>"] = (0, 0),
        ["<div style=\"display:flex\"><div style=\"flex:none;width:9px\"></div><div style=\"flex:none;width:150px\">*</div></div>"] = (9, 0),
        ["<ul style=\"margin:0;padding:0 0 0 14px;width:150px;list-style:none\"><li>*</ul>"] = (14, 0),
        ["<table style=\"border-spacing:0\"><tr><td style=\"padding:0 0 0 5px;width:150px;vertical-align:top\">*</table>"] = (5, 0),
    };

    public static MatrixTheoryData<string, string> OfAnyKind => new(Blocks.Keys, Texts.Keys);

    public static MatrixTheoryData<string, string> InAnyBox => new(Boxes.Keys, Texts.Keys);

    [Theory]
    [MemberData(nameof(OfAnyKind))]
    public void A_Block_Is_Below_Its_Line(string block, string text) =>
        AssertShows(Page("<div>*</div>", text, Blocks[block]), $"0 {Texts[text]} 30 12 #36c");

    [Theory]
    [MemberData(nameof(InAnyBox))]
    public void It_Is_Where_The_Lines_Begin(string box, string text) =>
        AssertShows(Page(box, text, Blocks["a block"]), $"{Boxes[box].Left} {Boxes[box].Top + Texts[text]} 30 12 #36c");

    /// <summary>The page may still say one thing: how far down it is, or how far to the side.</summary>
    [Theory]
    [InlineData("left:60px", 60, 20)]
    [InlineData("right:0", 120, 20)]
    [InlineData("top:3px", 0, 3)]
    [InlineData("bottom:0", 0, 88)]
    [InlineData("margin:5px 0 0 7px", 7, 25)]
    [InlineData("left:60px;margin-top:-5px", 60, 15)]
    [InlineData("top:3px;margin-left:8px", 8, 3)]
    [InlineData("left:60px;top:70px", 60, 70)]
    public void The_Page_Can_Say_One_Of_Both(string place, int left, int top)
    {
        foreach (string text in (string[])["one * two", "one * two<br>three", "one <b>two *</b> three", "one two three *four five six seven eight"])
        {
            AssertShows(Page("<div>*</div>", text, Blocks["a block"].Replace("absolute;", $"absolute;{place};")), $"{left} {top} 30 12 #36c");
            AssertShows(Page("<div>*</div>", text, Blocks["a picture"].Replace("absolute;", $"absolute;{place};")), $"{left} {top} 30 12 #36c");
        }
    }

    /// <summary>A box can be less high than its text, and hide the rest or scroll it. The place is below the text all the same.</summary>
    [Theory]
    [InlineData("height:20px")]
    [InlineData("height:20px;overflow:hidden")]
    [InlineData("height:30px;overflow:auto")]
    [InlineData("max-height:20px;overflow:scroll")]
    public void It_Is_Below_Text_That_Is_Longer_Than_Its_Box(string style)
    {
        string box = $"<div style=\"width:40px;{style}\">*</div>";
        AssertShows(Page(box, "one two three*", Blocks["a block"]), "0 60 30 12 #36c");
        AssertShows(Page(box, "one two <b style=\"padding:9px 0\">three</b>*", Blocks["a block"]), "0 60 30 12 #36c");
        AssertShows(Page(box, "one two <b style=\"line-height:36px\">three</b>*", Blocks["a block"]), "0 76 30 12 #36c");
        AssertShows(Page(box, "one<br><b style=\"display:inline-block;vertical-align:top;height:30px\"></b>*", Blocks["a block"]), "0 50 30 12 #36c");
    }

    /// <summary>But if there is room below the text, or nothing is cut off, it is where the text ends, whatever stands on its last line.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("height:20px")]
    [InlineData("height:70px")]
    [InlineData("height:70px;overflow:hidden")]
    [InlineData("max-height:70px;overflow:auto")]
    public void It_Is_Where_The_Text_Ends(string style)
    {
        string box = $"<div style=\"font-size:0;width:40px;{style}\">*</div>", high = "<b style=\"display:inline-block;vertical-align:middle;height:30px\"></b>";
        AssertShows(Page(box, $"{high}*", Blocks["a block"]), "0 30 30 12 #36c");
        AssertShows(Page(box, $"{high}<br>*", Blocks["a block"]), "0 30 30 12 #36c");
        AssertShows(Page(box, $"{high}<br>{high}*", Blocks["a block"]), "0 60 30 12 #36c");
    }

    /// <summary>What is inline is where the text has got to.</summary>
    [Theory]
    [InlineData("", 40, 20)]
    [InlineData("top:70px", 40, 70)]
    [InlineData("left:60px", 60, 20)]
    [InlineData("margin:3px 0 0 5px", 45, 23)]
    public void What_Is_Inline_Is_In_The_Text(string place, int left, int top)
    {
        string letter = Letter("40x20", "#fff");
        foreach (string text in (string[])["{0}{0}{0}{0}* two", "one<br>{0}*", "one<br>{0}*<br>two", "one<br><b>{0}<i>* two</i></b>", "<div>one</div>{0}*<div>two</div>", "one<br><i style=\"float:left;width:40px;height:20px\"></i>*"])
        {
            foreach (string inline in Inlines)
                AssertShows(Page("<div>*</div>", string.Format(text, letter), inline.Replace("absolute;", $"absolute;{place};")), $"{left} {top} 30 12 #36c");
        }
    }

    /// <summary>That is so for a picture as for a word, also at the end of a line that is full, and in an element that they are placed from.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("top:70px")]
    [InlineData("left:60px")]
    [InlineData("margin:3px 0 0 5px")]
    public void A_Picture_Is_Where_A_Word_Is(string place)
    {
        foreach (string text in (string[])["one * two", "*one", "one <b>two * three</b>", "one two three four five six * seven eight", "one <b style=\"position:relative\">two * three</b>", "one <b style=\"position:relative\">*</b> three"])
            AssertAlike(Page("<div>*</div>", text, $"<b style=\"position:absolute;{Look};{place}\"></b>"), Page("<div>*</div>", text, $"<img style=\"position:absolute;{place}\" {Picture}>"));
    }

    /// <summary>The items of a flex box or a grid are on no line, and what is positioned is none of them.</summary>
    [Theory]
    [InlineData("display:flex;gap:10px", "0 0 30 20 #c33, 40 0 40 20 #c33")]
    [InlineData("display:flex;justify-content:space-between", "0 0 30 20 #c33, 110 0 40 20 #c33")]
    [InlineData("display:inline-flex;gap:10px", "0 0 30 20 #c33, 40 0 40 20 #c33")]
    [InlineData("display:grid;grid-template-columns:50px 50px", "0 0 30 20 #c33, 50 0 40 20 #c33")]
    public void It_Is_No_Item(string style, string items)
    {
        foreach (string thing in Inlines.Concat(Blocks.Values.Where(static block => block.Contains("absolute"))))
        {
            string page = $"<div style=\"{style}\">{Box("30x20", "#c33")}*{Box("40x20", "#c33")}</div>";
            AssertShows(Page(page, "*", thing.Replace("absolute;", "absolute;left:20px;top:50px;")), $"{items}, 20 50 30 12 #36c");
        }
    }

    /// <summary>It moves with what it is in, also when that gets its place later.</summary>
    [Fact]
    public void It_Moves_With_Its_Lines()
    {
        string menu = $"one<div style=\"position:absolute;{Look}\"></div>";

        AssertShows(Page("*", $"<div style=\"display:flex;height:60px;align-items:center\"><div>{menu}</div></div>", ""), "0 40 30 12 #36c");
        AssertShows(Page("*", $"<table style=\"border-spacing:0\"><tr><td style=\"padding:0;width:40px;height:30px\"><td style=\"padding:0;vertical-align:bottom\">{menu}<br>two</table>", ""), "40 20 30 12 #36c");
        AssertShows(Page("*", $"<div style=\"display:grid;grid-template-columns:70px 70px\"><div>&nbsp;</div><div>{menu}</div></div>", ""), "70 20 30 12 #36c");
        AssertShows(Page("*", $"&nbsp;<br><span style=\"display:inline-block;position:relative\">{menu}<i style=\"float:left;height:50px\"></i></span>", ""), "0 40 30 12 #36c");
        AssertShows(Page("*", $"<ul style=\"margin:0;padding:0;list-style:none\"><li style=\"float:left;width:40px\">&nbsp;<li style=\"float:left\"><a href=\"x\">{menu}</a></ul>", ""), "40 20 30 12 #36c");
    }

    /// <summary>An element on the line can be what it is placed from. A positioned word knew that, even if there is nothing else in the element.</summary>
    [Theory]
    [InlineData("<b style=\"position:relative\">*</b>")]
    [InlineData("<b style=\"position:relative\">*</b><br>two")]
    [InlineData("one <b style=\"position:relative\">*</b> two")]
    [InlineData("one<br><b style=\"position:relative\">* two</b>")]
    [InlineData("one<br>two <b style=\"position:relative\">two * three</b> four")]
    [InlineData("one<br><b style=\"position:relative\"><i>two * three</i></b>")]
    [InlineData("one two three four <b style=\"position:relative\">five * six seven eight</b>")]
    public void An_Element_On_The_Line_Can_Be_What_It_Is_Placed_From(string text)
    {
        string word = Page("<div>*</div>", text, $"<b style=\"position:absolute;left:40px;top:30px;{Look}\"></b>");
        foreach (string block in Blocks.Values.Where(static block => block.Contains("absolute")))
            AssertAlike(word, Page("<div>*</div>", text, block.Replace("absolute;", "absolute;left:40px;top:30px;")));
        AssertAlike(word, Page("<div>*</div>", text, $"<img style=\"position:absolute;left:40px;top:30px\" {Picture}>"));
    }

    /// <summary>What is positioned stays in its place in the order: a later one covers it, on the same line or not.</summary>
    [Theory]
    [InlineData("display:block", "display:block")]
    [InlineData("display:block", "")]
    [InlineData("", "display:block")]
    [InlineData("display:flex", "display:inline-block")]
    public void The_Later_One_Is_Above(string first, string second)
    {
        string one = $"<b style=\"position:absolute;left:10px;top:10px;width:30px;height:30px;background:#c33;{first}\"></b>";
        string two = $"<b style=\"position:absolute;left:20px;top:20px;width:30px;height:30px;background:#36c;{second}\"></b>";
        foreach (string page in (string[])["{0}{1}", "a {0} b {1} c", "a {0}<br>{1} b", "a {0}<div>b</div>{1} c", "a <i>{0} b</i> {1}", "a {0} b <i style=\"position:relative;z-index:0\"></i>{1}"])
        {
            string shown = $"<div style=\"position:relative;color:transparent;font:14px/20px sans-serif\">{page}</div>";
            AssertShows(string.Format(shown, one, two), "10 10 30 30 #c33, 20 20 30 30 #36c");
            AssertShows(string.Format(shown, two, one), "20 20 30 30 #36c, 10 10 30 30 #c33");
        }

        // What is on the line can be positioned as well.
        AssertShows($"<div style=\"font-size:0\">{Letter("5x20", "#fff")}{one}{Letter("50x50", "#36c", "position:relative")}</div>", "10 10 30 30 #c33, 5 0 50 50 #36c");
        AssertShows($"<div style=\"font-size:0\">{Letter("5x20", "#fff")}{Letter("50x50", "#36c", "position:relative")}{one}</div>", "5 0 50 50 #36c, 10 10 30 30 #c33");
    }

    private static string Page(string box, string text, string thing) =>
        $"<style>a{{color:transparent!important;text-decoration:none}}</style><div style=\"position:relative;width:150px;height:100px;font:14px/20px sans-serif;color:transparent\">{box.Replace("*", text.Replace("*", thing))}</div>";
}
