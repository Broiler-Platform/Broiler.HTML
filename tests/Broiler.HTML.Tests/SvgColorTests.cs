using Broiler.HTML.Orchestration.Parse;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// The colours of what is in an <c>svg</c>, as in the icons of a page: from style sheets, from the colour of the text, from what is
/// around it, and black without any of these (SVG 2 §6 and §13).
/// </summary>
/// <remarks>
/// Only what an attribute named was painted, and in the names that Broiler.Layout knows. An icon without a fill was not there at all.
/// </remarks>
public sealed class SvgColorTests
{
    private const string Rect = "<rect x=\"10\" y=\"5\" width=\"30\" height=\"20\"/>", Green = "#00aa77";

    private static string Svg(string attributes, string content) => $"<svg width=\"60\" height=\"40\" viewBox=\"0 0 60 40\" {attributes}>{content}</svg>";

    /// <summary>A page with an icon that is one rectangle, and what is to be seen there.</summary>
    private static void AssertIcon(string page, string colour) => AssertShows(
        $"<div style=\"font-size:0;color:#cc3300\">{page}</div>", colour.Length == 0 ? "0 0 0 0 #fff" : $"10 5 30 20 {colour}");

    [Theory]
    [InlineData("", "black")]
    [InlineData("fill=\"#0a7\"", Green)]
    [InlineData("fill=\"none\"", "")]
    [InlineData("fill=\"currentColor\"", "#cc3300")]
    [InlineData("style=\"fill:currentcolor\"", "#cc3300")]
    [InlineData("fill=\"currentColor\" style=\"color:#0a7\"", Green)]
    [InlineData("fill=\"currentColor\" color=\"#0a7\"", Green)]
    [InlineData("fill=\"currentColor\" style=\"color:hsl(0 0% 40%)\"", "#666")]
    [InlineData("fill=\"currentColor\" style=\"color:rgb(0 170 119 / 50%)\"", "rgba(0,170,119,.5)")]
    [InlineData("fill=\"color-mix(in srgb,currentColor 100%,white)\"", "#cc3300")]
    public void An_Icon_Has_Its_Own_Colour_Or_That_Of_The_Text(string attributes, string colour)
    {
        AssertIcon(Svg(attributes, Rect), colour);
        AssertIcon(Svg("", $"<g {attributes}>{Rect}</g>"), colour);
        AssertIcon(Svg("", Rect.Replace("/>", $" {attributes}/>")), colour);
    }

    /// <summary>As in the cascade: attributes give way to rules, rules to the style of an element, and that to what is important.</summary>
    [Theory]
    [InlineData(".i{fill:#0a7}", "class=\"i\"", "", Green)]
    [InlineData(".i{fill:currentColor}", "class=\"i\"", "", "#cc3300")]
    [InlineData(".i{fill:currentColor;color:#0a7}", "class=\"i\"", "", Green)]
    [InlineData("svg rect{fill:#0a7}", "", "", Green)]
    [InlineData(".s{fill:#0a7}", "", "class=\"s\"", Green)]
    [InlineData(".s{fill:#0a7}", "", "class=\"s\" fill=\"red\"", Green)]
    [InlineData(".s{fill:red}", "", "class=\"s\" style=\"fill:#0a7\"", Green)]
    [InlineData(".s{fill:#0a7!important}", "", "class=\"s\" style=\"fill:red\"", Green)]
    [InlineData(".i{fill:red}", "class=\"i\"", "fill=\"#0a7\"", Green)]
    [InlineData(".i{fill:red}.s{fill:none}", "class=\"i\"", "class=\"s\"", "")]
    [InlineData(".i{fill:#0a7}.s{fill:inherit}", "class=\"i\"", "class=\"s\" fill=\"red\"", Green)]
    [InlineData(".s{color:#0a7}", "", "class=\"s\" fill=\"currentColor\"", Green)]
    [InlineData(":root{--c:#0a7}.i{fill:var(--c)}", "class=\"i\"", "", Green)]
    [InlineData(".i{fill:#0a7;fill-opacity:.5}", "class=\"i\"", "", "rgba(0,170,119,.5)")]
    [InlineData(".s{fill:#0a7;opacity:.5}", "", "class=\"s\"", "rgba(0,170,119,.5)")]
    [InlineData(".s{display:none}", "", "class=\"s\"", "")]
    [InlineData(".i:hover{fill:red}", "class=\"i\" fill=\"#0a7\"", "", Green)]
    // It is faded once, by its box, and not a second time in it.
    [InlineData(".i{fill:#0a7;opacity:.5}", "class=\"i\"", "", "rgba(0,170,119,.5)")]
    [InlineData("", "fill=\"#0a7\" style=\"opacity:.5\"", "", "rgba(0,170,119,.5)")]
    public void Style_Sheets_Paint_It(string rules, string root, string shape, string colour)
    {
        AssertIcon($"<style>{rules}</style>" + Svg(root, Rect.Replace("/>", $" {shape}/>")), colour);
        AssertIcon(Svg(root, $"<style>{rules}</style>" + Rect.Replace("/>", $" {shape}/>")), colour);
    }

