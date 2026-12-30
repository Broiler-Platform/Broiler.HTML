using System.Text;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Media.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>What an SVG shows through clips and masks, by filters, and with patterns, markers and pictures in it, as Chromium shows it.</summary>
public sealed class SvgEffectTests
{
    private const string Nothing = "0 0 0 0 #fff", Rect = "<rect width=\"60\" height=\"40\" fill=\"#36c\"";

    private static string Svg(string content) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"60\" height=\"40\">{content}</svg>";

    private static BBitmap Draw(string content) => BSvgRasterizer.RasterizeToBitmap(Encoding.UTF8.GetBytes(Svg(content)))!;

    /// <summary>A drawing shows these boxes, as a file and in a page. What shines through in two steps is not always the same number.</summary>
    private static void AssertDraws(string content, string boxes)
    {
        string svg = Svg(content);
        using var expected = TestContent.Paint(Boxes(boxes), Width, Height);
        foreach (string page in new[] { $"<img src=\"data:image/svg+xml,{Uri.EscapeDataString(svg)}\" style=\"display:block\">", $"<div style=\"font-size:0\">{svg}</div>" })
        {
            using var actual = TestContent.Paint(page, Width, Height);
            TestContent.AssertSame(expected, actual, tolerance: 1);
        }
    }

    [Theory]
    [InlineData("<clipPath id=\"c\"><rect x=\"10\" y=\"5\" width=\"20\" height=\"10\"/></clipPath>", "10 5 20 10 #36c")]
    [InlineData("<clipPath id=\"c\"><rect width=\"10\" height=\"10\"/><path d=\"M20 0h10v40h-10z\"/></clipPath>", "0 0 10 10 #36c, 20 0 10 40 #36c")]
    [InlineData("<clipPath id=\"c\"><path clip-rule=\"evenodd\" d=\"M0 0h30v30h-30zM10 10h10v10h-10z\"/></clipPath>", "0 0 30 30 #36c, 10 10 10 10 #fff")]
    [InlineData("<clipPath id=\"c\"><path fill-rule=\"evenodd\" d=\"M0 0h30v30h-30zM10 10h10v10h-10z\"/></clipPath>", "0 0 30 30 #36c")]
    [InlineData("<clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect x=\".5\" width=\".5\" height=\".25\"/></clipPath>", "30 0 30 10 #36c")]
    [InlineData("<clipPath id=\"c\" transform=\"translate(10 5)\"><rect width=\"20\" height=\"10\" transform=\"scale(.5 1)\"/></clipPath>", "10 5 10 10 #36c")]
    [InlineData("<clipPath id=\"c\" style=\"transform:translateX(50%)\"><rect width=\"20\" height=\"10\"/></clipPath>", "30 0 20 10 #36c")]
    [InlineData("<clipPath id=\"c\"><use href=\"#r\" x=\"5\"/></clipPath><defs><rect id=\"r\" width=\"20\" height=\"10\"/></defs>", "5 0 20 10 #36c")]
    // How a shape is painted does not matter, but whether it is there.
    [InlineData("<clipPath id=\"c\"><rect width=\"20\" height=\"10\" fill=\"none\" stroke=\"red\" stroke-width=\"9\" opacity=\"0\"/><rect x=\"30\" width=\"20\" height=\"10\" display=\"none\"/><rect y=\"20\" width=\"20\" height=\"10\" visibility=\"hidden\"/></clipPath>", "0 0 20 10 #36c")]
    [InlineData("<clipPath id=\"c\"/>", Nothing)]
    [InlineData("<clipPath id=\"other\"/>", "0 0 60 40 #36c")]
    // A clip can have a clip, which goes by the same shape.
    [InlineData("<clipPath id=\"c\" clip-path=\"url(#d)\" clipPathUnits=\"objectBoundingBox\"><rect width=\".5\" height=\".5\"/></clipPath><clipPath id=\"d\" clipPathUnits=\"objectBoundingBox\"><rect x=\".25\" width=\".5\" height=\"1\"/></clipPath>", "15 0 15 20 #36c")]
    [InlineData("<clipPath id=\"c\" clip-path=\"url(#d)\"><rect width=\"20\" height=\"20\"/></clipPath><clipPath id=\"d\"><rect x=\"10\" width=\"20\" height=\"20\"/></clipPath>", "10 0 10 20 #36c")]
    [InlineData("<clipPath id=\"c\"><rect width=\"20\" height=\"20\" clip-path=\"url(#d)\"/><rect y=\"30\" width=\"5\" height=\"5\"/></clipPath><clipPath id=\"d\"><rect x=\"10\" width=\"20\" height=\"20\"/></clipPath>", "10 0 10 20 #36c, 0 30 5 5 #36c")]
    public void A_Clip_Has_Any_Shape(string clip, string boxes)
    {
        AssertDraws($"{clip}{Rect} clip-path=\"url(#c)\"/>", boxes);
        AssertDraws($"{clip}<g style=\"clip-path:url('#c')\">{Rect}/></g>", boxes);
    }

