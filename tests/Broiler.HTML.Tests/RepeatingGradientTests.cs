using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A repeating gradient has its stops over and over again, before the first one and behind the last one (CSS Images 3 §3.3). It looks as in Chromium 159.
/// </summary>
/// <remarks>Nothing was painted for any of them.</remarks>
public sealed class RepeatingGradientTests
{
    private static string Box(string background, string size = "120x60") => ShownBoxes.Box(size, background);

    /// <summary>Stripes in a box that is 120 pixels wide and 60 high.</summary>
    [Theory]
    [InlineData("90deg, #36c 0 20px, #fc0 20px 40px", "0 0 120 60 #36c, 20 0 20 60 #fc0, 60 0 20 60 #fc0, 100 0 20 60 #fc0")]
    [InlineData("to left, #36c, #36c 50px, #fc0 50px, #fc0 60px", "0 0 120 60 #36c, 0 0 10 60 #fc0, 60 0 10 60 #fc0")]
    [InlineData("#36c 0 10px, #fc0 0 20px", "0 0 120 60 #36c, 0 10 120 10 #fc0, 0 30 120 10 #fc0, 0 50 120 10 #fc0")]
    [InlineData("0deg, #36c 0 20px, #fc0 0 40px", "0 0 120 60 #36c, 0 20 120 20 #fc0")]
    [InlineData("90deg, #36c 0 25%, #fc0 0 50%", "0 0 120 60 #36c, 30 0 30 60 #fc0, 90 0 30 60 #fc0")]
    [InlineData("90deg, #36c 0 1em, #fc0 0 60px", "0 0 120 60 #fc0, 0 0 16 60 #36c, 60 0 16 60 #36c")]
    // What is before the first stop.
    [InlineData("90deg, #36c 30px 50px, #fc0 0 70px", "0 0 120 60 #36c, 10 0 20 60 #fc0, 50 0 20 60 #fc0, 90 0 20 60 #fc0")]
    [InlineData("90deg, #36c -50px -30px, #fc0 -30px -10px", "0 0 120 60 #36c, 10 0 20 60 #fc0, 50 0 20 60 #fc0, 90 0 20 60 #fc0")]
    // A line that ends in the middle of a pixel, which has the next colour. All of them are as wide.
    [InlineData("90deg, #36c 0 58.5px, #fc0 0 60px", "0 0 120 60 #36c, 58 0 2 60 #fc0, 118 0 2 60 #fc0")]
    [InlineData("90deg, #36c 0 20.5px, #fc0 0 40px", "0 0 120 60 #fc0, 0 0 20 60 #36c, 40 0 20 60 #36c, 80 0 20 60 #36c")]
    public void Stripes_Go_On(string arguments, string boxes) => AssertShows(Box($"repeating-linear-gradient({arguments})"), boxes);

    /// <summary>The others, and a plain one that says the same.</summary>
    [Theory]
    [InlineData("repeating-radial-gradient(circle at 0 0, #36c 0 30px, #fc0 0 60px)", "radial-gradient(circle at 0 0, #36c 0 30px, #fc0 0 60px, #36c 0 90px, #fc0 0 120px, #36c 0)")]
    [InlineData("repeating-radial-gradient(40px 20px at 50% 30px, #36c 0 50%, #fc0 0 100%)", "radial-gradient(40px 20px at 50% 30px, #36c 0 50%, #fc0 0 100%, #36c 0 150%, #fc0 0 200%, #36c 0 250%)")]
    [InlineData("repeating-radial-gradient(closest-side, #36c, #36c 20px, #fc0 0, #fc0 30px)", "radial-gradient(closest-side, #36c 20px, #fc0 0 30px, #36c 0 50px, #fc0 0 60px, #36c 0 80px, #fc0 0)")]
    [InlineData("repeating-conic-gradient(#36c 0 50deg, #fc0 0 100deg)", "conic-gradient(#36c 0 50deg, #fc0 0 100deg, #36c 0 150deg, #fc0 0 200deg, #36c 0 250deg, #fc0 0 300deg, #36c 0 350deg, #fc0 0)")]
    [InlineData("repeating-conic-gradient(from 20deg at 20px 30px, #36c 10deg 100deg, #fc0 0 190deg)", "conic-gradient(from 30deg at 20px 30px, #36c 0 90deg, #fc0 0 180deg, #36c 0 270deg, #fc0 0)")]
    [InlineData("REPEATING-LINEAR-GRADIENT(60deg, #36c 0 50%, #fc0 0 100%)", "linear-gradient(60deg, #36c 50%, #fc0 0)")]
    [InlineData("repeating-linear-gradient(90deg, rgba(0, 0, 0, .5) 0 60px, transparent 0 120px), #fc0", "linear-gradient(90deg, rgba(0, 0, 0, .5) 50%, transparent 0), #fc0")]
    public void It_Is_The_Plain_One_Again_And_Again(string repeating, string writtenOut) => AssertAlike(Box(writtenOut), Box(repeating));

