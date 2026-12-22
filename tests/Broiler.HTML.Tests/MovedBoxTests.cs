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
}
