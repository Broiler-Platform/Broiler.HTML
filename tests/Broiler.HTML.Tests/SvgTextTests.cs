using Broiler.HTML.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// Text in an SVG stands where the file says, letter by letter if it has to (SVG 2 §11). Badges are made of that, and the labels of charts.
/// What these drawings show is what Chromium shows.
/// </summary>
/// <remarks>A file had no text at all, and one in a page had it without most of what these say.</remarks>
public sealed class SvgTextTests
{
    /// <summary>With 10 pixels, an X is a square of 8 pixels on the line and takes 10. An x is half as large in both, and a blank takes 5.</summary>
    private static readonly string Font = Register(false), Bold = Register(true);

    private static string Register(bool isWide)
    {
        string family = "SvgTextTests" + Guid.NewGuid().ToString("N")[..8], path = Path.Combine(Path.GetTempPath(), family + ".ttf");
        short width = isWide ? (short)1000 : (short)800;
        File.WriteAllBytes(path, RectangleFont.Build(missing: null, new(' ', 500, 0, 0, 0, 0), new('X', 1000, 0, 0, width, 800), new('x', 500, 0, 0, 400, 400)));
        try
        {
            Assert.NotNull(CompatProvider.ImageAdapter.LoadFontFromFile(path, family));
        }
        finally
        {
            File.Delete(path);
        }

        return family;
    }

    private static string Svg(string content, string attributes) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"120\" height=\"60\" font-family=\"{Font}\" font-size=\"10\" {attributes}>{content}</svg>";

    private static string AsFile(string content, string attributes = "") => $"<img src=\"data:image/svg+xml,{Uri.EscapeDataString(Svg(content, attributes))}\" style=\"display:block\">";

    private static string InPage(string content, string attributes = "") => $"<div style=\"font-size:0\">{Svg(content, attributes)}</div>";

    private static void AssertDraws(string content, string boxes, string attributes = "")
    {
        AssertShows(AsFile(content, attributes), boxes);
        AssertShows(InPage(content, attributes), boxes);
    }

    [Theory]
    [InlineData("<text x=\"10\" y=\"20\">Xx</text>", "10 12 8 8 #000, 20 16 4 4 #000")]
    [InlineData("<text x=\"10\" y=\"20\" font-size=\"20\" fill=\"#36c\">X</text>", "10 4 16 16 #36c")]
    [InlineData("<text x=\"1em\" y=\"50%\" font-size=\"20\">X</text>", "20 14 16 16 #000")]
    [InlineData("<g font-size=\"10\"><text x=\"10\" y=\"20\" font-size=\"200%\">X</text><text x=\"10\" y=\"40\" font-size=\"2em\">X</text></g>", "10 4 16 16 #000, 10 24 16 16 #000")]
    [InlineData("<text y=\"20\" fill=\"none\">X</text><text x=\"20\" y=\"20\" visibility=\"hidden\">X</text><text x=\"40\" y=\"20\" display=\"none\">X</text><text x=\"60\" y=\"20\"></text>", "0 0 0 0 #fff")]
    [InlineData("<text x=\"100\" y=\"150\" transform=\"scale(.1)\" font-size=\"100\">X</text>", "10 7 8 8 #000")]
    // Of the blanks between words one counts, and none before the first word or behind the last one.
    [InlineData("<text x=\"10\" y=\"20\">\n   X  \t X\n  </text>", "10 12 8 8 #000, 25 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" xml:space=\"preserve\"> X  X</text>", "15 12 8 8 #000, 35 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\">X <tspan> X</tspan></text>", "10 12 8 8 #000, 25 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\"><title>X</title>X<unknown>X</unknown></text>", "10 12 8 8 #000")]
    public void Text_Stands_On_Its_Line(string content, string boxes) => AssertDraws(content, boxes);

    [Theory]
    [InlineData("<text x=\"50\" y=\"20\" text-anchor=\"middle\">XX</text>", "40 12 8 8 #000, 50 12 8 8 #000")]
    [InlineData("<text x=\"50\" y=\"20\" text-anchor=\"end\">XX </text>", "30 12 8 8 #000, 40 12 8 8 #000")]
    [InlineData("<g style=\"text-anchor:middle\"><text x=\"50\" y=\"20\">X<tspan>X</tspan></text></g>", "40 12 8 8 #000, 50 12 8 8 #000")]
    // Each part with a place of its own is one by itself.
    [InlineData("<text y=\"20\" text-anchor=\"middle\"><tspan x=\"50\">XX</tspan><tspan x=\"50\" dy=\"20\">X</tspan></text>", "40 12 8 8 #000, 50 12 8 8 #000, 45 32 8 8 #000")]
    [InlineData("<text x=\"50\" y=\"20\">X<tspan x=\"50\" y=\"40\" text-anchor=\"end\">X</tspan></text>", "50 12 8 8 #000, 40 32 8 8 #000")]
    public void It_Begins_At_Its_Place_Or_Ends_There(string content, string boxes) => AssertDraws(content, boxes);