    /// <summary>A fill goes down from the elements around the icon, from the nearest one that has one, unless the icon does.</summary>
    [Theory]
    [InlineData("fill:#0a7", "", Green)]
    [InlineData("fill:currentColor;color:#36c", "style=\"color:#0a7\"", Green)]
    [InlineData("fill:red", "fill=\"#0a7\"", Green)]
    [InlineData("fill:red", "style=\"fill:#0a7\"", Green)]
    [InlineData("fill-opacity:.5", "fill=\"#0a7\"", "rgba(0,170,119,.5)")]
    [InlineData("opacity:1", "fill=\"#0a7\"", Green)]
    public void It_Inherits_From_What_Is_Around_It(string around, string root, string colour) => AssertIcon(
        $"<div style=\"fill:red\"><div style=\"{around}\"><p style=\"margin:0\">{Svg(root, Rect)}</p></div></div>", colour);

    [Theory]
    [InlineData("", "stroke=\"currentColor\" stroke-width=\"6\"")]
    [InlineData(".s{stroke:currentColor;stroke-width:6}", "class=\"s\" stroke=\"red\" stroke-width=\"2\"")]
    [InlineData(".s{stroke:currentColor;stroke-width:6px}", "class=\"s\"")]
    [InlineData("svg{stroke:currentColor;stroke-width:6px}", "")]
    [InlineData("body{stroke:currentColor;stroke-width:6px}", "")]
    [InlineData("", "style=\"stroke:currentColor;stroke-width:6\"")]
    [InlineData("path{stroke:currentColor;stroke-width:6;stroke-opacity:.5}", "", "stroke-opacity=\".5\"")]
    public void A_Line_Has_It(string rules, string line, string more = "")
    {
        static string Icon(string line) => "<div style=\"color:#c30\">" + Svg("fill=\"none\"", $"<path d=\"M10 10H40V30\" {line}/>") + "</div>";

        AssertAlike(Icon($"stroke=\"#cc3300\" stroke-width=\"6\" {more}"), $"<style>{rules}</style>" + Icon(line));
    }

    /// <summary>The outline of a rectangle lies on its edge, in an image as in the window. It was inside it.</summary>
    [Theory]
    [InlineData("#0a7", "7 2 36 26 #00aa77, 13 8 24 14 #fff")]
    [InlineData("#00aa7780", "7 2 36 26 #00aa7780, 13 8 24 14 #fff")]
    public void The_Outline_Of_A_Rectangle_Lies_On_Its_Edge(string colour, string boxes)
    {
        string page = "<div style=\"font-size:0\">" + Svg("fill=\"none\"", $"<rect x=\"10\" y=\"5\" width=\"30\" height=\"20\" stroke=\"{colour}\" stroke-width=\"6\"/>") + "</div>";

        AssertShows(page, boxes);
        WindowPaint.AssertLikeAnImage(page);
    }

    [Theory]
    [InlineData("", "stop-color=\"currentColor\"")]
    [InlineData("stop{stop-color:currentColor}", "")]
    [InlineData("stop{stop-color:currentColor;stop-opacity:0}", "", "")]
    public void A_Gradient_Has_It(string rules, string stop, string colour = "#cc3300") => AssertIcon(
        $"<style>{rules}</style>" + Svg("", $"<linearGradient id=\"g\"><stop {stop}/><stop offset=\"1\" {stop}/></linearGradient>" + Rect.Replace("/>", " fill=\"url(#g)\"/>")),
        colour);

