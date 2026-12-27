using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>An SVG file in an <c>object</c> or <c>embed</c> is a picture like in an <c>img</c>, wherever it is loaded from.</summary>
/// <remarks>
/// Only files on the disk were shown in an <c>object</c>. They had the size of the text that was to stand there without them, and lay behind
/// it. A page out of the network had nothing but this text.
/// </remarks>
public sealed class SvgObjectTests : IDisposable
{
    private static readonly BColor Blue = new(51, 102, 204), Red = new(204, 51, 51);

    private const string File = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"60\" height=\"30\"><rect width=\"60\" height=\"30\" fill=\"#36c\"/></svg>";

    private readonly string _folder = Directory.CreateTempSubdirectory("broiler svg ").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The colours of a page in the middle of the picture and beside it, and in the place of what is behind it.</summary>
    private static (BColor Picture, BColor Below, BColor Behind) Show(string element, string baseUrl)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(200, 60);
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><style>i{{display:inline-block;width:10px;height:10px;vertical-align:top;background:#c33}}</style><body style=\"margin:0;font-size:0\">{element}<i></i>", baseUrl: baseUrl);
        using var picture = new BBitmap(200, 60);
        picture.Clear(BColor.White);
        container.PerformLayout(picture, new RectangleF(0, 0, 200, 60));
        container.PerformPaint(picture, new RectangleF(0, 0, 200, 60));
        return (picture.GetPixel(30, 15), picture.GetPixel(30, 40), picture.GetPixel(65, 5));
    }

    public static TheoryData<string> Elements => new(
        [
            "<object data=\"a.svg\"></object>",
            "<object data=\"a.svg\" type=\"image/svg+xml\"><i></i></object>",
            "<object data=\"a.svg?1#part\"><p>text</p></object>",
            "<object data=\"picture\" type=\" IMAGE/SVG+xml; charset=utf-8\"></object>",
            "<embed src=\"a.svg\">",
            "<embed src=\"picture\" type=\"image/svg+xml\">",
            $"<embed src=\"data:image/svg+xml,{Uri.EscapeDataString(File)}\">",
            $"<object data=\"data:image/svg+xml,{Uri.EscapeDataString(File)}\">text</object>",
        ]);

    [Theory]
    [MemberData(nameof(Elements))]
    public void It_Is_Shown_From_The_Disk(string element)
    {
        System.IO.File.WriteAllText(Path.Combine(_folder, "a.svg"), File);
        System.IO.File.WriteAllText(Path.Combine(_folder, "picture"), File);

        // The name of a file has no question in it.
        Assert.Equal((Blue, BColor.White, Red), Show(element.Replace("?1#part", ""), new Uri(Path.Combine(_folder, "page.html")).AbsoluteUri));
    }

    [Theory]
    [MemberData(nameof(Elements))]
    public void It_Is_Shown_From_The_Network(string element)
    {
        using var server = new LoopbackHttpServer(request => request.Path.Split('?')[0] is "/a.svg" or "/picture"
            ? LoopbackResponse.Ok("image/svg+xml", System.Text.Encoding.UTF8.GetBytes(File)) : LoopbackResponse.NotFound());

        Assert.Equal((Blue, BColor.White, Red), Show(element, server.Url("/page.html")));
    }

    /// <summary>Without the file, and for files of other kinds, there is what stands in the element.</summary>
    [Theory]
    [InlineData("<object data=\"missing.svg\"><b style=\"display:inline-block;width:60px;height:30px;background:#c33\"></b></object>")]
    [InlineData("<object data=\"a.txt\"><b style=\"display:inline-block;width:60px;height:30px;background:#c33\"></b></object>")]
    [InlineData("<object data=\"a.svg\" type=\"text/plain\" style=\"display:none\"></object><b style=\"display:inline-block;width:60px;height:30px;background:#c33\"></b>")]
    [InlineData("<object><b style=\"display:inline-block;width:60px;height:30px;background:#c33\"></b></object>")]
    public void Otherwise_There_Is_What_Is_In_It(string element)
    {
        System.IO.File.WriteAllText(Path.Combine(_folder, "a.txt"), "text");

        Assert.Equal(Red, Show(element, new Uri(Path.Combine(_folder, "page.html")).AbsoluteUri).Picture);
    }
}