    [Theory]
    [InlineData("<text x=\"10\" y=\"20\">X<tspan fill=\"#36c\">X</tspan>X</text>", "10 12 8 8 #000, 20 12 8 8 #36c, 30 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\">X<tspan font-size=\"20\">X</tspan>X</text>", "10 12 8 8 #000, 20 4 16 16 #000, 40 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\">X<tspan dx=\"5\" dy=\"10\">X</tspan>X</text>", "10 12 8 8 #000, 25 22 8 8 #000, 35 22 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\">X<tspan x=\"10\" dy=\"2em\">X</tspan></text>", "10 12 8 8 #000, 10 32 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\">X<tspan display=\"none\">X</tspan><a href=\"#\">X</a></text>", "10 12 8 8 #000, 20 12 8 8 #000")]
    // Letter by letter.
    [InlineData("<text x=\"10 30 60\" y=\"20 30\">XXXX</text>", "10 12 8 8 #000, 30 22 8 8 #000, 60 22 8 8 #000, 70 22 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" dx=\"0,5 0,5\" dy=\"0 -5\">XXXX</text>", "10 12 8 8 #000, 25 7 8 8 #000, 35 7 8 8 #000, 50 7 8 8 #000")]
    [InlineData("<text x=\"10 20 30\" y=\"20\">X<tspan x=\"60\">X</tspan>X</text>", "10 12 8 8 #000, 60 12 8 8 #000, 30 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" letter-spacing=\"5\">XXX</text>", "10 12 8 8 #000, 25 12 8 8 #000, 40 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" style=\"letter-spacing:.5em\">XX</text>", "10 12 8 8 #000, 25 12 8 8 #000")]
    public void Parts_And_Letters_Have_Places_Of_Their_Own(string content, string boxes) => AssertDraws(content, boxes);

    [Theory]
    [InlineData("<text x=\"10\" y=\"20\" word-spacing=\"5\">X X X</text>", "10 12 8 8 #000, 30 12 8 8 #000, 50 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" style=\"word-spacing:.5em\">X <tspan>X</tspan></text>", "10 12 8 8 #000, 30 12 8 8 #000")]
    [InlineData("<text x=\"60\" y=\"20\" word-spacing=\"5\" text-anchor=\"middle\">X X </text>", "45 12 8 8 #000, 65 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" word-spacing=\"5\" textLength=\"65\">X X</text>", "10 12 8 8 #000, 65 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" word-spacing=\"0\" letter-spacing=\"0\">X X</text>", "10 12 8 8 #000, 25 12 8 8 #000")]
    public void There_Can_Be_More_Between_Words(string content, string boxes) => AssertDraws(content, boxes);

