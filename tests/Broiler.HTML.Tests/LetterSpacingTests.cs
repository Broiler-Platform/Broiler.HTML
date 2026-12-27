using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>Text with a <c>letter-spacing</c> is drawn letter by letter, each where layout has it.</summary>
public sealed class LetterSpacingTests
{
    [Theory]
    [InlineData("letter-spacing:10px", "ab c", "a|b|c")]
    [InlineData("letter-spacing:10px;text-transform:uppercase", "ab", "A|B")]
    [InlineData("letter-spacing:10px", "a\u0301b", "a\u0301|b")]
    [InlineData("letter-spacing:10px", "سلام", "سلام")]
    [InlineData("letter-spacing:normal", "ab c", "ab|c")]
    [InlineData("letter-spacing:0", "ab c", "ab|c")]
    [InlineData("letter-spacing:10px", "<b style='letter-spacing:normal'>ab</b>cd", "ab|c|d")]
    public void It_Is_Drawn_Letter_By_Letter(string style, string html, string expected)
    {
        using var page = FieldPage.Of($"<div style=\"font:20px Arial;{style}\">{html}</div>");

        Assert.Equal(expected, string.Join('|', page.Texts.Select(static item => item.Text)));
    }

    /// <summary>The ink of "ll" with 30px between is two bars as far apart as that and the letter itself.</summary>
    [Fact]
    public void The_Letters_Stand_Apart()
    {
        using var plain = FieldPage.Of("<span id=t style=\"font:40px Arial\">ll</span>");
        using var spaced = FieldPage.Of("<span id=t style=\"font:40px Arial;letter-spacing:30px\">ll</span>");

        Assert.Equal(plain.Bounds("t").Width + 60, spaced.Bounds("t").Width, 0.01f);
        Assert.Equal(DistanceOf(plain) + 30, DistanceOf(spaced), 1f);

        static float DistanceOf(FieldPage page)
        {
            var ink = page.InkIn(page.Bounds("t")).Select(static point => point.X).Distinct().Order().ToList();
            return ink.Last() - ink.First();
        }
    }

    /// <summary>A control does not have that of the text around it (HTML §15.3.10), but one that a page gives it.</summary>
    [Theory]
    [InlineData("", "abc")]
    [InlineData("letter-spacing:4px", "a|b|c")]
    public void A_Control_Has_Its_Own(string style, string expected)
    {
        using var page = FieldPage.Of($"<div style=\"letter-spacing:10px\"><button style=\"{style}\">abc</button></div>");

        Assert.Equal(expected, string.Join('|', page.Texts.Select(static item => item.Text)));
    }

    /// <summary>The shadow of a letter is behind the letters beside it.</summary>
    [Fact]
    public void All_Shadows_Are_Behind_The_Letters()
    {
        using var page = FieldPage.Of("<div style=\"letter-spacing:-2px;color:#000;text-shadow:3px 3px #f00\">ab</div>");
        var red = BColor.FromArgb(255, 255, 0, 0);

        Assert.Equal(["a shadow", "b shadow", "a", "b"], page.Texts.Select(item => item.Text + (item.TextShadowColor == red ? " shadow" : "")));
        Assert.Equal([0, 0, 255, 255], page.Texts.Select(static item => (int)item.Color.A));
    }

    [Fact]
    public void A_Background_Shows_Through_Each_Letter()
    {
        using var page = FieldPage.Of(
            "<div style=\"letter-spacing:9px;color:transparent;background:linear-gradient(red,blue);background-clip:text\">ab</div>");

        Assert.Equal(["a", "b"], page.Texts.Select(static item => item.Text));
        Assert.All(page.Texts, static item => Assert.IsType<TextBackground>(item.GradientStops));
    }
}
