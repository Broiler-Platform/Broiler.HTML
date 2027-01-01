using System.Drawing;
using System.Text;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>What an SVG shows, whether it is a file or stands in a page. All of it is what Chromium shows.</summary>
/// <remarks>
/// Gradients filled only rectangles, so that a shape with one was not there at all. Clips were rectangles, and there were no masks, patterns with
/// pictures, dashes, or ends of lines. Of 1,292 logos and flags, every tenth looked wrong as a file, and two of three in a page.
/// </remarks>
public sealed class SvgDrawingTests
{
    private const string Whole = "0 0 60 40 #36c", Nothing = "0 0 0 0 #fff";

    private const string Above = "<clipPath id=\"a\"><rect width=\"60\" height=\"20\"/></clipPath>", Below = "<clipPath id=\"a\"><rect y=\"20\" width=\"60\" height=\"20\"/></clipPath>";

    /// <summary>Blue on the left and yellow on the right, without anything between them.</summary>
    private const string Halves = "<stop offset=\".5\" stop-color=\"#36c\"/><stop offset=\".5\" stop-color=\"#fc0\"/>";

    private static string Svg(string content, string attributes) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" {attributes}>{content}</svg>";

    private static string Image(string svg) => $"<img src=\"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(svg))}\" style=\"display:block\">";

    private static string InPage(string svg) => $"<div style=\"font-size:0\">{svg}</div>";

    /// <summary>A drawing of 60 by 40 pixels shows these boxes.</summary>
    private static void AssertDraws(string content, string boxes, string attributes = "width=\"60\" height=\"40\"")
    {
        string svg = Svg(content, attributes);
        AssertShows(Image(svg), boxes);
        AssertShows(InPage(svg), boxes);
    }

    /// <summary>Two drawings look the same.</summary>
    private static void AssertSameDrawing(string expected, string actual)
    {
        const string Size = "width=\"60\" height=\"40\"";
        AssertAlike(Image(Svg(expected, Size)), Image(Svg(actual, Size)));
        AssertAlike(Image(Svg(expected, Size)), InPage(Svg(actual, Size)));
    }

    [Theory]
    [InlineData("<linearGradient id=\"g\">" + Halves + "</linearGradient>", "0 0 30 40 #36c, 30 0 30 40 #fc0")]
    [InlineData("<linearGradient id=\"g\" x2=\"0\" y2=\"1\">" + Halves + "</linearGradient>", "0 0 60 20 #36c, 0 20 60 20 #fc0")]
    [InlineData("<linearGradient id=\"g\" x1=\"100%\" x2=\"0%\">" + Halves + "</linearGradient>", "0 0 30 40 #fc0, 30 0 30 40 #36c")]
    [InlineData("<linearGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" x1=\"0\" x2=\"20\">" + Halves + "</linearGradient>", "0 0 10 40 #36c, 10 0 50 40 #fc0")]
    [InlineData("<linearGradient id=\"g\" gradientTransform=\"scale(.5)\">" + Halves + "</linearGradient>", "0 0 15 40 #36c, 15 0 45 40 #fc0")]
    [InlineData("<linearGradient id=\"g\" gradientTransform=\"rotate(90)\">" + Halves + "</linearGradient>", "0 0 60 20 #36c, 0 20 60 20 #fc0")]
    [InlineData("<linearGradient id=\"g\" x2=\".5\" spreadMethod=\"repeat\">" + Halves + "</linearGradient>", "0 0 60 40 #36c, 15 0 15 40 #fc0, 45 0 15 40 #fc0")]
    [InlineData("<linearGradient id=\"g\" x2=\".5\" spreadMethod=\"reflect\">" + Halves + "</linearGradient>", "0 0 60 40 #36c, 15 0 30 40 #fc0")]
    // What it does not say itself, it has from another one.
    [InlineData("<linearGradient id=\"a\" x2=\"0\" y2=\"1\">" + Halves + "</linearGradient><linearGradient id=\"g\" href=\"#a\"/>", "0 0 60 20 #36c, 0 20 60 20 #fc0")]
    [InlineData("<linearGradient id=\"a\" x2=\"0\" y2=\"1\">" + Halves + "</linearGradient><linearGradient id=\"g\" xlink:href=\"#a\" y2=\"2\"/>", Whole)]
    [InlineData("<linearGradient id=\"a\" href=\"#g\">" + Halves + "</linearGradient><linearGradient id=\"g\" href=\"#a\"/>", "0 0 30 40 #36c, 30 0 30 40 #fc0")]
    // One colour, or none.
    [InlineData("<linearGradient id=\"g\"><stop stop-color=\"#36c\"/></linearGradient>", Whole)]
    [InlineData("<linearGradient id=\"g\" x2=\"0\">" + Halves + "</linearGradient>", "0 0 60 40 #fc0")]
    [InlineData("<linearGradient id=\"g\"/>", Nothing)]
    [InlineData("<linearGradient id=\"g\"><stop/><stop offset=\"1\" stop-color=\"bogus\"/></linearGradient>", "0 0 60 40 #000")]
    // Its colours are its own, and not those of the shape.
    [InlineData("<g color=\"#36c\"><linearGradient id=\"g\"><stop stop-color=\"currentColor\"/></linearGradient></g>", Whole)]
    [InlineData("<radialGradient id=\"g\" r=\"9\"><stop stop-color=\"#36c\"/><stop offset=\"1\" stop-color=\"#36c\"/></radialGradient>", Whole)]
    public void A_Gradient_Fills_Any_Shape(string gradient, string boxes)
    {
        AssertDraws(gradient + "<path d=\"M0 0H60V40H0z\" fill=\"url(#g)\"/>", boxes);
        AssertDraws(gradient + "<g fill=\"url('#g') red\"><polygon points=\"0,0 60,0 60,40 0,40\"/></g>", boxes);
        AssertDraws(gradient + "<rect width=\"60\" height=\"40\" style=\"fill:url(#g)\"/>", boxes);

        // So does it the line of one.
        if (!gradient.Contains("userSpaceOnUse"))
            AssertDraws(gradient + "<path d=\"M0 0H60V40H0z\" stroke-width=\"40\" fill=\"none\" stroke=\"url(#g)\"/>", boxes);
    }

