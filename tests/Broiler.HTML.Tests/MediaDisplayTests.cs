using System.Drawing;

namespace Broiler.HTML.Tests;

/// <summary>
/// The <c>display</c> of a <c>&lt;video&gt;</c> or an <c>&lt;audio&gt;</c> is its author's. It says how the element takes part in what
/// is around it, and nothing of its inside, as it is replaced.
/// </summary>
/// <remarks>
/// <para>
/// Each was an inline-block, whatever its style said. One with <c>display: none</c> or <c>hidden</c> was there, and black if it had
/// <c>controls</c>. One with <c>display: block; margin: 0 auto</c> was not centred, and had room for text below it. And a video that
/// floats was 0px wide.
/// </para>
/// <para>
/// Every place and size here is the one Chromium 159 gives. An element is 60px by 30px in a block 300px wide, and with
/// <c>controls</c>, without which there is no <c>&lt;audio&gt;</c>.
/// </para>
/// </remarks>
public sealed class MediaDisplayTests
{
    private const string Before = "<i style='display:inline-block;vertical-align:top;width:10px;height:10px'></i>";
    private const string After = "<i id='next' style='display:inline-block;vertical-align:top;width:10px;height:10px'></i>";
    private const string Below = "<div id='next' style='height:10px'></div>";

    /// <summary>As a block, it is alone on its line, the next block starts where it ends, and its margins centre it.</summary>
    [Theory]
    [InlineData("block")]
    [InlineData("flow-root")]
    [InlineData("flex")]
    [InlineData("grid")]
    [InlineData("table")]
    [InlineData("table-cell")]
    [InlineData("list-item")]
    public void It_Can_Be_A_Block(string display)
    {
        AssertPlaces($"display:{display}", "", Below, "0,0 60x30", "0,30 300x10");
        AssertPlaces($"display:{display};margin:0 auto", "text-align:right", Below, "120,0 60x30", "0,30 300x10");
    }

    /// <summary>As a block, it goes beside a float of 100px by 40px, or below it, and not behind it.</summary>
    [Theory]
    [InlineData("60px", "100,0 60x30")]
    [InlineData("250px", "0,40 250x30")]
    [InlineData("100%", "0,40 300x30")]
    public void As_A_Block_It_Is_Not_Behind_A_Float(string width, string place)
    {
        foreach (string tag in (string[])["video", "audio"])
        {
            using var page = Page(tag, $"display:block;width:{width}", "", "", "<div style='float:left;width:100px;height:40px'></div>");
            Assert.Equal($"{tag} {place}", $"{tag} {Place(page, "media")}");
        }
    }

    /// <summary>Otherwise it stands on the line of what is around it.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("display:inline")]
    [InlineData("display:inline-block")]
    [InlineData("display:inline-flex")]
    [InlineData("display:inline-grid")]
    [InlineData("display:inline-table")]
    public void It_Can_Be_On_A_Line(string style) => AssertPlaces(style, "", After, "10,0 60x30", "70,0 10x10", Before);

    /// <summary>It can be hidden. Nothing is where it would be, and none of what is between its tags.</summary>
    [Theory]
    [InlineData("", "style='display:none'")]
    [InlineData("", "hidden")]
    [InlineData("", "style='display:contents'")]
    [InlineData("video, audio { display: none }", "")]
    public void It_Can_Be_Hidden(string sheet, string attributes)
    {
        foreach (string tag in (string[])["video", "audio"])
        {
            using var page = FieldPage.Of(
                $"<style>{sheet}</style><div id='room' style='width:300px'><{tag} controls {attributes}><p>Fallback</p></{tag}>{Below}</div>");

            Assert.Equal($"{tag} 0,0 300x10", $"{tag} {Place(page, "next")}");
            Assert.Empty(page.InkIn(new RectangleF(0, 0, 400, 200)));
        }
    }

    /// <summary>As a float, it has its width, and a line is beside it.</summary>
    [Theory]
    [InlineData("float:left", "0,0 60x30", "60,0 10x10")]
    [InlineData("float:right", "240,0 60x30", "0,0 10x10")]
    [InlineData("float:left;display:block", "0,0 60x30", "60,0 10x10")]
    [InlineData("float:left;display:inline", "0,0 60x30", "60,0 10x10")]
    public void It_Can_Float(string style, string place, string next) => AssertPlaces(style, "", After, place, next);

    /// <summary>In a grid and in a flex container, it is an item of that size, also in a column that is too low for it.</summary>
    /// <remarks>Not in an <c>inline-grid</c> with a width: with Broiler.Layout 0.1.0-preview.32, nothing in that is laid out.</remarks>
    [Theory]
    [InlineData("display:grid", "0,0 60x30")]
    [InlineData("display:inline-grid;width:auto", "0,0 60x30")]
    [InlineData("display:grid;justify-items:center", "120,0 60x30")]
    [InlineData("display:flex", "0,0 60x30")]
    [InlineData("display:flex;flex-direction:column", "0,0 60x30")]
    [InlineData("display:flex;flex-direction:column;height:20px", "0,0 60x30")]
    public void It_Can_Be_An_Item(string container, string place)
    {
        foreach (string style in (string[])["", "display:block", "display:inline-block"])
        {
            using var page = Page("video", style, container, "", "");
            Assert.Equal($"{style} {place}", $"{style} {Place(page, "media")}");
        }
    }

    /// <summary>Positioned, it is where its author has it.</summary>
    [Fact]
    public void It_Can_Be_Positioned() =>
        AssertPlaces("position:absolute;left:5px;top:7px", "position:relative", Below, "5,7 60x30", "0,0 300x10");

    private static void AssertPlaces(string style, string room, string after, string place, string next, string before = "")
    {
        foreach (string tag in (string[])["video", "audio"])
        {
            using var page = Page(tag, style, room, after, before);
            Assert.Equal((tag, style, place, next), (tag, style, Place(page, "media"), Place(page, "next")));
        }
    }

    private static FieldPage Page(string tag, string style, string room, string after, string before) => FieldPage.Of(
        $"<div id='room' style='width:300px;line-height:0;{room}'>{before}"
        + $"<{tag} id='media' controls style='width:60px;height:30px;vertical-align:top;{style}'></{tag}>{after}</div>");

    /// <summary>Where an element is in the box around it all, and how large.</summary>
    private static string Place(FieldPage page, string id)
    {
        RectangleF room = page.Bounds("room"), box = page.Bounds(id);
        return FormattableString.Invariant($"{Round(box.X - room.X)},{Round(box.Y - room.Y)} {Round(box.Width)}x{Round(box.Height)}");

        static double Round(float length) => Math.Round(length, 1);
    }
}
