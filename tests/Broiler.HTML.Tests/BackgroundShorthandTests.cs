using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.Parse;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// The shorthand <c>background</c> and the properties that it stands for (CSS Backgrounds 3 §3.10): however it is written, what is not
/// valid, what wins, and what comes from a variable.
/// </summary>
/// <remarks>
/// The style engine splits it at its blanks and takes what it does not know for a colour. <c>url(photo.jpg) center/cover</c>, which
/// most pages have, showed the picture in its own size, or nothing. An unknown colour was black.
/// </remarks>
public sealed class BackgroundShorthandTests
{
    /// <summary>A picture of 20 by 10 pixels, each in a colour of its own.</summary>
    private static readonly string Picture = $"url({TestContent.Picture()})";

    private static string Page(string style, string rules = "") =>
        $"<style>{rules.Replace("PICTURE", Picture)}</style><div class=\"a\" id=\"x\" style=\"width:90px;height:50px;{style.Replace("PICTURE", Picture)}\"></div>";

    /// <summary>A value, and the same in properties of their own.</summary>
    [Theory]
    [InlineData("PICTURE center/cover", "background-image:PICTURE;background-position:50% 50%;background-size:cover")]
    [InlineData("PICTURE center / cover", "background-image:PICTURE;background-position:50% 50%;background-size:cover")]
    [InlineData("PICTURE center/ cover", "background-image:PICTURE;background-position:50% 50%;background-size:cover")]
    [InlineData("PICTURE center /cover", "background-image:PICTURE;background-position:50% 50%;background-size:cover")]
    [InlineData("PICTURE center\n/\tcover", "background-image:PICTURE;background-position:50% 50%;background-size:cover")]
    [InlineData("PICTURE center/**/ / /**/cover", "background-image:PICTURE;background-position:50% 50%;background-size:cover")]
    [InlineData("PICTURE CENTER/COVER NO-REPEAT", "background-image:PICTURE;background-position:50% 50%;background-size:cover;background-repeat:no-repeat")]
    [InlineData("no-repeat center/contain PICTURE #336", "background-image:PICTURE;background-position:50% 50%;background-size:contain;background-repeat:no-repeat;background-color:#336")]
    [InlineData("#336 PICTURE no-repeat 50% 0/30px", "background-image:PICTURE;background-position:50% 0;background-size:30px;background-repeat:no-repeat;background-color:#336")]
    [InlineData("PICTURE 0 0/100% 100%", "background-image:PICTURE;background-size:100% 100%")]
    [InlineData("PICTURE 0/auto 30px", "background-image:PICTURE;background-position:0 50%;background-size:auto 30px")]
    [InlineData("PICTURE no-repeat", "background-image:PICTURE;background-repeat:no-repeat")]
    [InlineData("PICTURE", "background-image:PICTURE")]
    [InlineData("rgb(51 102 204 / 50%)", "background-color:rgba(51,102,204,.5)")]
    [InlineData("rgba(51,102,204,.5) PICTURE no-repeat center/30px", "background-image:PICTURE;background-position:50% 50%;background-size:30px;background-repeat:no-repeat;background-color:rgba(51,102,204,.5)")]
    // Functions for lengths, and those with a slash of their own.
    [InlineData("PICTURE no-repeat calc(100% - 10px) center/calc(10px + 20px)", "background-image:PICTURE;background-position:calc(100% - 10px) 50%;background-size:30px;background-repeat:no-repeat")]
    [InlineData("PICTURE no-repeat min(9px,50%) max(1px,10%)", "background-image:PICTURE;background-position:9px 4px;background-repeat:no-repeat")]
    // Positions of one to four words.
    [InlineData("PICTURE no-repeat top", "background-image:PICTURE;background-position:50% 0;background-repeat:no-repeat")]
    [InlineData("PICTURE no-repeat 7px", "background-image:PICTURE;background-position:7px 50%;background-repeat:no-repeat")]
    [InlineData("PICTURE no-repeat top right", "background-image:PICTURE;background-position:100% 0;background-repeat:no-repeat")]
    [InlineData("PICTURE no-repeat right 7px bottom 3px/30px 20px", "background-image:PICTURE;background-position:53px 27px;background-size:30px 20px;background-repeat:no-repeat")]
    [InlineData("PICTURE no-repeat bottom 3px left 7px", "background-image:PICTURE;background-position:7px 37px;background-repeat:no-repeat")]
    [InlineData("PICTURE no-repeat center right 7px", "background-image:PICTURE;background-position:63px 50%;background-repeat:no-repeat")]
    // Two words for the repetition.
    [InlineData("PICTURE repeat no-repeat 0 9px", "background-image:PICTURE;background-position:0 9px;background-repeat:repeat-x")]
    [InlineData("PICTURE 9px 0 no-repeat repeat", "background-image:PICTURE;background-position:9px 0;background-repeat:repeat-y")]
    // One box or two.
    [InlineData("PICTURE center/cover content-box;padding:5px", "padding:5px;background-image:PICTURE;background-position:50% 50%;background-size:cover;background-origin:content-box;background-clip:content-box")]
    [InlineData("PICTURE no-repeat border-box padding-box;border:5px solid transparent", "border:5px solid transparent;background-image:PICTURE;background-repeat:no-repeat;background-origin:border-box;background-clip:padding-box")]
    // Several images, and a colour below them.
    [InlineData("linear-gradient(rgba(0,0,0,.5),rgba(0,0,0,.2)),PICTURE center/cover", "background-image:linear-gradient(rgba(0,0,0,.5),rgba(0,0,0,.2)),PICTURE;background-position:0 0,50% 50%;background-size:auto,cover")]
    [InlineData("PICTURE no-repeat left/30px,PICTURE right/30px no-repeat,#ddd", "background-image:PICTURE,PICTURE;background-position:0 50%,100% 50%;background-size:30px;background-repeat:no-repeat;background-color:#ddd")]
    [InlineData("image-set(PICTURE 1x,url(none.png) 2x) center/cover", "background-image:PICTURE;background-position:50% 50%;background-size:cover")]
    public void It_Is_Like_Its_Properties(string value, string properties)
    {
        // As an attribute, in a rule, and in a window.
        AssertAlike(Page(properties), Page("background:" + value));
        AssertAlike(Page(properties), Page("", $".a{{background:{value}}}"));
        using var expected = new WindowPaint(Page(properties));
        using var actual = new WindowPaint(Page("background:" + value));
        using var one = expected.Paint();
        using var other = actual.Paint();
        for (int y = 0; y < WindowPaint.Height; y++)
        {
            for (int x = 0; x < WindowPaint.Width; x++)
                Assert.Equal(one.GetPixel(x, y), other.GetPixel(x, y));
        }
    }

