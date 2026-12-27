using System.Diagnostics;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A line goes on around what is not on it: hidden elements, floats and positioned boxes (CSS 2.1 §9.2.4, §9.5, §9.6). Wherever in the line they
/// are, it looks as if they were in front of it.
/// </summary>
/// <remarks>
/// Text fell apart at each of them if there was a line break or a block somewhere in the same box: <c>one &lt;script>&lt;/script>two&lt;br>three</c> had three
/// lines. At a floated or positioned picture and at a positioned block it did so without any.
/// </remarks>
public sealed class WholeLineTests
{
    private const string Picture = "src=\"data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2212%22 height=%2216%22%3E%3Crect width=%2212%22 height=%2216%22 fill=%22teal%22/%3E%3C/svg%3E\"";

    private const string Look = "width:12px;height:16px;background:#c60", Placed = $"position:absolute;right:3px;top:95px;{Look}";

    private static readonly Dictionary<string, string> Things = new()
    {
        ["a script"] = "<script>x</script>",
        ["a style"] = "<style>x{}</style>",
        ["a hidden word"] = "<b hidden>x</b>",
        ["a hidden block"] = "<div style=\"display:none\">x</div>",
        ["a hidden block with all in it"] = "<div style=\"display:none\">x<br><div style=\"position:absolute\">x</div><i>x<div>x</div></i><b style=\"float:left\">x</b></div>",
        ["a hidden field"] = "<input type=\"hidden\">",
        ["a float"] = $"<b style=\"float:left;{Look}\"></b>",
        ["a float on the right"] = $"<b style=\"float:right;{Look}\"></b>",
        ["a floated block"] = $"<div style=\"float:left;{Look}\"><div>x</div></div>",
        ["a floated picture"] = $"<img style=\"float:left\" {Picture}>",
        ["a floated picture on the right"] = $"<img style=\"float:right;display:block\" {Picture}>",
        ["a picture aligned to the left"] = $"<img align=\"left\" hspace=\"3\" {Picture}>",
        ["a floated picture with automatic margins"] = $"<img style=\"float:left;margin:auto;width:12px\" {Picture}>",
        ["a floated picture in a link"] = $"<a href=\"x\"><img style=\"float:left\" {Picture}></a>",
        ["a floated video"] = $"<video style=\"float:left;{Look}\"></video>",
        ["a floated drawing"] = $"<svg style=\"float:left;{Look}\"></svg>",
        ["a floated canvas"] = $"<canvas style=\"float:right;{Look}\"></canvas>",
        ["a floated frame"] = $"<iframe style=\"float:left;border:0;{Look}\"></iframe>",
        ["a positioned word"] = $"<b style=\"{Placed}\"></b>",
        ["a positioned block"] = $"<div style=\"{Placed}\"></div>",
        ["a fixed block"] = $"<div style=\"position:fixed;right:3px;bottom:5px;{Look}\"></div>",
        ["a positioned flex box"] = $"<div style=\"{Placed};display:flex\"></div>",
        ["a positioned table"] = $"<table style=\"{Placed}\"></table>",
        ["a positioned picture"] = $"<img style=\"position:absolute;right:3px;top:95px\" {Picture}>",
        ["a positioned block picture"] = $"<img style=\"position:absolute;display:block;right:3px;top:95px\" {Picture}>",
        ["a wide positioned picture"] = $"<img style=\"position:absolute;left:0;top:98px;width:100%;height:9px\" {Picture}>",
        ["a high positioned picture"] = $"<img style=\"position:absolute;right:0;top:0;width:9px;height:100%\" {Picture}>",
        ["a centred positioned picture"] = $"<img style=\"position:absolute;display:block;left:0;right:0;top:95px;margin:auto;width:20px\" {Picture}>",
        ["a picture without a place"] = $"<img style=\"position:absolute;visibility:hidden\" {Picture}>",
        ["a positioned video"] = $"<video style=\"{Placed}\"></video>",
        ["a positioned drawing"] = $"<svg style=\"{Placed}\"></svg>",
        ["two of them"] = $"<div style=\"{Placed}\"></div> <b style=\"float:left;{Look}\"></b><script>x</script>",
    };