    [Theory]
    [InlineData("<mask id=\"m\"><rect width=\"20\" height=\"10\" fill=\"#fff\"/></mask>", "0 0 20 10 #36c")]
    [InlineData("<mask id=\"m\"><rect width=\"60\" height=\"40\" fill=\"#fff\"/><rect x=\"10\" y=\"10\" width=\"20\" height=\"10\"/></mask>", "0 0 60 40 #36c, 10 10 20 10 #fff")]
    [InlineData("<mask id=\"m\"><rect width=\"20\" height=\"10\" fill=\"#fff\" fill-opacity=\".5\"/></mask>", "0 0 20 10 rgba(51,102,204,.5)")]
    [InlineData("<mask id=\"m\" style=\"mask-type:alpha\"><rect width=\"20\" height=\"10\"/></mask>", "0 0 20 10 #36c")]
    [InlineData("<mask id=\"m\" maskContentUnits=\"objectBoundingBox\"><rect x=\".5\" width=\".5\" height=\".25\" fill=\"#fff\"/></mask>", "30 0 30 10 #36c")]
    // Beyond its place it lets nothing through.
    [InlineData("<mask id=\"m\" width=\".5\" x=\"0\" y=\"0\" height=\"1\"><rect width=\"60\" height=\"40\" fill=\"#fff\"/></mask>", "0 0 30 40 #36c")]
    [InlineData("<mask id=\"m\" maskUnits=\"userSpaceOnUse\" x=\"10\" y=\"5\" width=\"20\" height=\"10\"><rect width=\"60\" height=\"40\" fill=\"#fff\"/></mask>", "10 5 20 10 #36c")]
    [InlineData("<mask id=\"m\"/>", Nothing)]
    // One that is behind itself counts as if it said nothing about that.
    [InlineData("<mask id=\"m\"><rect width=\"20\" height=\"10\" fill=\"#fff\" mask=\"url(#m)\"/></mask>", "0 0 20 10 #36c")]
    // What is in it may be behind another one, but not the mask itself.
    [InlineData("<mask id=\"m\"><g mask=\"url(#n)\"><rect width=\"20\" height=\"20\" fill=\"#fff\"/></g></mask><mask id=\"n\"><rect x=\"10\" width=\"20\" height=\"20\" fill=\"#fff\"/></mask>", "10 0 10 20 #36c")]
    [InlineData("<mask id=\"m\" mask=\"url(#n)\" opacity=\"0\" clip-path=\"url(#c)\"><rect width=\"20\" height=\"20\" fill=\"#fff\"/></mask><mask id=\"n\"/><clipPath id=\"c\"/>", "0 0 20 20 #36c")]
    [InlineData("<mask id=\"m\" transform=\"translate(10)\"><rect width=\"20\" height=\"20\" fill=\"#fff\"/></mask>", "0 0 20 20 #36c")]
    [InlineData("<clipPath id=\"m\"><rect width=\"20\" height=\"20\"/></clipPath>", "0 0 60 40 #36c")]
    public void A_Mask_Lets_Light_Through(string mask, string boxes)
    {
        AssertDraws($"{mask}{Rect} mask=\"url(#m)\"/>", boxes);
        AssertDraws($"{mask}<g style=\"mask:url(#m)\">{Rect}/></g>", boxes);
    }