    [Theory]
    [InlineData("r=\".25\"", "<circle cx=\"30\" cy=\"20\" r=\"5\" fill=\"#36c\"/>")]
    [InlineData("gradientUnits=\"userSpaceOnUse\" cx=\"10\" cy=\"25\" r=\"20\"", "<circle cx=\"10\" cy=\"25\" r=\"10\" fill=\"#36c\"/>")]
    [InlineData("gradientUnits=\"userSpaceOnUse\" cx=\"30\" cy=\"20\" r=\"20\" fr=\"10\"", "<circle cx=\"30\" cy=\"20\" r=\"15\" fill=\"#36c\"/>")]
    [InlineData("gradientUnits=\"userSpaceOnUse\" cx=\"30\" cy=\"20\" r=\"20\" gradientTransform=\"translate(-30) scale(2 1)\"", "<ellipse cx=\"30\" cy=\"20\" rx=\"20\" ry=\"10\" fill=\"#36c\"/>")]
    // Its circles grow from the focus to the last one, so that the one half way there is in the middle of both.
    [InlineData("gradientUnits=\"userSpaceOnUse\" cx=\"30\" cy=\"20\" r=\"20\" fx=\"20\"", "<circle cx=\"25\" cy=\"20\" r=\"10\" fill=\"#36c\"/>")]
    public void A_Radial_Gradient_Has_Circles(string attributes, string circle)
    {
        // The edges of a gradient without anything between two colours are hard, so that these are compared beside them.
        if (!attributes.Contains("userSpaceOnUse"))
            attributes = "gradientUnits=\"userSpaceOnUse\" cx=\"30\" cy=\"20\" r=\"10\"";
        using var expected = Draw("<rect width=\"60\" height=\"40\" fill=\"#fc0\"/>" + circle);
        using var actual = Draw($"<radialGradient id=\"g\" {attributes}>{Halves}</radialGradient><path d=\"M0 0H60V40H0z\" fill=\"url(#g)\"/>");

        int same = 0;
        for (int pixel = 0; pixel < 60 * 40; pixel++)
        {
            var color = expected.GetPixel(pixel % 60, pixel / 60);
            if (color != new BColor(51, 102, 204) && color != new BColor(255, 204, 0))
                continue;

            Assert.Equal(color, actual.GetPixel(pixel % 60, pixel / 60));
            same++;
        }

        Assert.InRange(same, 2000, 2399);
    }

    /// <summary>Where the first circle is outside of the last one, the colours are in a cone, and there is nothing beside it.</summary>
    [Fact]
    public void A_Radial_Gradient_Can_Be_A_Cone()
    {
        using var cone = Draw("<radialGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" cx=\"40\" cy=\"20\" r=\"8\" fx=\"10\" fy=\"20\"><stop stop-color=\"#36c\"/><stop offset=\"1\" stop-color=\"#36c\"/></radialGradient>"
            + "<rect width=\"60\" height=\"40\" fill=\"url(#g)\"/>");

        Assert.Equal([0, 255, 255, 0, 0, 255], new Point[] { new(5, 20), new(12, 20), new(40, 20), new(20, 5), new(20, 35), new(55, 12) }.Select(point => (int)cone.GetPixel(point.X, point.Y).A));
    }

    [Theory]
    // The ends of a line.
    [InlineData("<path d=\"M10 20H40\"/>", "10 15 30 10 #36c")]
    [InlineData("<path d=\"M10 20H40\" stroke-linecap=\"square\"/>", "5 15 40 10 #36c")]
    [InlineData("<path d=\"M20 20h0\" stroke-linecap=\"square\"/>", "15 15 10 10 #36c")]
    [InlineData("<path d=\"M20 20z\" stroke-linecap=\"square\"/>", "15 15 10 10 #36c")]
    [InlineData("<path d=\"M20 20h0\"/>", Nothing)]
    [InlineData("<path d=\"M20 20\" stroke-linecap=\"square\"/>", Nothing)]
    // Its corners.
    [InlineData("<path d=\"M10 40V10H60\"/>", "5 5 10 35 #36c, 5 5 55 10 #36c")]
    [InlineData("<path d=\"M10 40V10H60\" stroke-miterlimit=\"1.5\"/>", "5 5 10 35 #36c, 5 5 55 10 #36c")]
    [InlineData("<path d=\"M10 10H40V30H10z\"/>", "5 5 40 30 #36c, 15 15 20 10 #fff")]
    [InlineData("<rect x=\"10\" y=\"10\" width=\"30\" height=\"20\"/>", "5 5 40 30 #36c, 15 15 20 10 #fff")]
    [InlineData("<polyline points=\"10,10 40,10 40,30\"/>", "10 5 35 10 #36c, 35 5 10 25 #36c")]
    // It goes back on itself.
    [InlineData("<path d=\"M10 20H40H20\"/>", "10 15 30 10 #36c")]
    // It is as wide as the drawing makes it, unless it is to keep its width.
    [InlineData("<g transform=\"scale(2)\"><path d=\"M5 10H20\"/></g>", "10 10 30 20 #36c")]
    [InlineData("<g transform=\"scale(1 .4)\"><path d=\"M10 40H40M50 0V100\"/></g>", "10 14 30 4 #36c, 45 0 10 40 #36c")]
    [InlineData("<g transform=\"scale(2)\"><path d=\"M5 10H20\" vector-effect=\"non-scaling-stroke\"/></g>", "10 15 30 10 #36c")]
    [InlineData("<path d=\"M10 20H40\" stroke-width=\"0\"/>", Nothing)]
    [InlineData("<path d=\"M10 20H40\" stroke-width=\".25em\" font-size=\"40\"/>", "10 15 30 10 #36c")]
    [InlineData("<path d=\"M10 20H1e30\"/>", "10 15 50 10 #36c")]
    [InlineData("<g stroke-linecap=\"square\"><path d=\"M10 20H40\" stroke-linecap=\"inherit\"/></g>", "5 15 40 10 #36c")]
    [InlineData("<path d=\"M10 20H40\" stroke=\"bogus\"/>", "10 15 30 10 #36c")]
    // Pieces that lie over each other are one line, whichever way they go.
    [InlineData("<path d=\"M10 20H40V35M30 15H55\"/>", "10 15 35 10 #36c, 35 20 10 15 #36c, 30 10 25 10 #36c")]
    [InlineData("<path d=\"M10 20H40V5M30 25H55\"/>", "10 15 35 10 #36c, 35 5 10 15 #36c, 30 20 25 10 #36c")]
    [InlineData("<path d=\"M10 20H40H10\" stroke=\"#fff\"/><path d=\"M10 20H40H10\" stroke-opacity=\".5\"/>", "10 15 30 10 rgba(51,102,204,.5)")]
    public void A_Line_Has_Ends_And_Corners(string shape, string boxes) => AssertDraws($"<g fill=\"none\" stroke=\"#36c\" stroke-width=\"10\">{shape}</g>", boxes);