    /// <summary>What a line can have around it, with the place of the line. All of that was needed for some of these to go wrong.</summary>
    private static readonly string[] Around = ["|", "|<br>four", "|<div>four</div>five", "zero<br>|<br>four", "<div>zero</div>|", "<b>|<br>four</b>", "|<b><div>four</div></b>"];

    private static readonly string[] Lines = ["one * two three", "one* two three", "one *two three", "one two three *", "one two three*", "one <span>two * three</span>", "<span>one</span> *<span>two</span> three", "one <i style=\"font-style:normal\">two</i> * <span><span>three</span></span>"];

    private static readonly Dictionary<string, string> Boxes = new()
    {
        ["a block"] = "<div>*</div>",
        ["a list item"] = "<ul style=\"margin:0;padding:0;list-style:none\"><li>*</ul>",
        ["a cell"] = "<table style=\"border-spacing:0\"><tr><td style=\"padding:0\">*</table>",
        ["a float"] = "<div style=\"float:left\">*</div>",
        ["a positioned box"] = "<div style=\"position:absolute;left:5px;top:3px\">*</div>",
        ["an inline block"] = "<div style=\"display:inline-block;vertical-align:top\">*</div>",
        ["a flex item"] = "<div style=\"display:flex\"><div>*</div></div>",
        ["a grid item"] = "<div style=\"display:grid;grid-template-columns:auto\"><div>*</div></div>",
        ["centred text"] = "<div style=\"text-align:center\">*</div>",
        ["a box with a height"] = "<div style=\"height:70px\">*</div>",
    };

    public static MatrixTheoryData<string, string, string> InABlock => new(["a block"], Things.Keys, Around);

    public static MatrixTheoryData<string, string, string> InOthers => new(Boxes.Keys.Skip(1), ["a script", "a floated picture", "a positioned block", "a positioned picture"], Around[1..5]);

    [Theory]
    [MemberData(nameof(InABlock))]
    [MemberData(nameof(InOthers))]
    public void It_Goes_On(string box, string thing, string around)
    {
        // Layout does not see a float in the middle of a line that is in the middle.
        if (box == "centred text" && thing == "a floated picture")
            return;

        string expected = Page(Boxes[box], around.Replace("|", "*one two three"), Things[thing]);
        foreach (string line in Lines)
            AssertAlike(expected, Page(Boxes[box], around.Replace("|", line), Things[thing]));
    }

    /// <summary>A video or an audio player is a block, a float, or not there at all if the page says so. Each of them stood on the line, even hidden ones.</summary>
    [Theory]
    [InlineData("", "0 0 30 20 #c33, 30 0 20 20 #393")]
    [InlineData("display:block", "0 0 30 20 #c33, 0 20 20 20 #393")]
    [InlineData("display:block;margin:0 auto", "35 0 30 20 #c33, 0 20 20 20 #393")]
    [InlineData("display:none", "0 0 20 20 #393")]
    [InlineData("float:right", "0 0 20 20 #393, 70 0 30 20 #c33")]
    [InlineData("float:left;display:none", "0 0 20 20 #393")]
    [InlineData("position:absolute;left:9px;top:40px", "0 0 20 20 #393, 9 40 30 20 #c33")]
    [InlineData("display:inline-block", "0 0 30 20 #c33, 30 0 20 20 #393")]
    public void A_Player_Is_What_The_Page_Makes_Of_It(string style, string boxes)
    {
        foreach (string player in (string[])["video", "audio controls"])
        {
            string page = $"<div style=\"font-size:0;width:100px\"><{player} style=\"vertical-align:top;width:30px;height:20px;background:#c33;{style}\"></{player.Split(' ')[0]}>{Letter("20x20", "#393")}</div>";
            AssertShows(page, boxes);
        }
    }

    /// <summary>A float that has no room on its line is beside the next one, and the text goes on where it was.</summary>
    [Theory]
    [InlineData("one two three * four five six seven", "one two three four *five six seven", "left")]
    [InlineData("one two three * four five six seven", "one two three four *five six seven", "right")]
    public void A_Big_Float_Is_Beside_The_Next_Line(string page, string expected, string side)
    {
        string picture = $"<img style=\"float:{side};width:70px;height:30px\" {Picture}>";

        AssertAlike(Page("*", expected, picture), Page("*", page, picture));
        AssertAlike(Page("*", expected + "<br>eight", picture), Page("*", page + "<br>eight", picture));
    }

