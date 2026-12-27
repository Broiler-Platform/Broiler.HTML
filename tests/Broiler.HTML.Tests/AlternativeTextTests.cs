using System.Drawing;

namespace Broiler.HTML.Tests;

/// <summary>What stands in the place of an image that cannot be shown (HTML §15.4.2).</summary>
public sealed class AlternativeTextTests
{
    private const string Broken = "src=\"data:image/png;base64,AAAA\"";

    [Theory]
    [InlineData("alt=\"Two words\"", "Two words")]
    [InlineData("title=\"Title\"", "Title")]
    [InlineData("alt=\"Alt\" title=\"Title\"", "Alt")]
    [InlineData("alt=\"\" title=\"Title\"", "")]
    [InlineData("", "")]
    public void The_Text_Is_Shown(string attributes, string expected)
    {
        using var page = FieldPage.Of($"<p>a <img {Broken} {attributes}> b</p>");

        Assert.Equal($"a {expected} b".Replace("  ", " "), string.Join(' ', page.Texts.OrderBy(static text => text.Origin.X).Select(static text => text.Text.Trim())));
    }

    /// <summary>One without a size takes what its text needs, with an icon before it. One with an empty text is not there.</summary>
    [Fact]
    public void It_Is_As_Large_As_Its_Text()
    {
        using var page = FieldPage.Of($"<img id=\"a\" {Broken} alt=\"i\"><img id=\"b\" {Broken} alt=\"wide enough\"><img id=\"c\" {Broken} alt=\"\">");

        Assert.InRange(page.Bounds("a").Width, 17f, 24f);
        Assert.True(page.Bounds("b").Width > page.Bounds("a").Width + 30);
        Assert.Equal(0f, page.Container.GetElementRectangle("c")?.Width ?? 0f);
        Assert.NotEmpty(page.InkIn(new RectangleF(page.Bounds("a").X, page.Bounds("a").Y, 16, 18)));
    }

    /// <summary>A size the page gives is kept where there is no text to show. One with a text is part of the line, as in browsers.</summary>
    [Fact]
    public void It_Keeps_The_Size_The_Page_Gives()
    {
        using var page = FieldPage.Of($"<img id=\"a\" {Broken} width=\"60\" height=\"40\"><img id=\"b\" {Broken} width=\"60\" height=\"40\" alt=\"i\">");

        var box = page.Bounds("a");
        Assert.Equal(new SizeF(60, 40), box.Size);
        Assert.NotEmpty(page.InkIn(box));
        Assert.InRange(page.Bounds("b").Width, 17f, 24f);
    }

    [Fact]
    public void One_That_Loads_Has_No_Text()
    {
        using var page = FieldPage.Of($"<img id=\"a\" src=\"{TestContent.Picture()}\" alt=\"Text\">");

        Assert.Empty(page.Texts);
        Assert.Equal(new SizeF(20, 10), page.Bounds("a").Size);
    }

    /// <summary>The page can be laid out any number of times, and the text is there once.</summary>
    [Fact]
    public void It_Is_There_Once()
    {
        using var page = FieldPage.Of($"<div style=\"display:flex\"><img id=\"a\" {Broken} alt=\"Text\"></div>");
        var before = page.Bounds("a");

        page.Container.PerformLayout();
        page.Container.PerformLayout();

        Assert.Equal("Text", Assert.Single(page.Texts).Text.Trim());
        Assert.Equal(before, page.Bounds("a"));
    }

    [Fact]
    public void The_Image_Of_A_Style_Has_None()
    {
        using var page = FieldPage.Of("<style>p::before{content:url(\"data:image/png;base64,AAAA\")}</style><p title=\"No\">x</p>");

        Assert.Equal("x", Assert.Single(page.Texts).Text.Trim());
    }
}
