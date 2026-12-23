using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.Windows;
using Broiler.HTML.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// Where outlines lie and what they look like (CSS UI 4 §3). CSS leaves much of that open. What these pages show is what Chromium
/// shows.
/// </summary>
public sealed class OutlineTests
{
    private const string Outline = "outline:4px solid #393", Ring = "outline:auto #36c", Nothing = "0 0 0 0 #fff";

    /// <summary>A line or more, away from the edge of the page. Without letters, so that nothing but the boxes takes up room.</summary>
    private static string Lines(string content) => $"<div style=\"padding:20px;font-size:0\">{content}</div>";

    [Theory]
    [InlineData(Outline, "16 16 68 38 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:thick solid #393", "15 15 70 40 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:solid #393", "17 17 66 36 #393, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:3px", "13 13 74 44 #393, 17 17 66 36 #fff, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:-4px", "20 20 60 30 #393, 24 24 52 22 #ddd")]
    // A part of a pixel does not count, but there is at least one.
    [InlineData("outline:2.9px solid #393", "18 18 64 34 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:.4px solid #393", "19 19 62 32 #393, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:2.9px", "14 14 72 42 #393, 18 18 64 34 #fff, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:.4px", "15 15 70 40 #393, 19 19 62 32 #fff, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";outline-offset:-9.7px", "20 20 60 30 #ddd, 25 25 50 20 #393, 29 29 42 12 #ddd")]
    // Further in than there is room, it goes around a line or a point in the middle.
    [InlineData(Outline + ";outline-offset:-20px", "20 20 60 30 #ddd, 36 31 28 8 #393")]
    [InlineData(Outline + ";outline-offset:-99px", "20 20 60 30 #ddd, 46 31 8 8 #393")]
    [InlineData(Outline + ";outline-offset:-99px;width:61px;height:31px", "20 20 61 31 #ddd, 46 31 9 9 #393, 50 35 1 1 #ddd")]
    [InlineData(Outline + ";width:0;height:0", "16 16 8 8 #393")]
    [InlineData(Outline + ";outline-offset:3px;width:0;height:0", "13 13 14 14 #393, 17 17 6 6 #fff")]
    // Around a box without an area only if it reaches out of that, and an automatic one never.
    [InlineData(Outline + ";outline-offset:-3px;height:0", "19 16 62 8 #393")]
    [InlineData(Outline + ";outline-offset:-4px;height:0", Nothing)]
    [InlineData(Outline + ";outline-offset:-4px;width:0", Nothing)]
    [InlineData("outline:auto #393;height:0", Nothing)]
    [InlineData("outline:auto #393;outline-offset:5px;width:0", Nothing)]
    // Two lines, if there is room for a gap.
    [InlineData("outline:6px double #393", "14 14 72 42 #393, 16 16 68 38 #fff, 18 18 64 34 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:5px double #393", "15 15 70 40 #393, 17 17 66 36 #fff, 18 18 64 34 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:4px double #393", "16 16 68 38 #393, 17 17 66 36 #fff, 19 19 62 32 #393, 20 20 60 30 #ddd")]
    [InlineData("outline:2px double #393", "18 18 64 34 #393, 20 20 60 30 #ddd")]
    // On whole pixels, so that all sides are as wide.
    [InlineData(Outline + ";margin:20.4px 0 0 20.4px", "16 16 68 38 #393, 20 20 60 30 #ddd")]
    [InlineData(Outline + ";margin:19.6px 0 0 19.6px;width:60.6px;height:30.6px", "16 16 68 38 #393, 20 20 60 30 #ddd")]
    // None.
    [InlineData("outline:4px none #393", "20 20 60 30 #ddd")]
    [InlineData("outline:4px hidden #393", "20 20 60 30 #ddd")]
    [InlineData("outline:4px solid transparent", "20 20 60 30 #ddd")]
    [InlineData("outline:0 solid #393", "20 20 60 30 #ddd")]
    [InlineData(Outline + ";visibility:hidden", Nothing)]
    public void It_Lies_Outside_The_Box(string style, string boxes) =>
        AssertShows(Box("60x30", "#ddd", "margin:20px 0 0 20px;" + style), boxes);

    public static MatrixTheoryData<string, int> Borders => new(["dotted", "dashed", "solid", "double", "groove", "ridge", "inset", "outset"], [1, 2, 3, 5, 6]);

    /// <summary>In any style it looks like a border around the box.</summary>
    [Theory]
    [MemberData(nameof(Borders))]
    public void It_Looks_Like_A_Border(string style, int width) =>
        AssertAlike(
            Box("108x58", "none", $"margin:{16 - width}px;border:{width}px {style} #36c"),
            Box("100x50", "none", $"margin:20px;outline:{width}px {style} #36c;outline-offset:4px"));

    /// <summary>Its round corners get rounder by as much as it is away from the box, and square ones stay square.</summary>
    [Theory]
    [InlineData(20, 6, 0, 26)]
    [InlineData(4, 3, 10, 17)]
    [InlineData(1, 4, 4, 9)]
    [InlineData(20, 6, -4, 22)]
    [InlineData(3, 2, -9, 0)]
    [InlineData(0, 3, 10, 0)]
    public void Its_Corners_Are_Rounder_Than_The_Box(int radius, int width, int offset, int expected) =>
        AssertAlike(
            Box($"{100 + (2 * offset)}x{50 + (2 * offset)}", "none", $"margin:{30 - offset - width}px;border:{width}px solid #36c;border-radius:{expected}px"),
            Box("100x50", "none", $"margin:30px;outline:{width}px solid #36c;outline-offset:{offset}px;border-radius:{radius}px"));

    /// <summary>
    /// The ring around what has the focus: two pixels wide, over the edge of the box, with round corners, and with a white line
    /// around it that shows on a dark page. The width does not matter.
    /// </summary>
    [Theory]
    [InlineData("outline:auto #36c", 0)]
    [InlineData("outline:9px auto #36c", 0)]
    [InlineData("outline:auto #36c;outline-offset:5px", 5)]
    [InlineData("outline:auto #36c;outline-offset:-4px", -4)]
    public void An_Automatic_One_Is_A_Round_Ring(string style, int offset)
    {
        using var image = TestContent.Paint(Box("200x120", "#246", "", Box("80x60", "#ddd", $"position:absolute;left:20px;top:20px;{style}")), Width, Height);
        BColor page = new(0x22, 0x44, 0x66), blue = new(0x33, 0x66, 0xcc), box = new(0xdd, 0xdd, 0xdd);
        BColor outside = offset < 0 ? box : page, inside = offset > 0 ? page : box;

        int left = 20 - offset;
        Assert.Equal([outside, BColor.White, blue, blue, inside], Enumerable.Range(left - 3, 5).Select(x => image.GetPixel(x, 50)));
        Assert.Equal([inside, blue, blue, BColor.White, outside], Enumerable.Range(99 + offset - 1, 5).Select(x => image.GetPixel(x, 50)));
        Assert.Equal(outside, image.GetPixel(left - 2, left - 2));
        Assert.InRange(WindowPaint.Difference(blue, image.GetPixel(left, left)), 0, 9);
    }

    /// <summary>The window shows what an image shows. A see-through one is not darker anywhere.</summary>
    [Theory]
    [InlineData("outline:4px solid rgba(50,150,50,.5)")]
    [InlineData("outline:4px solid #393;opacity:.5")]
    [InlineData("outline:2px dotted rgba(50,150,50,.5)")]
    [InlineData("outline:6px double #393;outline-offset:2px")]
    [InlineData("outline:6px ridge #393")]
    public void It_Looks_So_In_The_Window(string style)
    {
        WindowPaint.AssertLikeAnImage(Lines(Box("90x40", "#ddd", style)));
    }

    public static TheoryData<string> Smooth => new(
        ["outline:4px solid rgba(50,150,50,.5)", "outline:3px dashed #393", "outline:5px dotted #393", "outline:4px solid #393;border-radius:9px", Ring]);

    /// <summary>So do those with smooth edges, however large the display shows the page.</summary>
    [Theory]
    [MemberData(nameof(Smooth))]
    public void It_Looks_So_On_Any_Display(string style) => AssertOnAnyDisplay(style, static () => new SmoothingRenderer());

    /// <summary>Through Direct2D, which draws the window on Windows.</summary>
    [Theory]
    [MemberData(nameof(Smooth))]
    public void Direct2D_Draws_It_Too(string style)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");
        AssertOnAnyDisplay(style, static () => new Direct2DRenderer());
    }

    private static void AssertOnAnyDisplay(string style, Func<IBroilerRenderer> renderer)
    {
        using var window = new WindowPaint(Lines(Box("90x40", "#ddd", style)), renderer());
        foreach (double scale in new[] { 1, 1.5, 2.5 })
            window.AssertNearAnImage(scale, tolerance: 40);
    }

    /// <summary>A page is painted in tiles without a seam where they meet.</summary>
    [Theory]
    [InlineData("outline:4px solid #393;border-radius:9px")]
    [InlineData("outline:3px dotted #393")]
    [InlineData(Ring)]
    public void It_Is_Painted_In_Tiles(string style) => TiledPaint.AssertSeamless(
        Lines(Box("90x330", "#ddd", style)), 200, 400);
}
