namespace Broiler.HTML.Tests;

/// <summary>
/// HTML §15.3.8 (Tables): the default style sheet has a <c>&lt;table&gt;</c> <c>box-sizing: border-box</c>, and a zero in its
/// <c>width</c> attribute is no width.
/// </summary>
/// <remarks>
/// The style sheet left the first out, and what is around a table went by that: a float around one with
/// <c>width: 100px</c> and 10px borders was 120px wide, and the table in it 100px. The sizes are those of Chromium 159.
/// </remarks>
public sealed class TableWidthTests
{
    /// <summary>The <c>width</c> of a table has its borders and padding in it, also to the box around it.</summary>
    [Theory]
    [InlineData("width: 100px", 100)]
    [InlineData("width: 100px; border: 10px solid", 100)]
    [InlineData("width: 100px; border: 10px solid; padding: 5px", 100)]
    [InlineData("width: 100px; border: 10px solid; border-collapse: collapse", 100)]
    // An author can still have it be that of the content box.
    [InlineData("width: 100px; border: 10px solid; box-sizing: content-box", 120)]
    public void A_Box_Around_A_Table_Is_As_Wide_As_Its_Width(string style, float width)
    {
        // That of 0.1.0-preview.28 adds the borders to a width whatever the box-sizing is, here also for a table.
        Assert.SkipUnless(WidthOfFloatAround("<div style=\"width: 100px; border: 10px solid; box-sizing: border-box\">x</div>") == 100,
            "This Broiler.Layout measures a box without its box-sizing.");

        Assert.Equal(width, WidthOfFloatAround($"<table style=\"{style}\"><tr><td>x</table>"));

        static float WidthOfFloatAround(string content)
        {
            using var page = FieldPage.Of($"<div id=\"float\" style=\"float: left\">{content}</div>");
            return page.Bounds("float").Width;
        }
    }

    /// <summary>What comes after a table in a flex row starts where the table ends.</summary>
    [Fact]
    public void An_Item_After_A_Table_Starts_Where_The_Table_Ends()
    {
        using var page = FieldPage.Of(
            "<div style=\"display: flex\"><table id=\"table\" style=\"width: 100px; border: 10px solid\"><tr><td>x</table><div id=\"next\">y</div></div>");

        Assert.Equal(100, page.Bounds("table").Width);
        Assert.Equal(page.Bounds("table").Right, page.Bounds("next").X);
    }

    /// <summary>A zero is no width, whatever comes after it. The words stay on one line.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("0%")]
    [InlineData("0px")]
    [InlineData(" 00.0 ")]
    [InlineData("0*")]
    public void A_Zero_In_The_Attribute_Is_No_Width(string width)
    {
        using var page = FieldPage.Of(
            $"<table id=\"zero\" width=\"{width}\"><tr><td>some words</table><table id=\"none\"><tr><td>some words</table>");

        Assert.Equal(page.Bounds("none").Size, page.Bounds("zero").Size);
    }

    /// <summary>Any other number is one, however small. The words are on two lines.</summary>
    [Theory]
    [InlineData("1")]
    [InlineData("0.5")]
    [InlineData("1%")]
    public void Another_Number_In_The_Attribute_Is_A_Width(string width)
    {
        using var page = FieldPage.Of(
            $"<table id=\"small\" width=\"{width}\"><tr><td>some words</table><table id=\"none\"><tr><td>some words</table>");

        Assert.True(page.Bounds("small").Width < page.Bounds("none").Width - 5);
        Assert.True(page.Bounds("small").Height > page.Bounds("none").Height + 5);
    }
}
