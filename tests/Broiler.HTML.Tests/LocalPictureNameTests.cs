using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Media.Image;

namespace Broiler.HTML.Tests;

/// <summary>A page on the disk shows the pictures beside it, whatever they are called.</summary>
/// <remarks>
/// A name with a blank was looked for in the current folder and not beside the page, and one in the address of a style sheet as it is
/// encoded there: a photo called <c>photo (1).jpg</c> was missing.
/// </remarks>
public sealed class LocalPictureNameTests : IDisposable
{
    private static readonly BColor Blue = new(51, 102, 204);

    private readonly string _folder = Directory.CreateTempSubdirectory("broiler pictures ").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("photo.png", "photo.png")]
    [InlineData("my photo.png", "my photo.png")]
    [InlineData("my photo.png", "my%20photo.png")]
    [InlineData("photo (1).png", "photo (1).png")]
    [InlineData("fünf.png", "fünf.png")]
    [InlineData("a+b,c.png", "a+b,c.png")]
    [InlineData("100%.png", "100%25.png")]
    public void It_Is_Found(string name, string address)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "pages"));
        Directory.CreateDirectory(Path.Combine(_folder, "my pictures"));
        using (var bitmap = new BBitmap(4, 4))
        {
            bitmap.Clear(Blue);
            bitmap.Save(Path.Combine(_folder, "my pictures", name));
        }

        File.WriteAllText(Path.Combine(_folder, "pages", "style.css"), $".b{{background:url(\"../my pictures/{address}\") center/cover}}");
        string page = Path.Combine(_folder, "pages", "page.html");

        using var container = TestContent.Container();
        container.MaxSize = new System.Drawing.SizeF(80, 20);
        container.SetHtmlWithStyleSet(
            $"<!DOCTYPE html><link rel=\"stylesheet\" href=\"style.css\"><style>i,img{{float:left;width:20px;height:20px}}</style><body style=\"margin:0\">"
            + $"<img src=\"../my pictures/{address}\"><i class=\"b\"></i><i style=\"background:url('../my pictures/{address}') center/cover\"></i>",
            baseUrl: new Uri(page).AbsoluteUri);
        using var picture = new BBitmap(80, 20);
        picture.Clear(BColor.White);
        container.PerformLayout(picture, new System.Drawing.RectangleF(0, 0, 80, 20));
        container.PerformPaint(picture, new System.Drawing.RectangleF(0, 0, 80, 20));

        Assert.Equal([Blue, Blue, Blue, BColor.White], new[] { 10, 30, 50, 70 }.Select(x => picture.GetPixel(x, 10)));
    }
}