    /// <summary>The letters of a text can be a box for it as well.</summary>
    [Fact]
    public void It_Can_Be_Clipped_To_Text()
    {
        static string Text(string style) => Page("font:bold 40px sans-serif;-webkit-text-fill-color:transparent;" + style).Replace("></div>", ">Word</div>");

        AssertAlike(Text("background-image:PICTURE;background-size:cover;background-clip:text"), Text("background:PICTURE 0 0/cover text"));
    }

    /// <summary>Where one of several images is none, no picture with that name is loaded.</summary>
    [Theory]
    [InlineData("background:PICTURE no-repeat,#ddd")]
    [InlineData("background-image:PICTURE,none;background-repeat:no-repeat;background-color:#ddd")]
    [InlineData("background-image:None,PICTURE;background-repeat:no-repeat;background-color:#ddd")]
    [InlineData("background-image:PICTURE;background-image:NONE;background-color:#ddd")]
    public void None_Is_Not_A_Picture(string style)
    {
        using var container = TestContent.Container();

        // It reports each picture that it cannot load.
        Assert.Empty(TestContent.Render(container, "<!DOCTYPE html>" + Page(style), "https://example.test/"));
        AssertAlike(Page(style.Contains("NONE") ? "background-color:#ddd" : "background:#ddd PICTURE no-repeat"), Page(style));
    }