    /// <summary>None of the colours of a gradient lies before the one in front of it.</summary>
    [Fact]
    public void The_Colours_Of_A_Gradient_Follow_Each_Other()
    {
        const string Gradient = "<linearGradient id=\"g\"><stop offset=\".5\" stop-color=\"#36c\"/><stop offset=\"{0}\" stop-color=\"#fc0\"/><stop offset=\"1\" stop-color=\"red\"/></linearGradient><rect width=\"60\" height=\"40\" fill=\"url(#g)\"/>";
        AssertSameDrawing(string.Format(Gradient, ".5"), string.Format(Gradient, ".2"));
    }

    [Theory]
    [InlineData("square")]
    [InlineData("round")]
    public void A_Closed_Line_Has_No_Ends(string cap)
    {
        const string Line = "<path d=\"M10 5H50V35z\" fill=\"none\" stroke=\"#36c\" stroke-width=\"8\" stroke-linejoin=\"bevel\" stroke-linecap=\"{0}\"/>";
        AssertSameDrawing(string.Format(Line, "butt"), string.Format(Line, cap));
    }

    /// <summary>
    /// An attribute that stands for a property of CSS has its keywords in any case, as a style has them (SVG 2 §6.6). They were known in lower
    /// case only, so that a shape with <c>display="NONE"</c> was there, and one with <c>visibility="VISIBLE"</c> was not.
    /// </summary>
    [Theory]
    [InlineData("fill", "none", "<rect x=\"10\" y=\"10\" width=\"30\" height=\"20\" stroke=\"#36c\" stroke-width=\"6\" {0}/>")]
    [InlineData("stroke", "none", "<g stroke=\"#fc0\" stroke-width=\"6\"><rect x=\"10\" y=\"10\" width=\"30\" height=\"20\" fill=\"#36c\" {0}/></g>")]
    [InlineData("stroke-linecap", "square", "<path d=\"M20 20H40\" stroke=\"#36c\" stroke-width=\"10\" {0}/>")]
    [InlineData("stroke-linejoin", "bevel", "<path d=\"M10 35V10H40\" fill=\"none\" stroke=\"#36c\" stroke-width=\"10\" {0}/>")]
    [InlineData("paint-order", "stroke", "<rect x=\"10\" y=\"10\" width=\"30\" height=\"20\" fill=\"#36c\" stroke=\"#fc0\" stroke-width=\"10\" {0}/>")]
    [InlineData("vector-effect", "non-scaling-stroke", "<path d=\"M2 5H12\" stroke=\"#36c\" stroke-width=\"2\" transform=\"scale(4)\" {0}/>")]
    [InlineData("fill-rule", "evenodd", "<path d=\"M5 5h40v30h-40zM15 10h20v20h-20z\" fill=\"#36c\" {0}/>")]
    [InlineData("clip-rule", "evenodd", "<clipPath id=\"c\"><path d=\"M5 5h40v30h-40zM15 10h20v20h-20z\" {0}/></clipPath><rect width=\"60\" height=\"40\" fill=\"#36c\" clip-path=\"url(#c)\"/>")]
    [InlineData("mask-type", "alpha", "<mask id=\"m\" {0}><rect width=\"30\" height=\"40\"/></mask><rect width=\"60\" height=\"40\" fill=\"#36c\" mask=\"url(#m)\"/>")]
    [InlineData("overflow", "visible", "<svg x=\"5\" y=\"5\" width=\"20\" height=\"10\" {0}><rect width=\"50\" height=\"30\" fill=\"#36c\"/></svg>")]
    [InlineData("display", "none", "<rect width=\"20\" height=\"40\" fill=\"#36c\"/><rect x=\"30\" width=\"20\" height=\"40\" fill=\"#fc0\" {0}/>")]
    [InlineData("visibility", "visible", "<g visibility=\"hidden\"><rect width=\"20\" height=\"40\" fill=\"#36c\" {0}/></g>")]
    [InlineData("text-anchor", "middle", "<text x=\"30\" y=\"25\" font-size=\"20\" {0}>abc</text>")]
    [InlineData("dominant-baseline", "hanging", "<text x=\"5\" y=\"15\" font-size=\"20\" {0}>abc</text>")]
    [InlineData("font-size", "x-large", "<text x=\"5\" y=\"30\" {0}>abc</text>")]
    [InlineData("font-weight", "bold", "<text x=\"5\" y=\"30\" font-size=\"20\" {0}>abc</text>")]
    [InlineData("font-style", "italic", "<text x=\"5\" y=\"30\" font-size=\"20\" {0}>abc</text>")]
    [InlineData("text-transform", "uppercase", "<text x=\"5\" y=\"30\" font-size=\"20\" {0}>abc</text>")]
    [InlineData("text-decoration", "underline", "<text x=\"5\" y=\"25\" font-size=\"20\" {0}>abc</text>")]
    public void A_Keyword_In_An_Attribute_Is_The_Same_In_Any_Case(string attribute, string keyword, string drawing) =>
        AssertSameDrawing(string.Format(drawing, $"{attribute}=\"{keyword}\""), string.Format(drawing, $"{attribute}=\"{keyword.ToUpperInvariant()}\""));

