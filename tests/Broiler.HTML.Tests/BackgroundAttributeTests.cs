using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Media.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// The <c>background</c> attribute holds a URL (HTML §15.3.2, the page, and §15.3.8, tables), taken as it is
/// written.
/// </summary>
/// <remarks>
/// It was put into lower case, as the keywords and colours of the attributes beside it are. A server that
/// tells cases apart had no such file, and a <c>data:</c> URL held another picture or none. The value then
/// stood in for a CSS one, so a comma or a bracket in it ended the URL.
/// </remarks>
public sealed class BackgroundAttributeTests
{
    [Theory]
    [InlineData("Img/Foo.PNG")]
    [InlineData("  Img/Foo.PNG ", "Img/Foo.PNG")]
    [InlineData("/Bilder/Größe.JPG?Id=A")]
    [InlineData("photo (1), final.JPG")]
    [InlineData("linear-gradient(red,red)")]
    public void The_Url_Is_Requested_As_Written(string attribute, string? expected = null)
    {
        Assert.Equal([expected ?? attribute], Requested($"<table background=\"{attribute}\"><tr><td>cell</td></tr></table>"));
    }

    [Fact]
    public void An_Empty_Attribute_Requests_Nothing() =>
        Assert.Empty(Requested("<table background=\"\"><tr><td background=\" \">cell</td></tr></table>"));

    /// <summary>It is a hint: the page's own CSS comes before it.</summary>
    [Fact]
    public void The_Pages_Css_Overrides_It() =>
        Assert.Equal(["Css.PNG"], Requested("<style>td { background-image: url(Css.PNG) }</style><table><tr><td background=\"Hint.PNG\">cell</td></tr></table>"));

    /// <summary>A <c>data:</c> URL, in which every letter's case counts, is painted: on the page and on a cell.</summary>
    [Theory]
    [InlineData("<body style=\"margin:0\" background=\"URL\">")]
    [InlineData("<body style=\"margin:0\"><table cellspacing=\"0\"><tr><td background=\"URL\" width=\"100\" height=\"60\"></td></tr></table>")]
    public void A_Data_Url_Is_Painted(string page)
    {
        using var picture = new BBitmap(4, 4);
        picture.Clear(BColor.FromArgb(255, 200, 40, 90));
        var url = "data:image/png;base64," + Convert.ToBase64String(picture.Encode(ImageEncodeFormat.Png));

        using var container = TestContent.Container();
        container.MaxSize = new SizeF(100, 60);
        Assert.Empty(TestContent.Render(container, "<!DOCTYPE html>" + page.Replace("URL", url), "https://example.test/"));
        using var paint = TiledPaint.Of(container, 100, 60, tiles: 1);

        Assert.Equal(BColor.FromArgb(255, 200, 40, 90), paint.Image.GetPixel(50, 30));
    }

    private static List<string> Requested(string body)
    {
        var sources = new List<string>();
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(300, 200);
        container.ImageLoad += (_, load) =>
        {
            sources.Add(load.Src);
            load.Handled = true;
        };

        TestContent.Render(container, $"<!DOCTYPE html><body>{body}</body>", "https://example.test/");
        return sources;
    }
}