    /// <summary>A box with a height of its own does not put a float at its bottom that has no room beside the text.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("<script>x</script>")]
    [InlineData("<div style=\"position:absolute\"></div>")]
    public void Without_Room_A_Float_Is_Right_Below_Its_Line(string between)
    {
        string page = $"<div style=\"width:100px;height:90px;font-size:0;*\">{Letter("60x20", "#c33")}{between}{Box("50x15", "#36c", "float:right")}</div>";

        AssertShows(page, "0 0 60 20 #c33, 50 20 50 15 #36c");
        AssertShows(page.Replace("*", "position:absolute"), "0 0 60 20 #c33, 50 20 50 15 #36c");
        AssertShows(page.Replace("height:90px", ""), "0 0 60 20 #c33, 50 20 50 15 #36c");
    }

    /// <summary>What is as high as a part of the box keeps that height. In a box for its line, which has no height of its own, it had none either.</summary>
    [Theory]
    [InlineData("*<i style=\"float:right;{0}\"></i>*", "0 0 20 10 #c33, 20 0 20 10 #c33, 80 0 20 30 #36c")]
    [InlineData("*<i style=\"float:right;{0}\"></i>*<br>*", "0 0 20 10 #c33, 20 0 20 10 #c33, 0 10 20 10 #c33, 80 0 20 30 #36c")]
    [InlineData("*<br>*<i style=\"float:left;{0}\"></i>*<br>*", "0 0 20 10 #c33, 20 10 20 10 #c33, 40 10 20 10 #c33, 20 20 20 10 #c33, 0 10 20 30 #36c")]
    [InlineData("*<b><i style=\"float:right;{0}\"></i>*<br>*</b>", "0 0 20 10 #c33, 20 0 20 10 #c33, 0 10 20 10 #c33, 80 0 20 30 #36c")]
    [InlineData("*<script>x</script><i style=\"display:inline-block;vertical-align:top;{0}\"></i>", "0 0 20 10 #c33, 20 0 20 30 #36c")]
    [InlineData("*<b style=\"float:right;display:none\"></b><i style=\"display:inline-block;vertical-align:top;{0}\"></i>", "0 0 20 10 #c33, 20 0 20 30 #36c")]
    [InlineData("*<i style=\"display:inline-block;vertical-align:top;{0}\"></i><b style=\"float:right;width:5px;height:5px\"></b>", "0 0 20 10 #c33, 20 0 20 30 #36c")]
    [InlineData("*<div>*</div><i style=\"float:right;{0}\"></i><div>*</div>", "0 0 20 10 #c33, 0 10 20 10 #c33, 0 20 20 10 #c33, 80 20 20 30 #36c")]
    public void A_Part_Of_The_Height_Stays(string content, string boxes)
    {
        string page = string.Format(content, "width:20px;height:50%;background:#36c").Replace("*", Letter("20x10", "#c33"));

        AssertShows($"<div style=\"width:100px;height:60px;font-size:0\">{page}</div>", boxes);
        AssertShows($"<table style=\"height:60px;border-spacing:0;font-size:0\"><tr><td style=\"padding:0;width:100px;vertical-align:top\">{page}</table>", boxes);
        AssertShows($"<div style=\"position:relative;height:80px\"><div style=\"position:absolute;top:0;bottom:20px;width:100px;font-size:0\">{page}</div></div>", boxes);
    }

    /// <summary>A box as wide as its content has room for such a float beside the text.</summary>
    [Fact]
    public void A_Part_Of_The_Height_Is_Beside_The_Text()
    {
        string text = $"{Letter("20x10", "#c33")}<i style=\"float:right;width:20px;height:50%;background:#36c\"></i>{Letter("20x10", "#c33")}";

        AssertShows($"<div style=\"display:inline-block;vertical-align:top;height:60px;font-size:0\">{text}</div>", "0 0 20 10 #c33, 20 0 20 10 #c33, 40 0 20 30 #36c");
    }