    /// <summary>The pattern behind a picture that is see-through.</summary>
    [Fact]
    public void Chequers_Are_A_Tile_Of_Two_Colours() => AssertShows(
        Box("repeating-conic-gradient(#36c 0 25%, #fc0 0 50%) 0 0 / 40px 40px", "80x40"),
        "0 0 80 40 #fc0, 20 0 20 20 #36c, 60 0 20 20 #36c, 0 20 20 20 #36c, 40 20 20 20 #36c");

    /// <summary>Thin lines have many stops. They are as the tiles of a plain gradient.</summary>
    [Theory]
    [InlineData("90deg", "2px 100%")]
    [InlineData("180deg", "100% 2px")]
    public void There_Can_Be_Very_Many(string angle, string tile) => AssertAlike(
        Box($"linear-gradient({angle}, #36c 1px, #fc0 1px) 0 0 / {tile}", "4000x4000"),
        Box($"repeating-linear-gradient({angle}, #36c 0 1px, #fc0 1px 2px)", "4000x4000"));

    /// <summary>Nobody has the memory for a picture of such a tile. The rest of the page is there.</summary>
    [Theory]
    [InlineData("linear-gradient(red, lime)")]
    [InlineData("repeating-linear-gradient(red, lime 20px)")]
    public void An_Enormous_One_Does_Not_Take_The_Page_Along(string gradient) =>
        AssertShows(Box($"{gradient} 0 0 / 1e9px 1e9px") + Box("#36c", "10x10"), "0 60 10 10 #36c");

    /// <summary>Where nothing of it can be seen, there is one colour.</summary>
    [Theory]
    // All of its stops are in one place: the last one.
    [InlineData("repeating-linear-gradient(90deg, #fc0 0, #36c 0)", "#36c")]
    [InlineData("repeating-linear-gradient(90deg, #fc0 50px, #c00, #36c 20px)", "#36c")]
    [InlineData("repeating-conic-gradient(#fc0 20deg, #36c 20deg)", "#36c")]
    // It is smaller than a pixel: the average. A colour counts as much as it is opaque.
    [InlineData("repeating-linear-gradient(90deg, #f00 0 .2px, #00f 0 .8px)", "rgb(64, 0, 191)")]
    [InlineData("repeating-linear-gradient(90deg, #f00, rgba(0, 0, 255, 0) .5px)", "rgba(255, 0, 0, .5)")]
    [InlineData("repeating-radial-gradient(closest-side at 0 0, #f00, #00f)", "rgb(128, 0, 128)")]
    [InlineData("repeating-radial-gradient(1000px .001px, #f00 0 10%, #00f 0 20%)", "rgb(128, 0, 128)")]
    public void One_That_Cannot_Be_Seen_Is_One_Colour(string gradient, string colour) => AssertAlike(Box(colour), Box(gradient));
}
