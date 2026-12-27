using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A picture with <c>display: block</c>, a width and an <c>auto</c> margin at its side is as wide as browsers have it, and
/// where they have it.
/// </summary>
/// <remarks>
/// Such a picture is wrapped in an anonymous block, and had its width and its side margins handed to that. So a floated one
/// was in the middle, where its block was, a positioned one was as wide as the box it is positioned in, and an <c>em</c> was
/// one of the font around it. Now it keeps them, unless it is an item of a column or a grid. The places are Chromium 159's, in
/// a page 400px wide.
/// </remarks>
public sealed class BlockImageTests
{
    private const int Width = 400, Height = 200;

    private static readonly BColor Red = BColor.FromArgb(255, 204, 51, 51);

    /// <summary>20 by 10 pixels, all of them red.</summary>
    private static readonly string Picture = TestContent.Picture(Red);

    /// <summary>600 by 300 pixels.</summary>
    private const string WidePicture = "data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%22600%22 height=%22300%22/%3E";

    /// <summary>Its margins place it between two edges. With one or none, they count as nothing.</summary>
    [Theory]
    [InlineData("left:0;right:0;margin:0 auto;width:100px", 150, 100)]
    [InlineData("left:0;right:0;margin:0 auto;width:50%", 100, 200)]
    [InlineData("left:0;right:0;margin:0 auto;width:100px;padding:10px", 140, 120)]
    [InlineData("left:0;right:0;margin:0 auto;width:300px;max-width:50%", 100, 200)]
    [InlineData("left:0;right:0;margin-left:auto;width:100px", 300, 100)]
    [InlineData("left:0;right:0;margin-right:auto;width:100px", 0, 100)]
    [InlineData("left:40px;right:0;margin:0 auto;width:100px", 170, 100)]
    [InlineData("left:20px;margin:0 auto;width:100px", 20, 100)]
    [InlineData("right:20px;margin:0 auto;width:100px", 280, 100)]
    [InlineData("margin:0 auto;width:100px", 0, 100)]
    public void A_Positioned_One_Is_Between_Its_Edges(string image, float left, float width)
    {
        foreach (string box in new[] { "", "display:flex;flex-direction:column", "display:grid" })
            AssertPlace($"position:relative;height:{Height}px;{box}", "position:absolute;" + image, left, width);

        AssertPlace("", "position:fixed;" + image, left, width);
    }

    [Theory]
    [InlineData("float:left;margin:0 auto;width:100px", 0, 100)]
    [InlineData("float:right;margin:0 auto;width:100px", 300, 100)]
    [InlineData("float:right;margin:0 10px 0 auto;width:100px;padding:5px", 280, 110)]
    [InlineData("float:left;margin:0 auto;width:50%", 0, 200)]
    [InlineData("float:right;margin-left:auto;width:300px;max-width:50%", 200, 200)]
    public void A_Floated_One_Is_At_The_Edge(string image, float left, float width) => AssertPlace("", image, left, width);

    /// <summary>The second of two is beside the first. Each was in the middle, one below the other.</summary>
    [Fact]
    public void Floated_Ones_Are_Side_By_Side()
    {
        const string Style = "display:block;float:left;margin:0 auto;width:100px";
        using var container = TiledPaint.Lay($"<img src=\"{Picture}\" style=\"{Style}\"><img id=\"image\" src=\"{Picture}\" style=\"{Style}\">", Width, Height);

        Assert.Equal(new RectangleF(100, 0, 100, 50), container.GetElementRectangle("image"));
    }

    /// <summary>It has a font size of 20px here, in 16px text.</summary>
    [Theory]
    [InlineData("margin:0 auto;width:5em", 150, 100)]
    [InlineData("margin:0 auto;width:5em;padding:10px", 140, 120)]
    [InlineData("margin:0 auto 0 1em;width:100px", 20, 100)]
    [InlineData("margin:0 auto;width:5em;max-width:100%", 150, 100)]
    [InlineData("margin:0 auto;width:300px;max-width:5em", 150, 100)]
    [InlineData("margin:0 auto;width:10px;min-width:5em", 150, 100)]
    public void An_Em_Is_One_Of_Its_Own_Font(string image, float left, float width) => AssertPlace("", "font-size:20px;" + image, left, width);

    [Theory]
    [InlineData("margin:0 auto;width:100px", 150, 100)]
    [InlineData("margin:0 auto;width:100px;padding:10px", 140, 120)]
    [InlineData("margin:0 auto;width:100px;height:50px;padding:10px;box-sizing:border-box", 150, 100)]
    [InlineData("margin-left:auto;width:50%", 200, 200)]
    [InlineData("margin:0 auto;width:50%;padding:0 5%", 80, 240)]
    [InlineData("margin:0 auto;width:300px;max-width:50%", 100, 200)]
    [InlineData("margin:0 auto;width:500px", 0, 500)]
    [InlineData("margin:0 auto;width:fit-content", 190, 20)]
    public void One_In_A_Block_Is_Where_Its_Margins_Put_It(string image, float left, float width) => AssertPlace("", image, left, width);

