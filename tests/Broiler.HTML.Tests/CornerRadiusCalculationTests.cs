using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A corner radius can be a calculation, by itself and beside others: <c>calc(1rem + 4px) / 10px</c> is an
/// ellipse of 20px by 10px. A percentage in it counts against the width of the box across, and against its
/// height down.
/// </summary>
/// <remarks>
/// <para>
/// Layout keeps such a value in one piece since Broiler.Layout 0.1.0-preview.27, and works out the radius
/// across. Before, it split <c>border-radius</c> at every space. The paint walker could put a value of up to
/// four pieces together again, but not one with a slash.
/// </para>
/// <para>
/// Each box is 200px wide and 100px tall, and its font 16px unless stated. The radii are Chromium's.
/// </para>
/// </remarks>
public sealed class CornerRadiusCalculationTests
{
    /// <summary>One to four values go clockwise from the top left, and those behind the slash are the vertical radii.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", new double[] { 20, 20, 20, 20, 20, 20, 20, 20 })]
    [InlineData("max(10px, 1.5em)", new double[] { 24, 24, 24, 24, 24, 24, 24, 24 })]
    [InlineData("calc(1rem + 4px) max(10px, 1.5em)", new double[] { 20, 20, 24, 24, 20, 20, 24, 24 })]
    [InlineData("5px calc(1rem + 4px) max(10px, 1.5em)", new double[] { 5, 5, 20, 20, 24, 24, 20, 20 })]
    [InlineData("1px calc(1rem + 4px) 3px max(10px, 1.5em)", new double[] { 1, 1, 20, 20, 3, 3, 24, 24 })]
    [InlineData("calc(1rem + 4px) / 10px", new double[] { 20, 10, 20, 10, 20, 10, 20, 10 })]
    [InlineData("10px / calc(1rem + 4px)", new double[] { 10, 20, 10, 20, 10, 20, 10, 20 })]
    [InlineData("calc(3rem / 2) 6px / max(10px, 1.5em) calc(1rem / 2) 3px", new double[] { 24, 24, 6, 8, 24, 3, 6, 8 })]
    [InlineData("calc(10% + 4px)", new double[] { 24, 14, 24, 14, 24, 14, 24, 14 })]
    [InlineData("calc(10% + 4px) / calc(20% + 1em)", new double[] { 24, 36, 24, 36, 24, 36, 24, 36 })]
    // A radius below 0 counts as 0, and leaves the corner square.
    [InlineData("5px 20px / calc(10% - 1rem) 10px", new double[] { 0, 0, 20, 10, 0, 0, 20, 10 })]
    public void The_Shorthand_Gives_Each_Corner_Both_Radii(string value, double[] expected)
    {
        AssertRadii(expected, $"border-radius: {value}");
    }

    /// <summary>A single corner takes one value for both radii, or a horizontal and a vertical one.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20, 20)]
    [InlineData("calc(1rem + 4px) 10px", 20, 10)]
    [InlineData("10px calc(1rem + 4px)", 10, 20)]
    [InlineData("max(10%, 16px)", 20, 16)]
    [InlineData("5px calc(10% + 4px)", 5, 14)]
    public void A_Corner_Takes_One_Value_Or_Two(string value, double horizontal, double vertical)
    {
        AssertRadii([horizontal, vertical, 0, 0, 0, 0, 0, 0], $"border-top-left-radius: {value}");
        AssertRadii([0, 0, horizontal, vertical, 0, 0, 0, 0], $"border-top-right-radius: {value}");
        AssertRadii([0, 0, 0, 0, horizontal, vertical, 0, 0], $"border-bottom-right-radius: {value}");
        AssertRadii([0, 0, 0, 0, 0, 0, horizontal, vertical], $"border-bottom-left-radius: {value}");
    }

    /// <summary>
    /// An em is that of the font the box really has. Only layout knows it for some, such as a monospace font
    /// without a size of its own, which has 13px. Its em was taken for 16px in a calculation, and shrank a
    /// length beside it.
    /// </summary>
    [Theory]
    [InlineData("font-family: monospace; border-radius: max(10px, 1.5em)", 19.5, 19.5)]
    [InlineData("font-family: monospace; border-radius: calc(1em + 4px) / 10px", 17, 10)]
    [InlineData("font-family: monospace; border-radius: 1em / 10px", 13, 10)]
    [InlineData("font-family: monospace; border-radius: 1em / 2em", 13, 26)]
    [InlineData("font-size: smaller; border-radius: calc(1em + 4px)", 17.333, 17.333)]
    [InlineData("font-size: 20px; border-radius: max(10px, 1.5em)", 30, 30)]
    public void An_Em_Is_That_Of_The_Box(string style, double horizontal, double vertical)
    {
        AssertRadii([horizontal, vertical, horizontal, vertical, horizontal, vertical, horizontal, vertical], style);
    }

    /// <summary>
    /// Both radii are zoomed once, whatever they are written as, and a percentage takes the sides of the
    /// zoomed box. Layout zooms only for a host that switches it on, and the switch is not public.
    /// </summary>
    [Theory]
    [InlineData("10px 5px", 20, 10)]
    [InlineData("calc(1rem + 4px)", 40, 40)]
    [InlineData("calc(1rem + 4px) 10px", 40, 20)]
    [InlineData("10px max(10px, 1.5em)", 20, 48)]
    [InlineData("calc(10% + 4px)", 48, 28)]
    public void Both_Radii_Are_Zoomed_Once(string radii, double horizontal, double vertical)
    {
        var nativeZoom = typeof(Fragment).Assembly.GetType("Broiler.Layout.Engine.NativeZoom")?.GetField("Enabled");
        Assert.NotNull(nativeZoom);

        nativeZoom.SetValue(null, true);
        try
        {
            AssertRadii([horizontal, vertical, 0, 0, 0, 0, 0, 0], $"zoom: 2; border-top-left-radius: {radii}");
        }
        finally
        {
            nativeZoom.SetValue(null, false);
        }
    }

    /// <summary>
    /// The horizontal and the vertical radius of each corner, clockwise from the top left, that the background
    /// of a box with this style is clipped to. With one of them 0 a corner is square, and both count as 0.
    /// </summary>
    private static void AssertRadii(double[] expected, string style)
    {
        using var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
        };
        container.SetHtmlWithStyleSet(
            "<!DOCTYPE html><html><body style=\"margin: 0\">"
            + $"<div style=\"width: 200px; height: 100px; background: black; {style}\"></div></body></html>",
            null,
            "https://example.test/page");
        container.PerformLayout();

        // Without a round corner nothing is clipped, and every radius is 0.
        var clip = container.CreateDisplayList().Items.OfType<ClipItem>().FirstOrDefault(static clip =>
            clip.CornerNw > 0 || clip.CornerNe > 0 || clip.CornerSe > 0 || clip.CornerSw > 0) ?? new ClipItem();
        (double Across, double Down)[] corners =
        [
            (clip.CornerNw, clip.CornerNwY), (clip.CornerNe, clip.CornerNeY),
            (clip.CornerSe, clip.CornerSeY), (clip.CornerSw, clip.CornerSwY),
        ];
        Assert.Equal(expected, corners.SelectMany(static corner => corner is { Across: > 0, Down: > 0 }
            ? new[] { Math.Round(corner.Across, 3), Math.Round(corner.Down, 3) }
            : [0, 0]));
    }
}
