namespace Broiler.HTML.Tests;

/// <summary>
/// A <c>width</c> or <c>height</c> attribute is a dimension value (HTML §2.3.4.4): a number without a sign, then a
/// percent sign or anything else, which does not count. Any other text says nothing.
/// </summary>
/// <remarks>
/// It was taken for a CSS length, with <c>px</c> after it if it was none. So an empty attribute made a box of no size,
/// and <c>iframe.width = ''</c> left a frame that nothing was in. Every size here is Chrome's.
/// </remarks>
public sealed class DimensionAttributeTests
{
    [Theory]
    [InlineData("", 300)]
    [InlineData(" ", 300)]
    [InlineData("abc", 300)]
    [InlineData("auto", 300)]
    [InlineData("-5", 300)]
    [InlineData("+5", 300)]
    [InlineData(".5", 300)]
    [InlineData("0", 0)]
    [InlineData("120", 120)]
    [InlineData(" 120px", 120)]
    [InlineData("12.75", 12.75)]
    [InlineData("12.", 12)]
    [InlineData("12.5.5", 12.5)]
    [InlineData("30em", 30)]
    [InlineData("50%", 200)]
    [InlineData("12.5%", 50)]
    [InlineData("50 %", 50)]
    public void A_Frame_Is_As_Wide_As_The_Attribute_Says(string width, double expected) =>
        Assert.Equal(expected, WidthOf($"<iframe id=\"e\" width=\"{width}\" style=\"border: 0\"></iframe>"), 0.05);

    /// <summary>On an <c>&lt;svg&gt;</c>, it is a CSS length.</summary>
    [Fact]
    public void An_Svg_Takes_A_Css_Length() =>
        Assert.Equal(48, WidthOf("<svg id=\"e\" width=\"3em\" height=\"10\" style=\"display: block; font-size: 16px\"></svg>"), 0.05);

    private static double WidthOf(string element)
    {
        using var container = TestContent.Container();
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html><body style=\"margin: 0\"><div style=\"width: 400px\">{element}</div>", "https://example.test/"));

        return container.GetElementRectangle("e")!.Value.Width;
    }
}