    /// <summary>
    /// A column takes the block around the picture for its item, so that still has its width and margins. A grid reads them from the
    /// picture in it.
    /// </summary>
    /// <remarks>
    /// Not in an <c>inline-grid</c> with <c>width: 100%</c>: with Broiler.Layout 0.1.0-preview.32, nothing in that is laid out, not even
    /// a block of text.
    /// </remarks>
    [Theory]
    [InlineData("margin:0 auto;width:100px", 150, 100)]
    [InlineData("margin:0 auto;width:100px;padding:10px", 140, 120)]
    [InlineData("margin:0 auto;width:100px;height:50px;padding:10px;box-sizing:border-box", 150, 100)]
    [InlineData("margin-left:auto;width:50%", 200, 200)]
    [InlineData("margin:0 auto;width:300px;max-width:50%", 100, 200)]
    [InlineData("margin:0 auto;width:100px;float:right", 150, 100)]
    public void So_Is_One_In_A_Column_Or_A_Grid(string image, float left, float width)
    {
        foreach (string align in new[] { "normal", "start", "center", "end" })
        {
            AssertPlace($"display:flex;flex-direction:column;align-items:{align}", image, left, width);
            AssertPlace($"display:inline-flex;width:100%;flex-direction:column;align-items:{align}", image, left, width);
            AssertPlace($"display:grid;justify-items:{align}", image, left, width);
        }
    }

    /// <summary>
    /// With a percentage for its <c>max-width</c>, a picture of 600px does not make the box around it wider than there is room
    /// for, which is 300px here.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"display:flex\"><div style=\"flex:1\">IMAGE</div><div style=\"width:100px;flex-shrink:0\"></div></div>", 0, 300)]
    [InlineData("<div style=\"display:flex\"><div>IMAGE</div><div style=\"width:100px;flex-shrink:0\"></div></div>", 0, 300)]
    [InlineData("<div style=\"display:grid;grid-template-columns:100px 1fr\"><div></div><div>IMAGE</div></div>", 100, 300)]
    [InlineData("<table style=\"width:100%;border-spacing:0\"><tr><td style=\"padding:0;width:100px\"></td><td style=\"padding:0\">IMAGE</td></tr></table>", 100, 300)]
    [InlineData("<div style=\"width:300px\"><div style=\"display:inline-block\">IMAGE</div></div>", 0, 300)]
    public void A_Wide_One_Gives_Way_To_The_Box_Around_It(string page, float left, float width)
    {
        foreach (string image in new[] { "width:fit-content;max-width:100%", "width:max-content;max-width:100%" })
            AssertPlaceOf(page.Replace("IMAGE", $"<img id=\"image\" src=\"{WidePicture}\" style=\"display:block;margin:0 auto;{image}\">"), left, width);
    }

    /// <summary>In a box as wide as its content, half of that is the same in each layout, as when a window is resized.</summary>
    [Theory]
    [InlineData("float:left")]
    [InlineData("position:absolute")]
    [InlineData("display:inline-block")]
    public void Half_As_Wide_As_Its_Box_It_Stays_So(string box) => AssertPlace(box, "margin:0 auto;width:200px;max-width:50%", 50, 100);

    /// <summary>It is painted where a script finds it.</summary>
    [Theory]
    [InlineData("position:absolute;left:0;right:0;margin:0 auto;width:100px;height:50px", 150)]
    [InlineData("float:right;margin:0 auto;width:100px;height:50px", 300)]
    [InlineData("font-size:20px;margin:0 auto;width:5em;height:50px", 150)]
    public void It_Is_Painted_There(string image, int left)
    {
        using var expected = TestContent.Paint($"<div style=\"width:100px;height:50px;margin-left:{left}px;background:#c33\"></div>", Width, Height);
        using var actual = TestContent.Paint(Page("position:relative", image), Width, Height);

        TestContent.AssertSame(expected, actual);
    }

    private static void AssertPlace(string box, string image, float left, float width) => AssertPlaceOf(Page(box, image), left, width);

    /// <summary>The border box of the picture in 16px text, in the first layout and in another one.</summary>
    private static void AssertPlaceOf(string page, float left, float width)
    {
        using var container = TiledPaint.Lay($"<div style=\"font:16px/20px sans-serif\">{page}</div>", Width, Height);
        for (int layout = 1; layout <= 2; layout++)
        {
            var place = container.GetElementRectangle("image")!.Value;
            Assert.True(Math.Abs(left - place.X) < 0.1f && Math.Abs(width - place.Width) < 0.1f,
                $"It is {place.Width}px wide at {place.X}px in layout {layout}, and not {width}px at {left}px: {page}");
            container.PerformLayout();
        }
    }

    private static string Page(string box, string image) =>
        $"<div style=\"{box}\"><img id=\"image\" src=\"{Picture}\" style=\"display:block;{image}\"></div>";
}
