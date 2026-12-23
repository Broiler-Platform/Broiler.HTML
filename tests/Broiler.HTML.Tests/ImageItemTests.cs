using System.Drawing;
using System.Globalization;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Media.Image;

namespace Broiler.HTML.Tests;

/// <summary>An image as an item of a grid or a flex container, or as none. The places are those of Chromium 159.</summary>
public sealed class ImageItemTests
{
    private const string Grid = "display:grid;grid-template-columns:100px 200px;width:400px";
    private const string Column = "display:flex;flex-direction:column;width:400px";

    private static readonly BColor Red = BColor.FromArgb(255, 204, 51, 51);

    /// <summary>Its <c>z-index</c> puts it behind the box.</summary>
    [Theory]
    [InlineData("display:grid;grid-template:60px/40px 100px;position:relative", "display:block;position:fixed;left:9px;top:0;z-index:-1", "9 0 60 40 #c33, 0 0 40 60 #9cf")]
    public void It_Is_Painted_By_Its_Z_Index(string container, string style, string boxes)
    {
        string expected = string.Concat(boxes.Split(", ").Select(static box => box.Split(' ')).Select(static box =>
            $"<div style=\"position:absolute;left:{box[0]}px;top:{box[1]}px;width:{box[2]}px;height:{box[3]}px;background:{box[4]}\"></div>"));
        using var same = TestContent.Paint(expected, 200, 100);
        using var actual = TestContent.Paint($"<div style=\"{container}\">{Image(Picture(60, 40), style)}<div style=\"height:60px;background:#9cf\"></div></div>", 200, 100);

        TestContent.AssertSame(same, actual);
    }

    /// <summary>Out of the flow it is no item, and takes no cell, no gap and no room from the box.</summary>
    [Theory]
    [InlineData(Grid, "0 0 30 90")]
    [InlineData($"{Grid};justify-items:end", "70 0 30 90")]
    [InlineData($"{Column};gap:10px", "0 0 30 90")]
    [InlineData("display:flex;gap:10px;width:400px", "0 0 30 90")]
    [InlineData("display:flex;justify-content:space-between;width:400px", "0 0 30 90")]
    public void It_Takes_No_Place_When_It_Is_Positioned(string container, string box)
    {
        Assert.Equal(("340 50 60 40", box), Positioned("display:inline;position:absolute"));
        Assert.Equal(("340 50 60 40", box), Positioned("display:block;position:absolute"));
        Assert.Equal(("740 560 60 40", box), Positioned("display:block;position:fixed"));

        (string Image, string Box) Positioned(string style)
        {
            string image = Image(Picture(60, 40), $"{style};right:0;bottom:0;order:-1;align-self:center;justify-self:center");
            return Places($"<div style=\"position:relative;{container}\">{image}<div id=\"box\" style=\"width:30px;height:90px\"></div></div>");
        }
    }

    /// <summary>A fixed one has its place and its size in the window, also if the grid around it is positioned.</summary>
    [Fact]
    public void A_Fixed_One_Goes_By_The_Window()
    {
        string image = Image(Picture(60, 40), "display:block;position:fixed;right:0;bottom:0;width:50%");
        string page = $"<div style=\"position:relative;{Grid}\">{image}<div id=\"box\" style=\"height:90px\"></div></div>";

        Assert.Equal(("400 333.3 400 266.7", "0 0 100 90"), Places(page));
    }

    private static string Image(string picture, string style) => $"<img id=\"image\" src=\"{picture}\" style=\"{style}\">";

    /// <summary>The border boxes of the image and of the box on a page: left, top, width and height, to a tenth of a pixel.</summary>
    private static (string Image, string Box) Places(string body)
    {
        var document = HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><html><body style=\"margin:0\">{body}</body></html>").Document;
        using var container = TestContent.Container();
        container.SetDocumentWithStyleSet(document, baseUrl: "https://example.test/");
        var geometry = container.GetLayoutGeometry(new SizeF(800, 600));

        return (Place("image"), Place("box"));

        string Place(string id)
        {
            var place = geometry[document.Descendants().OfType<DomElement>().Single(element => element.GetAttribute("id") == id)].BorderBox;
            return string.Join(' ', new[] { place.X, place.Y, place.Width, place.Height }
                .Select(static length => (Math.Round(length, 1) + 0.0).ToString("0.#", CultureInfo.InvariantCulture)));
        }
    }

    /// <summary>The data URL of a red picture.</summary>
    private static string Picture(int width, int height)
    {
        using var bitmap = new BBitmap(width, height);
        bitmap.Clear(Red);
        return "data:image/png;base64," + Convert.ToBase64String(bitmap.Encode(ImageEncodeFormat.Png));
    }
}
