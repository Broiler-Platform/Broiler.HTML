using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.Parse;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// The colour of the text of a box in its borders, in its background and wherever else a page names <c>currentcolor</c> (CSS Color 4 §9).
/// </summary>
/// <remarks>All of that was black.</remarks>
public sealed class CurrentColorTests
{
    private const string Green = "#00aa77";

    /// <summary>A box with green text, in a box with red text.</summary>
    private static string Page(string style, string rules = "") =>
        $"<style>{rules}</style><div style=\"padding:20px;color:#cc3300\"><div class=\"a\" style=\"width:60px;height:30px;color:{Green};{style}\"></div></div>";

    /// <summary>A style, and the same one with its colours written out.</summary>
    [Theory]
    [InlineData("border:3px solid currentColor", "border:3px solid #00aa77")]
    [InlineData("border:CURRENTCOLOR solid 3px", "border:3px solid #00aa77")]
    [InlineData("border:3px solid red;border-color:currentcolor blue", "border:3px solid;border-color:#00aa77 blue")]
    [InlineData("border-left:9px solid currentColor;border-bottom:4px dashed currentColor", "border-left:9px solid #00aa77;border-bottom:4px dashed #00aa77")]
    [InlineData("background:currentColor", "background:#00aa77")]
    [InlineData("background-color:currentcolor", "background:#00aa77")]
    [InlineData("background:linear-gradient(90deg,currentColor 50%,#fc0 0)", "background:linear-gradient(90deg,#00aa77 50%,#fc0 0)")]
    [InlineData("background:radial-gradient(currentColor 40%,white 0) currentColor", "background:radial-gradient(#00aa77 40%,white 0) #00aa77")]
    [InlineData("background:conic-gradient(currentColor 25%,#fc0 0)", "background:conic-gradient(#00aa77 25%,#fc0 0)")]
    [InlineData("background:color-mix(in srgb,currentColor 50%,white)", "background:color-mix(in srgb,#00aa77 50%,white)")]
    [InlineData("--c:currentColor;border:3px solid var(--c);background:linear-gradient(var(--c),white)", "border:3px solid #00aa77;background:linear-gradient(#00aa77,white)")]
    [InlineData("border:3px solid var(--none,currentColor)", "border:3px solid #00aa77")]
    [InlineData("box-shadow:0 0 0 3px currentColor;outline:2px solid currentColor;outline-offset:6px", "box-shadow:0 0 0 3px #00aa77;outline:2px solid #00aa77;outline-offset:6px")]
    // See-through.
    [InlineData("color:rgba(0,170,119,.5);border:4px solid currentColor;background:currentColor", "border:4px solid rgba(0,170,119,.5);background:rgba(0,170,119,.5)")]
    public void It_Is_That_Of_The_Text(string style, string writtenOut) => AssertAlike(Page(writtenOut), Page(style));

    [Theory]
    [InlineData("background:currentColor", "background:inherit", Green)]
    [InlineData("background:#36c", "background:inherit", "#3366cc")]
    [InlineData("--c:currentColor", "background:var(--c)", Green)]
    public void A_Child_That_Inherits_The_Keyword_Has_Its_Own_Colour(string parent, string child, string colour) => AssertShows(
        $"<div style=\"height:20px;color:#c30;{parent};width:0\"><div style=\"width:60px;height:20px;color:{Green};{child}\"></div></div>",
        $"0 0 60 20 {colour}");

    [Theory]
    [InlineData("background:currentColor", "", "0 0 20 9 #cc3300")]
    public void Generated_Content_Has_It_From_Its_Element(string style, string more, string boxes)
    {
        string height = style.StartsWith("background", StringComparison.Ordinal) ? "9px" : "0";
        AssertShows(
            $"<style>p{{margin:0;color:#c30;border:0 solid #36c}}p::before{{content:\"\";display:block;width:20px;height:{height};{style};{more}}}</style><p></p>",
            boxes);
    }

    [Theory]
    [InlineData("text-shadow:30px 9px currentColor", "text-shadow:30px 9px #00aa77")]
    [InlineData("text-shadow:30px 9px", "text-shadow:30px 9px #00aa77")]
    [InlineData("text-shadow:currentColor 30px 9px", "text-shadow:30px 9px #00aa77")]
    [InlineData("text-shadow:30px 9px #36c", "text-shadow:#3366cc 30px 9px")]
    // The letters are filled with another colour. What is around them is not.
    [InlineData("-webkit-text-fill-color:currentColor;background:linear-gradient(currentColor,white)", "background:linear-gradient(#00aa77,white)")]
    [InlineData("-webkit-text-fill-color:color-mix(in srgb,currentColor 50%,white)", "color:color-mix(in srgb,#00aa77 50%,white)")]
    public void Text_Has_It_In_Its_Shadow_And_Its_Letters(string style, string writtenOut)
    {
        static string Text(string style) => $"<div style=\"color:#c30\"><p style=\"margin:0;font:40px/50px sans-serif;color:#0a7;{style}\">Abc</p></div>";

        AssertAlike(Text(writtenOut), Text(style));
    }

    /// <summary>A name is only the keyword if it is one by itself.</summary>
    [Theory]
    [InlineData("currentColor", "red")]
    [InlineData("linear-gradient(currentcolor,CURRENTCOLOR 9px)", "linear-gradient(red,red 9px)")]
    [InlineData("color-mix(in srgb, currentColor, blue)", "color-mix(in srgb, red, blue)")]
    [InlineData("url(currentColor.png), currentColor", "url(currentColor.png), red")]
    [InlineData("url(\"data:image/svg+xml,<g fill='currentColor'/>)\") currentColor", "url(\"data:image/svg+xml,<g fill='currentColor'/>)\") red")]
    [InlineData("'currentColor' \"currentColor\" currentColor", "'currentColor' \"currentColor\" red")]
    [InlineData("my-currentcolor currentcolor-2 currentcolors", "my-currentcolor currentcolor-2 currentcolors")]
    public void Only_The_Keyword_Is_Replaced(string value, string expected) => Assert.Equal(expected, CurrentColor.Resolve(value, "red"));

    /// <summary>The window shows what an image shows.</summary>
    [Fact]
    public void The_Window_Has_The_Same_Colours() => WindowPaint.AssertLikeAnImage(
        "<div style=\"padding:20px;color:#c30\"><div style=\"width:60px;height:30px;color:#0a7;border:5px solid currentColor;border-left-width:9px;"
        + "background:linear-gradient(90deg,currentColor 30px,white 0);outline:2px solid currentColor;outline-offset:4px\"></div></div>");
}
