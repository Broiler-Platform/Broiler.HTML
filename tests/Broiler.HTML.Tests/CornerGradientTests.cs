using Broiler.Graphics.Color;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A gradient to a corner is turned so that the colour in its middle runs through the two corners beside that one, whatever the shape of its box
/// (CSS Images 3 §3.1.1).
/// </summary>
/// <remarks>It ran at 45 degrees, which is right in a square only. Pages cut the edge of a section at an angle with such a gradient.</remarks>
public sealed class CornerGradientTests
{
    /// <summary>Which side of the line from one corner to the other each pixel is on.</summary>
    [Theory]
    [InlineData("to top right", 120, 60)]
    [InlineData("to right top", 50, 110)]
    [InlineData("to bottom right", 120, 60)]
    [InlineData("to right bottom", 197, 11)]
    [InlineData("to bottom left", 120, 60)]
    [InlineData("to left bottom", 31, 117)]
    [InlineData("to top left", 120, 60)]
    [InlineData("TO Left Top", 200, 120)]
    [InlineData("to top left", 90, 90)]
    public void The_Middle_Runs_Through_The_Corners_Beside_It(string corner, int width, int height)
    {
        using var paint = TestContent.Paint(Box($"{width}x{height}", $"linear-gradient({corner}, #36c 50%, #fc0 50%)"), Width, Height);
        bool isRight = corner.Contains("right", StringComparison.OrdinalIgnoreCase), isTop = corner.Contains("top", StringComparison.OrdinalIgnoreCase);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // How far the middle of the pixel is towards the corner, where the sides of the box are 1. The two corners beside that are at 1.
                double across = (x + .5) / width, down = (y + .5) / height;
                double towards = (isRight ? across : 1 - across) + (isTop ? 1 - down : down);
                if (Math.Abs(towards - 1) > .0001)
                    Assert.Equal(BColor.FromArgb(towards < 1 ? 0xFF3366CC : 0xFFFFCC00), paint.GetPixel(x, y));
            }
        }
    }

    /// <summary>It goes by the tile, and not by the box that is filled with it.</summary>
    [Fact]
    public void Each_Tile_Has_Its_Own_Corners() => AssertAlike(
        Box("40x20", "linear-gradient(to bottom right, #36c 50%, #fc0 50%)") + Box("40x20", "linear-gradient(to bottom right, #36c 50%, #fc0 50%)"),
        Box("40x40", "linear-gradient(to bottom right, #36c 50%, #fc0 50%) 0 0 / 40px 20px"));

    /// <summary>The ends are in the corner that it goes to and in the one across from that.</summary>
    [Fact]
    public void It_Ends_In_The_Corners()
    {
        using var paint = TestContent.Paint(Box("160x40", "linear-gradient(to top right, #000, #fff)"), Width, Height);

        Assert.InRange(paint.GetPixel(0, 39).R, 0, 4);
        Assert.InRange(paint.GetPixel(159, 0).R, 251, 255);
        Assert.InRange(paint.GetPixel(0, 0).R, 123, 127);
        Assert.InRange(paint.GetPixel(159, 39).R, 128, 132);
    }
}
