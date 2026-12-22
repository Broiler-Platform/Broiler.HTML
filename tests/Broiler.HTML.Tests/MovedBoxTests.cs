using System.Drawing;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Tests;

/// <summary>
/// Boxes that a <c>transform</c> moves, as many scripts do to put a menu into its place, show where browsers have them.
/// </summary>
/// <remarks><c>translateY(-50%)</c> took the half of the width.</remarks>
public sealed class MovedBoxTests
{
    /// <summary>
    /// A percentage goes by the size of the box in the direction that it is moved in, and lengths of any kind can be given.
    /// </summary>
    [Theory]
    [InlineData("translateY(100%)", 0, 20)]
    [InlineData("translateY(-50%)", 0, -10)]
    [InlineData("translateX(-50%)", -30, 0)]
    [InlineData("translate(50%)", 30, 0)]
    [InlineData("translate(-50%, -50%)", -30, -10)]
    [InlineData("translate3d(50%, 100%, 0)", 30, 20)]
    [InlineData("translateY(calc(100% + 4px))", 0, 24)]
    [InlineData("translate(calc(50% - 10px), calc(-1 * 5px))", 20, -5)]
    [InlineData("translate(1em, 0.5em)", 20, 10)]
    [InlineData("translateY(1rem)", 0, 16)]
    [InlineData("translateX(10vw)", 20, 0)]
    [InlineData("translate(7px, 3px) translateY(100%)", 7, 23)]
    [InlineData("matrix(1, 0, 0, 1, 7, 3)", 7, 3)]
    [InlineData("matrix(1 0 0 1 7 3)", 7, 3)]
    public void A_Box_Is_Moved_As_In_Browsers(string transform, int x, int y)
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"position:absolute;left:70px;top:40px;width:60px;height:20px;font-size:20px;background:#c33;transform:{transform}\"></div>", 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        var red = new BColor(0xcc, 0x33, 0x33);
        for (int row = 0; row < 100; row++)
        {
            for (int column = 0; column < 200; column++)
                Assert.Equal(new Rectangle(70 + x, 40 + y, 60, 20).Contains(column, row), paint.Image.GetPixel(column, row) == red);
        }
    }

    /// <summary>
    /// <c>translate</c>, <c>rotate</c> and <c>scale</c> as properties do the same as the functions of that name, before
    /// those in <c>transform</c>.
    /// </summary>
    [Theory]
    [InlineData("translate:20px", "translate(20px)")]
    [InlineData("translate:-50% -50%", "translate(-50%, -50%)")]
    [InlineData("translate:50% calc(100% + 5px)", "translate(50%, calc(100% + 5px))")]
    [InlineData("--x:-50%;--y:10px;translate:var(--x) var(--y)", "translate(-50%, 10px)")]
    [InlineData("translate:20px 10px 5px", "translate(20px, 10px)")]
    [InlineData("rotate:45deg", "rotate(45deg)")]
    [InlineData("rotate:z .125turn", "rotate(45deg)")]
    [InlineData("rotate:0 0 1 45deg", "rotate(45deg)")]
    [InlineData("rotate:45deg z", "rotate(45deg)")]
    [InlineData("rotate:x 45deg", "translate(0)")]
    [InlineData("rotate:0 1 0 45deg", "translate(0)")]
    [InlineData("scale:1.5", "scale(1.5)")]
    [InlineData("scale:150% .5", "scale(1.5, .5)")]
    [InlineData("translate:20px 10px;rotate:30deg;scale:1.5;transform:translate(10px,0)", "translate(20px, 10px) rotate(30deg) scale(1.5) translate(10px, 0)")]
    [InlineData("scale:2;translate:9px;transform:none", "translate(9px) scale(2)")]
    [InlineData("translate:none;rotate:none;scale:NONE", "translate(0)")]
    public void Properties_Of_Their_Own_Move_A_Box_As_Well(string properties, string transform)
    {
        const string Box = "position:absolute;left:70px;top:40px;width:60px;height:20px;background:linear-gradient(90deg,#c33,#26a)";
        foreach (string page in new[] { "<div style=\"{0};{1}\"></div>", "<style>p::before {{ content: \"\"; {0}; {1} }}</style><p></p>" })
        {
            using var expected = TiledPaint.Lay(string.Format(page, Box, "transform:" + transform), 200, 100);
            using var actual = TiledPaint.Lay(string.Format(page, Box, properties), 200, 100);
            using var one = TiledPaint.Of(expected, 200, 100, tiles: 1);
            using var other = TiledPaint.Of(actual, 200, 100, tiles: 1);

            byte[] pixels = one.Image.ToPixelBuffer().Rgba;
            Assert.Equal(pixels, other.Image.ToPixelBuffer().Rgba);
            Assert.Contains(pixels, static value => value < 255);
        }
    }

    /// <summary>They also make the box contain what is fixed in it, and lie above what comes after it.</summary>
    [Theory]
    [InlineData("translate:10px 5px")]
    [InlineData("transform:translate(10px,5px)")]
    public void Properties_Of_Their_Own_Make_A_Stacking_Context(string property)
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"{property};height:40px\"><div style=\"position:fixed;left:20px;top:20px;width:60px;height:20px;background:#c33;z-index:-1\"></div></div>"
            + "<div style=\"margin-top:-40px;height:50px;background:#26a\"></div>", 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        Assert.Equal(new BColor(0xcc, 0x33, 0x33), paint.Image.GetPixel(89, 44));
        Assert.Equal(new BColor(0x22, 0x66, 0xaa), paint.Image.GetPixel(25, 22));
    }
}