    /// <summary>The words of other attributes are not from CSS, and count only as SVG writes them. Two names are the same only if they are written alike.</summary>
    [Theory]
    [InlineData("<linearGradient id=\"g\" gradientUnits=\"USERSPACEONUSE\" x1=\"0\" x2=\"20\">" + Halves + "</linearGradient><rect width=\"60\" height=\"40\" fill=\"url(#g)\"/>", Whole)]
    [InlineData("<linearGradient id=\"g\" x2=\".5\" spreadMethod=\"REPEAT\">" + Halves + "</linearGradient><rect width=\"60\" height=\"40\" fill=\"url(#g)\"/>", "0 0 15 40 #36c, 15 0 45 40 #fc0")]
    [InlineData("<linearGradient id=\"g\"><stop stop-color=\"red\"/></linearGradient><linearGradient id=\"G\"><stop stop-color=\"#36c\"/></linearGradient><rect width=\"60\" height=\"40\" fill=\"url(#G)\"/>", Whole)]
    [InlineData("<filter id=\"f\" x=\"0\" y=\"0\" width=\"1\" height=\"1\"><feFlood flood-color=\"#36c\" result=\"None\"/><feFlood flood-color=\"red\" result=\"none\"/><feMerge><feMergeNode in=\"None\"/></feMerge></filter>"
        + "<rect width=\"60\" height=\"40\" filter=\"url(#f)\"/>", Whole)]
    public void The_Words_Of_Other_Attributes_Are_Not(string drawing, string boxes) => AssertDraws(drawing, boxes);

    [Theory]
    [InlineData("stroke-dasharray=\"10\"", "0 15 60 10 #36c, 10 15 10 10 #fff, 30 15 10 10 #fff, 50 15 10 10 #fff")]
    [InlineData("stroke-dasharray=\"20 10\"", "0 15 20 10 #36c, 30 15 20 10 #36c")]
    [InlineData("stroke-dasharray=\"20,10\" stroke-dashoffset=\"5\"", "0 15 15 10 #36c, 25 15 20 10 #36c, 55 15 5 10 #36c")]
    [InlineData("stroke-dasharray=\"20 10\" stroke-dashoffset=\"-5\"", "5 15 20 10 #36c, 35 15 20 10 #36c")]
    // Three lengths take turns, so that dashes become gaps.
    [InlineData("stroke-dasharray=\"10 5 5\"", "0 15 10 10 #36c, 15 15 5 10 #36c, 30 15 5 10 #36c, 40 15 10 10 #36c, 55 15 5 10 #36c")]
    [InlineData("stroke-dasharray=\"0 20\" stroke-linecap=\"square\"", "-5 15 10 10 #36c, 15 15 10 10 #36c, 35 15 10 10 #36c")]
    [InlineData("stroke-dasharray=\"25 100\" pathLength=\"100\"", "0 15 15 10 #36c")]
    [InlineData("stroke-dasharray=\"1em .5em\" font-size=\"20\"", "0 15 20 10 #36c, 30 15 20 10 #36c")]
    [InlineData("stroke-dasharray=\"none\"", "0 15 60 10 #36c")]
    [InlineData("stroke-dasharray=\"0 0\"", "0 15 60 10 #36c")]
    [InlineData("stroke-dasharray=\"10 -5\"", "0 15 60 10 #36c")]
    [InlineData("stroke-dasharray=\"20 10 -5 5\"", "0 15 60 10 #36c")]
    public void A_Line_Has_Dashes(string attributes, string boxes)
    {
        AssertDraws($"<path d=\"M0 20H60\" stroke=\"#36c\" stroke-width=\"10\" {attributes}/>", boxes);
        AssertDraws($"<line y1=\"20\" x2=\"60\" y2=\"20\" stroke=\"#36c\" stroke-width=\"10\" {attributes}/>", boxes);
    }

    /// <summary>Dashes go on around the corners of a shape.</summary>
    [Fact]
    public void Dashes_Go_Around_Corners() => AssertDraws(
        "<rect x=\"10\" y=\"10\" width=\"30\" height=\"20\" fill=\"none\" stroke=\"#36c\" stroke-width=\"2\" stroke-dasharray=\"40 10\"/>",
        "10 9 31 2 #36c, 39 9 2 11 #36c, 9 29 31 2 #36c, 9 20 2 11 #36c");

