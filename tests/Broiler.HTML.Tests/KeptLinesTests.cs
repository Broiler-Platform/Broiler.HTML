using Broiler.HTML.Core.Entities;
using Broiler.Layout.IR;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A line break in preformatted text does what a <c>&lt;br></c> does (CSS Text 3 §5.1). So a box that is as wide as its content is as wide as
/// the widest line.
/// </summary>
/// <remarks>It was as wide as all lines in a row: the column with the numbers beside some code, a tooltip, or a bubble in a chat.</remarks>
public sealed class KeptLinesTests
{
    /// <summary>Boxes that are as wide as what is in them, or lie in such a box, and a block that is not.</summary>
    private static readonly Dictionary<string, string> Boxes = new()
    {
        ["a block"] = "<div style=\"background:#fd6;?\">*</div>",
        ["a float"] = "<div style=\"float:left;background:#fd6;?\">*</div>",
        ["a positioned box"] = "<div style=\"position:absolute;right:5px;top:5px;background:#fd6;?\">*</div>",
        ["a fixed box"] = "<div style=\"position:fixed;right:5px;top:5px;background:#fd6;?\">*</div>",
        ["an inline block"] = "<div style=\"display:inline-block;background:#fd6;?\">*</div>",
        ["a cell"] = "<table style=\"border-spacing:0\"><tr><td style=\"padding:0;background:#fd6;?\">*<td style=\"padding:0\">x</table>",
        ["a cell of the page"] = "<div style=\"display:table-cell;background:#fd6;?\">*</div>",
        ["a flex item"] = "<div style=\"display:flex\"><div style=\"background:#fd6;?\">*</div><div>x</div></div>",
        ["a grid item"] = "<div style=\"display:grid;grid-template-columns:auto 1fr\"><div style=\"background:#fd6;?\">*</div><div>x</div></div>",
        ["a block as wide as its content"] = "<div style=\"width:fit-content;background:#fd6;?\">*</div>",
        ["a legend"] = "<fieldset style=\"border:0;margin:0;padding:0\"><legend style=\"padding:0;background:#fd6;?\">*</legend></fieldset>",
        ["a block in a float"] = "<div style=\"float:left;background:#fd6\"><div style=\"?\">*</div></div>",
        ["a block in a block in a flex item"] = "<div style=\"display:flex\"><div style=\"background:#fd6\"><div><div style=\"?\">*</div></div></div><div>x</div></div>",
        ["a part of a float"] = "<div style=\"float:left;background:#fd6\"><div style=\"width:100%;?\">*</div></div>",
        ["an element in a float"] = "<div style=\"float:left;background:#fd6\"><span style=\"?\">*</span></div>",
    };

    /// <summary>Texts with lines, and the same with line breaks.</summary>
    private static readonly Dictionary<string, string> Texts = new()
    {
        ["one\ntwo\nthree four"] = "one<br>two<br>three four",
        ["one\n\ntwo\n"] = "one<br><br>two<br>",
        ["\none"] = "<br>one",
        ["<b>one</b> two\n<b>three</b> four"] = "<b>one</b> two<br><b>three</b> four",
        ["one <b>two\nthree</b> four"] = "one <b>two</b><br><b>three</b> four",
        ["one\n<i style=\"display:inline-block;width:12px;height:12px;background:#c33\"></i>\ntwo"] = "one<br><i style=\"display:inline-block;width:12px;height:12px;background:#c33\"></i><br>two",
        ["one<br>two\nthree"] = "one<br>two<br>three",
        ["<i>one\n</i>\n<b>two</b>"] = "<i>one</i><br><br><b>two</b>",
        ["<span>one\n</span><span>\n</span><span>two\n</span>"] = "one<br><br>two",
    };

    public static MatrixTheoryData<string, string, string> All => new(Boxes.Keys, Texts.Keys, ["pre", "pre-wrap", "pre-line", "break-spaces"]);

    [Theory]
    [MemberData(nameof(All))]
    public void A_Box_Is_As_Wide_As_The_Widest_Line(string box, string text, string whiteSpace) =>
        AssertAlike(Page(Boxes[box], Texts[text], "nowrap"), Page(Boxes[box], text, whiteSpace));