    /// <summary>The box around something that stands here in place of something else is where that is seen.</summary>
    [Fact]
    public void What_Is_Used_Has_A_Box() => AssertDraws(
        "<clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect width=\".5\" height=\"1\"/></clipPath><defs><g id=\"r\"><rect x=\"5\" y=\"5\" width=\"20\" height=\"10\" fill=\"#36c\"/></g></defs>"
        + "<g clip-path=\"url(#c)\"><use href=\"#r\" x=\"10\" y=\"10\"/></g>", "15 15 10 10 #36c");

    /// <summary>A mask counts as much of a colour as the eye does.</summary>
    [Theory]
    [InlineData("#fff", 255)]
    [InlineData("red", 54)]
    [InlineData("lime", 182)]
    [InlineData("blue", 18)]
    [InlineData("#808080", 128)]
    [InlineData("#000", 0)]
    public void A_Mask_Goes_By_Light(string color, int alpha)
    {
        using var drawing = Draw($"<mask id=\"m\"><rect width=\"60\" height=\"40\" fill=\"{color}\"/></mask>{Rect} mask=\"url(#m)\"/>");
        Assert.InRange(drawing.GetPixel(30, 20).A, alpha - 1, alpha + 1);
    }

    [Theory]
    // As a whole, or each by itself.
    [InlineData("<g opacity=\".5\"><rect width=\"30\" height=\"30\" fill=\"#fc0\"/><rect x=\"10\" y=\"10\" width=\"30\" height=\"20\" fill=\"#36c\"/></g>", "0 0 30 30 rgba(255,204,0,.5), 10 10 20 20 #fff, 10 10 30 20 rgba(51,102,204,.5)")]
    [InlineData("<g fill-opacity=\".5\"><rect width=\"30\" height=\"30\" fill=\"#fc0\"/><rect x=\"10\" y=\"10\" width=\"30\" height=\"20\" fill=\"#36c\"/></g>", "0 0 30 30 rgba(255,204,0,.5), 10 10 30 20 rgba(51,102,204,.5)")]
    [InlineData("<rect width=\"30\" height=\"30\" opacity=\"50%\" fill=\"#fc0\"/><rect x=\"30\" width=\"30\" height=\"30\" opacity=\"0\"/><rect y=\"30\" width=\"30\" height=\"10\" opacity=\"7\" fill=\"#36c\"/>", "0 0 30 30 rgba(255,204,0,.5), 0 30 30 10 #36c")]
    [InlineData("<rect width=\"30\" height=\"30\" fill=\"#ff0\"/><rect x=\"10\" y=\"10\" width=\"10\" height=\"10\" fill=\"#0ff\" style=\"mix-blend-mode:multiply\"/>", "0 0 30 30 #ff0, 10 10 10 10 #0f0")]
    [InlineData("<rect width=\"30\" height=\"30\" fill=\"#f00\"/><g style=\"mix-blend-mode:screen\"><rect x=\"10\" y=\"10\" width=\"10\" height=\"10\" fill=\"#0f0\"/></g>", "0 0 30 30 #f00, 10 10 10 10 #ff0")]
    [InlineData("<rect width=\"30\" height=\"30\" fill=\"#fc0\" style=\"filter:invert(1)\"/><g filter=\"invert(1) invert(1)\"><rect x=\"30\" width=\"30\" height=\"30\" fill=\"#36c\"/></g>", "0 0 30 30 #03f, 30 0 30 30 #36c")]
    // The line may be below what is filled.
    [InlineData("<rect x=\"10\" y=\"10\" width=\"20\" height=\"20\" fill=\"#fc0\" stroke=\"#36c\" stroke-width=\"8\"/>", "6 6 28 28 #36c, 14 14 12 12 #fc0")]
    [InlineData("<g paint-order=\"stroke\"><rect x=\"10\" y=\"10\" width=\"20\" height=\"20\" fill=\"#fc0\" stroke=\"#36c\" stroke-width=\"8\"/></g>", "6 6 28 28 #36c, 10 10 20 20 #fc0")]
    public void Parts_Are_Faded_And_Mixed(string content, string boxes) => AssertDraws(content, boxes);

