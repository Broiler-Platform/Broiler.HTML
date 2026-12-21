using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Core.Handlers;
using Broiler.HTML.Image;
using Broiler.Media.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A <c>data:</c> image a document shows several times is decoded for its first two uses and copied after
/// that (<see cref="InlineImageBodies"/>).
/// </summary>
public sealed class InlineImageTests
{
    private static readonly BColor Red = BColor.FromArgb(255, 220, 30, 30);
    private static readonly BColor Blue = BColor.FromArgb(255, 30, 30, 220);

    /// <summary>The first use keeps nothing; every use from the second on gets one and the same body.</summary>
    [Fact]
    public void A_Body_Is_Kept_From_The_Second_Use()
    {
        var bodies = new InlineImageBodies();
        int reads = 0;
        byte[] Read(string url)
        {
            reads++;
            return [1, 2, 3];
        }

        Assert.Null(bodies.Repeated("data:image/png,a", Read));
        Assert.Equal(0, reads);

        var second = bodies.Repeated("data:image/png,a", Read);
        Assert.NotNull(second);
        Assert.Same(second, bodies.Repeated("data:image/png,a", Read));
        Assert.Equal(1, reads);

        Assert.Null(bodies.Repeated("data:image/png,b", Read));
    }

    /// <summary>A URL that holds no image is no image the second time either.</summary>
    [Fact]
    public void A_Url_Without_An_Image_Stays_One()
    {
        var bodies = new InlineImageBodies();

        Assert.Null(bodies.Repeated("data:image/png;nonsense", static _ => null));
        Assert.Null(bodies.Repeated("data:image/png;nonsense", static _ => null));
    }

    /// <summary>
    /// Each box shows the picture, the shared ones and one of its own between them, and a new document in
    /// the same container starts afresh.
    /// </summary>
    [Fact]
    public void Every_Use_Of_A_Repeated_Image_Is_Painted()
    {
        string red = Url(Red), blue = Url(Blue);
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(100, 20);

        Assert.Equal([Red, Red, Blue, Red, Red], Paint(red, red, blue, red, red));
        Assert.Equal([Blue, Blue, Blue, Red, Blue], Paint(blue, blue, blue, red, blue));

        BColor[] Paint(params string[] sources)
        {
            var page = "<!DOCTYPE html><body style=\"margin:0;font-size:0\">" + string.Concat(sources.Select(static source =>
                $"<img width=\"20\" height=\"20\" src=\"{source}\">"));
            Assert.Empty(TestContent.Render(container, page, "https://example.test/"));

            using var bitmap = new BBitmap(100, 20);
            bitmap.Clear(BColor.White);
            container.PerformPaint(bitmap, new RectangleF(0, 0, 100, 20));
            return sources.Select((_, index) => bitmap.GetPixel(index * 20 + 10, 10)).ToArray();
        }
    }

    private static string Url(BColor color)
    {
        using var bitmap = new BBitmap(20, 20);
        bitmap.Clear(color);
        return "data:image/png;base64," + Convert.ToBase64String(bitmap.Encode(ImageEncodeFormat.Png));
    }
}
