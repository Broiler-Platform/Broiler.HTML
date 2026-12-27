using System.Diagnostics;
using System.Drawing;
using System.Text;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Image.Adapters;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>How an SVG file is read: its style sheets, what is wrong in it, and what would take forever.</summary>
public sealed class SvgDocumentTests
{
    private const string Rect = "<rect width=\"20\" height=\"10\"", Blue = "0 0 20 10 #36c", Nothing = "0 0 0 0 #fff";

    private static string Svg(string content, string attributes = "") => $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"60\" height=\"40\" {attributes}>{content}</svg>";

    private static string Image(string file, string style = "") => $"<img src=\"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(file))}\" style=\"display:block;{style}\">";

    /// <summary>As in the cascade: attributes give way to rules, rules to the style of an element, and that to what is important.</summary>
    [Theory]
    [InlineData("rect{fill:#36c}", "", "", Blue)]
    [InlineData(".s{fill:#36c}", "", "class=\"s\" fill=\"red\"", Blue)]
    [InlineData("#s,.t{fill:#36c}", "", "id=\"s\"", Blue)]
    [InlineData("svg>g .s{fill:#36c}.s{fill:red}", "", "class=\"s\"", Blue)]
    [InlineData(".s{fill:red}", "", "class=\"s\" style=\"fill:#36c\"", Blue)]
    [InlineData(".s{fill:#36c!important}", "", "class=\"s\" style=\"fill:red\"", Blue)]
    [InlineData("<![CDATA[ g > rect { fill: #36c } ]]>", "", "", Blue)]
    [InlineData("g{fill:#36c}", "", "", Blue)]
    [InlineData("g{fill:#36c}rect{fill:inherit}", "", "fill=\"red\"", Blue)]
    [InlineData("g{color:#36c}rect{fill:currentColor}", "", "", Blue)]
    [InlineData("rect{fill:var(--c)}:root{--c:#36c}", "", "", Blue)]
    [InlineData("g{fill:#36c;fill-opacity:.5}", "", "", "0 0 20 10 rgba(51,102,204,.5)")]
    [InlineData("rect{display:none}", "", "fill=\"#36c\"", Nothing)]
    [InlineData("rect{width:20px;transform:translate(10px,5px)}", "", "fill=\"#36c\"", "10 5 20 10 #36c")]
    // It asks for the size that the file is shown in.
    [InlineData("@media(max-width:60px){rect{fill:#36c}}@media(min-width:61px){rect{fill:red}}", "", "", Blue)]
    [InlineData("rect{fill:#36c}@media(prefers-color-scheme:dark){rect{fill:red}}@media print{rect{fill:red}}", "", "", Blue)]
    public void A_File_Can_Have_Style_Sheets(string sheet, string root, string shape, string boxes) =>
        AssertShows(Image(Svg($"<style>{sheet}</style><g>{Rect} {shape}/></g>", root)), boxes);

    /// <summary>What cannot be read counts as if it were not there.</summary>
    [Theory]
    [InlineData("fill=\"#36c\"", "fill=\"bogus\"", Blue)]
    [InlineData("fill=\"#36c\"", "fill=\"\"", Blue)]
    [InlineData("fill=\"#36c\"", "fill=\"none\"", Nothing)]
    [InlineData("fill=\"#36c\"", "fill=\"transparent\"", Nothing)]
    [InlineData("fill=\"#36c\"", "fill=\"inherit\" fill-opacity=\"many\"", Blue)]
    [InlineData("fill=\"#36c\"", "fill=\"url(#none)\"", Nothing)]
    [InlineData("fill=\"red\"", "fill=\"url(#none) #36c\"", Blue)]
    [InlineData("fill=\"red\"", "fill=\"rgb(20% 40% 80%)\"", Blue)]
    [InlineData("fill=\"red\"", "fill=\"hsl(220,60%,50%)\"", Blue)]
    [InlineData("fill=\"red\"", "fill=\"tomato\"", "0 0 20 10 #ff6347")]
    [InlineData("fill=\"red\"", "fill=\"RebeccaPurple\"", "0 0 20 10 #663399")]
    [InlineData("fill=\"red\"", "fill=\"#36C\" stroke=\"bogus\" stroke-width=\"9\"", Blue)]
    [InlineData("fill=\"red\"", "fill=\"#36c\" opacity=\"-1\"", Nothing)]
    [InlineData("fill=\"red\"", "fill=\"#36c\" fill-opacity=\"-1\"", Nothing)]
    [InlineData("fill=\"red\"", "fill=\"#36c\" fill-opacity=\"3\"", Blue)]
    public void Colours_Are_Those_Of_Style_Sheets(string around, string shape, string boxes) => AssertShows(Image(Svg($"<g {around}>{Rect} {shape}/></g>")), boxes);