    [Theory]
    [InlineData("stroke-linecap=\"round\"", "M10 20H40", "<rect x=\"10\" y=\"15\" width=\"30\" height=\"10\"/><circle cx=\"10\" cy=\"20\" r=\"5\"/><circle cx=\"40\" cy=\"20\" r=\"5\"/>")]
    [InlineData("stroke-linecap=\"round\"", "M20 20h0", "<circle cx=\"20\" cy=\"20\" r=\"5\"/>")]
    [InlineData("stroke-linejoin=\"round\"", "M10 40V10H60", "<path d=\"M5 40V10H10V5H60V15H15V40z\"/><circle cx=\"10\" cy=\"10\" r=\"5\"/>")]
    [InlineData("stroke-linejoin=\"round\"", "M10 20H40H20", "<rect x=\"10\" y=\"15\" width=\"30\" height=\"10\"/><circle cx=\"40\" cy=\"20\" r=\"5\"/>")]
    [InlineData("stroke-linejoin=\"bevel\"", "M10 40V10H60", "<path d=\"M5 40V10L10 5H60V15H15V40z\"/>")]
    [InlineData("stroke-miterlimit=\"1\"", "M10 40V10H60", "<path d=\"M5 40V10L10 5H60V15H15V40z\"/>")]
    public void Ends_And_Corners_Can_Be_Round_Or_Cut(string attributes, string line, string shapes)
    {
        using var expected = Draw($"<g fill=\"#36c\">{shapes}</g>");
        using var actual = Draw($"<path d=\"{line}\" fill=\"none\" stroke=\"#36c\" stroke-width=\"10\" {attributes}/>");

        // Where two of the shapes touch, both cover a part of a pixel, and a line all of it.
        for (int pixel = 0; pixel < 60 * 40; pixel++)
            Assert.InRange(expected.GetPixel(pixel % 60, pixel / 60).A - actual.GetPixel(pixel % 60, pixel / 60).A, -40, 40);
    }

    /// <summary>
    /// At the end of a curve, a corner goes by the direction that the curve has there, and not by that of the first of the straight lines that it is made
    /// of. So this one is a right angle, whose tip fills whole pixels.
    /// </summary>
    [Fact]
    public void A_Curve_Has_Exact_Corners()
    {
        using var drawing = Draw("<path d=\"M10 25A20 20 0 0 1 50 25z\" fill=\"none\" stroke=\"#36c\" stroke-width=\"10\"/>");

        Assert.All(new[] { (5, 29), (6, 28), (54, 29), (53, 28) }, tip => Assert.InRange(drawing.GetPixel(tip.Item1, tip.Item2).A, 245, 255));
        Assert.All(new[] { (4, 29), (4, 26), (55, 29), (55, 26), (5, 30) }, beside => Assert.InRange(drawing.GetPixel(beside.Item1, beside.Item2).A, 0, 15));
    }

    [Theory]
    [InlineData("<path d=\"M10 5h40v30h-40zM20 10h20v20h-20z\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"M10 5h40v30h-40zM20 10v20h20v-20z\"/>", "10 5 40 30 #36c, 20 10 20 20 #fff")]
    [InlineData("<path fill-rule=\"evenodd\" d=\"M10 5h40v30h-40zM20 10h20v20h-20z\"/>", "10 5 40 30 #36c, 20 10 20 20 #fff")]
    [InlineData("<g fill-rule=\"evenodd\"><polygon points=\"10 5 50 5 50 35 10 35 10 5 20 10 40 10 40 30 20 30 20 10 10 5\"/></g>", "10 5 40 30 #36c, 20 10 20 20 #fff")]
    // Numbers need nothing between them, and what is wrong ends a path.
    [InlineData("<path d=\"M10-5V5.5.5zm0 10h40v30H10z\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"M10 5h4e1V35H10z L nonsense M0 0H60V40z\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"M10 5 50 5 50 35 10 35\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"m10 5 40 0 0 30-40 0\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"H60V40H0z\"/><path/><path d=\"\"/><polygon points=\"0 0 60 0 60 forty\"/><polygon/>", Nothing)]
    [InlineData("<path d=\"M10 5H50V35H10z 0 0 60 0 60 40\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"M10 5H50V35H10zM0 0A9 9 0 2 1 60 40\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"M10 5H50V35H10zM0 0H60V40e H0z\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"M10 5H50V35H10zM0 0H60V40.H0z\"/>", "10 5 40 30 #36c")]
    [InlineData("<polygon points=\"10 5 50 5 50 35 10 35 7\"/>", "10 5 40 30 #36c")]
    // There may be a comma behind a number, but not two of them.
    [InlineData("<path d=\"M10,5,H50,V35,H10,z\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\"M10 5H50V35H10zM0 0H60,,V40H0z\"/>", "10 5 40 30 #36c")]
    [InlineData("<path d=\",M10 5H50V35H10z\"/>", Nothing)]
    [InlineData("<polygon points=\"10,5 , 50,5 , 50,35 , 10,35, \"/>", "10 5 40 30 #36c")]
    [InlineData("<polygon points=\"10,5,,50,5,50,35,10,35\"/>", Nothing)]
    [InlineData("<polygon points=\"10 5 50 5 50 35 10 35 0 forty\"/>", Nothing)]
    // A line can go further than anybody sees.
    [InlineData("<path d=\"M10 -1e30H50V1e30H10z\"/>", "10 0 40 40 #36c")]
    // Shapes without an extent, or with a wrong one.
    [InlineData("<rect width=\"0\" height=\"9\"/><rect width=\"-9\" height=\"9\"/><rect width=\"9\"/><circle/><circle r=\"-5\"/><ellipse rx=\"9\" ry=\"\"/>", Nothing)]
    [InlineData("<rect x=\"10\" y=\"5\" width=\"40\" height=\"30\" rx=\"0\" ry=\"9\"/>", "10 5 40 30 #36c")]
    [InlineData("<rect x=\"50%\" y=\"25%\" width=\"25%\" height=\"50%\"/>", "30 10 15 20 #36c")]
    [InlineData("<rect style=\"x:10px;y:5px;width:40px;height:30px\"/>", "10 5 40 30 #36c")]
    [InlineData("<rect x=\"10PX\" y=\"5\" width=\"40Px\" height=\"30\"/>", "10 5 40 30 #36c")]
    [InlineData("<use href=\"other.svg#r\"/><use href=\"r\"/><defs><rect id=\"r\" width=\"60\" height=\"40\"/></defs>", Nothing)]
    public void Shapes_Are_Filled(string shape, string boxes) => AssertDraws($"<g fill=\"#36c\">{shape}</g>", boxes);