    /// <summary>Only what is an SVG element gets that, and not the page in it.</summary>
    [Fact]
    public void A_Page_In_It_Is_A_Page() => AssertIcon(
        "<svg width=\"60\" height=\"40\"><foreignObject x=\"10\" y=\"5\" width=\"30\" height=\"20\"><div xmlns=\"http://www.w3.org/1999/xhtml\" "
        + "style=\"height:20px;color:#0a7;background:currentColor;fill:red\"></div></foreignObject></svg>", Green);

    /// <summary>A copy of the page says what the page says, and not what became of it.</summary>
    [Fact]
    public void The_Page_Is_Exported_As_It_Is()
    {
        const string Icon = "<svg class=\"i\" viewBox=\"0 0 9 9\" style=\"fill: red;\"><path stroke=\"currentColor\" d=\"M0 0H9\"></path></svg>";
        using var container = TiledPaint.Lay($"<style>.i{{opacity:.5;stroke-width:4}}path{{fill:#0a7}}</style>{Icon}", Width, Height);

        Assert.Contains(Icon, container.GetHtml());
    }

    /// <summary>A file has its own colours, whatever is around it.</summary>
    [Theory]
    [InlineData("", "", "black")]
    [InlineData("fill=\"#0a7\"", "", Green)]
    [InlineData("style=\"fill:#0a7\"", "", Green)]
    [InlineData("", "fill=\"currentColor\"", "black")]
    [InlineData("color=\"#0a7\" fill=\"currentColor\"", "", Green)]
    [InlineData("style=\"color:#0a7\"", "fill=\"currentColor\"", Green)]
    [InlineData("color=\"red\"", "color=\"#0a7\" fill=\"currentColor\"", Green)]
    [InlineData("color=\"#0a7\"", "color=\"currentColor\" fill=\"currentColor\"", Green)]
    public void A_File_Has_Its_Own_Colours(string root, string shape, string colour)
    {
        string file = Svg($"xmlns=\"http://www.w3.org/2000/svg\" {root}", $"<g color=\"blue\"></g><g>{Rect.Replace("/>", $" {shape}/>")}</g>");
        string address = "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(file));

        AssertIcon($"<img src=\"{address}\" width=\"60\" height=\"40\">", colour);
        AssertIcon($"<div style=\"width:60px;height:40px;background:url({address})\"></div>", colour);
        AssertIcon($"<object data=\"{address}\" type=\"image/svg+xml\" width=\"60\" height=\"40\"></object>", colour);
    }

    /// <summary>In a file only what is in its tags is changed.</summary>
    [Theory]
    [InlineData("<svg fill='none'><text>currentColor</text></svg>", "<svg fill='none'><text>currentColor</text></svg>")]
    [InlineData("<?xml version=\"1.0\"?><svg width=\"9\"/>", "<?xml version=\"1.0\"?><svg fill=\"black\" width=\"9\"/>")]
    [InlineData("<svg data-fill=\"9\"><rect fill=\"red\"/></svg>", "<svg fill=\"black\" data-fill=\"9\"><rect fill=\"red\"/></svg>")]
    [InlineData("<svg fill=\"none\" stroke='currentColor'/>", "<svg fill=\"none\" stroke='black'/>")]
    [InlineData("<svg style=\"fill:red\"/>", "<svg style=\"fill:red\"/>")]
    [InlineData("<svg fill=\"none\" stroke=\"currentcolor\"><a currentColor=\"9\" fill=\"url(#currentColor)\"/></svg>", "<svg fill=\"none\" stroke=\"black\"><a currentColor=\"9\" fill=\"url(#currentColor)\"/></svg>")]
    [InlineData("<svg fill=\"none\"><g color=\"red\"><a stop-color=\"blue\" style=\"stroke:currentColor\"/></g><b stroke=\"currentColor\"/></svg>",
        "<svg fill=\"none\"><g color=\"red\"><a stop-color=\"blue\" style=\"stroke:red\"/></g><b stroke=\"black\"/></svg>")]
    [InlineData("no picture", "no picture")]
    public void A_File_Is_Changed_In_Its_Tags(string file, string expected) => Assert.Equal(expected, SvgPresentation.ApplyToFile(file));
}