    /// <summary>The blanks are those of the text. Only "pre-line" does not keep them.</summary>
    [Theory]
    [InlineData("pre", "&nbsp;&nbsp;one&nbsp;&nbsp;two<br>&nbsp;three")]
    [InlineData("pre-wrap", "&nbsp;&nbsp;one&nbsp;&nbsp;two<br>&nbsp;three")]
    [InlineData("break-spaces", "&nbsp;&nbsp;one&nbsp;&nbsp;two<br>&nbsp;three")]
    [InlineData("pre-line", "one two<br>three")]
    public void Blanks_Are_Kept_Or_Not(string whiteSpace, string expected)
    {
        foreach (string box in (string[])[Boxes["a float"], Boxes["a cell"], Boxes["a block"]])
            AssertAlike(Page(box, expected, "nowrap"), Page(box, "  one  two\n three", whiteSpace));
    }

    /// <summary>"break-spaces" keeps blanks and lines wherever the text is. Layout does not know it.</summary>
    [Fact]
    public void Every_Way_To_Keep_Lines_Does_So()
    {
        foreach (string text in Texts.Keys)
            AssertAlike(Page("<div style=\"?\">*</div>", text, "pre-wrap"), Page("<div style=\"?\">*</div>", text, "break-spaces"));
    }

    /// <summary>A line break alone between two blocks makes one empty line, and not two.</summary>
    [Theory]
    [InlineData("<div>one</div>\n<div>two</div>\n", "<div>one</div><div>&nbsp;</div><div>two</div><div>&nbsp;</div>")]
    [InlineData("<div>one</div>\n\n<div>two</div>", "<div>one</div><div>&nbsp;</div><div>&nbsp;</div><div>two</div>")]
    [InlineData("<p style=\"margin:0\">one</p> \n <b>two</b>\n<div>three</div>", "<div>one</div><div>&nbsp;</div><div><b>two</b></div><div>three</div>")]
    public void Between_Blocks_It_Is_An_Empty_Line(string text, string expected)
    {
        foreach (string whiteSpace in (string[])["pre", "pre-wrap", "pre-line", "break-spaces"])
        {
            // Another blank is before the word if blanks are kept.
            string line = whiteSpace == "pre-line" ? expected : expected.Replace("<div><b>", "<div>&nbsp;<b>");

            foreach (string box in (string[])[Boxes["a block"], Boxes["a float"], Boxes["a cell"]])
                AssertAlike(Page(box, line, "normal"), Page(box, text, whiteSpace));
        }
    }

    /// <summary>A <c>&lt;br></c> behind it makes an empty line, and what floats there is not beside the text.</summary>
    [Theory]
    [InlineData("one\n<br>two", "one<br><br>two")]
    [InlineData("one\n\n<br>", "one<br><br><br>")]
    [InlineData("<b>one</b> two\n<br><b>three</b>", "<b>one</b> two<br><br><b>three</b>")]
    [InlineData("one\n\n<img style=\"float:left;width:20px;height:30px;background:#c33\">two", "one<br><br><img style=\"float:left;width:20px;height:30px;background:#c33\">two")]
    [InlineData("one\n\n<b style=\"float:right;width:20px;height:30px;background:#c33\"></b>", "one<br><br><b style=\"float:right;width:20px;height:30px;background:#c33\"></b>")]
    public void What_Is_Behind_It_Is_On_The_Next_Line(string text, string expected)
    {
        foreach (string box in (string[])[Boxes["a block"], Boxes["a float"], Boxes["a cell"]])
        {
            foreach (string whiteSpace in (string[])["pre", "pre-wrap", "pre-line"])
                AssertAlike(Page(box, expected, "nowrap"), Page(box, text, whiteSpace));
        }
    }

