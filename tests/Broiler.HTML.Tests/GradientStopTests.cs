using System.Globalization;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Where the colours of a gradient lie (CSS Images 3 §3.4.3): a length is measured along the gradient line,
/// a stop without a position lies midway between its neighbours, and one past either end still colours what is
/// before the end.
/// </summary>
/// <remarks>
/// The stops were read before the size of the gradient was known, and a pixel was taken for a hundredth of
/// it: right for a box 100 pixels long and no other. The box here is 200 by 100 pixels, an em 20.
/// </remarks>
public sealed class GradientStopTests
{
    [Theory]
    [InlineData("90deg, red 50px, blue 150px", "0.25 0.75")]
    [InlineData("red 20px, blue 60px", "0.2 0.6")]
    [InlineData("90deg, red 2em, blue 6em", "0.2 0.6")]
    [InlineData("90deg, red 1in, blue", "0.48 1")]
    [InlineData("90deg, red calc(50% - 20px), blue calc(50% + 20px)", "0.4 0.6")]
    [InlineData("45deg, red 53.033px, blue 159.099px", "0.25 0.75")]
    [InlineData("90deg, red 0 40px, blue 40px 90px, lime 90px", "0 0.2 0.2 0.45 0.45")]
    [InlineData("90deg, red 25%, blue 75%", "0.25 0.75")]
    [InlineData("red, lime, blue", "0 0.5 1")]
    [InlineData("red, orange, lime, blue", "0 0.3333 0.6667 1")]
    [InlineData("90deg, red 100px, lime, blue", "0.5 0.75 1")]
    [InlineData("90deg, red, orange, lime 60px, blue", "0 0.15 0.3 1")]
    [InlineData("90deg, red 80%, blue 30%, lime", "0.8 0.8 1")]
    [InlineData("90deg, red 80%, blue 30%, orange, lime 90%", "0.8 0.8 0.85 0.9")]
    public void Each_Stop_Lies_Where_Css_Puts_It(string arguments, string positions) =>
        Assert.Equal(positions, Positions(Stops($"linear-gradient({arguments})")));

    /// <summary>
    /// The line is cut off at its ends, where it has the colour the stops on both sides of the end give it.
    /// </summary>
    [Theory]
    [InlineData("90deg, #000, #fff 400px", "0 1", 0, 128)]
    [InlineData("90deg, #000 -100px, #fff 100px", "0 0.5", 128, 255)]
    [InlineData("90deg, #000 -100%, #fff 200%", "0 1", 85, 170)]
    [InlineData("90deg, #000 -50%, #fff -10%", "0", 255, 255)]
    [InlineData("90deg, #000 110%, #fff 200%", "1", 0, 0)]
    public void A_Stop_Past_An_End_Colours_What_Is_Before_It(string arguments, string positions, int first, int last)
    {
        var stops = Stops($"linear-gradient({arguments})");

        Assert.Equal(positions, Positions(stops));
        Assert.InRange(stops[0].Color.R, first - 1, first + 1);
        Assert.InRange(stops[^1].Color.R, last - 1, last + 1);
    }

    /// <summary>
    /// A dot of 5 pixels in each tile of 20: a radial gradient's lengths run from its centre, which a length
    /// can place as well.
    /// </summary>
    [Theory]
    [InlineData("#000 5px, #fff 5px", 10, 10)]
    [InlineData("circle at 6px 0.4em, #000 5px, #fff 5px", 6, 8)]
    [InlineData("circle at right 6px bottom 8px, #000 5px, #fff 5px", 14, 12)]
    public void Lengths_Place_The_Dots_Of_A_Pattern(string arguments, int centreX, int centreY)
    {
        using var container = TiledPaint.Lay(Box($"radial-gradient({arguments})", "background-size:20px 20px"), 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        foreach (int tile in new[] { 0, 60 })
        {
            Assert.Equal(BColor.Black, paint.Image.GetPixel(tile + centreX, tile + centreY));
            Assert.Equal(BColor.Black, paint.Image.GetPixel(tile + centreX + 4, tile + centreY));
            Assert.Equal(BColor.Black, paint.Image.GetPixel(tile + centreX, tile + centreY - 4));
            Assert.Equal(BColor.White, paint.Image.GetPixel(tile + centreX - 6, tile + centreY));
            Assert.Equal(BColor.White, paint.Image.GetPixel(tile + centreX, tile + centreY + 6));
        }
    }

    /// <summary>A conic gradient's stops are angles, and follow the same rules.</summary>
    [Theory]
    [InlineData("red 90deg, lime, blue 270deg", "0.25 0.5 0.75")]
    [InlineData("red 0 25%, blue 100grad", "0 0.25 0.25")]
    [InlineData("#000, #fff 720deg", "0 1")]
    public void A_Conic_Gradients_Angles_Follow_The_Same_Rules(string arguments, string positions) =>
        Assert.Equal(positions, Positions(Stops($"conic-gradient({arguments})")));

    private static string Box(string gradient, string style = "") =>
        $"<div style=\"width:200px;height:100px;font-size:20px;background-image:{gradient};{style}\"></div>";

    private static IReadOnlyList<GradientStop> Stops(string gradient)
    {
        using var container = TiledPaint.Lay(Box(gradient), 200, 100);
        return Assert.Single(container.CreateDisplayList().Items.OfType<DrawTiledGradientItem>()).Stops!;
    }

    private static string Positions(IReadOnlyList<GradientStop> stops) =>
        string.Join(" ", stops.Select(static stop => Math.Round(stop.Position, 4).ToString("0.####", CultureInfo.InvariantCulture)));
}