    [Theory]
    [InlineData("<circle cx=\"30\" cy=\"20\" r=\"15\"/>", "<ellipse cx=\"30\" cy=\"20\" rx=\"15\" ry=\"15\"/>")]
    [InlineData("<circle cx=\"30\" cy=\"20\" r=\"15\"/>", "<ellipse cx=\"30\" cy=\"20\" rx=\"15\"/>")]
    [InlineData("<circle cx=\"30\" cy=\"20\" r=\"15\"/>", "<rect x=\"15\" y=\"5\" width=\"30\" height=\"30\" rx=\"15\"/>")]
    [InlineData("<circle cx=\"30\" cy=\"20\" r=\"15\"/>", "<rect x=\"15\" y=\"5\" width=\"30\" height=\"30\" rx=\"40\" ry=\"90\"/>")]
    [InlineData("<rect x=\"15\" y=\"5\" width=\"30\" height=\"30\" rx=\"5\" ry=\"5\"/>", "<rect x=\"15\" y=\"5\" width=\"30\" height=\"30\" ry=\"5\"/>")]
    [InlineData("<rect x=\"15\" y=\"5\" width=\"30\" height=\"30\" rx=\"5\" ry=\"5\"/>", "<rect x=\"15\" y=\"5\" width=\"30\" height=\"30\" rx=\"5\" ry=\"-9\"/>")]
    [InlineData("<ellipse cx=\"30\" cy=\"20\" rx=\"20\" ry=\"10\"/>", "<path d=\"M10 20A20 10 0 0 1 50 20 20 10 0 0 1 10 20\"/>")]
    [InlineData("<ellipse cx=\"30\" cy=\"20\" rx=\"20\" ry=\"10\"/>", "<path d=\"M10 20a20 10 0 0140 0a20 10 0 11-40 0\"/>")]
    [InlineData("<ellipse cx=\"30\" cy=\"20\" rx=\"20\" ry=\"10\"/>", "<path d=\"M10 20a2 1 0 0140 0a2 1 0 01-40 0\"/>")]
    // Of the two circles through its ends, each has a long way and a short one.
    [InlineData(Above + "<circle cx=\"30\" cy=\"12.5\" r=\"12.5\" clip-path=\"url(#a)\"/>", "<path d=\"M20 20A12.5 12.5 0 1 1 40 20z\"/>")]
    [InlineData(Above + "<circle cx=\"30\" cy=\"27.5\" r=\"12.5\" clip-path=\"url(#a)\"/>", "<path d=\"M20 20A12.5 12.5 0 0 1 40 20z\"/>")]
    [InlineData(Below + "<circle cx=\"30\" cy=\"27.5\" r=\"12.5\" clip-path=\"url(#a)\"/>", "<path d=\"M20 20A12.5 12.5 0 1 0 40 20z\"/>")]
    [InlineData(Below + "<circle cx=\"30\" cy=\"12.5\" r=\"12.5\" clip-path=\"url(#a)\"/>", "<path d=\"M20 20A12.5 12.5 0 0 0 40 20z\"/>")]
    [InlineData("<path d=\"M10 5H50V35z\"/>", "<path d=\"M10 5H50V35A0 9 0 0 1 10 5\"/>")]
    [InlineData("<path d=\"M10 5C20 40 40 40 50 5C60 -30 5 0 10 5\"/>", "<path d=\"M10 5C20 40 40 40 50 5S5 0 10 5\"/>")]
    [InlineData("<path d=\"M10 20Q20 0 30 20Q40 40 50 20\"/>", "<path d=\"M10 20Q20 0 30 20T50 20\"/>")]
    // It goes on smoothly only behind a curve of the same kind.
    [InlineData("<path d=\"M10 20Q20 0 30 20C30 20 50 40 55 10V35H10z\"/>", "<path d=\"M10 20Q20 0 30 20S50 40 55 10V35H10z\"/>")]
    [InlineData("<path d=\"M10 20C10 0 30 0 30 20L55 10V35H10z\"/>", "<path d=\"M10 20C10 0 30 0 30 20T55 10V35H10z\"/>")]
    [InlineData("<path d=\"M10 20Q20 0 30 20Q40 40 50 20\"/>", "<path d=\"m10 20q10-20 20 0t20 0\"/>")]
    [InlineData("<path d=\"M10 5H50V35z\"/>", "<path d=\"M10 5h40l0 30L10 5\"/>")]
    public void Curves_Can_Be_Said_In_Several_Ways(string one, string other) => AssertNearlySame(Draw(one), Draw(other), 30);

