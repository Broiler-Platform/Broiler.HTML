using Broiler.Graphics.Color;

namespace Broiler.HTML.Tests;

/// <summary>What a <c>transform</c> turns shows whole and in its place.</summary>
/// <remarks>
/// A picture that is a block turned around its corner instead of its middle.
/// </remarks>
public sealed class TurnedContentTests
{
    /// <summary>A picture turns, grows and is cut like any box of its size, whatever lines it lies in.</summary>
    [Theory]
    [InlineData("transform:rotate(30deg)")]
    [InlineData("transform:rotate(90deg)")]
    [InlineData("transform:scale(1.5)")]
    [InlineData("transform:scale(.5);transform-origin:0 0")]
    [InlineData("transform:rotate(10deg);transform-origin:right bottom")]
    [InlineData("transform:translate(-50%,25%)")]
    [InlineData("clip-path:circle(40%)")]
    [InlineData("clip-path:polygon(50% 0,100% 100%,0 100%)")]
    public void A_Picture_Has_The_Middle_Of_Its_Box(string style)
    {
        string red = TestContent.Picture(new BColor(200, 50, 50));
        string page = $"<div style=\"padding:20px 60px;line-height:0\"><div style=\"width:60px;height:40px;background:rgb(200,50,50);{style}\"></div></div>";

        RoundCornerTests.AssertSame(page, $"<div style=\"padding:20px 60px;line-height:0\"><img src=\"{red}\" style=\"display:block;width:60px;height:40px;{style}\"></div>");
        RoundCornerTests.AssertSame(page, $"<div style=\"padding:20px 60px;line-height:0\"><img src=\"{red}\" style=\"width:60px;height:40px;{style}\"></div>");
        RoundCornerTests.AssertSame(page, $"<div style=\"padding:20px 60px;line-height:0;display:flex\"><img src=\"{red}\" style=\"width:60px;height:40px;{style}\"></div>");
    }
}