    /// <summary>The sizes of a font can be words, and some letters are thicker than others.</summary>
    [Theory]
    [InlineData("font-size=\"xx-small\"", "font-size=\"9\"")]
    [InlineData("font-size=\"x-small\"", "font-size=\"10\"")]
    [InlineData("font-size=\"small\"", "font-size=\"13\"")]
    [InlineData("font-size=\"medium\"", "font-size=\"16\"")]
    [InlineData("font-size=\"large\"", "font-size=\"18\"")]
    [InlineData("font-size=\"x-large\"", "font-size=\"24\"")]
    [InlineData("font-size=\"xx-large\"", "font-size=\"32\"")]
    [InlineData("font-size=\"larger\"", "font-size=\"24\"")]
    [InlineData("font-size=\"smaller\"", "font-size=\"16.666666\"")]
    [InlineData("font-size=\"inherit\"", "")]
    [InlineData("font-weight=\"600\"", "font-weight=\"bold\"")]
    [InlineData("font-weight=\"500\"", "")]
    [InlineData("font-weight=\"bolder\"", "font-weight=\"bold\"")]
    [InlineData("font-style=\"oblique\"", "font-style=\"italic\"")]
    [InlineData("text-transform=\"uppercase\"", "", "RAG ON")]
    [InlineData("text-transform=\"lowercase\"", "", "rag on")]
    [InlineData("text-transform=\"capitalize\"", "", "RaG On")]
    [InlineData("text-transform=\"none\"", "")]
    public void Its_Look_Can_Be_A_Word(string attributes, string same, string text = "raG on")
    {
        static string Text(string attributes, string text) => $"<svg width=\"190\" height=\"60\" font-family=\"serif\" font-size=\"20\"><text x=\"10\" y=\"40\" {attributes}>{text}</text></svg>";

        AssertAlike(Text(same, text), Text(attributes, "raG on"));
        AssertAlike(Text(same, text), $"<img src=\"data:image/svg+xml,{Uri.EscapeDataString(Text(attributes, "raG on").Replace("<svg", "<svg xmlns=\"http://www.w3.org/2000/svg\""))}\">");
    }

    /// <summary>A line along a text is as thick as a tenth of the font. It has the colour of what asks for it, and goes from its first letter to its last one.</summary>
    [Theory]
    [InlineData("<text x=\"10\" y=\"20\" text-decoration=\"underline\">X X</text>", "10 12 8 8 #000, 25 12 8 8 #000, 10 21 25 1 #000")]
    [InlineData("<text x=\"10\" y=\"20\" text-decoration=\"underline\">X<tspan text-decoration=\"overline\">X</tspan></text>", "10 12 8 8 #000, 20 12 8 8 #000, 10 21 20 1 #000, 20 11 10 1 #000")]
    [InlineData("<text x=\"10\" y=\"20\" text-decoration=\"none\">X</text>", "10 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"40\" font-size=\"20\" style=\"text-decoration:underline\">X </text>", "10 24 16 16 #000, 10 41 20 2 #000")]
    [InlineData("<g fill=\"#36c\" text-decoration=\"underline\"><text x=\"10\" y=\"20\" fill=\"#fc0\">X <tspan fill=\"red\" text-decoration=\"none\">X</tspan></text></g>", "10 12 8 8 #fc0, 25 12 8 8 red, 10 21 25 1 #36c")]
    [InlineData("<text x=\"10\" y=\"20\">X <tspan text-decoration=\"underline\" fill=\"#36c\">X</tspan> X</text>", "10 12 8 8 #000, 25 12 8 8 #36c, 40 12 8 8 #000, 25 21 10 1 #36c")]
    [InlineData("<text x=\"10\" y=\"20\" letter-spacing=\"5\" text-decoration=\"underline\">XX</text>", "10 12 8 8 #000, 25 12 8 8 #000, 10 21 30 1 #000")]
    [InlineData("<text x=\"60\" y=\"20\" text-anchor=\"end\" text-decoration=\"underline\">X</text>", "50 12 8 8 #000, 50 21 10 1 #000")]
    [InlineData("<text x=\"10\" y=\"20\" transform=\"rotate(90 10 20)\" text-decoration=\"underline\">X</text>", "10 20 8 8 #000, 8 20 1 10 #000")]
    public void There_Can_Be_A_Line_Below_It(string content, string boxes) => AssertDraws(content, boxes);

    /// <summary>The other two lines are above the letters and through them.</summary>
    [Fact]
    public void There_Can_Be_Lines_Above_It_And_Through_It()
    {
        static int[] Rows(string line)
        {
            using var drawing = TestContent.Paint(InPage($"<text x=\"10\" y=\"40\" font-size=\"20\" fill=\"none\"><tspan fill=\"#000\">X</tspan></text><g fill=\"#36c\" text-decoration=\"{line}\"><text x=\"60\" y=\"40\" font-size=\"20\" fill=\"none\">X</text></g>"), Width, Height);
            return [.. Enumerable.Range(0, Height).Where(y => drawing.GetPixel(70, y).R < 200)];
        }

        int[] above = Rows("overline"), through = Rows("line-through"), both = Rows("overline line-through");
        Assert.InRange(above.Length, 2, 3);
        Assert.InRange(through.Length, 2, 3);
        Assert.True(above[^1] < 24 && through[0] >= 28 && through[^1] < 40, $"{above[0]} and {through[0]}");
        Assert.Equal([.. above, .. through], both);
    }

    /// <summary>Letters can be turned where they stand. The last angle goes for all that follow.</summary>
    [Theory]
    [InlineData("<text x=\"20\" y=\"20\" rotate=\"90\">XX</text>", "20 20 8 8 #000, 30 20 8 8 #000")]
    [InlineData("<text x=\"20\" y=\"20\" rotate=\"0 90\">XXX</text>", "20 12 8 8 #000, 30 20 8 8 #000, 40 20 8 8 #000")]
    [InlineData("<text x=\"20\" y=\"20\" rotate=\"90\">X<tspan rotate=\"0\">X</tspan>X</text>", "20 20 8 8 #000, 30 12 8 8 #000, 40 20 8 8 #000")]
    [InlineData("<text x=\"40 60\" y=\"20\" rotate=\"180,180\">XX</text>", "32 20 8 8 #000, 52 20 8 8 #000")]
    [InlineData("<text x=\"40\" y=\"20\" rotate=\"90\" text-anchor=\"middle\">XX</text>", "30 20 8 8 #000, 40 20 8 8 #000")]
    public void Letters_Can_Be_Turned(string content, string boxes) => AssertDraws(content, boxes);

    /// <summary>A badge says how wide its text is to be, so that it fits in every font.</summary>
    [Theory]
    [InlineData("<text x=\"10\" y=\"20\" textLength=\"50\">XXX</text>", "10 12 8 8 #000, 30 12 8 8 #000, 50 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" textLength=\"50\"> XXX\n</text>", "10 12 8 8 #000, 30 12 8 8 #000, 50 12 8 8 #000")]
    [InlineData("<text x=\"60\" y=\"20\" textLength=\"50\" text-anchor=\"middle\">XXX</text>", "35 12 8 8 #000, 55 12 8 8 #000, 75 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" textLength=\"60\" lengthAdjust=\"spacingAndGlyphs\">XXX</text>", "10 12 16 8 #000, 30 12 16 8 #000, 50 12 16 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" textLength=\"50\">X</text>", "10 12 8 8 #000")]
    [InlineData("<text x=\"10\" y=\"20\" textLength=\"0\">XX</text>", "10 12 8 8 #000, 20 12 8 8 #000")]
    public void It_Can_Be_As_Wide_As_It_Is_To_Be(string content, string boxes) => AssertDraws(content, boxes);

    [Theory]
    [InlineData("middle", 32)]
    [InlineData("central", 33)]
    [InlineData("hanging", 36.4)]
    [InlineData("mathematical", 34)]
    [InlineData("text-before-edge", 38)]
    [InlineData("text-after-edge", 28)]
    [InlineData("alphabetic", 30)]
    [InlineData("nonsense", 30)]
    public void Its_Line_Can_Lie_Above_Or_Below_Its_Place(string baseline, double line) => AssertAlike(
        AsFile(FormattableString.Invariant($"<text x=\"10\" y=\"{line}\">X</text>")), InPage($"<g dominant-baseline=\"{baseline}\"><text x=\"10\" y=\"30\">X</text></g>"));

    /// <summary>Its letters are shapes like any other.</summary>
    [Theory]
    [InlineData("<text x=\"10\" y=\"20\" fill=\"none\" stroke=\"#36c\" stroke-width=\"2\">X</text>", "9 11 10 10 #36c, 11 13 6 6 #fff")]
    [InlineData("<linearGradient id=\"g\"><stop offset=\".5\" stop-color=\"#36c\"/><stop offset=\".5\" stop-color=\"#fc0\"/></linearGradient><text x=\"10\" y=\"20\" fill=\"url(#g)\">X<tspan>X</tspan></text>", "10 12 8 8 #36c, 20 12 8 8 #fc0")]
    [InlineData("<clipPath id=\"c\"><text x=\"10\" y=\"20\">X</text></clipPath><rect width=\"60\" height=\"40\" fill=\"#36c\" clip-path=\"url(#c)\"/>", "10 12 8 8 #36c")]
    [InlineData("<text x=\"10\" y=\"20\" transform=\"rotate(90 10 20)\">Xx</text>", "10 20 8 8 #000, 10 30 4 4 #000")]
    [InlineData("<defs><text id=\"t\" y=\"20\">X</text></defs><use href=\"#t\" x=\"30\" fill=\"#36c\"/>", "30 12 8 8 #36c")]
    [InlineData("<text x=\"10\" y=\"20\" opacity=\".5\">X</text>", "10 12 8 8 rgba(0,0,0,.5)")]
    public void It_Is_Painted_Like_Any_Shape(string content, string boxes) => AssertDraws(content, boxes);

    /// <summary>Each letter stands upright on the point of the path that is below its middle.</summary>
    [Theory]
    [InlineData("<textPath href=\"#p\">XX</textPath>", "10 12 8 8 #000, 20 12 8 8 #000")]
    [InlineData("<textPath xlink:href=\"#p\" startOffset=\"30\">XX</textPath>", "40 12 8 8 #000, 50 20 8 8 #000")]
    [InlineData("<textPath href=\"#p\" startOffset=\"50%\">X</textPath>", "50 20 8 8 #000")]
    [InlineData("<textPath href=\"#p\" startOffset=\"100%\" text-anchor=\"end\">X</textPath>", "50 50 8 8 #000")]
    [InlineData("<textPath href=\"#p\" startOffset=\"75\">XXX</textPath>", "50 55 8 5 #000")]
    [InlineData("<textPath href=\"#p\" startOffset=\"99\"><tspan dy=\"20\">XX</tspan></textPath>", "0 0 0 0 #fff")]
    [InlineData("<textPath href=\"#p\" text-decoration=\"underline\">X</textPath>", "10 12 8 8 #000, 10 21 10 1 #000")]
    [InlineData("<textPath href=\"#p\" startOffset=\"-10\">XX</textPath>", "10 12 8 8 #000")]
    [InlineData("<textPath href=\"#none\">XX</textPath>", "0 0 0 0 #fff")]
    [InlineData("<textPath href=\"#p\">X<tspan fill=\"#36c\">X</tspan></textPath>", "10 12 8 8 #000, 20 12 8 8 #36c")]
    public void It_Can_Go_Along_A_Path(string text, string boxes) => AssertDraws($"<path id=\"p\" d=\"M10 20H50V60\" fill=\"none\"/><text>{text}</text>", boxes);

    /// <summary>The font comes from an attribute, a style, a style sheet, or from what is around the drawing.</summary>
    [Fact]
    public void It_Has_The_Font_That_It_Asks_For()
    {
        const string Boxes = "10 4 20 16 #000";
        AssertShows($"<style>.t{{font:20px {Bold}}}</style>" + InPage("<text class=\"t\" x=\"10\" y=\"20\">X</text>"), Boxes);
        AssertDraws($"<style>.t{{font:20px {Bold}}}</style><text class=\"t\" x=\"10\" y=\"20\">X</text>", Boxes);
        AssertDraws($"<text style=\"font:normal 20px/3 missing, {Bold}\" x=\"10\" y=\"20\">X</text>", Boxes);
        AssertDraws($"<g font-family=\"{Bold}\"><text font-size=\"20\" x=\"10\" y=\"20\">X</text></g>", Boxes);

        string svg = "<svg width=\"120\" height=\"60\"><text x=\"10\" y=\"20\">X</text></svg>";
        AssertShows($"<div style=\"font:20px/1 {Bold}\">{svg}</div>", Boxes);
        AssertShows($"<div style=\"font:10px/1 {Bold}\">{svg.Replace("<svg", "<svg font-size=\"20\"")}</div>", Boxes);
        AssertShows($"<div style=\"font:40px/1 {Font}\">{svg.Replace("<svg", $"<svg font-size=\"9\" style=\"font-size:.5em;font-family:{Bold}\"")}</div>", Boxes);
    }

    /// <summary>Without any, it has the one that all text of a page has.</summary>
    [Fact]
    public void Without_A_Font_It_Has_That_Of_Any_Text()
    {
        const string Text = "<text x=\"10\" y=\"30\" font-size=\"24\"{0}>Rag</text>";
        string page = $"<svg width=\"120\" height=\"60\">{string.Format(Text, "")}</svg>", named = $"<svg width=\"120\" height=\"60\">{string.Format(Text, " font-family=\"serif\"")}</svg>";

        AssertAlike(named, page);
        AssertAlike(named, $"<img src=\"data:image/svg+xml,{Uri.EscapeDataString(page.Replace("<svg", "<svg xmlns=\"http://www.w3.org/2000/svg\""))}\" style=\"display:block\">");
    }

    /// <summary>What is said about its colours and places is found in style sheets as well.</summary>
    [Fact]
    public void A_Page_Can_Style_It() => AssertShows(
        "<style>.l{fill:#36c;text-anchor:middle;letter-spacing:5px;dominant-baseline:text-before-edge}.l tspan{fill:#fc0}</style>"
        + InPage("<text class=\"l\" x=\"50\" y=\"10\">X<tspan>X</tspan></text>"), "35 10 8 8 #36c, 50 10 8 8 #fc0");

    /// <summary>A style sheet for the page does not make boxes of it, which would show the text a second time.</summary>
    [Theory]
    [InlineData("text{display:block}")]
    [InlineData("svg *{display:block}")]
    [InlineData("g,text,tspan{display:inline}")]
    public void It_Is_No_Box_Of_The_Page(string rules) => AssertShows(
        $"<style>{rules}</style>" + InPage("<g><text x=\"50\" y=\"40\">X<tspan>X</tspan></text></g>"), "50 32 8 8 #000, 60 32 8 8 #000");
}