    [Theory]
    [InlineData("<feOffset dx=\"-2\" dy=\"1\"/>", "8 11 20 10 #36c")]
    [InlineData("<feOffset in=\"SourceAlpha\" dx=\"10\"/>", "20 10 12 10 #000")]
    [InlineData("<feFlood flood-color=\"#fc0\"/>", "8 9 24 12 #fc0")]
    [InlineData("<feFlood flood-color=\"#fc0\" flood-opacity=\".5\"/><feComposite in2=\"SourceGraphic\" operator=\"in\"/>", "10 10 20 10 rgba(255,204,0,.5)")]
    [InlineData("<feOffset dx=\"5\" result=\"a\"/><feFlood flood-color=\"#fc0\"/><feComposite in2=\"a\" operator=\"in\"/><feMerge><feMergeNode/><feMergeNode in=\"SourceGraphic\"/></feMerge>", "10 10 20 10 #36c, 30 10 2 10 #fc0")]
    [InlineData("<feOffset dx=\"5\" result=\"a\"/><feComposite in=\"SourceGraphic\" in2=\"a\" operator=\"out\"/>", "10 10 5 10 #36c")]
    [InlineData("<feOffset dx=\"5\" result=\"a\"/><feComposite in=\"SourceGraphic\" in2=\"a\" operator=\"atop\"/>", "15 10 17 10 #36c")]
    [InlineData("<feOffset dx=\"5\" result=\"a\"/><feComposite in=\"SourceGraphic\" in2=\"a\" operator=\"xor\"/>", "10 10 5 10 #36c, 30 10 2 10 #36c")]
    [InlineData("<feOffset dx=\"5\" result=\"a\"/><feComposite in=\"SourceGraphic\" in2=\"a\"/>", "10 10 22 10 #36c")]
    [InlineData("<feComposite in2=\"SourceGraphic\" operator=\"arithmetic\" k2=\".5\"/>", "10 10 20 10 rgba(51,102,204,.5)")]
    [InlineData("<feFlood flood-color=\"#ff0\" result=\"a\"/><feBlend in=\"SourceGraphic\" in2=\"a\" mode=\"multiply\"/>", "8 9 24 12 #ff0, 10 10 20 10 #360")]
    [InlineData("<feDropShadow dx=\"2\" dy=\"1\" stdDeviation=\"0\" flood-color=\"#fc0\"/>", "12 11 20 10 #fc0, 10 10 20 10 #36c")]
    [InlineData("<feColorMatrix values=\"0 0 1 0 0 0 1 0 0 0 1 0 0 0 0 0 0 0 1 0\"/>", "10 10 20 10 #c63")]
    [InlineData("<feColorMatrix values=\"0 0 0 0 1 0 0 0 0 1 0 0 0 0 1 0 0 0 .5 0\"/><feMerge><feMergeNode in=\"SourceAlpha\"/><feMergeNode/></feMerge>", "10 10 20 10 #808080")]
    [InlineData("<feColorMatrix type=\"saturate\" values=\"1\"/><feColorMatrix type=\"hueRotate\"/><feColorMatrix/><feColorMatrix values=\"1 2\"/><feGaussianBlur/>", "10 10 20 10 #36c")]
    [InlineData("<feColorMatrix type=\"luminanceToAlpha\"/><feColorMatrix values=\"1 0 0 0 0 0 1 0 0 0 0 0 1 0 0 0 0 0 9 0\"/>", "10 10 20 10 #000")]
    // A step that nobody knows passes on what it gets, and without any nothing is left.
    [InlineData("<feTurbulence baseFrequency=\"1\"/><feOffset dx=\"2\"/>", "12 10 20 10 #36c")]
    [InlineData("<title>T</title>", Nothing)]
    public void A_Filter_Changes_A_Shape(string steps, string boxes)
    {
        string filter = $"<filter id=\"f\" color-interpolation-filters=\"sRGB\">{steps}</filter>";
        AssertDraws(filter + "<rect x=\"10\" y=\"10\" width=\"20\" height=\"10\" fill=\"#36c\" filter=\"url(#f)\"/>", boxes);
        AssertDraws(filter + "<g filter=\"url(#f)\"><rect x=\"10\" y=\"10\" width=\"20\" height=\"10\" fill=\"#36c\"/></g>", boxes);
        AssertDraws(filter + "<g transform=\"scale(2)\"><rect x=\"5\" y=\"5\" width=\"10\" height=\"5\" fill=\"#36c\" filter=\"url(#none)\"/></g>", "10 10 20 10 #36c");
    }

