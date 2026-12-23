using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The colours in <c>bgcolor</c>, <c>bordercolor</c> and the <c>color</c> of a <c>&lt;font&gt;</c>, by the HTML
/// Standard's rules for parsing a legacy colour value.
/// </summary>
/// <remarks>
/// They were taken for CSS, so a cell with <c>bgcolor="ffcc00"</c> was black, and the black text in it could not be read.
/// The expected colours are Chromium's.
/// </remarks>
public sealed class LegacyColorAttributeTests
{
    [Theory]
    [InlineData("#ffcc00", "ffcc00")]
    [InlineData("ffcc00", "ffcc00")]
    [InlineData("FFCC00", "ffcc00")]
    [InlineData("\n #FFCC00\t", "ffcc00")]
    // Three digits are doubled with the # alone. Without it each is a colour's only one.
    [InlineData("#fc0", "ffcc00")]
    [InlineData("fc0", "0f0c00")]
    // The names are those of CSS, without its system colours.
    [InlineData("tan", "d2b48c")]
    [InlineData(" LightGrey ", "d3d3d3")]
    [InlineData("rebeccapurple", "663399")]
    [InlineData("ButtonFace", "b000ce")]
    [InlineData("currentcolor", "c0e000")]
    // Whatever else it is, it is a colour. What is no digit is 0.
    [InlineData("light blue", "000be0")]
    [InlineData("chucknorris", "c00000")]
    [InlineData("rgb(255,0,0)", "002500")]
    [InlineData("#0000ff;", "00ff00")]
    [InlineData("\U0001F600\U0001F600ff", "0000ff")]
    [InlineData("#", "000000")]
    [InlineData(" ", "000000")]
    // Any number of digits is cut into three, and of each part the first two count, after the zeros all three have.
    [InlineData("#1", "010000")]
    [InlineData("#fffff", "fffff0")]
    [InlineData("#ff0000ff", "ff00ff")]
    [InlineData("123456789", "124578")]
    [InlineData("001002003", "010203")]
    // Of more than eight digits it is the last eight, before the zeros go.
    [InlineData("900000012900000340900005600", "000356")]
    public void Any_Text_Is_A_Colour(string value, string expected)
    {
        Assert.Equal(expected, Background($"bgcolor=\"{value}\""));
        Assert.Equal(expected, Text($"<font color=\"{value}\">marker</font>"));
        Assert.Equal(expected, Border($"bordercolor=\"{value}\""));
    }

    /// <summary>Of a very long one the first 128 characters count.</summary>
    [Theory]
    [InlineData(4, "ef45ab")]
    [InlineData(8, "34ef9a")]
    [InlineData(9, "34ef9a")]
    public void It_Can_Be_Of_Any_Length(int times, string expected) =>
        Assert.Equal(expected, Background($"bgcolor=\"{string.Concat(Enumerable.Repeat("0123456789abcdef", times))}\""));

    [Theory]
    [InlineData("")]
    [InlineData("transparent")]
    [InlineData(" Transparent ")]
    public void Without_A_Colour_The_Attribute_Does_Nothing(string value)
    {
        Assert.Equal(Background(""), Background($"bgcolor=\"{value}\""));
        Assert.Equal("ff0000", Text($"<div style=\"color: red\"><font color=\"{value}\">marker</font></div>"));
        Assert.Equal(Border(""), Border($"bordercolor=\"{value}\""));
    }

    /// <summary>It is a hint: the page's own CSS comes before it.</summary>
    [Fact]
    public void The_Pages_Css_Overrides_It()
    {
        Assert.Equal("00ff00", Background("bgcolor=\"ffcc00\" style=\"background-color: lime\""));
        Assert.Equal("00ff00", Text("<style>font { color: lime }</style><font color=\"ffcc00\">marker</font>"));
    }

    /// <summary>
    /// Other elements than <c>&lt;font&gt;</c> have a <c>color</c> of another kind. The rules would make a green of this one.
    /// </summary>
    [Fact]
    public void A_Component_Does_Not_Get_The_Colour_Of_A_Word() =>
        Assert.NotEqual("00a000", Text("<my-button color=\"primary\">marker</my-button>"));

    private static string Background(string attributes) =>
        Hex(Boxes(Layout($"<table><tr><td {attributes}>marker</td></tr></table>")).First(static box => box.Style.TagName == "td").Style.ActualBackgroundColor);

    private static string Border(string attributes) =>
        Hex(Boxes(Layout($"<table border=\"3\" {attributes}><tr><td>marker</td></tr></table>")).First(static box => box.Style.TagName == "table").Style.ActualBorderTopColor);

    private static string Text(string body) =>
        Hex(Boxes(Layout(body)).SelectMany(static box => box.Lines ?? []).SelectMany(static line => line.Inlines).Single(static text => text.Text == "marker").Style.ActualColor);

    private static string Hex(BColor color) => color.A == 255 ? $"{color.R:x2}{color.G:x2}{color.B:x2}" : $"{color.A:x2} of {color.R:x2}{color.G:x2}{color.B:x2}";

    private static Fragment Layout(string body)
    {
        using var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
        };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><html><body>" + body + "</body></html>", null, "about:blank");
        container.PerformLayout();
        return container.LatestFragmentTree ?? throw new InvalidOperationException("No fragment tree.");
    }

    private static IEnumerable<Fragment> Boxes(Fragment fragment) =>
        fragment.Children.SelectMany(Boxes).Prepend(fragment);
}
