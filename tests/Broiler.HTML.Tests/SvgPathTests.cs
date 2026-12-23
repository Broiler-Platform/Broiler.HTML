using Broiler.Graphics.Rendering;
using Broiler.Graphics.Windows;

namespace Broiler.HTML.Tests;

/// <summary>
/// The paths of an SVG in a window: an icon looks as in an image. A render list has no command for them, so that a small image shows
/// them.
/// </summary>
/// <remarks>Most icons were not there at all.</remarks>
public sealed class SvgPathTests
{
    private static string Svg(string content, string attributes = "") =>
        $"<svg width=\"96\" height=\"96\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#0a7\" stroke-width=\"2\" {attributes}>{content}</svg>";

    public static TheoryData<string> Pages => new(
        [
            Svg("<path d=\"M4 4H20V20H4Z\" fill=\"#36c\" stroke=\"none\"/>"),
            Svg("<path d=\"M4 12L12 4L20 12L12 20Z\"/>"),
            Svg("<polygon points=\"4,4 20,4 20,20\" fill=\"#36c\"/>"),
            Svg("<polyline points=\"4,12 10,18 20,6\"/>"),
            // The dot of an exclamation mark is a line without a length.
            Svg("<line x1=\"12\" y1=\"4\" x2=\"12\" y2=\"13\"/><line x1=\"12\" y1=\"18\" x2=\"12.01\" y2=\"18\"/>"),
            // Each over the ones before it, whatever they are.
            Svg("<path d=\"M2 2H16V16H2Z\" fill=\"#36c\"/><rect x=\"6\" y=\"6\" width=\"14\" height=\"8\" fill=\"#fc0\" stroke=\"none\"/><path d=\"M10 4H14V20H10Z\" fill=\"#c30\"/>"),
            Svg("<path d=\"M4 4H20V20H4Z\" fill=\"#36c\" stroke=\"none\"/>", "style=\"opacity:.5\""),
            // Outside of its box, and in a round one.
            "<div style=\"padding:20px\">" + Svg("<path d=\"M-4 4H28V20H-4Z\" fill=\"#36c\" stroke=\"none\"/>", "style=\"overflow:visible\"") + "</div>",
            "<div style=\"width:96px;height:96px;overflow:hidden;border-radius:50%\">" + Svg("<path d=\"M0 0H24V24H0Z\" fill=\"#36c\" stroke=\"none\"/>") + "</div>",
            // Below the end of the window.
            "<div style=\"margin-top:50px\">" + Svg("<path d=\"M4 4H20V20H4Z\" fill=\"#36c\" stroke=\"none\"/>") + "</div>",
        ]);

    [Theory]
    [MemberData(nameof(Pages))]
    public void The_Window_Shows_What_An_Image_Shows(string page) => WindowPaint.AssertLikeAnImage(page);

    [Theory]
    [MemberData(nameof(Pages))]
    public void So_It_Does_On_Any_Display(string page) => AssertOnAnyDisplay(page, new SmoothingRenderer());

    /// <summary>Through Direct2D, which draws the window on Windows.</summary>
    [Theory]
    [MemberData(nameof(Pages))]
    public void So_Does_Direct2D(string page)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");
        AssertOnAnyDisplay(page, new Direct2DRenderer());
    }

    private static void AssertOnAnyDisplay(string page, IBroilerRenderer renderer)
    {
        using var window = new WindowPaint(page, renderer);

        Assert.Empty(window.List.UnsupportedItems);
        foreach (double scale in new[] { 1, 1.5, 2.5 })
            window.AssertNearAnImage(scale, tolerance: 48);
    }

    /// <summary>A line may keep the width that it has on the page, however large the drawing is shown there and on whatever display.</summary>
    [Fact]
    public void A_Line_Can_Keep_Its_Width() => AssertOnAnyDisplay(
        Svg("<path d=\"M4 6H20\" stroke-width=\"8\" vector-effect=\"non-scaling-stroke\"/><path d=\"M4 18H20\" stroke-width=\"2\"/>"), new SmoothingRenderer());

    /// <summary>It turns with the box that it is in.</summary>
    [Fact]
    public void An_Icon_Can_Be_Turned() => AssertOnAnyDisplay(
        "<div style=\"width:96px;transform:rotate(30deg)\">" + Svg("<path d=\"M4 4H20V12H4Z\" fill=\"#36c\" stroke=\"none\"/><line x1=\"4\" y1=\"18\" x2=\"20\" y2=\"18\"/>") + "</div>",
        new SmoothingRenderer());

    /// <summary>In a round box it is still one image, of which parts are shown. The others are for the corners.</summary>
    [Fact]
    public void An_Icon_Stays_One_Image_In_A_Round_Box()
    {
        using var window = new WindowPaint("<div style=\"width:96px;height:96px;overflow:hidden;border-radius:50%\">" + Svg("<path d=\"M0 0H24V24H0Z\"/>"));

        Assert.Single(window.Images.Select(static image => image.Image).Distinct(), static image => image.PixelSize is { Width: 96, Height: 96 });
    }

    /// <summary>
    /// The paths of an icon are one image, which is no larger than they are. It has two pixels for each one of the page in both
    /// directions, as a display may show the page larger.
    /// </summary>
    [Fact]
    public void An_Icon_Is_One_Small_Image()
    {
        using var window = new WindowPaint("<div style=\"padding:30px 60px\">" + Svg("<path d=\"M14 14H18V18H14Z\"/><polyline points=\"15,15 19,19\"/><line x1=\"14\" y1=\"19\" x2=\"19\" y2=\"14\"/>"), new SmoothingRenderer());

        var image = Assert.Single(window.Images);
        Assert.InRange(image.Destination.Width, 20, 48);
        Assert.InRange(image.Destination.Height, 20, 48);
        Assert.Equal(2, image.Source.Width / image.Destination.Width, 3);
    }

    /// <summary>The lines of a diagram are as sharp in it as they are in an image, on displays of all kinds.</summary>
    [Fact]
    public void The_Lines_Of_A_Diagram_Stay_Sharp()
    {
        const string Diagram = "<svg width=\"900\" height=\"600\" stroke=\"#0a7\" stroke-width=\"2\"><path d=\"M0 20H900M0 580H900M50 0V600\"/></svg>";
        WindowPaint.AssertLikeAnImage(Diagram, tolerance: 0);

        using var window = new WindowPaint(Diagram, new SmoothingRenderer());
        using var picture = window.Paint();
        Assert.Equal([255, 0, 0, 255], new[] { 18, 19, 20, 21 }.Select(y => (int)picture.GetPixel(100, y).R));
        Assert.Equal([255, 0, 0, 255], new[] { 48, 49, 50, 51 }.Select(x => (int)picture.GetPixel(x, 50).R));
    }
}