    [Theory]
    [InlineData("<defs><rect id=\"r\" width=\"20\" height=\"10\"/></defs><use href=\"#r\" fill=\"#36c\"/><use xlink:href=\"#r\" x=\"30\" y=\"20\" fill=\"#fc0\"/>", "0 0 20 10 #36c, 30 20 20 10 #fc0")]
    [InlineData("<rect id=\"r\" width=\"20\" height=\"10\" fill=\"#36c\"/><use href=\"#r\" transform=\"translate(30 10) scale(1 2)\" fill=\"red\"/>", "0 0 20 10 #36c, 30 10 20 20 #36c")]
    [InlineData("<g fill=\"red\"><rect id=\"r\" width=\"20\" height=\"10\"/></g><use href=\"#r\" y=\"10\" fill=\"#36c\"/>", "0 0 20 10 red, 0 10 20 10 #36c")]
    [InlineData("<use href=\"#r\"/><use/><use href=\"other.svg#r\"/>", Nothing)]
    // A symbol has a place of its own, beyond which it does not show.
    [InlineData("<symbol id=\"s\" viewBox=\"0 0 2 2\"><rect width=\"9\" height=\"9\" fill=\"#36c\"/></symbol><use href=\"#s\" x=\"10\" y=\"5\" width=\"20\" height=\"20\"/>", "10 5 20 20 #36c")]
    [InlineData("<symbol id=\"s\" viewBox=\"0 0 2 2\" width=\"10\" height=\"10\"><rect width=\"9\" height=\"9\" fill=\"#36c\"/></symbol><use href=\"#s\" height=\"20\"/>", "0 5 10 15 #36c")]
    [InlineData("<symbol id=\"s\" viewBox=\"0 0 2 2\" overflow=\"visible\"><rect width=\"3\" height=\"1\" fill=\"#36c\"/></symbol><use href=\"#s\" width=\"20\" height=\"20\"/>", "0 0 30 10 #36c")]
    [InlineData("<symbol id=\"s\" fill=\"#36c\" opacity=\".5\"><rect width=\"20\" height=\"10\"/></symbol><use href=\"#s\"/>", "0 0 20 10 rgba(51,102,204,.5)")]
    [InlineData("<svg x=\"10\" y=\"5\" width=\"20\" height=\"20\" viewBox=\"0 0 2 2\"><rect width=\"9\" height=\"1\" fill=\"#36c\"/></svg>", "10 5 20 10 #36c")]
    [InlineData("<svg x=\"10\" y=\"5\" width=\"20\" height=\"20\" overflow=\"visible\"><rect width=\"30\" height=\"10\" fill=\"#36c\"/></svg>", "10 5 30 10 #36c")]
    [InlineData("<svg x=\"10\" y=\"5\" viewBox=\"0 0 0 9\"><rect width=\"30\" height=\"10\" fill=\"#36c\"/></svg>", Nothing)]
    [InlineData("<symbol id=\"s\"><rect width=\"9\" height=\"9\"/></symbol><defs><rect width=\"9\" height=\"9\"/></defs><title>T</title><desc>D</desc><metadata/><unknown><rect width=\"9\" height=\"9\"/></unknown>", Nothing)]
    // One in itself would never end.
    [InlineData("<g id=\"a\"><rect width=\"20\" height=\"10\" fill=\"#36c\"/><use href=\"#a\" y=\"10\"/></g>", "0 0 20 10 #36c")]
    [InlineData("<g id=\"a\"><rect width=\"9\" height=\"9\" fill=\"#36c\"/><use href=\"#b\" x=\"10\"/></g><g id=\"b\"><rect y=\"10\" width=\"9\" height=\"9\" fill=\"#fc0\"/><use href=\"#a\" y=\"20\"/></g>",
        "0 0 9 9 #36c, 10 10 9 9 #fc0, 0 10 9 9 #fc0, 0 20 9 9 #36c")]
    // Of what a program can choose from, it gets the first that is for everybody.
    [InlineData("<switch><foreignObject requiredExtensions=\"x\"/><g requiredExtensions=\"y\"><rect width=\"60\" height=\"40\"/></g><g><rect width=\"20\" height=\"10\" fill=\"#36c\"/></g><rect width=\"60\" height=\"40\"/></switch>", "0 0 20 10 #36c")]
    [InlineData("<switch><rect systemLanguage=\"de\" width=\"60\" height=\"40\"/><rect width=\"20\" height=\"10\" fill=\"#36c\"/></switch>", "0 0 20 10 #36c")]
    public void Parts_Are_Used_Again(string content, string boxes) => AssertDraws(content, boxes);

