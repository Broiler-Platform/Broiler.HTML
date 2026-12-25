using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.IR;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary><c>background-repeat</c> in both directions, rounded and with space between the images (CSS Backgrounds 3 §3.4).</summary>
/// <remarks>
/// Of two words nothing was known, and <c>round</c> did nothing. <c>space</c> was in images alone, with the same word for both
/// directions. A window repeated all of these like any other.
/// </remarks>
public sealed class BackgroundRepeatTests
{
    /// <summary>A picture of 20 by 10 pixels in red.</summary>
    private static readonly string Red = $"url({TestContent.Picture(new BColor(204, 51, 51))})";

    /// <summary>A picture of 20 by 10 pixels, each in a colour of its own.</summary>
    private static readonly string Colors = $"url({TestContent.Picture()})";

    private static string Page(string image, string style) => $"<div style=\"box-sizing:border-box;background-image:{image};{style}\"></div>";

    [Theory]
    // Both directions have a word of their own.
    [InlineData("width:50px;height:25px;background-repeat:repeat no-repeat", "0 0 50 10 #c33")]
    [InlineData("width:50px;height:25px;background-repeat:no-repeat repeat", "0 0 20 25 #c33")]
    [InlineData("width:50px;height:25px;background-repeat:NO-REPEAT no-repeat", "0 0 20 10 #c33")]
    [InlineData("width:50px;height:25px;background-repeat:repeat repeat", "0 0 50 25 #c33")]
    // As many as fit, the first and the last at the edges. The position does not matter then.
    [InlineData("width:68px;height:10px;background-repeat:space", "0 0 20 10 #c33, 24 0 20 10 #c33, 48 0 20 10 #c33")]
    [InlineData("width:68px;height:34px;background-repeat:space;background-position:7px 3px", "0 0 20 10 #c33, 24 0 20 10 #c33, 48 0 20 10 #c33, 0 12 20 10 #c33, 24 12 20 10 #c33, 48 12 20 10 #c33, 0 24 20 10 #c33, 24 24 20 10 #c33, 48 24 20 10 #c33")]
    [InlineData("width:44px;height:25px;background-repeat:space no-repeat", "0 0 20 10 #c33, 24 0 20 10 #c33")]
    [InlineData("width:44px;height:25px;background-repeat:space repeat", "0 0 20 25 #c33, 24 0 20 25 #c33")]
    [InlineData("width:44px;height:32px;background-repeat:repeat space", "0 0 44 10 #c33, 0 11 44 10 #c33, 0 22 44 10 #c33")]
    [InlineData("width:40px;height:20px;background-repeat:space", "0 0 40 20 #c33")]
    // If fewer than two fit, there is one, at its position.
    [InlineData("width:39px;height:15px;background-repeat:space", "0 0 20 10 #c33")]
    [InlineData("width:39px;height:15px;background-repeat:space;background-position:right bottom", "19 5 20 10 #c33")]
    // They go on where they are seen outside of the area that they are placed in.
    [InlineData("width:92px;height:10px;padding:0 12px;background-repeat:space no-repeat;background-origin:content-box", "0 0 8 10 #c33, 12 0 20 10 #c33, 36 0 20 10 #c33, 60 0 20 10 #c33, 84 0 8 10 #c33")]
    public void Each_Direction_Is_Repeated_By_Itself(string style, string boxes)
    {
        AssertShows(Page(Red, style), boxes);
        AssertShows(Page("linear-gradient(#c33,#c33)", "background-size:20px 10px;" + style), boxes);
        WindowPaint.AssertLikeAnImage(Page(Red, style));
        WindowPaint.AssertLikeAnImage(Page("linear-gradient(#c33,#c33)", "background-size:20px 10px;" + style));
    }