    /// <summary>If all of them are none, there is but a colour, clipped by the last one.</summary>
    [Theory]
    [InlineData("background:none,none", "background:none")]
    [InlineData("background:none,none #ddd", "background:#ddd")]
    [InlineData("background-image:none,none;background-color:#ddd", "background:#ddd")]
    [InlineData("padding:9px;background:none border-box,content-box #ddd", "padding:9px;background:content-box #ddd")]
    public void Many_Times_None_Is_None(string style, string plain)
    {
        AssertSameIfEmpty(Page(plain), Page(style));
        AssertSameIfEmpty("<style>html{background:none}body{background:#36c}</style>", $"<style>html{{{style.Replace(" #ddd", "").Replace("background-color:#ddd", "")}}}body{{background:#36c}}</style>");
    }

    /// <summary>What is not valid leaves the one before it as it is. It is not painted black.</summary>
    [Theory]
    [InlineData("background:nonsense")]
    [InlineData("background:FFF")]
    [InlineData("background:red blue")]
    [InlineData("background:")]
    [InlineData("background:PICTURE PICTURE")]
    [InlineData("background:PICTURE center/cover nonsense")]
    [InlineData("background:PICTURE cover")]
    [InlineData("background:PICTURE center/")]
    [InlineData("background:PICTURE/cover")]
    [InlineData("background:PICTURE center/cover/cover")]
    [InlineData("background:PICTURE center/-5px")]
    [InlineData("background:PICTURE left left")]
    [InlineData("background:PICTURE top 5px")]
    [InlineData("background:PICTURE 1px 2px 3px")]
    [InlineData("background:PICTURE center 5px left 5px")]
    [InlineData("background:PICTURE 5")]
    [InlineData("background:PICTURE no-repeat fixed no-repeat")]
    [InlineData("background:PICTURE left no-repeat top")]
    [InlineData("background:PICTURE left top center")]
    [InlineData("background:PICTURE left 5px 6px")]
    [InlineData("background:PICTURE center/cover contain")]
    [InlineData("background:-webkit-linear-gradient(to right,red,lime)")]
    [InlineData("background:-webkit-linear-gradient(left right,red,lime)")]
    [InlineData("background:-webkit-linear-gradient(center,red,lime)")]
    [InlineData("background:-webkit-linear-gradient(90,red,lime)")]
    [InlineData("background:-webkit-linear-gradient()")]
    [InlineData("background:-moz-linear-gradient(left,red,lime)")]
    [InlineData("background:PICTURE text border-area")]
    [InlineData("background:PICTURE repeat-x repeat-y")]
    [InlineData("background:PICTURE border-box border-box border-box")]
    [InlineData("background:red,PICTURE")]
    [InlineData("background:PICTURE,")]
    [InlineData("background:rgb(1,2)")]
    [InlineData("background:-moz-linear-gradient(top,red,blue)")]
    [InlineData("background-color:none")]
    [InlineData("background-color:FFF")]
    [InlineData("background-color:PICTURE")]
    [InlineData("background-color:#12")]
    [InlineData("background-image:photo.png")]
    [InlineData("background-image:-o-linear-gradient(red,blue)")]
    [InlineData("background-image:PICTURE,red")]
    [InlineData("background-position:left left")]
    [InlineData("background-position:1px 2px 3px")]
    [InlineData("background-position-x:nonsense")]
    [InlineData("background-position-x:top")]
    [InlineData("background-position-x:left 5px right")]
    [InlineData("background-position-y:5px bottom")]
    [InlineData("background-size:cover\\9")]
    [InlineData("background-size:1px 2px 3px")]
    [InlineData("background-size:-5px")]
    [InlineData("background-repeat:nonsense")]
    [InlineData("background-repeat:repeat-x repeat-x")]
    [InlineData("background-repeat:round space round")]
    [InlineData("background-origin:text")]
    [InlineData("background-clip:content")]
    [InlineData("background-clip:content-box content-box")]
    [InlineData("background-color:red,blue")]
    [InlineData("background-color:#c33\\9")]
    // It is valid, but cannot be painted.
    [InlineData("background-color:rgb(calc(1 + 2) 3 4)")]
    public void What_Is_Not_Valid_Is_Left_Out(string declaration)
    {
        const string Before = "border:3px solid transparent;background:linear-gradient(90deg,#36c 50%,transparent 0) 30px 0/50px 20px no-repeat #fc0";

        AssertAlike(Page(Before), Page(Before + ";" + declaration));
        AssertAlike(Page(Before), Page("", $".a{{{Before}}}.a{{{declaration}}}"));
    }

    /// <summary>What can be written in more than one way stays valid.</summary>
    [Theory]
    [InlineData("background-color:RED", "background:#f00")]
    [InlineData("background-color:Transparent", "background:none")]
    [InlineData("background-color:LightSalmon", "background:#ffa07a")]
    [InlineData("background-color:canvastext", "background:#000")]
    [InlineData("background-color:#F008", "background:rgba(255,0,0,.5333)")]
    [InlineData("background-color:rgb(from red r g b)", "background:#f00")]
    [InlineData("background-color:color-mix(in srgb,red 100%,blue)", "background:#f00")]
    [InlineData("background-color:color-mix(in srgb,rgb(255 0 0),hsl(0deg 100% 50%))", "background:#f00")]
    [InlineData("background-color:color-mix(in srgb,currentColor,currentColor);color:red", "background:#f00")]
    [InlineData("background-color:var(--c)", "background:#f00")]
    [InlineData("background-color:rgb(var(--n),0,0)", "background:#f00")]
    [InlineData("background-color:initial", "background:none")]
    [InlineData("background-image:NONE", "background:#36c")]
    [InlineData("background-image:var(--p)", "background:#36c PICTURE")]
    [InlineData("background-image:PICTURE;background-size:COVER", "background:#36c PICTURE 0 0/cover")]
    [InlineData("background-image:PICTURE,PICTURE;background-repeat:no-repeat;background-position-x:0,Right 5px", "background:PICTURE no-repeat,PICTURE no-repeat 65px 0 #36c")]
    [InlineData("background-image:PICTURE;background-repeat:var(--r);background-size:var(--s)", "background:#36c PICTURE 0 0/30px 20px no-repeat")]
    [InlineData("background-image:PICTURE;background-position-y:var(--s)", "background:#36c PICTURE")]
    public void What_Is_Valid_Counts(string declaration, string plain) =>
        AssertSameIfEmpty(Page(plain), Page($"--c:red;--n:255;--p:{Picture};--r:no-repeat;--s:30px 20px;background-color:#36c;{declaration}"));

    /// <summary>With a variable, it turns out too late that a value is not valid. The property has none then, and it is not black.</summary>
    [Theory]
    [InlineData("background-color:var(--none)", "background:PICTURE no-repeat")]
    [InlineData("background-color:var(--word)", "background:PICTURE no-repeat")]
    [InlineData("background-color:rgba(var(--none),.5)", "background:PICTURE no-repeat")]
    [InlineData("background-color:var(--none,nonsense)", "background:PICTURE no-repeat")]
    [InlineData("background-image:var(--word)", "background:#36c")]
    [InlineData("background-image:linear-gradient(var(--none),red)", "background:#36c")]
    [InlineData("background-image:PICTURE,var(--none)", "background:#36c")]
    [InlineData("background-repeat:var(--word)", "background:#36c PICTURE")]
    [InlineData("background-repeat:no-repeat var(--none)", "background:#36c PICTURE")]
    [InlineData("background-size:60px;background-size:var(--word)", "background:#36c PICTURE no-repeat")]
    [InlineData("background-position:9px;background-position:var(--word)", "background:#36c PICTURE no-repeat")]
    [InlineData("background-position-x:9px;background-position-x:var(--none)", "background:#36c PICTURE no-repeat")]
    // It is not a variable there.
    [InlineData("background-image:url(\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='9' height='9'%3E%3Crect width='9' height='9' fill='red' class='var(--none)'/%3E%3C/svg%3E\")", "background:#36c linear-gradient(red,red) 0 0/9px 9px no-repeat")]
    public void A_Variable_May_Be_Of_No_Use(string declaration, string plain) =>
        AssertSameIfEmpty(Page(plain), Page("", $":root{{--word:nonsense}}.a{{background:#36c PICTURE no-repeat}}div.a{{{declaration}}}"));

    [Theory]
    [InlineData("background-color:#36c;color:red", "-broiler-background-color:#36c;color:red")]
    [InlineData("background-image:url(a.png), linear-gradient(red, blue);background-size:cover", "-broiler-background-image:url(a.png), linear-gradient(red, blue);-broiler-background-size:cover")]
    [InlineData("background-position-x:right 5px;background-position-y:50%", "-broiler-background-position-x:right 5px;-broiler-background-position-y:50%")]
    [InlineData("-webkit-background-clip:text;-webkit-background-size:cover", "-broiler-background-clip:text;-broiler-background-size:cover")]
    [InlineData("background-blend-mode:multiply", "background-blend-mode:multiply")]
    public void The_Renderer_Keeps_Background_Longhand_Values(string style, string rewritten) =>
        Assert.Equal(rewritten, DeclarationRewriter.Rewrite(style));

    /// <summary>The shorthand takes the place of all of its properties, and later ones or stronger ones that of its parts.</summary>
    [Theory]
    [InlineData(".a{background-size:cover;background-position:5px 5px;background:PICTURE}", "", "background:PICTURE")]
    [InlineData(".a{background:PICTURE;background-size:cover}", "", "background:PICTURE 0 0/cover")]
    [InlineData(".a{background-size:cover}", "background:PICTURE", "background:PICTURE")]
    [InlineData(".a{background-size:cover!important}", "background:PICTURE", "background:PICTURE 0 0/cover")]
    [InlineData(".a{background:PICTURE center/cover!important}", "background-color:red;background-size:9px;background-position:9px", "background:PICTURE center/cover")]
    [InlineData("#x{background-position:right bottom}.a{background:#ddd PICTURE center/30px no-repeat}", "", "background:#ddd PICTURE right bottom/30px no-repeat")]
    [InlineData(".a{background:#ddd center/cover no-repeat}", "background-image:PICTURE", "background:#ddd PICTURE center/cover no-repeat")]
    [InlineData(".a{background:PICTURE}", "background:#36c", "background-color:#36c")]
    [InlineData(".a{background:PICTURE #36c}", "background:none", "background:transparent")]
    [InlineData(".a{background:PICTURE #36c}", "background:0 0", "background:transparent")]
    [InlineData(".a{background:PICTURE #36c}", "background:unset", "background:transparent")]
    [InlineData("@media (min-width:1px){.a{background:PICTURE center/cover}}", "", "background:PICTURE center/cover")]
    public void The_Cascade_Decides_Which(string rules, string style, string plain) => AssertSameIfEmpty(Page(plain), Page(style, rules));

    /// <summary>Three properties are also known by the names from before they were a standard (Compatibility Standard, Legacy name aliases).</summary>
    [Theory]
    [InlineData("background:PICTURE;-webkit-background-size:30px 20px", "background:PICTURE 0 0/30px 20px")]
    [InlineData("background:PICTURE no-repeat;-webkit-background-origin:content-box", "background:PICTURE no-repeat content-box border-box")]
    [InlineData("background:#36c;-webkit-background-clip:content-box", "background:#36c content-box")]
    [InlineData("background:#36c;-webkit-background-clip:nonsense", "background:#36c")]
    [InlineData("--b:content-box;background:#36c;-webkit-background-clip:var(--b)", "background:#36c content-box")]
    // Both names are for one property, of which the last value counts, or the important one.
    [InlineData("-webkit-background-clip:content-box;background:#36c", "background:#36c")]
    [InlineData("background:#36c;background-clip:border-box;-webkit-background-clip:content-box", "background:#36c content-box")]
    [InlineData("background:#36c;-webkit-background-clip:content-box;background-clip:border-box", "background:#36c")]
    [InlineData("background:#36c;-webkit-background-clip:content-box!important;background-clip:border-box", "background:#36c content-box")]
    public void Some_Properties_Have_An_Old_Name(string style, string plain)
    {
        AssertAlike(Page("padding:9px;" + plain), Page("padding:9px;" + style));
        AssertAlike(Page("padding:9px;" + plain), Page("padding:9px", $".a{{{style}}}"));
    }

    /// <summary>
    /// A linear gradient from before the standard names the side that it comes from, and its angles begin at the right and go the other way round
    /// (Compatibility Standard, CSS Gradient Functions).
    /// </summary>
    [Theory]
    [InlineData("-webkit-linear-gradient(#36c,#fc0)", "linear-gradient(#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(rgba(51,102,204,.5) 20%,#fc0)", "linear-gradient(rgba(51,102,204,.5) 20%,#fc0)")]
    [InlineData("-webkit-linear-gradient(transparent,#fc0)", "linear-gradient(transparent,#fc0)")]
    [InlineData("-webkit-linear-gradient(top,#36c,#fc0)", "linear-gradient(to bottom,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(bottom,#36c,#fc0)", "linear-gradient(to top,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(left,#36c 10%,#fc0 80%)", "linear-gradient(to right,#36c 10%,#fc0 80%)")]
    [InlineData("-WEBKIT-Linear-Gradient( Right , #36c , #fc0 )", "linear-gradient(to left,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(0deg,#36c,#fc0)", "linear-gradient(90deg,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(0,#36c,#fc0)", "linear-gradient(90deg,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(90deg,#36c,#fc0)", "linear-gradient(0deg,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(-45deg,#36c,#fc0)", "linear-gradient(135deg,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(.5turn,#36c,#fc0)", "linear-gradient(270deg,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(top left,#36c,#fc0)", "linear-gradient(135deg,#36c,#fc0)")]
    [InlineData("-webkit-linear-gradient(left,#36c,#fc0) 9px 9px/30px 20px no-repeat #ddd", "linear-gradient(90deg,#36c,#fc0) 9px 9px/30px 20px no-repeat #ddd")]
    [InlineData("-webkit-linear-gradient(left,rgba(0,0,0,.5),transparent),PICTURE", "linear-gradient(90deg,rgba(0,0,0,.5),transparent),PICTURE")]
    [InlineData("-webkit-linear-gradient(var(--from),#36c,#fc0)", "linear-gradient(90deg,#36c,#fc0)")]
    public void A_Gradient_Can_Be_In_An_Old_Notation(string old, string standard)
    {
        AssertAlike(Page("background:" + standard), Page("--from:left;background:#c33;background:" + old));
        if (!old.Contains('/'))
            AssertAlike(Page("background-image:" + standard), Page("--from:left", $".a{{background-image:{old}}}"));
    }

    /// <summary>A position has two directions, each with a property of its own.</summary>
    [Theory]
    [InlineData("background-position-x:right", "100% 0")]
    [InlineData("background-position-x:20px;background-position-y:100%", "20px 100%")]
    [InlineData("background-position:center;background-position-y:0", "50% 0")]
    [InlineData("background-position-y:0;background-position:center", "50% 50%")]
    [InlineData("background-position-y:7px!important;background-position:center", "50% 7px")]
    [InlineData("background-position-x:right 7px", "63px 0")]
    [InlineData("background-position-x:right 7px;background-position-y:50%", "63px 50%")]
    [InlineData("background-position-x:25%;background-position-y:bottom 7px", "25% 33px")]
    [InlineData("background-position-x:center;background-position-y:bottom 7px", "50% 33px")]
    [InlineData("background-position-x:calc(100% - 7px)", "63px 0")]
    [InlineData("--p:right 7px bottom 3px;background-position:var(--p)", "63px 37px")]
    [InlineData("--p:7px;background-position:center var(--p)", "50% 7px")]
    // In a page without a doctype, a length needs no unit. That may be so in any.
    [InlineData("background-position:7 3", "7px 3px")]
    public void Its_Directions_Can_Be_Set_One_By_One(string style, string position)
    {
        string expected = Page($"background:PICTURE no-repeat {position}");

        AssertAlike(expected, Page("background-image:PICTURE;background-repeat:no-repeat;" + style));
        AssertAlike(expected, Page("", $".a{{background:PICTURE no-repeat;{style}}}"));
    }

    /// <summary>Each direction is a list, and starts over if it is shorter than the other one.</summary>
    [Theory]
    [InlineData("background-position-x:0,50%,100%;background-position-y:9px", "0 9px,50% 9px,100% 9px")]
    [InlineData("background-position-x:0,50%,100%;background-position-y:0,30px", "0 0,50% 30px,100% 0")]
    [InlineData("background-position-x:0,50%;background-position-y:0,20px,100%", "0 0,50% 20px,0 100%")]
    [InlineData("background-position-x:right;background-position-y:0,20px,bottom 0", "100% 0,100% 20px,100% 100%")]
    public void Its_Directions_Are_Lists(string style, string positions)
    {
        const string Three = "background-image:PICTURE,PICTURE,PICTURE;background-repeat:no-repeat;";

        AssertAlike(Page(Three + "background-position:" + positions), Page(Three + style));
    }

    /// <summary>A variable stands for a part of it, for several, or for all.</summary>
    [Theory]
    [InlineData("--b:PICTURE center/cover", "var(--b)", "PICTURE center/cover")]
    [InlineData("--b:PICTURE", "var(--b) center/cover no-repeat", "PICTURE center/cover no-repeat")]
    [InlineData("--b:cover", "PICTURE center/var(--b)", "PICTURE center/cover")]
    [InlineData("--b:center/cover", "PICTURE var(--b) no-repeat", "PICTURE center/cover no-repeat")]
    [InlineData("--b:#ddd", "var(--b) PICTURE no-repeat", "#ddd PICTURE no-repeat")]
    [InlineData("--b:#36c", "var(--b)", "#36c")]
    [InlineData("--b:51,102,204", "rgba(var(--b),.5) PICTURE center/30px no-repeat", "rgba(51,102,204,.5) PICTURE center/30px no-repeat")]
    [InlineData("--b:PICTURE,PICTURE", "var(--b) 0 9px", "PICTURE,PICTURE 0 9px")]
    [InlineData("--b:var(--c);--c:PICTURE", "var(--b) center/cover", "PICTURE center/cover")]
    [InlineData("", "var(--none,PICTURE center/cover)", "PICTURE center/cover")]
    // It turns out too late that these are not valid. There is no background then.
    [InlineData("--b:nonsense", "PICTURE var(--b)", "none")]
    [InlineData("", "PICTURE var(--none)", "none")]
    [InlineData("", "PICTURE rgb(var(--none),0,0)", "none")]
    public void A_Variable_Is_Any_Part_Of_It(string variable, string value, string plain)
    {
        AssertSameIfEmpty(Page("background:" + plain), Page($"{variable};background:#c33;background:{value}"));
        AssertSameIfEmpty(Page("background:" + plain), Page("", $":root{{{variable}}}.a{{background:#c33}}div.a{{background:{value}}}"));
    }

    /// <summary>What wins against a shorthand with a variable is known before the variable is.</summary>
    [Fact]
    public void A_Variable_Does_Not_Change_The_Order()
    {
        AssertAlike(Page("background:#ddd PICTURE 9px 9px/30px no-repeat"), Page("--b:PICTURE center/cover #c33", ".a{background:var(--b);background-size:30px;background-position:9px 9px;background-repeat:no-repeat;background-color:#ddd}"));
        AssertAlike(Page("background:#c33 PICTURE center/cover"), Page("--b:PICTURE center/cover #c33", ".a{background-size:30px;background-color:#ddd;background:var(--b)}"));
    }

    /// <summary>A child has the background of its parent if it asks for it, and so does generated content.</summary>
    [Theory]
    [InlineData("background:PICTURE right 7px bottom 3px/30px no-repeat")]
    [InlineData("--b:PICTURE right 7px bottom 3px/30px no-repeat;background:var(--b)")]
    [InlineData("background:PICTURE center/cover")]
    public void It_Can_Be_Inherited(string parent)
    {
        string expected = Page(parent), hidden = "position:absolute;left:0;top:0;width:90px;height:50px;background:inherit";

        AssertAlike(expected, Page(parent).Replace("></div>", "><div style=\"width:90px;height:50px;background:inherit\"></div></div>"));
        AssertAlike(expected, Page(parent + ";position:relative", $".a::before{{content:\"\";{hidden}}}"));
        AssertAlike(expected, Page(parent).Replace("></div>", "><div style=\"width:90px;height:50px;background-image:PICTURE;background-size:inherit;background-repeat:inherit;background-position:inherit\"></div></div>".Replace("PICTURE", Picture)));
    }

    /// <summary>The colour of selected text comes from a shorthand as well, whatever is in it.</summary>
    [Theory]
    [InlineData("#36c")]
    [InlineData("var(--c)")]
    [InlineData("none 0 0/cover #36c")]
    public void Selected_Text_Has_It(string value)
    {
        using var container = TestContent.Container();
        TestContent.Render(container, $"<style>:root{{--c:#36c}}::selection{{background:{value}}}</style><p>one</p>", "https://example.test/");

        Assert.Equal(new BColor(51, 102, 204), container.HtmlContainerInt.SelectionBackColor);
    }

    /// <summary>One box is for the place of the image and for its clip, except for those that it can only be clipped to.</summary>
    [Theory]
    [InlineData("content-box", "content-box", "content-box")]
    [InlineData("border-box content-box", "border-box", "content-box")]
    [InlineData("text", "padding-box", "text")]
    [InlineData("text border-box", "border-box", "text")]
    [InlineData("content-box text", "content-box", "text")]
    [InlineData("border-area", "border-box", "border-area")]
    public void Its_Boxes_Are_A_Place_And_A_Clip(string boxes, string origin, string clip)
    {
        var parts = BackgroundSyntax.Read("background", "url(a.png) " + boxes)!;

        Assert.Equal((origin, clip), (parts["background-origin"], parts["background-clip"]));
    }

    /// <summary>An image cannot be placed in the letters of a text.</summary>
    [Theory]
    [InlineData("content-box", true)]
    [InlineData("text", false)]
    [InlineData("border-area", false)]
    public void Not_Every_Box_Is_A_Place(string box, bool isPlace)
    {
        Assert.Equal(isPlace, BackgroundSyntax.Read("background-origin", box) is not null);
        Assert.NotNull(BackgroundSyntax.Read("background-clip", box));
    }

    /// <summary>What an address contains does not matter.</summary>
    [Theory]
    [InlineData("url(a.png)")]
    [InlineData("url(\"a (1),b/c.png\")")]
    [InlineData("url('a;b red/cover.png')")]
    [InlineData("url( a.png )")]
    [InlineData("URL(a.png)")]
    [InlineData("url(data:image/svg+xml,%3Csvg%20viewBox='0%200%201%201'/%3E)")]
    public void An_Address_Is_Taken_As_It_Is(string address)
    {
        var parts = BackgroundSyntax.Read("background", $"{address}center/cover no-repeat")!;

        Assert.Equal((address, "center", "center", "cover", "no-repeat"),
            (parts["background-image"], parts["background-position-x"], parts["background-position-y"], parts["background-size"], parts["background-repeat"]));
    }

    private static void AssertSameIfEmpty(string expected, string actual)
    {
        using var one = TestContent.Paint(expected, Width, Height);
        using var other = TestContent.Paint(actual, Width, Height);

        TestContent.AssertSame(one, other);
    }
}