    /// <summary>Lengths in a filter are those of the shape, and it has a region, beyond which nothing shows.</summary>
    [Theory]
    [InlineData("", "20 10 12 10 #36c")]
    [InlineData("x=\"0\" y=\"0\" width=\"2\" height=\"1\"", "20 10 20 10 #36c")]
    [InlineData("filterUnits=\"userSpaceOnUse\" x=\"0\" y=\"6\" width=\"30\" height=\"2\"", "20 12 20 4 #36c")]
    [InlineData("primitiveUnits=\"objectBoundingBox\" x=\"0\" y=\"0\" width=\"9\" height=\"1\"", "50 10 10 10 #36c", ".125")]
    public void A_Filter_Has_A_Place(string attributes, string boxes, string dx = "5") => AssertDraws(
        $"<filter id=\"f\" {attributes}><feOffset dx=\"{(dx == ".125" ? "2" : dx)}\"/></filter><g transform=\"scale(2)\"><rect x=\"5\" y=\"5\" width=\"10\" height=\"5\" fill=\"#36c\" filter=\"url(#f)\"/></g>",
        boxes);

    /// <summary>A blur spreads what is there, evenly to all sides, by the curve of Gauss. For a wide one, the standard has a way that comes near it.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(1.9)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void A_Blur_Spreads_Evenly(double deviation)
    {
        using var blurred = Draw(FormattableString.Invariant($"<filter id=\"f\" x=\"-2\" y=\"-2\" width=\"5\" height=\"5\"><feGaussianBlur stdDeviation=\"{deviation}\"/></filter><rect x=\"25\" y=\"15\" width=\"10\" height=\"10\" filter=\"url(#f)\"/>"));

        double all = 0;
        for (int y = 0; y < 40; y++)
        {
            for (int x = 0; x < 60; x++)
            {
                int alpha = blurred.GetPixel(x, y).A;
                all += alpha / 255d;
                Assert.InRange(alpha - blurred.GetPixel(59 - x, y).A, -1, 1);
                Assert.InRange(alpha - blurred.GetPixel(x, 39 - y).A, -1, 1);

                double expected = 255 * Share(x + 0.5 - 30) * Share(y + 0.5 - 20);
                Assert.InRange(alpha - expected, deviation < 2 ? -4 : -14, deviation < 2 ? 4 : 14);
            }
        }

        Assert.InRange(all, 94, 104);

        // How much of a strip of 10 pixels reaches a place this far from its middle.
        double Share(double away) => Enumerable.Range(0, 1000).Average(i => Math.Exp(-Math.Pow(away - 5 + ((i + 0.5) / 100), 2) / (2 * deviation * deviation))) * 10 / (deviation * Math.Sqrt(2 * Math.PI));
    }

    /// <summary>Without another word, colours are mixed by their light, and not by their numbers.</summary>
    [Fact]
    public void A_Filter_Mixes_Light()
    {
        static BColor Middle(string colors) => Draw($"<filter id=\"f\" {colors}><feColorMatrix values=\".5 .5 0 0 0 .5 .5 0 0 0 0 0 0 0 0 0 0 0 1 0\"/></filter><rect width=\"60\" height=\"40\" fill=\"red\" filter=\"url(#f)\"/>").GetPixel(30, 20);

        Assert.Equal(new BColor(188, 188, 0), Middle(""));
        Assert.Equal(new BColor(188, 188, 0), Middle("color-interpolation-filters=\"linearRGB\""));
        Assert.Equal(new BColor(128, 128, 0), Middle("color-interpolation-filters=\"sRGB\""));

        // In a style, and in any letter case.
        Assert.Equal(new BColor(128, 128, 0), Middle("style=\"color-interpolation-filters:sRGB\""));
        Assert.Equal(new BColor(128, 128, 0), Middle("style=\"color-interpolation-filters:SRGB\""));
        Assert.Equal(new BColor(128, 128, 0), Middle("color-interpolation-filters=\"srgb\""));
        Assert.Equal(new BColor(188, 188, 0), Middle("style=\"color-interpolation-filters:LINEARRGB\""));
    }

