using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// The colour functions of a CSS <c>filter</c> value, parsed once for the layer they apply to
/// (<see cref="ColorFilter"/>). Expected colours follow the matrices of Filter Effects §16.
/// </summary>
public sealed class ColorFilterTests
{
    [Theory]
    [InlineData("invert(1)", 0xFF0A141Eu, 0xFFF5EBE1u)]
    [InlineData("invert()", 0xFF0A141Eu, 0xFFF5EBE1u)]
    [InlineData("invert(0%)", 0xFF0A141Eu, 0xFF0A141Eu)]
    [InlineData("grayscale(1)", 0xFFFF0000u, 0xFF363636u)]
    [InlineData("brightness(200%)", 0xFF0A14C8u, 0xFF1428FFu)]
    [InlineData("contrast(0)", 0xFF0A14C8u, 0xFF808080u)]
    [InlineData("opacity(50%)", 0xC80A141Eu, 0x640A141Eu)]
    [InlineData("saturate(0)", 0xFFFF0000u, 0xFF363636u)]
    [InlineData("sepia(1)", 0xFFFFFFFFu, 0xFFFFFFEFu)]
    [InlineData("hue-rotate(180deg)", 0xFFFF0000u, 0xFF006D6Du)]
    [InlineData("hue-rotate(0.5turn)", 0xFFFF0000u, 0xFF006D6Du)]
    public void Each_Function_Gives_The_Colour_Its_Matrix_Does(string filter, uint colour, uint expected) =>
        Assert.Equal(Argb(expected), ColorFilter.Parse(filter).Apply(Argb(colour)));

    /// <summary>Half as bright and then inverted is not inverted and then half as bright.</summary>
    [Fact]
    public void Functions_Apply_Left_To_Right()
    {
        var grey = BColor.FromArgb(255, 200, 200, 200);

        Assert.Equal(BColor.FromArgb(255, 155, 155, 155), ColorFilter.Parse("brightness(50%) invert(1)").Apply(grey));
        Assert.Equal(BColor.FromArgb(255, 28, 28, 28), ColorFilter.Parse("invert(1) brightness(50%)").Apply(grey));
    }

    /// <summary>A function the rasterizer does not model leaves the others their effect.</summary>
    [Fact]
    public void An_Unsupported_Function_Is_Skipped() =>
        Assert.Equal(Argb(0xFFF5EBE1), ColorFilter.Parse("blur(4px) INVERT(1) drop-shadow(0 0 2px red)").Apply(Argb(0xFF0A141E)));

    private static BColor Argb(uint value) =>
        BColor.FromArgb((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
}
