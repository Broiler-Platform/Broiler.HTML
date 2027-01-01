using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.Parse;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// The colour of the text of a box in its borders, in its background and wherever else: where a page names <c>currentcolor</c>, and
/// where it gives a border or a shadow no colour (CSS Color 4 §9, CSS Backgrounds 3 §3.1).
/// </summary>
/// <remarks>All of that was black.</remarks>
public sealed class CurrentColorTests
{
    private const string Green = "#00aa77";

    /// <summary>A box with green text, in a box with red text.</summary>
    private static string Page(string style, string rules = "") =>
        $"<style>{rules}</style><div style=\"padding:20px;color:#cc3300\"><div class=\"a\" style=\"width:60px;height:30px;color:{Green};{style}\"></div></div>";

    /// <summary>A style, and the same one with its colours written out.</summary>
    [Theory]
    [InlineData("border:3px solid currentColor", "border:3px solid #00aa77")]
    [InlineData("border:CURRENTCOLOR solid 3px", "border:3px solid #00aa77")]
    [InlineData("border:3px solid red;border-color:currentcolor blue", "border:3px solid;border-color:#00aa77 blue")]
    [InlineData("border-left:9px solid currentColor;border-bottom:4px dashed currentColor", "border-left:9px solid #00aa77;border-bottom:4px dashed #00aa77")]
    [InlineData("background:currentColor", "background:#00aa77")]
    [InlineData("background-color:currentcolor", "background:#00aa77")]
    [InlineData("background:linear-gradient(90deg,currentColor 50%,#fc0 0)", "background:linear-gradient(90deg,#00aa77 50%,#fc0 0)")]
    [InlineData("background:radial-gradient(currentColor 40%,white 0) currentColor", "background:radial-gradient(#00aa77 40%,white 0) #00aa77")]
    [InlineData("background:conic-gradient(currentColor 25%,#fc0 0)", "background:conic-gradient(#00aa77 25%,#fc0 0)")]
    [InlineData("background:color-mix(in srgb,currentColor 50%,white)", "background:color-mix(in srgb,#00aa77 50%,white)")]
    [InlineData("--c:currentColor;border:3px solid var(--c);background:linear-gradient(var(--c),white)", "border:3px solid #00aa77;background:linear-gradient(#00aa77,white)")]
    [InlineData("border:3px solid var(--none,currentColor)", "border:3px solid #00aa77")]
    [InlineData("box-shadow:0 0 0 3px currentColor;outline:2px solid currentColor;outline-offset:6px", "box-shadow:0 0 0 3px #00aa77;outline:2px solid #00aa77;outline-offset:6px")]
    // No colour given.
    [InlineData("border:3px solid", "border:3px solid #00aa77")]
    [InlineData("border:solid", "border:3px solid #00aa77")]
    [InlineData("border-style:solid;border-width:3px", "border:3px solid #00aa77")]
    [InlineData("border-right:5px solid", "border-right:5px solid #00aa77")]
    [InlineData("border-block:5px solid", "border-top:5px solid #00aa77;border-bottom:5px solid #00aa77")]
    [InlineData("border-inline:5px solid", "border-left:5px solid #00aa77;border-right:5px solid #00aa77")]
    [InlineData("border:3px solid red;border-top:3px solid", "border:3px solid red;border-top-color:#00aa77")]
    [InlineData("border:3px solid red;border-color:initial", "border:3px solid #00aa77")]
    [InlineData("border:3px solid red;border-color:unset", "border:3px solid #00aa77")]
    [InlineData("border:3px solid red;border-color:revert", "border:3px solid #00aa77")]
    [InlineData("border:3px solid red;border-color:revert-layer", "border:3px solid #00aa77")]
    [InlineData("border:3px solid red;border-left-color:initial", "border:3px solid red;border-left-color:#00aa77")]
    [InlineData("box-shadow:4px 4px", "box-shadow:4px 4px #00aa77")]
    // A given one, black as well.
    [InlineData("border:3px solid black", "border:3px solid #000")]
    [InlineData("border:3px solid rgb(0, 0, 0)", "border:3px solid #000")]
    [InlineData("border:3px solid;border-color:rgb(0, 0, 0) red", "border:3px solid;border-color:#000 red")]
    // Declared after or before it, or see-through.
    [InlineData("border:3px solid;color:#3366cc", "border:3px solid #3366cc")]
    [InlineData("color:rgba(0,170,119,.5);border:4px solid;background:currentColor", "border:4px solid rgba(0,170,119,.5);background:rgba(0,170,119,.5)")]
    public void It_Is_That_Of_The_Text(string style, string writtenOut) => AssertAlike(Page(writtenOut), Page(style));