    [Theory]
    [InlineData("patternUnits=\"userSpaceOnUse\" width=\"20\" height=\"20\"", "<rect width=\"10\" height=\"10\" fill=\"#36c\"/>", "0 0 10 10 #36c, 20 0 10 10 #36c, 40 0 10 10 #36c, 0 20 10 10 #36c, 20 20 10 10 #36c, 40 20 10 10 #36c")]
    [InlineData("patternUnits=\"userSpaceOnUse\" x=\"5\" y=\"5\" width=\"60\" height=\"60\"", "<rect width=\"10\" height=\"10\" fill=\"#36c\"/>", "5 5 10 10 #36c")]
    [InlineData("width=\".5\" height=\"1\"", "<rect width=\"10\" height=\"10\" fill=\"#36c\"/>", "0 0 10 10 #36c, 30 0 10 10 #36c")]
    [InlineData("width=\"50%\" height=\"1\" patternContentUnits=\"objectBoundingBox\"", "<rect width=\".25\" height=\".25\" fill=\"#36c\"/>", "0 0 15 10 #36c, 30 0 15 10 #36c")]
    [InlineData("width=\".5\" height=\"1\" viewBox=\"0 0 3 4\"", "<rect width=\"1\" height=\"1\" fill=\"#36c\"/>", "0 0 10 10 #36c, 30 0 10 10 #36c")]
    [InlineData("patternUnits=\"userSpaceOnUse\" width=\"10\" height=\"40\" patternTransform=\"translate(5) scale(3 1)\"", "<rect width=\"5\" height=\"10\" fill=\"#36c\"/>", "5 0 15 10 #36c, 35 0 15 10 #36c")]
    [InlineData("href=\"#q\" height=\"40\"", "", "0 0 10 10 #36c, 30 0 10 10 #36c")]
    [InlineData("patternUnits=\"userSpaceOnUse\" width=\"60\" height=\"40\"", "<rect width=\"10\" height=\"10\" fill=\"url(#p)\"/><rect x=\"20\" width=\"10\" height=\"10\" fill=\"#36c\"/>", "20 0 10 10 #36c")]
    public void A_Pattern_Is_Repeated(string attributes, string content, string boxes)
    {
        string pattern = "<pattern id=\"q\" patternUnits=\"userSpaceOnUse\" width=\"30\" height=\"20\"><rect width=\"10\" height=\"10\" fill=\"#36c\"/></pattern>" + $"<pattern id=\"p\" {attributes}>{content}</pattern>";
        AssertDraws(pattern + "<path d=\"M0 0H60V40H0z\" fill=\"url(#p)\"/>", boxes);
        AssertDraws(pattern + "<rect width=\"60\" height=\"40\" style=\"fill:url(#p) red\"/>", boxes);
    }

    /// <summary>One without anything in it gives way to the colour behind it.</summary>
    [Theory]
    [InlineData("width=\"0\" height=\"9\"", "<rect width=\"10\" height=\"10\"/>")]
    [InlineData("width=\"9\" height=\"9\"", "")]
    public void An_Empty_Pattern_Does_Not_Count(string attributes, string content)
    {
        string pattern = $"<pattern id=\"p\" patternUnits=\"userSpaceOnUse\" {attributes}>{content}</pattern>";
        AssertDraws(pattern + "<rect width=\"20\" height=\"10\" fill=\"url(#p)\"/>", Nothing);
        AssertDraws(pattern + "<rect width=\"20\" height=\"10\" fill=\"url(#p) #36c\"/>", "0 0 20 10 #36c");
    }