    /// <summary>Up to where a file is broken, it is shown. Browsers do that when it is opened by itself, but not for a picture.</summary>
    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"20\" height=\"10\" fill=\"#36c\"/><rect width=\"60", Blue)]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"20\" height=\"10\" fill=\"#36c\"/>&nothing;<rect width=\"60\" height=\"40\"/></svg>", Blue)]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"20\" height=\"10\" fill=\"#36c\"/></g></svg>", Blue)]
    [InlineData("<svg><rect width=\"20\" height=\"10\" fill=\"#36c\"/></svg>", Blue)]
    // What programs leave in a file is no part of the drawing.
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:x=\"urn:x\"><x:rect width=\"60\" height=\"40\"/><x:g><rect width=\"60\" height=\"40\"/></x:g><rect x:width=\"60\" width=\"20\" height=\"10\" fill=\"#36c\"/></svg>", Blue)]
    [InlineData("<v:svg xmlns:v=\"http://www.w3.org/2000/svg\"><v:rect width=\"20\" height=\"10\" fill=\"#36c\"/></v:svg>", Blue)]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><use xlink:href=\"#r\"/><defs><rect id=\"r\" width=\"20\" height=\"10\" fill=\"#36c\"/></defs></svg>", Blue)]
    // It can name parts of its text.
    [InlineData("<!DOCTYPE svg [<!ENTITY blue \"#36c\"><!ENTITY ns \"http://www.w3.org/2000/svg\">]><svg xmlns=\"&ns;\"><rect width=\"20\" height=\"10\" fill=\"&blue;\"/></svg>", Blue)]
    [InlineData("<?xml version=\"1.0\" encoding=\"utf-16\"?><svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"20\" height=\"10\" fill=\"#36c\"/></svg>", Blue)]
    // Of two with the same name, the first one counts.
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><defs><rect id=\"r\" width=\"20\" height=\"10\" fill=\"#36c\"/><rect id=\"r\" width=\"60\" height=\"40\"/></defs><use href=\"#r\"/></svg>", Blue)]
    public void What_Is_Wrong_Is_Left_Out(string file, string boxes) => AssertShows(Image(file), boxes);

    /// <summary>The marks at the beginning of a file say in which way its letters are written.</summary>
    [Fact]
    public void Letters_Can_Be_Written_In_Several_Ways()
    {
        foreach (var encoding in new Encoding[] { new UTF8Encoding(true), Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            byte[] data = [.. encoding.GetPreamble(), .. encoding.GetBytes(Svg($"{Rect} fill=\"#36c\"/>"))];
            using var drawing = SvgFile.Read(data, isRemembered: false)!.Draw(new SizeF(60, 40), 1).Bitmap;
            Assert.Equal(new BColor(51, 102, 204), drawing.GetPixel(5, 5));
        }
    }

    [Theory]
    [InlineData("<svg/>", true)]
    [InlineData("<svg", true)]
    [InlineData(" \r\n<svg\n>", true)]
    [InlineData("<?xml version=\"1.0\"?><!-- <html> --><SVG>", true)]
    [InlineData("<s:svg>", true)]
    [InlineData("<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"svg11.dtd\" [<!ENTITY a \">\">", true)]
    [InlineData("<!doctype html><svg>", true)]
    [InlineData("<!DOCTYPE html><html><svg>", false)]
    [InlineData("<svgs>", false)]
    [InlineData("<html>", false)]
    [InlineData("svg", false)]
    [InlineData("<", false)]
    [InlineData("<!-- <svg>", false)]
    [InlineData("  ", false)]
    [InlineData("", false)]
    public void It_Is_Known_By_Its_Beginning(string file, bool isSvg)
    {
        Assert.Equal(isSvg, BSvgRasterizer.IsSvgData(Encoding.UTF8.GetBytes(file)));
        Assert.Equal(isSvg, BSvgRasterizer.IsSvgData([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(file)]));
        Assert.Equal(isSvg, BSvgRasterizer.IsSvgData([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(file)]));
    }

    [Theory]
    [InlineData("style=\"background:#fc0\"", "0 0 60 40 #fc0, 0 0 20 10 #36c")]
    [InlineData("style=\"background-color:#fc0;opacity:.5\"", "0 0 60 40 #fc0, 0 0 20 10 rgba(51,102,204,.5)")]
    [InlineData("background=\"#fc0\" background-color=\"red\"", Blue)]
    [InlineData("opacity=\".5\"", "0 0 20 10 rgba(51,102,204,.5)")]
    [InlineData("transform=\"rotate(180)\"", "40 30 20 10 #36c")]
    [InlineData("transform=\"scale(2)\" viewBox=\"0 0 60 40\"", "0 0 10 0 #36c")]
    [InlineData("transform=\"scale(2)\" transform-origin=\"0 0\"", "0 0 40 20 #36c")]
    [InlineData("style=\"transform:translate(50%,25%)\"", "30 10 20 10 #36c")]
    [InlineData("style=\"transform:translate(1em);font-size:10px\"", "10 0 20 10 #36c")]
    // One that names a wrong box does not name any.
    [InlineData("viewBox=\"0 0 30 20 x\"", Blue)]
    [InlineData("viewBox=\"0 0 30 -20\"", Blue)]
    [InlineData("viewBox=\"0,,0,30,20\"", Blue)]
    [InlineData("viewBox=\"0,0,30,20,\"", Blue)]
    [InlineData("viewBox=\" 0,0 , 30 20 \"", "0 0 40 20 #36c")]
    [InlineData("viewBox=\"0 0 30 0\"", Nothing)]
    [InlineData("clip-path=\"url(#c)\"", "0 0 5 10 #36c")]
    public void The_Whole_Drawing_Can_Be_Changed(string attributes, string boxes) =>
        AssertShows(Image(Svg($"<clipPath id=\"c\"><rect width=\"5\" height=\"40\"/></clipPath>{Rect} fill=\"#36c\"/>", attributes)), boxes);

    /// <summary>A file without a box is made to fit its place, and is turned as it lies there, so that a square stays one.</summary>
    [Theory]
    [InlineData("", "40 10 40 20 #36c")]
    [InlineData("transform=\"rotate(90)\"", "50 0 20 40 #36c")]
    [InlineData("style=\"transform:translate(50%,10px)\"", "100 20 20 20 #36c")]
    public void It_Is_Turned_In_Its_Place(string attributes, string boxes) =>
        AssertShows(Image(Svg("<rect x=\"20\" y=\"10\" width=\"20\" height=\"20\" fill=\"#36c\"/>", attributes), "width:120px;height:40px"), boxes);

    /// <summary>Percentages in it go by its own size, and not by that of its place.</summary>
    [Theory]
    [InlineData("width:120px;height:40px", "0 0 60 20 #36c")]
    [InlineData("width:30px;height:60px", "0 0 15 30 #36c")]
    public void Its_Parts_Go_By_Its_Own_Size(string style, string boxes) =>
        AssertShows(Image(Svg("<rect width=\"50%\" height=\"50%\" fill=\"#36c\"/>"), style), boxes);

    /// <summary>A place in whole pixels is not always of the shape of the drawing. There is no line at its edge for that.</summary>
    [Theory]
    [InlineData("viewBox=\"0 0 3 1\"", "width:100px;height:auto", "0 0 100 33 #000")]
    [InlineData("viewBox=\"0 0 1 3\"", "height:100px;width:auto", "0 0 33 100 #000")]
    [InlineData("viewBox=\"0 0 3 1\"", "width:100px;height:36px", "0 1 100 33 #000")]
    public void It_Goes_To_The_Edge_Of_Its_Place(string attributes, string style, string boxes)
    {
        string file = $"<svg xmlns=\"http://www.w3.org/2000/svg\" {attributes}><rect width=\"9\" height=\"9\"/></svg>";
        using var drawing = TestContent.Paint(Image(file, style), Width, Height);
        int[] box = [.. boxes.Split(' ').Take(4).Select(int.Parse)];
        foreach (var (x, y) in new[] { (0, 0), (box[2] - 1, 0), (0, box[3] - 1), (box[2] - 1, box[3] - 1) })
            Assert.InRange(drawing.GetPixel(box[0] + x, box[1] + y).R, 0, style.Contains("36px") ? 200 : 0);
    }

    /// <summary>What a file asks for may be more than anybody has time or memory for. The rest of it is there nevertheless.</summary>
    [Theory]
    [MemberData(nameof(Endless))]
    public void Nothing_Takes_Forever(string content)
    {
        string file = Svg(content + $"{Rect} fill=\"#36c\"/>");
        var time = Stopwatch.StartNew();
        using var drawing = BSvgRasterizer.RasterizeToBitmap(Encoding.UTF8.GetBytes(file))!;
        SvgMarkupAdapter.Read(file, new SizeF(60, 40), isCut: false)?.Bitmap.Dispose();

        Assert.InRange(time.Elapsed.TotalSeconds, 0, 30);
        Assert.Equal((60, 40), (drawing.Width, drawing.Height));
    }

    public static TheoryData<string> Endless => new(
        [
            Repeat("<g>", 20_000) + Repeat("</g>", 20_000),
            "<defs><g id=\"a0\"><rect width=\"1\" height=\"1\"/></g>" + Chain(12, i => $"<g id=\"a{i + 1}\">{Repeat($"<use href=\"#a{i}\"/>", 10)}</g>") + "</defs><use href=\"#a12\" opacity=\".5\"/>",
            "<defs><g id=\"a0\"><rect width=\"1\" height=\"1\"/></g>" + Chain(12, i => $"<g id=\"a{i + 1}\">{Repeat($"<use href=\"#a{i}\"/>", 10)}</g>") + "<mask id=\"m\"/></defs><use href=\"#a12\" mask=\"url(#m)\"/>",
            Chain(40, i => $"<mask id=\"m{i}\"><rect width=\"60\" height=\"40\" fill=\"#fff\" mask=\"url(#m{i + 1})\"/><rect width=\"9\" height=\"9\" fill=\"#fff\" mask=\"url(#m{i + 1})\"/></mask>") + "<rect width=\"60\" height=\"40\" mask=\"url(#m0)\"/>",
            Chain(40, i => $"<pattern id=\"p{i}\" patternUnits=\"userSpaceOnUse\" width=\"50\" height=\"50\"><rect width=\"50\" height=\"50\" fill=\"url(#p{i + 1})\" stroke=\"url(#p{i + 1})\"/></pattern>") + "<rect width=\"60\" height=\"40\" fill=\"url(#p0)\"/>",
            "<path d=\"M0 0H1e9\" stroke=\"red\" stroke-dasharray=\".0001\"/><circle r=\"9\" stroke=\"red\" stroke-dasharray=\"1e-30\" stroke-dashoffset=\"1e30\"/>",
            "<filter id=\"f\"><feGaussianBlur stdDeviation=\"1e9\"/><feOffset dx=\"1e30\" dy=\"-1e30\"/></filter><rect width=\"60\" height=\"40\" filter=\"url(#f)\"/>",
            "<rect width=\"1e38\" height=\"1e38\" stroke=\"red\" stroke-width=\"1e38\"/><path d=\"M1e38 1e38L-1e38-1e38 1e38 0z\" stroke=\"red\"/><rect transform=\"scale(1e30)\" width=\"1e30\" height=\"9\"/><rect transform=\"scale(0)\" width=\"9\" height=\"9\" stroke=\"red\"/>",
            "<pattern id=\"p\" width=\"1e-9\" height=\"1e9\" patternUnits=\"userSpaceOnUse\"><rect width=\"9\" height=\"9\"/></pattern><rect width=\"60\" height=\"40\" fill=\"url(#p)\"/>",
            $"<path d=\"M0 0{Repeat("l1 1-1-1", 50_000)}\" stroke=\"red\"/>",
        ]);

    /// <summary>What a file says about others is not looked up, and what it repeats has an end.</summary>
    [Fact]
    public void A_File_Reads_No_Others()
    {
        string secret = Path.GetTempFileName();
        File.WriteAllText(secret, "#ff0000");
        try
        {
            string fileUri = new Uri(secret).AbsoluteUri;
            AssertShows(Image($"<!DOCTYPE svg [<!ENTITY secret SYSTEM \"{fileUri}\">]>" + Svg($"{Rect} fill=\"#36c\"/><g>&secret;</g>")), Blue);
        }
        finally
        {
            File.Delete(secret);
        }

        string laughs = "<!DOCTYPE svg [<!ENTITY a0 \"aaaaaaaaaa\">" + Chain(12, i => $"<!ENTITY a{i + 1} \"{Repeat($"&a{i};", 10)}\">") + "]>";
        AssertShows(Image(laughs + Svg($"{Rect} fill=\"#36c\"/><text>&a12;</text><rect width=\"60\" height=\"40\"/>")), Blue);
    }

    private static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

    private static string Chain(int count, Func<int, string> link) => string.Concat(Enumerable.Range(0, count).Select(link));
}
