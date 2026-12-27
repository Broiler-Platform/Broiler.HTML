using System.Drawing;
using System.Globalization;
using Broiler.HTML.Orchestration.IR;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>What the property <c>transform</c> says, for the boxes of a page and for the parts of an SVG.</summary>
/// <remarks>
/// Values that no browser takes moved a box, such as <c>translate(10, 5)</c>, and in an SVG there were neither <c>translateX</c> nor
/// <c>scaleX</c>, nor any units.
/// </remarks>
public sealed class TransformListTests
{
    [Theory]
    [InlineData("translate(10px)", "1 0 0 1 10 0")]
    [InlineData("translate(10px, -5px)", "1 0 0 1 10 -5")]
    [InlineData("translate(50%, 10%)", "1 0 0 1 100 10")]
    [InlineData("translate(0, 0)", "1 0 0 1 0 0")]
    [InlineData("translate(1em, .5em)", "1 0 0 1 20 10")]
    [InlineData("translate(calc(50% - 5px), 0)", "1 0 0 1 95 0")]
    [InlineData("translateX(50%)", "1 0 0 1 100 0")]
    [InlineData("translateY(10%)", "1 0 0 1 0 10")]
    [InlineData("scale(2)", "2 0 0 2 0 0")]
    [InlineData("scale(2, .5)", "2 0 0 0.5 0 0")]
    [InlineData("scale(50%, 200%)", "0.5 0 0 2 0 0")]
    [InlineData("scaleX(-1)", "-1 0 0 1 0 0")]
    [InlineData("scaleY(3)", "1 0 0 3 0 0")]
    [InlineData("rotate(90deg)", "0 1 -1 0 0 0")]
    [InlineData("rotate(.25turn)", "0 1 -1 0 0 0")]
    [InlineData("rotate(-100grad)", "0 -1 1 0 0 0")]
    [InlineData("rotate(3.14159265rad)", "-1 0 0 -1 0 0")]
    [InlineData("rotate(0)", "1 0 0 1 0 0")]
    [InlineData("rotateZ(90deg)", "0 1 -1 0 0 0")]
    [InlineData("skew(45deg)", "1 0 1 1 0 0")]
    [InlineData("skew(0, 45deg)", "1 1 0 1 0 0")]
    [InlineData("skewX(45deg)", "1 0 1 1 0 0")]
    [InlineData("skewY(45deg)", "1 1 0 1 0 0")]
    [InlineData("matrix(1, 2, 3, 4, 5, 6)", "1 2 3 4 5 6")]
    // One after the other: the last one is the first that is done.
    [InlineData("translate(10px, 5px) scale(2) translate(1px)", "2 0 0 2 12 5")]
    [InlineData("translate(10px)rotate(90deg)translate(10px)", "0 1 -1 0 10 10")]
    // However it is written.
    [InlineData("  TRANSLATE( 1IN ,\n5PX )  ", "1 0 0 1 96 5")]
    [InlineData("translate(10px, 5px", "1 0 0 1 10 5")]
    // Names from space for what stays on the page.
    [InlineData("translate3d(10px, 5%, 3px)", "1 0 0 1 10 5")]
    [InlineData("scale3d(2, 3, 4)", "2 0 0 3 0 0")]
    [InlineData("rotate3d(0, 0, 2, 90deg)", "0 1 -1 0 0 0")]
    [InlineData("rotate3d(0, 0, -1, 90deg)", "0 -1 1 0 0 0")]
    [InlineData("matrix3d(1, 2, 0, 0, 3, 4, 0, 0, 0, 0, 1, 0, 5, 6, 0, 1)", "1 2 3 4 5 6")]
    // What leaves the page is left out.
    [InlineData("translate(10px) translateZ(9px) scaleZ(2) rotateX(60deg) rotateY(60deg) rotate3d(1, 1, 0, 60deg)", "1 0 0 1 10 0")]
    [InlineData("perspective(100px) translate(10px) matrix3d(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 2, 0, 5, 6, 0, 1)", "1 0 0 1 10 0")]
    public void All_Functions_Are_Read(string value, string expected)
    {
        var matrix = TransformList.Read(value, new SizeF(200, 100), fontSize: 20)!.Value;

        float[] numbers = [matrix.M11, matrix.M12, matrix.M21, matrix.M22, matrix.M31, matrix.M32];
        Assert.Equal(expected, string.Join(' ', numbers.Select(static number => (MathF.Round(number, 4) + 0f).ToString(CultureInfo.InvariantCulture))));
    }

    /// <summary>With one mistake, all of it counts for nothing.</summary>
    [Theory]
    [InlineData("none")]
    [InlineData("10px")]
    [InlineData("translate(10, 5)")]
    [InlineData("translate(10px 5px)")]
    [InlineData("translate(10px, 5px, 1px)")]
    [InlineData("translate(10px,)")]
    [InlineData("translate()")]
    [InlineData("translate (10px)")]
    [InlineData("translate3d(10px, 5px)")]
    [InlineData("translateX(10px, 5px)")]
    [InlineData("translateX(wide)")]
    [InlineData("scale(2 2)")]
    [InlineData("scale(2px)")]
    [InlineData("scale(NaN)")]
    [InlineData("rotate(90)")]
    [InlineData("rotate(90deg, 10px)")]
    [InlineData("rotate(50%)")]
    [InlineData("rotate3d(0deg, 0, 1, 90deg)")]
    [InlineData("skewX(20)")]
    [InlineData("matrix(1, 0, 0, 1, 10px, 5px)")]
    [InlineData("matrix(100%, 0, 0, 1, 10, 5)")]
    [InlineData("matrix(1, 0, 0, 1, 10)")]
    [InlineData("translate(10px), rotate(90deg)")]
    [InlineData("translate(10px) right")]
    [InlineData("translate(10px) move(1px)")]
    public void A_Mistake_Makes_All_Of_It_Invalid(string value)
    {
        Assert.Null(TransformList.Read(value, new SizeF(200, 100), fontSize: 20));
        AssertShows(Box("60x40", "#36c", $"margin:10px;transform:{value}"), "10 10 60 40 #36c");
    }

    [Theory]
    [InlineData("translate(10px, 5px)", "20 15 60 40 #36c")]
    [InlineData("translate(50%, 50%)", "40 30 60 40 #36c")]
    [InlineData("translate(1em)", "26 10 60 40 #36c")]
    [InlineData("translateX(10px) scaleY(.5)", "20 20 60 20 #36c")]
    [InlineData("rotate(.25turn)", "20 0 40 60 #36c")]
    [InlineData("scale(50%)", "25 20 30 20 #36c")]
    [InlineData("translate3d(0, 0, 0)", "10 10 60 40 #36c")]
    public void A_Box_Is_Painted_There(string value, string box) => AssertShows(Box("60x40", "#36c", $"margin:10px;transform:{value}"), box);
}