    /// <summary>Behind it nothing is on the line. So a positioned block is at the top of that line, and not below it.</summary>
    [Theory]
    [InlineData("one\n*two", "one<br>*two")]
    [InlineData("<b>one\n</b>*two", "<b>one</b><br>*two")]
    [InlineData("one\ntwo*", "one<br>two*")]
    public void Behind_It_The_Line_Is_Empty(string text, string expected)
    {
        const string Block = "<div style=\"position:absolute;width:30px;height:12px;background:#36c\"></div>";
        foreach (string whiteSpace in (string[])["pre", "pre-wrap", "pre-line", "break-spaces"])
        {
            foreach (string box in (string[])[Boxes["a block"], Boxes["a float"], Boxes["a cell"]])
                AssertAlike(Page(box, expected.Replace("*", Block), "normal"), Page(box, text.Replace("*", Block), whiteSpace));
        }
    }

    /// <summary>A float behind it is on the next line, also if there is a line break or a block later.</summary>
    [Theory]
    [InlineData("one\n*two<br>three", "one<br>*two<br>three")]
    [InlineData("one <b>two\n</b>*<div>three</div>", "one <b>two</b><br>*<div>three</div>")]
    [InlineData("one\ntwo * three<br>four", "one<br>two * three<br>four")]
    public void A_Float_Behind_It_Is_On_The_Next_Line(string text, string expected)
    {
        foreach (string whiteSpace in (string[])["pre", "pre-wrap", "pre-line", "break-spaces"])
        {
            foreach (string side in (string[])["left", "right"])
            {
                string thing = $"<i style=\"float:{side};width:20px;height:12px;background:#36c\"></i>";

                // Where blanks are kept there are two around the float.
                AssertAlike(Page(Boxes["a block"], expected.Replace(" * ", whiteSpace == "pre-line" ? " * " : "&nbsp;*&nbsp;").Replace("*", thing), "normal"), Page(Boxes["a block"], text.Replace("*", thing), whiteSpace));
            }
        }
    }

    /// <summary>A line needs a box of its own for that. A text that has its width from the page has none, nor has a very long one.</summary>
    [Theory]
    [InlineData("<div style=\"float:left;?\">*</div>", 3, false)]
    [InlineData("<div style=\"float:left;?\">*</div>", 1000, false)]
    [InlineData("<div style=\"float:left;?\">*</div>", 1002, true)]
    [InlineData("<div style=\"?\">*</div>", 3, true)]
    [InlineData("<div style=\"float:left;width:90px;?\">*</div>", 3, true)]
    [InlineData("<div style=\"float:left\"><div style=\"width:90px;?\">*</div></div>", 3, true)]
    [InlineData("<div style=\"display:flex\"><div style=\"width:50%;?\">*</div></div>", 3, false)]
    [InlineData("<div style=\"width:50%;?\">*</div>", 3, true)]
    public void Only_Some_Texts_Need_It(string box, int lines, bool isWhole)
    {
        string text = string.Join('\n', Enumerable.Range(1, lines));
        using var container = TestContent.Container();
        Assert.Empty(TestContent.Render(container, Page(box, text, "pre"), "https://page.test/"));

        Assert.Equal(isWhole, container.GetHtml(HtmlGenerationStyle.None).Contains("1\n2\n"));
    }

    /// <summary>The text in a field stays in one piece. The user may write another one there, and a line break is no element in it.</summary>
    [Fact]
    public void A_Field_Keeps_Its_Text()
    {
        using var container = TestContent.Container();
        Assert.Empty(TestContent.Render(container, Page("<div style=\"float:left\"><textarea id=\"x\" style=\"?\">*</textarea></div>", "one\ntwo", "pre-wrap"), "https://page.test/"));
        Assert.DoesNotContain("<br", container.GetHtml(HtmlGenerationStyle.None));

        var field = container.GetElementRectangle("x")!.Value;
        Assert.True(container.SetEditableInputValueAtDocumentPoint(new(field.X + 9, field.Y + 9), "three\nfour"));
        container.PerformLayout();

        Assert.Equal(["three", "four"], container.CreateDisplayList().Items.OfType<DrawTextItem>().Select(static item => item.Text.Trim()).Where(static word => word.Length > 0));
    }

    private static string Page(string box, string text, string whiteSpace) =>
        $"<div style=\"position:relative;width:180px;height:115px;font:14px/20px sans-serif\">{box.Replace("?", $"white-space:{whiteSpace}").Replace("*", text)}</div>";
}
