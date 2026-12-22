using System.Globalization;
using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The shape and the size of a radial gradient (CSS Images 3 §3.2), as Chromium draws them.
/// </summary>
/// <remarks>
/// Every radial gradient was an ellipse that reached the farthest sides of its box. The default reaches the
/// farthest corner, so nearly each of them was too small by a third; <c>circle</c>, the size keywords and
/// lengths were skipped. The box here is 200 by 100 pixels, an em 20.
/// </remarks>
public sealed class RadialGradientTests
{
    [Theory]
    // The default is an ellipse through the farthest corner.
    [InlineData("", 141.42, 70.71)]
    [InlineData("ellipse", 141.42, 70.71)]
    [InlineData("circle", 111.8, 111.8)]
    [InlineData("at 50px 30px", 212.13, 98.99)]
    [InlineData("circle at 50px 30px", 165.53, 165.53)]
    // From (50, 30) the closest sides are 50 and 30 away, the farthest 150 and 70.
    [InlineData("closest-side at 50px 30px", 50, 30)]
    [InlineData("circle closest-side at 50px 30px", 30, 30)]
    [InlineData("farthest-side at 50px 30px", 150, 70)]
    [InlineData("circle farthest-side at 50px 30px", 150, 150)]
    [InlineData("closest-corner at 50px 30px", 70.71, 42.43)]
    [InlineData("circle closest-corner at 50px 30px", 58.31, 58.31)]
    [InlineData("ellipse farthest-corner at 50px 30px", 212.13, 98.99)]
    [InlineData("circle farthest-corner at 50px 30px", 165.53, 165.53)]
    // A centre outside the box is as far from the sides as it is.
    [InlineData("farthest-side at -40px 50%", 240, 50)]
    [InlineData("circle closest-corner at -40px 50%", 64.03, 64.03)]
    // One length is the radius of a circle, two are those of an ellipse.
    [InlineData("40px", 40, 40)]
    [InlineData("circle 2em", 40, 40)]
    [InlineData("60px 20px", 60, 20)]
    [InlineData("ellipse 30% 40%", 60, 40)]
    [InlineData("calc(50% - 40px) 1em", 60, 20)]
    // The words come in any order and case.
    [InlineData("closest-side circle at 50px 30px", 30, 30)]
    [InlineData("40px circle at left 3em top 2em", 40, 40)]
    [InlineData("CIRCLE Closest-Side AT 50px 30px", 30, 30)]
    [InlineData("circle 40px at 50px 30px in oklch", 40, 40)]
    [InlineData("in hsl longer hue circle 40px", 40, 40)]
    public void The_Shape_Has_The_Size_Css_Gives_It(string shape, double radiusX, double radiusY)
    {
        var radii = Assert.IsType<RadialGradientStops>(Item($"{(shape.Length > 0 ? shape + ", " : "")}red, blue").Stops).Radii;

        Assert.Equal(radiusX, radii.Width, 0.01);
        Assert.Equal(radiusY, radii.Height, 0.01);
    }

    /// <summary>
    /// Outside its shape a gradient goes on for as long as it has stops: the ellipse handed to the canvas
    /// runs through the last of them.
    /// </summary>
    [Theory]
    [InlineData("circle 50px, red, blue", 50, "0 1")]
    [InlineData("circle 50px, red 10px, blue 40px", 50, "0.2 0.8")]
    [InlineData("circle 20px, red 10px, blue 60px", 60, "0.1667 1")]
    [InlineData("circle 50px, red, lime 100%, blue 180%", 90, "0 0.5556 1")]
    [InlineData("circle 20px, red 150%, blue 250%", 50, "0.6 1")]
    [InlineData("60px 20px, red 30px, blue 90px", 90, "0.3333 1")]
    public void Stops_Beyond_The_Shape_Are_Kept(string arguments, double radiusX, string positions)
    {
        var stops = Assert.IsType<RadialGradientStops>(Item(arguments).Stops);

        Assert.Equal(radiusX, stops.Radii.Width, 0.01);
        Assert.Equal(positions, string.Join(" ", stops.Select(static stop => Math.Round(stop.Position, 4).ToString("0.####", CultureInfo.InvariantCulture))));
    }