    [Theory]
    [InlineData("marker-start=\"url(#m)\"", "9 9 2 2 #36c")]
    [InlineData("marker-mid=\"url(#m)\"", "29 9 2 2 #36c")]
    [InlineData("marker-end=\"url(#m)\"", "29 29 2 2 #36c")]
    [InlineData("style=\"marker:url(#m)\"", "9 9 2 2 #36c, 29 9 2 2 #36c, 29 29 2 2 #36c")]
    [InlineData("marker-end=\"url(#wide)\"", "24 24 12 12 #fc0")]
    [InlineData("marker-end=\"url(#wide)\" stroke-width=\"2\" stroke=\"#fff\"", "18 18 24 22 #fc0")]
    [InlineData("marker-end=\"url(#box)\" stroke-width=\"2\"", "25 25 10 10 #36c")]
    // One that turns points in the direction of the line: down at its end, to the lower right in its middle.
    [InlineData("marker-start=\"url(#turns)\"", "10 9 6 2 #36c")]
    [InlineData("marker-end=\"url(#turns)\"", "29 30 2 6 #36c")]
    [InlineData("marker-start=\"url(#back)\"", "4 9 6 2 #36c")]
    [InlineData("marker-end=\"url(#back)\"", "29 30 2 6 #36c")]
    [InlineData("marker-end=\"url(#quarter)\"", "29 30 2 6 #36c")]
    [InlineData("marker-start=\"url(#line)\" color=\"red\" stroke=\"#fc0\" stroke-width=\"0\"", Nothing)]
    [InlineData("marker-start=\"url(#line)\" marker-end=\"url(#shape)\" stroke=\"#fc0\" stroke-opacity=\"0\"", "9 9 2 2 #fc0")]
    [InlineData("marker-end=\"url(#none)\" marker-mid=\"none\"", Nothing)]
    public void A_Line_Has_Markers(string attributes, string boxes)
    {
        const string Markers = "<marker id=\"m\" refX=\"1\" refY=\"1\"><rect width=\"2\" height=\"2\" fill=\"#36c\"/></marker>"
            + "<marker id=\"wide\" refX=\"6\" refY=\"6\" markerWidth=\"12\" markerHeight=\"12\"><rect width=\"99\" height=\"99\" fill=\"#fc0\"/></marker>"
            + "<marker id=\"box\" viewBox=\"0 0 2 2\" refX=\"1\" refY=\"1\" markerUnits=\"userSpaceOnUse\" markerWidth=\"10\" markerHeight=\"10\"><rect width=\"2\" height=\"2\" fill=\"#36c\"/></marker>"
            + "<marker id=\"turns\" orient=\"auto\" refY=\"1\" markerWidth=\"6\"><rect width=\"6\" height=\"2\" fill=\"#36c\"/></marker>"
            + "<marker id=\"back\" orient=\"auto-start-reverse\" refY=\"1\" markerWidth=\"6\"><rect width=\"6\" height=\"2\" fill=\"#36c\"/></marker>"
            + "<marker id=\"quarter\" orient=\"90deg\" refY=\"1\" markerWidth=\"6\"><rect width=\"6\" height=\"2\" fill=\"#36c\"/></marker>"
            + "<marker id=\"line\" refX=\"1\" refY=\"1\"><rect width=\"2\" height=\"2\" fill=\"context-stroke\"/></marker>"
            + "<marker id=\"shape\" refX=\"1\" refY=\"1\"><rect width=\"2\" height=\"2\" fill=\"context-fill\"/></marker>";
        AssertDraws(Markers + $"<path d=\"M10 10H30V30\" fill=\"none\" {attributes}/>", boxes);
        AssertDraws(Markers + $"<g {attributes}><polyline points=\"10,10 30,10 30,30\" fill=\"none\"/></g>", boxes);
    }