    /// <summary>A variable may be the colour. Later versions of the style engine turn down a border with two of them.</summary>
    [Theory]
    [InlineData("border:1px solid var(--c)")]
    [InlineData("border-top:var(--w) solid var(--c,red)")]
    [InlineData("outline:1px solid var(--c)")]
    [InlineData("border:2px solid #26a")]
    [InlineData("border:RED THIN DOTTED")]
    [InlineData("border-left:calc(1px + .1em) solid rgb(0 0 0 / 50%)")]
    [InlineData("border-block:1px solid red")]
    [InlineData("border-inline-start:1px solid var(--c)")]
    [InlineData("border-color:revert")]
    [InlineData("outline:auto 5px color-mix(in srgb, red, blue)")]
    [InlineData("outline:inherit")]
    public void A_Border_With_A_Variable_Or_A_Colour_Keeps_Its_Declaration(string style) => Assert.Equal(style, DeclarationRewriter.Rewrite(style));

    /// <summary>In one for a border the keyword is written in another way. The style engine would put the colour of the text in its place.</summary>
    [Theory]
    [InlineData("border:2px solid", "border:2px solid KEYWORD")]
    [InlineData("border-right:Thick Double", "border-right:Thick Double KEYWORD")]
    [InlineData("border-top:0 none currentColor", "border-top:0 none KEYWORD")]
    [InlineData("border-inline:1px solid", "border-inline:1px solid KEYWORD")]
    [InlineData("border-color:currentColor red", "border-color:KEYWORD red")]
    [InlineData("border-block-end-color:initial", "border-block-end-color:KEYWORD")]
    [InlineData("border:unset", "border:medium none KEYWORD")]
    [InlineData("outline:auto", "outline:auto currentcolor")]
    public void One_Without_Gets_The_Keyword(string style, string written) =>
        Assert.Equal(written.Replace("KEYWORD", "color-mix(in srgb,currentcolor,currentcolor)"), DeclarationRewriter.Rewrite(style));

    /// <summary>
    /// The sides of a border can be named by the flow of the text, too. In the cascade that is the same property as the side that it comes to, and a note
    /// with a bar at its side has the colour of that.
    /// </summary>
    [Theory]
    [InlineData("border:2px solid #ccc;border-inline-start:9px solid #36c", "border:2px solid #ccc;border-left:9px solid #36c")]
    [InlineData("border:3px solid red;border-inline-start-color:#36c", "border:3px solid red;border-left-color:#36c")]
    [InlineData("border:3px solid red;border-inline-color:#36c gold", "border:3px solid;border-color:red gold red #36c")]
    [InlineData("border:3px solid red;border-block-color:#36c", "border:3px solid;border-color:#36c red")]
    [InlineData("--c:#36c;border:3px solid red;border-block-end-color:var(--c)", "border:3px solid;border-color:red red #36c")]
    // Without a colour it is that of the text, or a light grey where it is shaded.
    [InlineData("border:3px solid red;border-block-start:6px solid", "border:3px solid red;border-top:6px solid #00aa77")]
    [InlineData("border:3px solid red;border-inline-end-color:currentColor", "border:3px solid red;border-right-color:#00aa77")]
    [InlineData("border:3px solid red;border-inline-end-color:initial", "border:3px solid red;border-right-color:#00aa77")]
    [InlineData("border:3px solid red;border-inline-start:6px inset", "border:3px solid red;border-left:6px inset #eee")]
    // The last one counts, or the important one, by whichever name.
    [InlineData("border-inline-start-color:#36c;border:3px solid red", "border:3px solid red")]
    [InlineData("border-inline-start-color:#36c!important;border:3px solid red", "border:3px solid red;border-left-color:#36c")]
    [InlineData("border:3px solid red;border-inline-start-color:#36c;border-left-color:gold", "border:3px solid red;border-left-color:gold")]
    [InlineData("border:3px solid red;border-left-color:gold;border-inline-start-color:#36c", "border:3px solid red;border-left-color:#36c")]
    // Which side it is depends on the text.
    [InlineData("direction:rtl;border:3px solid red;border-inline-start-color:#36c", "border:3px solid red;border-right-color:#36c")]
    [InlineData("writing-mode:vertical-rl;border:3px solid red;border-inline-start-color:#36c", "border:3px solid red;border-top-color:#36c")]
    [InlineData("writing-mode:vertical-rl;border-block:3px solid #36c gold;border-inline:5px solid red", "border:solid red;border-width:5px 0")]
    [InlineData("writing-mode:vertical-rl;border-block:3px solid #36c;border-inline:5px solid red", "border:solid;border-width:5px 3px;border-color:red #36c")]
    public void The_Sides_Of_A_Flow_Have_It_Too(string flow, string sides)
    {
        AssertAlike(Page(sides), Page(flow));
        AssertAlike(Page(sides), Page("", $".a{{{flow}}}"));
    }