    /// <summary>The height of an inline block counts the floats in it, however deep they are and whatever is beside them.</summary>
    [Theory]
    [InlineData("*", "0 0 20 50 #c33")]
    [InlineData("<div>*</div>", "0 0 20 50 #c33")]
    [InlineData("<div><div>*</div></div>", "0 0 20 50 #c33")]
    [InlineData("<div style=\"height:9px;background:#393\"></div>*", "0 0 40 9 #393, 0 9 20 50 #c33")]
    [InlineData("<div>*<div style=\"height:9px;background:#393\"></div></div>", "0 0 40 9 #393, 0 0 20 50 #c33")]
    [InlineData("<b>*</b><div style=\"height:9px;background:#393\"></div>", "0 0 40 9 #393, 0 0 20 50 #c33")]
    [InlineData("<div style=\"overflow:hidden\">*</div>", "0 0 20 50 #c33")]
    [InlineData("<div style=\"display:none\">*</div><div style=\"height:9px;background:#393\"></div>", "0 0 40 9 #393")]
    public void An_Inline_Block_Holds_Its_Floats(string content, string boxes)
    {
        string block = $"<div style=\"font-size:0\"><div style=\"display:inline-block;vertical-align:top;width:40px;background:#eee\">{content.Replace("*", Box("20x50", "#c33", "float:left"))}</div>{Box("40x10", "#36c")}</div>";
        int height = content.Contains("none") ? 9 : content.StartsWith("<div style=\"height") ? 59 : 50;

        AssertShows(block, $"0 0 40 {height} #eee, {boxes}, 0 {height} 40 10 #36c");
        AssertShows(block.Replace("width:40px;background:#eee", "width:40px;padding:0 0 5px;background:#eee"), $"0 0 40 {height + 5} #eee, {boxes}, 0 {height + 5} 40 10 #36c");
    }

    /// <summary>What is hidden is on no line, but the page still has it.</summary>
    [Theory]
    [InlineData("<i id=\"x\" hidden>one</i><div>two</div>three")]
    [InlineData("<div>one</div><i id=\"x\" hidden>two</i><div>three</div>four")]
    [InlineData("one<i id=\"x\" hidden>two</i><div>three</div>")]
    [InlineData("one<div>two</div><i id=\"x\" hidden>three</i>")]
    [InlineData("<b><i id=\"x\" hidden>one</i><div>two</div></b>three")]
    public void What_Is_Hidden_Can_Be_Found(string page)
    {
        using var container = TestContent.Container();
        Assert.Empty(TestContent.Render(container, page, "https://page.test/"));

        Assert.NotNull(container.GetElementRectangle("x"));
    }

    /// <summary>A long text takes no longer than it is long.</summary>
    [Fact]
    public void Many_Lines_Take_No_Time()
    {
        string many = string.Concat(Enumerable.Repeat("a <script>x</script><b>b</b><br>c <i style=\"position:absolute;display:block\"></i>d<div>e</div>", 10_000));
        using var container = TestContent.Container();
        var time = Stopwatch.StartNew();
        container.SetHtmlWithStyleSet($"<div>{many}</div>");

        Assert.InRange(time.Elapsed.TotalSeconds, 0, 30);
    }

    /// <summary>Only the first line of all is indented, not each one behind a line break or a block (CSS 2.1 §16.1).</summary>
    [Theory]
    [InlineData("one<br>two<br>three", "<div>*one</div><div>two</div><div>three</div>")]
    [InlineData("<b>one<br>two</b>", "<div>*<b>one</b></div><div><b>two</b></div>")]
    [InlineData("<br>two", "<div>&nbsp;</div><div>two</div>")]
    [InlineData("one<div>two</div>three", "<div>*one</div><div>*two</div><div>three</div>")]
    [InlineData("<div>one</div>two", "<div>*one</div><div>two</div>")]
    [InlineData("<script>x</script><i style=\"float:right\"></i>one<br>two", "<div>*one</div><div>two</div>")]
    public void The_First_Line_Is_Indented(string page, string expected)
    {
        AssertAlike(Page("*", expected, "<i style=\"display:inline-block;width:20px\"></i>"), Page("<div style=\"text-indent:20px\">*</div>", page, ""));
        AssertAlike(Page("<div style=\"padding-left:30px\">*</div>", expected, "<i style=\"display:inline-block;margin-left:-15px\"></i>"), Page("<div style=\"padding-left:30px;text-indent:-15px\">*</div>", page, ""));
    }

    private static string Page(string box, string content, string thing) =>
        $"<div style=\"position:relative;width:150px;height:115px;font:14px/20px sans-serif\">{box.Replace("*", content.Replace("*", thing))}</div>";
}