    [Theory]
    [InlineData("translate(10 5)", "10 5 20 10 #36c")]
    [InlineData("translate(10)scale(2,1)", "10 0 40 10 #36c")]
    [InlineData("matrix(1 0 0 2 10 5)", "10 5 20 20 #36c")]
    [InlineData("translate(20) rotate(90)", "10 0 10 20 #36c")]
    [InlineData("rotate(180 20 10)", "20 10 20 10 #36c")]
    [InlineData(" translate ( 1e1 , 5 ) , scale(1) ", "10 5 20 10 #36c")]
    [InlineData("translate(20-5)", "20 -5 20 10 #36c")]
    [InlineData("skewX(0) skewY(0) translate(10)", "10 0 20 10 #36c")]
    // One mistake, and none of it counts. The functions of a style are not the same.
    [InlineData("nonsense", "0 0 20 10 #36c")]
    [InlineData("translate(10 5) nonsense", "0 0 20 10 #36c")]
    [InlineData("translate(10 5) scale(1 2 3)", "0 0 20 10 #36c")]
    [InlineData("translate(10px, 5px)", "0 0 20 10 #36c")]
    [InlineData("translate(10, NaN)", "0 0 20 10 #36c")]
    [InlineData("translate(10,,5)", "0 0 20 10 #36c")]
    [InlineData("translate(10,5,)", "0 0 20 10 #36c")]
    [InlineData("translate(10 5),", "0 0 20 10 #36c")]
    [InlineData("translate(10 5),,scale(2)", "0 0 20 10 #36c")]
    [InlineData("translate(10 5", "0 0 20 10 #36c")]
    [InlineData("translate(10 5 3)", "0 0 20 10 #36c")]
    [InlineData("translateX(10)", "0 0 20 10 #36c")]
    [InlineData("TRANSLATE(10 5)", "0 0 20 10 #36c")]
    [InlineData("rotate(90deg)", "0 0 20 10 #36c")]
    [InlineData("rotate(90 20)", "0 0 20 10 #36c")]
    [InlineData("scale(1 2 3)", "0 0 20 10 #36c")]
    [InlineData("scale()", "0 0 20 10 #36c")]
    [InlineData("scale(2)\" transform-origin=\"10 5", "-10 -5 40 20 #36c")]
    [InlineData("rotate(90)\" transform-origin=\"center", "40 -10 10 20 #36c")]
    [InlineData("rotate(180)\" transform-origin=\"right 50%", "100 30 20 10 #36c")]
    [InlineData("rotate(180)\" style=\"transform-box:fill-box\" transform-origin=\"left bottom", "-20 10 20 10 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"bottom left", "0 20 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"bottom", "15 20 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"right", "30 10 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"center 20px", "15 10 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"20 10 5px", "10 5 10 5 #36c")]
    // With a mistake in it, it counts as if it were not there.
    [InlineData("scale(.5)\" transform-origin=\"bottom 20px", "0 0 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"20px left", "0 0 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"right right", "0 0 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"20px nowhere", "0 0 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"20 10 5%", "0 0 10 5 #36c")]
    [InlineData("scale(.5)\" transform-origin=\"20 10 5 1", "0 0 10 5 #36c")]
    public void Shapes_Are_Moved_And_Turned(string transform, string boxes)
    {
        AssertDraws($"<rect width=\"20\" height=\"10\" fill=\"#36c\" transform=\"{transform}\"/>", Cut(boxes));
        AssertDraws($"<g transform=\"{transform}\"><rect width=\"20\" height=\"10\" fill=\"#36c\"/></g>", Cut(boxes));
    }

    /// <summary>A style says it with the functions of CSS, and in several properties. It counts more than an attribute.</summary>
    [Theory]
    [InlineData("transform:translateX(5px)", "15 10 20 10 #36c")]
    [InlineData("transform:translate(1em, .5em);font-size:10px", "20 15 20 10 #36c")]
    [InlineData("transform:translate(50%, 25%)", "40 20 20 10 #36c")]
    [InlineData("transform:translate(50%, 50%);transform-box:fill-box", "20 15 20 10 #36c")]
    [InlineData("transform:scale(50%, 2)", "5 20 10 20 #36c")]
    [InlineData("transform:rotate(.25turn);transform-box:fill-box;transform-origin:center", "15 5 10 20 #36c")]
    [InlineData("transform:rotate(180deg);transform-box:fill-box", "-10 0 20 10 #36c")]
    [InlineData("transform:scaleX(-1);transform-origin:calc(50% - 5px) 0", "20 10 20 10 #36c")]
    [InlineData("transform:none", "10 10 20 10 #36c")]
    [InlineData("transform:translate(5 5)", "10 10 20 10 #36c")]
    [InlineData("translate:5px 10px", "15 20 20 10 #36c")]
    [InlineData("rotate:90deg;transform-box:fill-box;transform-origin:50%", "15 5 10 20 #36c")]
    [InlineData("scale:2 .5;transform:translateX(5px)", "30 5 40 5 #36c")]
    public void A_Style_Moves_And_Turns_Them(string style, string boxes)
    {
        AssertDraws($"<rect x=\"10\" y=\"10\" width=\"20\" height=\"10\" fill=\"#36c\" style=\"{style}\"/>", Cut(boxes));
        AssertDraws($"<style>.g{{{style}}}</style><g class=\"g\"><rect x=\"10\" y=\"10\" width=\"20\" height=\"10\" fill=\"#36c\"/></g>", Cut(boxes));
        if (style.StartsWith("transform:"))
            AssertDraws($"<rect x=\"10\" y=\"10\" width=\"20\" height=\"10\" fill=\"#36c\" transform=\"scale(9)\" style=\"{style.Replace("(5 5)", "(0,0)")}\"/>", Cut(boxes));
    }

    /// <summary>What the attribute says is done first, and then what these properties say.</summary>
    [Fact]
    public void An_Attribute_And_A_Style_Go_Together() => AssertDraws(
        "<rect width=\"20\" height=\"10\" fill=\"#36c\" transform=\"scale(.5)\" style=\"translate:20px 10px\"/>", "20 10 10 5 #36c");

    /// <summary>The part of boxes that is within a drawing.</summary>
    private static string Cut(string boxes) => string.Join(", ", boxes.Split(", ").Select(static box => box.Split(' ')).Select(static box =>
    {
        var shown = Rectangle.Intersect(new Rectangle(0, 0, 60, 40), new Rectangle(int.Parse(box[0]), int.Parse(box[1]), int.Parse(box[2]), int.Parse(box[3])));
        return $"{shown.X} {shown.Y} {shown.Width} {shown.Height} {box[4]}";
    }));

    private static BBitmap Draw(string content) => BSvgRasterizer.RasterizeToBitmap(Encoding.UTF8.GetBytes(Svg(content, "width=\"60\" height=\"40\"")))!;

    private static void AssertNearlySame(BBitmap expected, BBitmap actual, int tolerance)
    {
        using (expected)
        using (actual)
        {
            Assert.Contains(Enumerable.Range(0, 60 * 40), pixel => expected.GetPixel(pixel % 60, pixel / 60).A > 0);
            for (int pixel = 0; pixel < 60 * 40; pixel++)
                Assert.InRange(expected.GetPixel(pixel % 60, pixel / 60).A - actual.GetPixel(pixel % 60, pixel / 60).A, -tolerance, tolerance);
        }
    }
}