    /// <summary>Where it comes from: rules that win or lose, the parent, or the box itself.</summary>
    [Theory]
    [InlineData(".a{border:3px solid}", "", Green)]
    [InlineData(".a{border:3px solid red}div.a{border:3px solid}", "", Green)]
    [InlineData(".a{border:3px solid!important}", "border:3px solid red", Green)]
    [InlineData(".a{border:3px solid}div.a{border-color:#36c}", "", "#3366cc")]
    [InlineData("div.a{border-color:#36c}.a{border-block:3px solid;border-inline:3px solid}", "", "#3366cc")]
    [InlineData("div.a{border-top:3px solid #36c}.a{border-block:9px solid}.a.a.a{border-bottom:3px solid #36c;border-inline:3px solid #36c}", "", "#3366cc")]
    [InlineData("@media (min-width:1px){.a{border:3px solid}}", "", Green)]
    // The parent has a border colour, names the keyword, or says nothing. It is the colour of the box then.
    [InlineData("div{border:0 solid #36c}", "border:3px solid;border-color:inherit", "#3366cc")]
    [InlineData("div{border:0 solid #36c}", "border:3px solid;border-block-color:inherit;border-inline-color:inherit", "#3366cc")]
    [InlineData("div{border:0 solid currentColor}", "border:3px solid red;border-color:inherit", Green)]
    [InlineData("div{border:0 solid currentColor}", "border:3px solid red;border-block-color:inherit;border-inline-color:inherit", Green)]
    [InlineData("", "border:3px solid red;border-color:inherit", Green)]
    [InlineData("div{border:3px solid;border-width:0}", "border:inherit;border-width:3px", Green)]
    [InlineData("div{border:0 solid #36c}", "border:initial;border-style:solid;border-width:3px", Green)]
    [InlineData("div{border:0 solid #36c}", "border-top:unset;border-style:solid;border-width:3px;border-right:3px solid;border-bottom:3px solid;border-left:3px solid", Green)]
    // The colour of the text is that of the parent itself, or mixed with it.
    [InlineData("", "border:3px solid;color:inherit", "#cc3300")]
    [InlineData("", "border:3px solid;color:currentcolor", "#cc3300")]
    [InlineData("", "border:3px solid;color:color-mix(in srgb,currentColor 100%,white)", "#cc3300")]
    public void The_Cascade_Decides_Which(string rules, string style, string colour) =>
        AssertAlike(Page("border:3px solid " + colour), Page(style, rules));

    /// <summary>Each side has it from the same side.</summary>
    [Fact]
    public void Sides_Are_Inherited_One_By_One() => AssertAlike(
        Page("border:solid;border-width:2px 4px 6px 8px;border-color:#36c gold #c30 black"),
        "<div style=\"border:0 solid;border-color:#36c gold #c30 black\">" + Page("border:solid;border-width:2px 4px 6px 8px;border-color:inherit").Replace("<div style=\"padding", "<div style=\"border:0 solid;border-color:inherit;padding") + "</div>");

    /// <summary>An outline without a colour does not have that of another rule.</summary>
    [Theory]
    [InlineData(".a{outline:3px solid!important}.a{outline:2px solid red}", "")]
    [InlineData(".a{outline:2px solid red}", "outline:3px solid")]
    public void An_Outline_Has_It(string rules, string style) => AssertAlike(Page("outline:3px solid " + Green), Page(style, rules));

    [Theory]
    [InlineData("background:currentColor", "background:inherit", Green)]
    [InlineData("background:#36c", "background:inherit", "#3366cc")]
    [InlineData("--c:currentColor", "background:var(--c)", Green)]
    public void A_Child_That_Inherits_The_Keyword_Has_Its_Own_Colour(string parent, string child, string colour) => AssertShows(
        $"<div style=\"height:20px;color:#c30;{parent};width:0\"><div style=\"width:60px;height:20px;color:{Green};{child}\"></div></div>",
        $"0 0 60 20 {colour}");