    /// <summary>Where a line turns, a marker points between both directions, and where it is closed, there is one more.</summary>
    [Fact]
    public void Markers_Are_Where_A_Line_Turns()
    {
        const string Marker = "<marker id=\"m\" orient=\"auto\" markerWidth=\"9\" markerHeight=\"9\" refY=\"1\" overflow=\"visible\"><rect width=\"9\" height=\"2\"/></marker>";
        using var expected = Draw("<rect width=\"9\" height=\"2\" transform=\"translate(30 10) rotate(45) translate(0 -1)\"/>");
        using var actual = Draw(Marker + "<path d=\"M10 10C15 10 20 10 30 10C30 20 30 25 30 30\" fill=\"none\" marker-mid=\"url(#m)\"/>");
        for (int pixel = 0; pixel < 60 * 40; pixel++)
            Assert.InRange(expected.GetPixel(pixel % 60, pixel / 60).A - actual.GetPixel(pixel % 60, pixel / 60).A, -30, 30);

        AssertDraws("<marker id=\"m\" refX=\"1\" refY=\"1\"><rect width=\"2\" height=\"2\" fill=\"rgba(51,102,204,.5)\"/></marker><path d=\"M10 10H30V30z\" fill=\"none\" marker-start=\"url(#m)\" marker-end=\"url(#m)\"/>",
            "9 9 2 2 rgba(51,102,204,.5), 9 9 2 2 rgba(51,102,204,.5)");
    }

    /// <summary>A picture in a drawing, of 20 by 10 pixels.</summary>
    [Theory]
    [InlineData("", "0 0 20 10 #36c")]
    [InlineData("x=\"10\" y=\"5\" width=\"40\" height=\"20\"", "10 5 40 20 #36c")]
    [InlineData("width=\"40\"", "0 0 40 20 #36c")]
    [InlineData("height=\"20\"", "0 0 40 20 #36c")]
    [InlineData("width=\"40\" height=\"40\"", "0 10 40 20 #36c")]
    [InlineData("width=\"40\" height=\"40\" preserveAspectRatio=\"xMinYMin\"", "0 0 40 20 #36c")]
    [InlineData("width=\"20\" height=\"20\" preserveAspectRatio=\"none\"", "0 0 20 20 #36c")]
    [InlineData("x=\"10\" width=\"20\" height=\"20\" preserveAspectRatio=\"xMidYMid slice\"", "10 0 20 20 #36c")]
    [InlineData("transform=\"rotate(90) translate(0 -20)\"", "10 0 10 20 #36c")]
    [InlineData("width=\"0\" height=\"9\"", Nothing)]
    [InlineData("visibility=\"hidden\"", Nothing)]
    public void A_Picture_Can_Be_In_It(string attributes, string boxes)
    {
        string picture = TestContent.Picture(new BColor(51, 102, 204));
        AssertDraws($"<image href=\"{picture}\" {attributes}/>", boxes);
        AssertDraws($"<defs><image id=\"i\" xlink:href=\"{picture}\" {attributes}/></defs><use href=\"#i\"/>", boxes);
    }

    /// <summary>A drawing loads nothing, so that a picture has to be in it.</summary>
    [Fact]
    public void Other_Files_Are_Not_Loaded() => AssertDraws(
        "<image href=\"other.png\" width=\"20\" height=\"20\"/><image width=\"20\" height=\"20\"/><image href=\"data:text/plain,Hi\" width=\"20\" height=\"20\"/>", Nothing);

    /// <summary>All pixels of a picture count in one that is much smaller, and a drawing in a drawing is drawn as large as it shows.</summary>
    [Fact]
    public void A_Picture_In_It_Is_Shown_In_Its_Size()
    {
        using var small = new BBitmap(64, 64);
        for (int pixel = 0; pixel < 64 * 64; pixel++)
            small.SetPixel(pixel % 64, pixel / 64, pixel % 4 == 0 ? BColor.Black : BColor.White);
        string stripes = Convert.ToBase64String(small.Encode(ImageEncodeFormat.Png));
        using var shown = Draw($"<image href=\"data:image/png;base64,{stripes}\" width=\"8\" height=\"8\"/>");
        Assert.All(Enumerable.Range(0, 64), pixel => Assert.InRange(shown.GetPixel(pixel % 8, pixel / 8).R, 185, 197));

        AssertDraws($"<image width=\"60\" height=\"40\" href=\"data:image/svg+xml,{Uri.EscapeDataString("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"6\" height=\"4\" viewBox=\"0 0 6 4\"><rect x=\"1\" y=\"1\" width=\"2\" height=\"1\" fill=\"#36c\"/></svg>")}\"/>",
            "10 10 20 10 #36c");
    }
}
