using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.Windows;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The dashes and dots of a border without round corners lie where Chromium has them. CSS leaves that open, but a side has to
/// begin and end with one, so that the corners are closed.
/// </summary>
/// <remarks>The pen that drew them began a side with one and ended it with whatever was left, often with a gap.</remarks>
public sealed class DashedSideTests
{
    /// <summary>
    /// Sides as Chromium paints them, pixel by pixel: covered, or empty, or covered by so many tenths. A round dot covers a
    /// little less at its edges.
    /// </summary>
    public static TheoryData<string, int, string> Sides => new()
    {
        { "dashed", 1, "###" },
        { "dashed", 1, "###.3##7.6##4.9##12##8.4##6.7##3.###" },
        { "dashed", 1, "###.2##7.5##5.7##2.###.2##7.5##5.7##2.###" },
        { "dashed", 2, "##########" },
        { "dashed", 2, "#####6...6#####" },
        { "dashed", 2, "######.....7#####3....3#####7.....######" },
        { "dashed", 2, "######...8#####3..5#####5..3#####8...######" },
        { "dashed", 3, "######.5#####5.######" },
        { "dashed", 3, "######..5#####5..######..5#####5..######" },
        { "dashed", 3, "######..8#####2.6#####4.4#####6.2#####8.1######" },
        { "dashed", 4, "########.....7#######3....3#######7.....########" },
        { "dashed", 5, "########4...4########" },
        { "dashed", 6, "#####################" },
        { "dashed", 6, "############.....############.....############" },
        { "dotted", 1, "##" },
        { "dotted", 1, "##.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#" },
        { "dotted", 1, "#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#" },
        { "dotted", 2, "##.##..##..##..##..##..##..##..##..##.##" },
        { "dotted", 2, "##.##..##..##..##..##..##..##..##..##..##" },
        { "dotted", 2, "##...##..##..##..##..##..##..##..##..##..##" },
        { "dotted", 3, "###....###" },
        { "dotted", 3, "###..###...###...###...###...###...###..###" },
        { "dotted", 3, "###....###...###...###...###...###...###...###" },
        { "dotted", 5, "9###9.....2####7.....5####4.....7####2.....####9" },
        { "dotted", 6, "9####9.......6#####2......3#####6.......9####9" },
    };

    [Theory]
    [MemberData(nameof(Sides))]
    public void They_Lie_Where_Chromium_Has_Them(string style, int width, string side)
    {
        var across = DashedSide.PartsOf(new RectangleF(0, 7, side.Length, width), isHorizontal: true, width, style == "dotted").ToList();
        var down = DashedSide.PartsOf(new RectangleF(7, 0, width, side.Length), isHorizontal: false, width, style == "dotted").ToList();

        Assert.All(across, part => Assert.Equal((7, width), (part.Top, part.Height)));
        Assert.Equal(across.Select(static part => new RectangleF(part.Y, part.X, part.Height, part.Width)), down);
        for (int x = 0; x < side.Length; x++)
        {
            float covered = across.Sum(part => Math.Max(0, Math.Min(part.Right, x + 1) - Math.Max(part.Left, x)));
            Assert.True(Math.Abs(covered - Covered(side[x])) < 0.15f, $"{covered} of pixel {x} is covered.");
        }
    }

    /// <summary>Small dots lie in whole pixels, even if the side does not.</summary>
    [Fact]
    public void Small_Dots_Lie_In_Whole_Pixels()
    {
        var dots = DashedSide.PartsOf(new RectangleF(3.4f, 7, 13.2f, 2), isHorizontal: true, width: 2, isDotted: true).ToList();

        Assert.Equal([3, 7, 11, 15], dots.Select(static dot => dot.X));
        Assert.All(dots, static dot => Assert.Equal(2, dot.Width));
    }

    /// <summary>Larger ones are round, in an image and in the window.</summary>
    [Fact]
    public void Large_Dots_Are_Round()
    {
        const string Page = "<div style=\"width:84px;height:36px;border:12px dotted #36c\"></div>";
        using var image = TestContent.Paint(Page, 200, 100);
        using var window = new WindowPaint(Page);
        using var shown = window.Paint();

        foreach (Func<int, int, BColor> pixel in new Func<int, int, BColor>[] { image.GetPixel, shown.GetPixel })
        {
            Assert.All(new[] { (0, 0), (11, 0), (0, 11), (11, 11), (107, 0), (107, 59) }, place => Assert.Equal(BColor.White, pixel(place.Item1, place.Item2)));
            Assert.All(new[] { (6, 6), (1, 6), (6, 10), (101, 6), (101, 53) }, place => Assert.Equal(new BColor(0x33, 0x66, 0xcc), pixel(place.Item1, place.Item2)));
        }
    }

    /// <summary>An image has them on whole pixels, on all four sides.</summary>
    [Theory]
    [MemberData(nameof(Sides))]
    public void An_Image_Has_Them_On_Whole_Pixels(string style, int width, string side)
    {
        if (width > 3 && style == "dotted")
            return;

        int length = side.Length, far = length - width;
        using var image = TestContent.Paint(
            $"<div style=\"box-sizing:border-box;width:{length}px;height:{length}px;border:{width}px {style} #36c\"></div>", 60, 60);
        for (int along = 0; along < length; along++)
        {
            for (int row = 0; row < width; row++)
            {
                BColor[] pixels = [image.GetPixel(along, row), image.GetPixel(along, far + row), image.GetPixel(row, along), image.GetPixel(far + row, along)];
                Assert.All(pixels, pixel => Assert.Contains(pixel, new[] { BColor.White, new BColor(0x33, 0x66, 0xcc) }));
                if (length > 2 * width && along >= width && along < far && Covered(side[along]) is < 0.45f or > 0.55f)
                    Assert.All(pixels, pixel => Assert.Equal(Covered(side[along]) > 0.5f, pixel != BColor.White));
            }
        }
    }

    public static TheoryData<string> Borders => new(
        ["1px dashed #36c", "3px dashed #36c", "3px dashed rgba(50,100,200,.5)", "1px dotted #36c", "2px dotted #36c", "5px dotted #36c"]);

    /// <summary>The window has them as well.</summary>
    [Theory]
    [MemberData(nameof(Borders))]
    public void The_Window_Has_The_Same(string border) => AssertOnAnyDisplay(border, new SmoothingRenderer());

    /// <summary>Through Direct2D, which draws the window on Windows.</summary>
    [Theory]
    [MemberData(nameof(Borders))]
    public void Direct2D_Draws_Them_Too(string border)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");
        AssertOnAnyDisplay(border, new Direct2DRenderer());
    }

    private static void AssertOnAnyDisplay(string border, IBroilerRenderer renderer)
    {
        using var window = new WindowPaint($"<div style=\"margin:9px;width:123px;height:61px;border:{border}\"></div>", renderer);
        foreach (double scale in new[] { 1, 1.5, 2.5 })
            window.AssertNearAnImage(scale, tolerance: 40);
    }

    private static float Covered(char pixel) => pixel switch { '#' => 1f, '.' => 0f, _ => (pixel - '0') / 10f };
}