    [Theory]
    [InlineData("border:9px solid", "", "0 0 38 18 #cc3300, 9 9 20 0 #fff")]
    [InlineData("border-style:solid;border-width:9px", "", "0 0 38 18 #cc3300, 9 9 20 0 #fff")]
    [InlineData("background:currentColor", "", "0 0 20 9 #cc3300")]
    [InlineData("border:9px solid", "color:#00aa77", "0 0 38 18 #00aa77, 9 9 20 0 #fff")]
    [InlineData("border:9px solid;border-color:inherit", "color:#00aa77", "0 0 38 18 #3366cc, 9 9 20 0 #fff")]
    [InlineData("border:9px solid red;border-block:9px solid;border-inline-color:currentColor", "", "0 0 38 18 #cc3300, 9 9 20 0 #fff")]
    [InlineData("border:9px solid red;border-block-color:#36c;border-inline-color:inherit", "", "0 0 38 18 #3366cc, 9 9 20 0 #fff")]
    public void Generated_Content_Has_It_From_Its_Element(string style, string more, string boxes)
    {
        string height = style.StartsWith("background", StringComparison.Ordinal) ? "9px" : "0";
        AssertShows(
            $"<style>p{{margin:0;color:#c30;border:0 solid #36c}}p::before{{content:\"\";display:block;width:20px;height:{height};{style};{more}}}</style><p></p>",
            boxes);
    }

    /// <summary>The arrow of a menu: borders that nobody sees, and one that has the colour of the text.</summary>
    [Fact]
    public void An_Arrow_Has_It()
    {
        static string Arrow(string colour) => "<style>p{color:#c30}p::after{content:\"\";display:inline-block;border-right:9px solid transparent;"
            + $"border-left:9px solid transparent;border-top:9px solid{colour}}}</style><p>menu </p>";

        AssertAlike(Arrow(" #cc3300"), Arrow(""));
        AssertAlike(Arrow(" #cc3300"), Arrow(" currentColor"));
    }

    /// <summary>Of a shaded border without a colour one would see nothing on black. Browsers shade a light grey instead.</summary>
    [Theory]
    [InlineData("groove", 6)]
    [InlineData("ridge", 4)]
    [InlineData("inset", 2)]
    [InlineData("outset", 1)]
    public void A_Shaded_Border_Is_Grey(string shades, int width)
    {
        AssertAlike(Page($"border:{width}px {shades} #eee"), Page($"border:{width}px {shades}"));
        AssertAlike(Page($"border:{width}px {shades} #eee"), Page($"border:{width}px {shades} currentColor"));
        AssertAlike(Page($"border:{width}px solid #00aa77;border-top:{width}px {shades} #eee"), Page($"border:{width}px solid;border-top-style:{shades}"));
    }

    /// <summary>Elements that have a border by themselves.</summary>
    [Theory]
    [InlineData("<hr>", "<hr style=\"border:1px inset #eee\">")]
    [InlineData("<hr style=\"border-style:solid\">", "<hr style=\"border:1px solid #808080\">")]
    [InlineData("<hr style=\"border:0;border-top:4px solid\">", "<hr style=\"border:0;border-top:4px solid #808080\">")]
    [InlineData("<hr style=\"border:0;border-top:4px solid;color:#0a7\">", "<hr style=\"border:0;border-top:4px solid #00aa77\">")]
    [InlineData("<style>hr{border:2px solid #0a7}</style><hr>", "<hr style=\"border-color:#00aa77;border-style:solid;border-width:2px\">")]
    [InlineData("<iframe></iframe>", "<iframe style=\"border:2px inset #eee\"></iframe>")]
    [InlineData("<iframe style=\"border-style:solid;color:#0a7\"></iframe>", "<iframe style=\"border:2px solid #00aa77\"></iframe>")]
    [InlineData("<div style=\"color:#0a7\"><img border=\"3\" width=\"40\" height=\"20\"></div>", "<img style=\"border:3px solid #00aa77\" width=\"40\" height=\"20\">")]
    [InlineData("<table border=\"3\" style=\"color:#0a7\"><tr><td>&nbsp;</table>", "<table border=\"3\"><tr><td>&nbsp;</table>")]
    [InlineData("<fieldset style=\"color:#0a7;border:3px solid;height:20px\"></fieldset>", "<fieldset style=\"border:3px solid #00aa77;height:20px\"></fieldset>")]
    [InlineData("<input style=\"border:3px solid red;border-color:revert\">", "<input style=\"border:3px solid #767676\">")]
    // An attribute gives the table its colour, and the cells take it from there.
    [InlineData(
        "<table bordercolor=\"#36c\" style=\"color:#0a7\"><tbody style=\"border-color:inherit\"><tr style=\"border-color:inherit\"><td style=\"border:3px solid red;border-color:inherit\">&nbsp;</table>",
        "<table><tr><td style=\"border:3px solid #36c\">&nbsp;</table>")]
    [InlineData(
        "<table bordercolor=\"#36c\"><tbody style=\"border:inherit\"><tr style=\"border:inherit\"><td style=\"border:3px solid red;border-inline-color:inherit\">&nbsp;</table>",
        "<table><tr><td style=\"border:3px solid;border-color:red #36c\">&nbsp;</table>")]
    public void Elements_With_Borders_Of_Their_Own(string element, string writtenOut) => AssertAlike(writtenOut, element);

