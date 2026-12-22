using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The <c>size</c> attribute of a <c>&lt;font&gt;</c>, by the HTML Standard's rules for parsing a legacy font size
/// (§15.3.4): a number from 1 to 7 that stands for a size, or one with a sign that counts from 3.
/// </summary>
/// <remarks>
/// It was taken for a length, so the text of a page from the nineties was one to seven pixels high, and where it had
/// <c>size="-1"</c> it was not there at all. The expected sizes are Chromium's.
/// </remarks>
public sealed class FontSizeAttributeTests
{
    [Theory]
    [InlineData("1", 10)]
    [InlineData("2", 13)]
    [InlineData("3", 16)]
    [InlineData("4", 18)]
    [InlineData("5", 24)]
    [InlineData("6", 32)]
    [InlineData("7", 48)]
    [InlineData("+0", 16)]
    [InlineData("+1", 18)]
    [InlineData("+4", 48)]
    [InlineData("-1", 13)]
    [InlineData("-2", 10)]
    // There is none beyond the first and the last.
    [InlineData("0", 10)]
    [InlineData("8", 48)]
    [InlineData("+9", 48)]
    [InlineData("-9", 10)]
    // White space before the number is skipped, and what comes after it does not count.
    [InlineData(" \t\n5", 24)]
    [InlineData("5 ", 24)]
    [InlineData("2px", 13)]
    [InlineData("+1.9", 18)]
    [InlineData("1e1", 10)]
    public void A_Number_Stands_For_A_Size(string size, int pixels) =>
        Assert.Equal(WidthOf($"<span style=\"font-size: {pixels}px\">marker</span>"), WidthOf($"<font size=\"{size}\">marker</font>"));

    /// <summary>
    /// The Standard has no limit for the number, and these are past the last size like any other. Chromium takes one that
    /// is too long for an <c>int</c> for 0.
    /// </summary>
    [Theory]
    [InlineData("99999999999", 48)]
    [InlineData("+2147483647", 48)]
    [InlineData("-99999999999", 10)]
    public void A_Number_Can_Be_Of_Any_Length(string size, int pixels) =>
        A_Number_Stands_For_A_Size(size, pixels);

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("-")]
    [InlineData("+ 1")]
    [InlineData("+-1")]
    [InlineData("large")]
    [InlineData("\u00A05")]
    public void Without_A_Number_The_Size_Is_Inherited(string size) =>
        Assert.Equal(
            WidthOf("<span style=\"font-size: 30px\">marker</span>"),
            WidthOf($"<div style=\"font-size: 30px\"><font size=\"{size}\">marker</font></div>"));

    [Theory]
    // It counts from 3, whatever the size of the text around it is.
    [InlineData("<font size=\"5\"><font size=\"+1\">marker</font></font>", 18)]
    [InlineData("<div style=\"font-size: 30px\"><FONT SIZE=-1>marker</FONT></div>", 13)]
    // What is inside inherits the size, and is relative to it.
    [InlineData("<font size=\"5\"><span>marker</span></font>", 24)]
    [InlineData("<font size=\"5\"><span style=\"font-size: 1.5em\">marker</span></font>", 36)]
    // It is a hint, and comes after the page's own CSS.
    [InlineData("<style>font { font-size: 20px }</style><font size=\"5\">marker</font>", 20)]
    [InlineData("<font size=\"5\" style=\"font-size: 20px\">marker</font>", 20)]
    // Other elements have no such attribute.
    [InlineData("<span size=\"5\">marker</span>", 16)]
    public void It_Is_The_Size_Of_The_Text_Inside(string body, int pixels) =>
        Assert.Equal(WidthOf($"<span style=\"font-size: {pixels}px\">marker</span>"), WidthOf(body));

    /// <summary>The normal size is smaller in a monospace font, and size 3 is that one.</summary>
    [Theory]
    [InlineData("<font size=\"3\"><code>marker</code></font>")]
    [InlineData("<tt><font size=\"3\">marker</font></tt>")]
    public void Size_Three_Is_The_Normal_Size(string body) =>
        Assert.Equal(WidthOf("<code>marker</code>"), WidthOf(body));

    /// <summary>How wide the word <c>marker</c> is in <paramref name="body"/>.</summary>
    private static float WidthOf(string body)
    {
        using var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
        };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><html><body>" + body + "</body></html>", null, "about:blank");
        container.PerformLayout();
        var tree = container.LatestFragmentTree ?? throw new InvalidOperationException("No fragment tree.");

        return Assert.Single(Texts(tree), static text => text.Text == "marker").Width;
    }

    private static IEnumerable<InlineFragment> Texts(Fragment fragment) =>
        (fragment.Lines ?? []).SelectMany(static line => line.Inlines).Concat(fragment.Children.SelectMany(Texts));
}