    /// <summary>A shape without width or height leaves only the last colour, as do stops that all lie before the centre.</summary>
    [Theory]
    [InlineData("circle 0, red, blue")]
    [InlineData("40px 0, red, blue")]
    [InlineData("0 40px, red 20px, blue 60px")]
    [InlineData("closest-side at left, red, blue")]
    [InlineData("closest-corner at 0 0, red, blue")]
    [InlineData("circle 50px, red -50%, blue -10%")]
    public void A_Shape_Of_No_Size_Is_The_Last_Colour(string arguments)
    {
        using var container = TiledPaint.Lay(Box(arguments), 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        foreach (var (x, y) in new[] { (0, 0), (100, 50), (199, 99) })
            Assert.Equal(BColor.FromArgb(255, 0, 0, 255), paint.Image.GetPixel(x, y));
    }

    /// <summary>What describes no shape makes the whole gradient invalid: the box shows its background colour.</summary>
    [Theory]
    [InlineData("circle 40%")]
    [InlineData("circle 40px 20px")]
    [InlineData("ellipse 40px")]
    [InlineData("-10px")]
    [InlineData("40px -5px")]
    [InlineData("circle 40")]
    [InlineData("circle circle")]
    [InlineData("closest-side farthest-side")]
    [InlineData("40px closest-side")]
    [InlineData("10px 20px 30px")]
    [InlineData("square at center")]
    [InlineData("circle 10deg")]
    [InlineData("circle rgb(255, 0, 0)")]
    // Nor does a length the renderer cannot work out make a shape of these.
    [InlineData("-8cqw")]
    [InlineData("circle 8cqw 8cqw")]
    [InlineData("8cqw closest-side")]
    [InlineData("ellipse clamp(10px, 50px, 30px)")]
    [InlineData("circle clamp(10%, 20%, 30%)")]
    public void A_Shape_That_Is_None_Paints_Nothing(string shape)
    {
        using var container = TiledPaint.Lay(Box($"{shape}, red, blue", "background-color:lime"), 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        Assert.Equal(BColor.FromArgb(255, 0, 255, 0), paint.Image.GetPixel(100, 50));
    }

    /// <summary>
    /// A valid size may have a unit or function that Broiler.CSS does not know, such as <c>cqw</c> or
    /// <c>round()</c>. The whole gradient vanished over it. It is still a circle or an ellipse around its
    /// centre, and a stop given in pixels lies where it would in any size.
    /// </summary>
    [Theory]
    [InlineData("circle clamp(10px, 50px, 30px)", true)]
    [InlineData("CLAMP(10px, 50px, 30px)", true)]
    [InlineData("circle calc(1px * sqrt(900))", true)]
    [InlineData("8cqw", true)]
    [InlineData("8cqw 45px", false)]
    [InlineData("ellipse 20% round(43px, 5px)", false)]
    public void A_Size_That_Cannot_Be_Worked_Out_Leaves_The_Shape(string shape, bool isCircle)
    {
        string arguments = $"{shape} at 60px 40px, red 20px, blue 20px";
        var radii = Assert.IsType<RadialGradientStops>(Item(arguments).Stops).Radii;
        Assert.Equal(isCircle, radii.Width == radii.Height);

        using var container = TiledPaint.Lay(Box(arguments), 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);
        Assert.Equal(BColor.FromArgb(255, 255, 0, 0), paint.Image.GetPixel(79, 40));
        Assert.Equal(BColor.FromArgb(255, 0, 0, 255), paint.Image.GetPixel(80, 40));
    }

    /// <summary>
    /// The shape in pixels: a hard edge at its end, looked for to the right of the centre and below it, and on
    /// the diagonal, where an ellipse is as far from its centre as its equation says.
    /// </summary>
    [Theory]
    [InlineData("circle 40px", 40, 40)]
    [InlineData("60px 20px", 60, 20)]
    [InlineData("circle closest-side", 50, 50)]
    [InlineData("30% 40%", 60, 40)]
    public void The_Canvas_Draws_The_Shape(string shape, int radiusX, int radiusY)
    {
        using var container = TiledPaint.Lay(Box($"{shape}, black 100%, white 100%"), 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        for (int y = 0; y < 100; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                double across = (x + 0.5 - 100) / radiusX, down = (y + 0.5 - 50) / radiusY;
                double distance = Math.Sqrt(across * across + down * down);
                if (Math.Abs(distance - 1) > 0.001)
                    Assert.Equal(distance < 1 ? BColor.Black : BColor.White, paint.Image.GetPixel(x, y));
            }
        }
    }

    /// <summary>The default fades out at the corners, where the sides are at 1/√2 of the way.</summary>
    [Fact]
    public void The_Default_Ends_In_The_Corners()
    {
        using var container = TiledPaint.Lay(Box("black, white"), 200, 100);
        using var paint = TiledPaint.Of(container, 200, 100, tiles: 1);

        Assert.InRange(paint.Image.GetPixel(0, 0).R, 252, 255);
        Assert.InRange(paint.Image.GetPixel(199, 99).R, 252, 255);
        Assert.InRange(paint.Image.GetPixel(199, 50).R, 178, 182);
        Assert.InRange(paint.Image.GetPixel(100, 0).R, 177, 182);
    }

    /// <summary>The other two kinds find their colour space and centre among the words the same way.</summary>
    [Fact]
    public void Linear_And_Conic_Gradients_Read_Their_Words_In_Any_Order()
    {
        var linear = Item("in oklch to right, red, blue", "linear");
        Assert.Equal((90f, "oklch"), (linear.Angle, linear.InterpolationSpace));
        linear = Item("100grad in hsl shorter hue, red, blue", "linear");
        Assert.Equal((90f, "hsl"), (linear.Angle, linear.InterpolationSpace));

        var conic = Item("from 90deg at 50px 25% in hsl, red, blue", "conic");
        Assert.Equal((90f, 0.25f, 0.25f, "hsl"), (conic.FromAngle, conic.CenterX, conic.CenterY, conic.InterpolationSpace));
        conic = Item("in oklch, red, blue", "conic");
        Assert.Equal((2, "oklch"), (conic.Stops!.Count, conic.InterpolationSpace));
    }

    private static string Box(string arguments, string style = "", string kind = "radial") =>
        $"<div style=\"width:200px;height:100px;font-size:20px;{style};background-image:{kind}-gradient({arguments})\"></div>";

    private static DrawTiledGradientItem Item(string arguments, string kind = "radial")
    {
        using var container = TiledPaint.Lay(Box(arguments, kind: kind), 200, 100);
        return Assert.Single(container.CreateDisplayList().Items.OfType<DrawTiledGradientItem>());
    }
}