    /// <summary>Of two cells the one whose border wins has its own colour there, and not that of the other one.</summary>
    [Fact]
    public void A_Collapsed_Border_Has_The_Colour_Of_Its_Cell()
    {
        const string Table = "<table style=\"border-collapse:collapse;color:#0a7\"><tr><td style=\"border:2px solid BLUE;padding:9px\"><td style=\"border:6px solid RED;color:#c30;padding:9px\"></table>";

        AssertAlike(Table.Replace("BLUE", Green).Replace("RED", "#cc3300"), Table.Replace("BLUE", "").Replace("RED", "currentColor"));
    }

    [Theory]
    [InlineData("text-shadow:30px 9px currentColor", "text-shadow:30px 9px #00aa77")]
    [InlineData("text-shadow:30px 9px", "text-shadow:30px 9px #00aa77")]
    [InlineData("text-shadow:currentColor 30px 9px", "text-shadow:30px 9px #00aa77")]
    [InlineData("text-shadow:30px 9px #36c", "text-shadow:#3366cc 30px 9px")]
    // The letters are filled with another colour. What is around them is not.
    [InlineData("-webkit-text-fill-color:#36c;border:3px solid", "color:#3366cc;border:3px solid #00aa77")]
    [InlineData("-webkit-text-fill-color:currentColor;background:linear-gradient(currentColor,white)", "background:linear-gradient(#00aa77,white)")]
    [InlineData("-webkit-text-fill-color:color-mix(in srgb,currentColor 50%,white)", "color:color-mix(in srgb,#00aa77 50%,white)")]
    public void Text_Has_It_In_Its_Shadow_And_Its_Letters(string style, string writtenOut)
    {
        static string Text(string style) => $"<div style=\"color:#c30\"><p style=\"margin:0;font:40px/50px sans-serif;color:#0a7;{style}\">Abc</p></div>";

        AssertAlike(Text(writtenOut), Text(style));
    }

    /// <summary>A name is only the keyword if it is one by itself.</summary>
    [Theory]
    [InlineData("currentColor", "red")]
    [InlineData("linear-gradient(currentcolor,CURRENTCOLOR 9px)", "linear-gradient(red,red 9px)")]
    [InlineData("color-mix(in srgb, currentColor, blue)", "color-mix(in srgb, red, blue)")]
    [InlineData("url(currentColor.png), currentColor", "url(currentColor.png), red")]
    [InlineData("url(\"data:image/svg+xml,<g fill='currentColor'/>)\") currentColor", "url(\"data:image/svg+xml,<g fill='currentColor'/>)\") red")]
    [InlineData("'currentColor' \"currentColor\" currentColor", "'currentColor' \"currentColor\" red")]
    [InlineData("my-currentcolor currentcolor-2 currentcolors", "my-currentcolor currentcolor-2 currentcolors")]
    public void Only_The_Keyword_Is_Replaced(string value, string expected) => Assert.Equal(expected, CurrentColor.Resolve(value, "red"));

    /// <summary>The window shows what an image shows.</summary>
    [Fact]
    public void The_Window_Has_The_Same_Colours() => WindowPaint.AssertLikeAnImage(
        "<div style=\"padding:20px;color:#c30\"><div style=\"width:60px;height:30px;color:#0a7;border:5px solid;border-left:9px solid currentColor;"
        + "background:linear-gradient(90deg,currentColor 30px,white 0);outline:2px solid;outline-offset:4px\"></div></div>");
}
