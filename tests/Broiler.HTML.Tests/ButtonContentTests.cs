using System.Drawing;

namespace Broiler.HTML.Tests;

/// <summary>What is in a <c>button</c> is in the middle of its height (HTML §15.5.2), as in browsers.</summary>
/// <remarks>It was at the top, as in another box.</remarks>
public sealed class ButtonContentTests
{
    private const string Style = "margin: 0; width: 90px; border: 2px solid; padding: 0; font: 16px/20px Arial; ";

    private static FieldPage PageOf(string content, string style, string around = "BUTTON") =>
        FieldPage.Of(around.Replace("BUTTON", $"<button id=\"b\" style=\"{Style}{style}\">{content}</button>"));

    private static float MiddleOf(RectangleF box) => box.Top + (box.Height / 2);

    [Theory]
    [InlineData("height: 60px", 60)]
    [InlineData("min-height: 60px", 60)]
    [InlineData("height: 60px; box-sizing: content-box", 64)]
    [InlineData("height: 60px; display: block", 60)]
    [InlineData("height: 60px; display: inline", 60)]
    [InlineData("height: 60px; float: left", 60)]
    [InlineData("height: 60px; position: absolute; top: 30px", 60)]
    [InlineData("height: 60px; align-content: end", 60)]
    [InlineData("height: 24px", 24)]
    [InlineData("", 24)]
    public void It_Is_In_The_Middle(string style, int height)
    {
        foreach (var content in new[] { "Text", "<b>Text</b>", "<div>Text</div>", "\n <span>Text</span>\n" })
        {
            using var page = PageOf(content, style);

            var button = page.Bounds("b");
            Assert.Equal(height, button.Height, 0.1f);
            Assert.Equal(MiddleOf(button), MiddleOf(Assert.Single(page.Texts).Bounds), 1.1f);
        }
    }

    [Theory]
    [InlineData("<div style=\"display: flex; height: 80px\">BUTTON</div>")]
    [InlineData("<div style=\"display: grid; grid-template-rows: 80px\">BUTTON</div>")]
    public void It_Is_In_The_Middle_Of_A_Stretched_One(string around)
    {
        using var page = PageOf("Text", string.Empty, around);

        var button = page.Bounds("b");
        Assert.Equal(80, button.Height, 0.1f);
        Assert.Equal(MiddleOf(button), MiddleOf(Assert.Single(page.Texts).Bounds), 1.1f);
    }

    [Fact]
    public void All_Of_Its_Lines_Are()
    {
        using var page = PageOf("One<br>Two", "height: 100px");

        var button = page.Bounds("b");
        Assert.Equal(2, page.Texts.Count);
        Assert.Equal(MiddleOf(button) - 10, MiddleOf(page.Texts[0].Bounds), 1.1f);
        Assert.Equal(MiddleOf(button) + 10, MiddleOf(page.Texts[1].Bounds), 1.1f);
    }

    [Fact]
    public void The_Text_Beside_It_Stands_On_The_Same_Line()
    {
        using var page = PageOf("Text", "height: 60px", "<div style=\"font: 16px/20px Arial\">BUTTON Next</div>");

        Assert.Equal(2, page.Texts.Count);
        Assert.Equal(page.Texts[0].Bounds.Top, page.Texts[1].Bounds.Top, 0.6f);
    }

    [Fact]
    public void What_Is_Higher_Than_It_Starts_At_Its_Top()
    {
        using var page = PageOf("<div id=\"i\" style=\"height: 50px\"></div>", "height: 24px");
        Assert.Equal(page.Bounds("b").Top + 2, page.Bounds("i").Top, 0.1f);
    }

    [Fact]
    public void What_Is_As_High_As_The_Button_Stays_So()
    {
        using var page = PageOf("<div id=\"i\" style=\"height: 100%\">Text</div>", "height: 60px");
        Assert.Equal(56, page.Bounds("i").Height, 0.1f);
    }

    [Theory]
    [InlineData("flex-start", 12)]
    [InlineData("flex-end", 48)]
    public void One_That_Is_A_Flex_Container_Places_It_Itself(string align, int middle)
    {
        using var page = PageOf("Text", $"height: 60px; display: flex; align-items: {align}");
        Assert.Equal(page.Bounds("b").Top + middle, MiddleOf(Assert.Single(page.Texts).Bounds), 1.1f);
    }
}
