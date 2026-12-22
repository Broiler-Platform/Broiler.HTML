using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Core.Utils;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// An angle means the same in a transform, a filter and a gradient, whichever of the four CSS units it is
/// written in (CSS Values 4 §7.1).
/// </summary>
/// <remarks>
/// Each of them read angles for itself. Three of the four looked for <c>rad</c> before <c>grad</c>, which
/// ends in it, or for no <c>grad</c> at all, so <c>rotate(100grad)</c> did not rotate.
/// </remarks>
public sealed class CssAngleTests
{
    [Theory]
    [InlineData("90deg", 90f)]
    [InlineData("100grad", 90f)]
    [InlineData("-50GRAD", -45f)]
    [InlineData("0.25turn", 90f)]
    [InlineData("3.1415927rad", 180f)]
    [InlineData(" 45deg ", 45f)]
    [InlineData("0", 0f)]
    public void An_Angle_Is_Read_In_Any_Unit(string token, float degrees)
    {
        Assert.True(CssAngle.TryParseDegrees(token, out float inDegrees));
        Assert.Equal(degrees, inDegrees, 3);
        Assert.True(CssAngle.TryParseRadians(token, out float inRadians));
        Assert.Equal(degrees * MathF.PI / 180f, inRadians, 4);
    }

    [Theory]
    [InlineData("")]
    [InlineData("90")]
    [InlineData("grad")]
    [InlineData("1 0deg")]
    [InlineData("50%")]
    [InlineData("red")]
    public void What_Has_No_Angle_Unit_Is_No_Angle(string token)
    {
        Assert.False(CssAngle.TryParseDegrees(token, out _));
        Assert.False(CssAngle.TryParseRadians(token, out _));
    }

    /// <summary>A right angle is painted alike in every unit.</summary>
    [Theory]
    [InlineData("transform:rotate(ANGLE);background:linear-gradient(red,blue)")]
    [InlineData("transform:skewX(ANGLE);background:#246", "20deg", "22.2222222grad")]
    [InlineData("filter:hue-rotate(ANGLE);background:#c33")]
    [InlineData("background:linear-gradient(ANGLE,red,blue)")]
    [InlineData("background:linear-gradient(ANGLE in oklch,red,blue)")]
    [InlineData("background:conic-gradient(from ANGLE,red,blue)")]
    public void Every_Property_Reads_It_Alike(string style, string degrees = "90deg", string gradians = "100grad")
    {
        var expected = Paint(style.Replace("ANGLE", degrees));

        Assert.Equal(expected, Paint(style.Replace("ANGLE", gradians)));
        Assert.NotEqual(expected, Paint(style.Replace("ANGLE", "0deg")));
    }

    /// <summary>A gradient's angle may be a bare 0, which points up as <c>0deg</c> does.</summary>
    [Fact]
    public void A_Gradient_Takes_A_Bare_Zero() =>
        Assert.Equal(Paint("background:linear-gradient(0deg,red,blue)"), Paint("background:linear-gradient(0,red,blue)"));

    private static byte[] Paint(string style)
    {
        using var container = TiledPaint.Lay($"<div style=\"margin:20px;width:60px;height:40px;{style}\"></div>", 100, 80);
        using var paint = TiledPaint.Of(container, 100, 80, tiles: 1);
        return paint.Image.PixelBytes.ToArray();
    }
}