    /// <summary>
    /// They get larger or smaller, so that a whole number of them fits. If only one direction is rounded and the page does not
    /// say how long the other one is, they keep their shape.
    /// </summary>
    /// <param name="size">The size that the page asks for, of 20 by 10 pixels.</param>
    /// <param name="plain">The repetition without rounding that looks the same with a size of <paramref name="fitting"/>.</param>
    [Theory]
    [InlineData("72x20", "round", "20px 10px", "repeat", "18px 10px")]
    [InlineData("69x20", "round", "20px 10px", "repeat", "23px 10px")]
    [InlineData("70x20", "round", "20px 10px", "repeat", "17.5px 10px")]
    [InlineData("72x27", "round", "20px 10px", "repeat", "18px 9px")]
    [InlineData("8x3", "round", "20px 10px", "repeat", "8px 3px")]
    [InlineData("72x27", "round", "auto", "repeat", "18px 9px")]
    [InlineData("69x20", "round", "20px", "repeat", "23px 10px")]
    [InlineData("72x30", "round no-repeat", "20px 10px", "repeat-x", "18px 10px")]
    [InlineData("72x30", "round repeat", "20px 10px", "repeat", "18px 10px")]
    [InlineData("80x36", "repeat round", "20px 10px", "repeat", "20px 9px")]
    [InlineData("72x30", "round no-repeat", "20px", "repeat-x", "18px 9px")]
    [InlineData("72x30", "round repeat", "20px auto", "repeat", "18px 9px")]
    [InlineData("80x36", "repeat round", "auto 10px", "repeat", "18px 9px")]
    [InlineData("80x36", "no-repeat round", "auto 10px", "repeat-y", "18px 9px")]
    [InlineData("72x10", "round no-repeat", "contain", "repeat-x", "18px 9px")]
    [InlineData("72x30", "round no-repeat", "auto", "repeat-x", "18px 9px")]
    public void Rounded_They_Fit(string box, string repeat, string size, string plain, string fitting)
    {
        string[] sides = box.Split('x');
        string Rounded(string image) => Page(image, $"width:{sides[0]}px;height:{sides[1]}px;background-repeat:{repeat};background-size:{size}");
        string Plain(string image) => Page(image, $"width:{sides[0]}px;height:{sides[1]}px;background-repeat:{plain};background-size:{fitting}");

        // A gradient has no size of its own.
        string[] images = size.Contains("px ") && !size.Contains("auto") ? [Colors, "linear-gradient(135deg,#36c,#fc0)"] : [Colors];
        foreach (string image in images)
        {
            AssertAlike(Plain(image), Rounded(image));
            using var expected = new WindowPaint(Plain(image));
            using var actual = new WindowPaint(Rounded(image));
            using var one = expected.Paint();
            using var other = actual.Paint();
            for (int y = 0; y < WindowPaint.Height; y++)
            {
                for (int x = 0; x < WindowPaint.Width; x++)
                    Assert.Equal(one.GetPixel(x, y), other.GetPixel(x, y));
            }
        }
    }

    /// <summary>An image that is not repeated is sharp in the middle of a box, wherever that is.</summary>
    [Theory]
    [InlineData("width:41px;height:31px;background-position:center", "11 11 20 10 #c33")]
    [InlineData("width:41px;height:31px;background-position:right 10.4px bottom 3.6px", "11 17 20 10 #c33")]
    [InlineData("width:41px;height:31px;background-size:50% 50%", "0 0 21 16 #c33")]
    [InlineData("width:41px;height:31px;background-size:50% 50%;background-position:right bottom", "21 16 20 15 #c33")]
    [InlineData("width:41px;height:31px;background-size:15.4px 8.4px;background-position:3.3px 3.3px", "3 3 15 8 #c33")]
    public void One_That_Is_Not_Repeated_Lies_On_Whole_Pixels(string style, string boxes)
    {
        AssertShows(Page(Red, style + ";background-repeat:no-repeat"), boxes);
        WindowPaint.AssertLikeAnImage(Page(Red, style + ";background-repeat:no-repeat"));
    }

    [Theory]
    [InlineData("repeat-x", "repeat", "no-repeat", "repeat-x")]
    [InlineData("repeat-y", "no-repeat", "repeat", "repeat-y")]
    [InlineData("repeat", "repeat", "repeat", "repeat")]
    [InlineData("space round", "space", "round", "repeat-y")]
    [InlineData("  round\n no-repeat ", "round", "no-repeat", "repeat-x")]
    [InlineData("NO-Repeat", "no-repeat", "no-repeat", "no-repeat")]
    public void Its_Words_Are_For_Both_Directions(string value, string across, string down, string name)
    {
        var repetition = Repetition.Of(value);

        Assert.Equal((across, down, name), (repetition.Across, repetition.Down, repetition.Name));
    }
}
