using System.Drawing;
using System.Numerics;
using System.Text.RegularExpressions;
using Broiler.HTML.Image;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A page that goes by the height of the window, while nobody can say how high that is, as for an image that is as large as its
/// content. The page is as tall as its content then, and all of that shows.
/// </summary>
/// <remarks>
/// <c>100vh</c> was 99,999 pixels there. A page that asked for at least the height of the window gave an image 100,000 pixels
/// tall, and what was at the end of the window, such as a footer, was not in the image at all.
/// </remarks>
public sealed class EndlessWindowTests
{
    private const string Text = "<p>Some text on a page</p>";
    private const string Wide = "<div style=\"width:900px;height:1px\"></div>";

    /// <summary>It is taller than the window that lengths go by if there is none.</summary>
    private static readonly string Lines = string.Concat(Enumerable.Range(1, 40).Select(static i => $"<p>line{i}</p>"));

    private static string Page(string css, string body) =>
        $"<!DOCTYPE html><html><head><style>body{{margin:0}}{css}</style></head><body>{body}</body></html>";

    private static Size ImageOf(string html)
    {
        using var image = HtmlRender.RenderToImageAutoSizedWithStyleSet(html, maxWidth: 800);
        return new Size(image.Width, image.Height);
    }

    private static HtmlContainer LaidOut(string html, SizeF most = default, SizeF page = default)
    {
        var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = most };
        if (!page.IsEmpty)
            container.PageSize = page;
        container.SetHtmlWithStyleSet(html);
        container.PerformLayout();
        return container;
    }

    private static RectangleF Box(HtmlContainer container, string id) => container.GetElementRectangle(id)!.Value;

    /// <summary>The words that are not in an image of the size of the page, that something cuts off, or that lie over others.</summary>
    private static List<string> WordsThatCannotBeRead(HtmlContainer container)
    {
        var clips = new Stack<RectangleF>([new RectangleF(PointF.Empty, container.ActualSize)]);
        var transforms = new Stack<Matrix3x2>([Matrix3x2.Identity]);
        var words = new List<(string Text, RectangleF Place, RectangleF Seen)>();
        foreach (var item in container.CreateDisplayList().Items)
        {
            switch (item)
            {
                case ClipItem clip:
                    clips.Push(RectangleF.Intersect(clips.Peek(), Transformed(clip.ClipRect)));
                    break;
                case RestoreItem:
                    clips.Pop();
                    break;
                case TransformItem { Matrix: var m } transform:
                    transforms.Push(Matrix3x2.CreateTranslation(-transform.OriginX, -transform.OriginY) * new Matrix3x2(m[0], m[1], m[2], m[3], m[4], m[5])
                        * Matrix3x2.CreateTranslation(transform.OriginX, transform.OriginY) * transforms.Peek());
                    break;
                case RestoreTransformItem:
                    transforms.Pop();
                    break;
                case DrawTextItem word when !string.IsNullOrWhiteSpace(word.Text):
                    words.Add((word.Text, Transformed(word.Bounds), RectangleF.Intersect(Transformed(word.Bounds), clips.Peek())));
                    break;
            }
        }

        return
        [
            .. words.Where(word => word.Place.Height < 5 || word.Seen.Height < word.Place.Height - 3 || word.Seen.Width < word.Place.Width - 3
                || words.Exists(other => other != word && RectangleF.Intersect(other.Place, word.Place) is { Width: > 2, Height: > 4 }))
                .Select(static word => word.Text)
        ];

        RectangleF Transformed(RectangleF place)
        {
            var (start, end) = (Vector2.Transform(new(place.Left, place.Top), transforms.Peek()), Vector2.Transform(new(place.Right, place.Bottom), transforms.Peek()));
            return RectangleF.FromLTRB(start.X, start.Y, end.X, end.Y);
        }
    }

    /// <summary>A page that is at least as tall as the window gives the same image as one that does not say so.</summary>
    [Theory]
    [InlineData("<!DOCTYPE html><html><head><style>body{margin:0}.a{min-height:100vh}</style></head><body><div class=a><p>Some text on a page</p></div></body></html>")]
    [InlineData("<!DOCTYPE html><html><head><style>html,body{height:100%;margin:0}</style></head><body><p>Some text on a page</p></body></html>")]
    public void There_Is_No_Window_To_Fill(string html) => Assert.Equal(ImageOf(Page(string.Empty, Text)), ImageOf(html));

    public static TheoryData<string> HeightsThatGoByTheWindow
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (string unit in (string[])["vh", "svh", "lvh", "dvh", "vb", "dvb", "vmin", "svmin", "dvmin", "vmax", "lvmax", "dvmax", "VH"])
            {
                foreach (string height in (string[])["height:100U", "min-height:100U", "max-height:50U", "height:calc(100U - 60px)", "max-height:calc(100U - 60px)"])
                    data.Add($".a{{[{height.Replace("U", unit)};]overflow:hidden}}");
            }

            data.AddRange(
                "[.a{height:100vh}]", ".a{[height:100vh;]overflow:auto}", ".a{[height:100vh;]overflow:scroll}", ".a{[height:100vh;]overflow:clip}",
                ".a{[height:50vh;max-height:50vh;min-height:50vh;]overflow:hidden}", ".a{[block-size:100vh;max-block-size:100vh;]overflow:hidden}",
                ".a{[height:min(100vh, 90vw);]overflow:hidden}", ".a{[--h:1vh;height:calc(var(--h, 1vh) * 100);]overflow:hidden}",
                ".a{[height:100vh;contain:strict;]overflow:hidden}", ".a{writing-mode:vertical-rl;[height:100vh]}",
                ".a{[height:100vh;]padding:10px;box-sizing:border-box;overflow:hidden}",
                "[html,body{height:100%}]", "[html,body{min-height:100%}]", "[html{height:100%}body{min-height:100%}]", "[html{max-height:100%}]",
                "[html,body,.a{height:100%}].a{overflow:auto}", "html,body{[height:100%;]overflow:hidden}.a{[height:100%;]overflow:auto}",
                "[html,body{height:100%}].a{[height:calc(100% - 60px);]overflow:hidden}",
                "[body{height:100vh}].a{[height:50%;]overflow:hidden}", "[body{height:100vh}].a{[max-height:50%;]overflow:hidden}");
            return data;
        }
    }

    /// <summary>
    /// A height that goes by the window counts as not given, a least height as none, and a greatest height sets no limit. The image
    /// is as wide as it would be without them, too.
    /// </summary>
    /// <param name="css">What is in brackets goes by the window.</param>
    [Theory]
    [MemberData(nameof(HeightsThatGoByTheWindow))]
    public void The_Page_Is_As_Tall_As_Its_Content(string css)
    {
        string plain = Regex.Replace(css, @"\[.*?\]", string.Empty);
        css = css.Replace("[", string.Empty).Replace("]", string.Empty);
        foreach (string body in (string[])[$"<div class=a>{Text}</div>", $"<div class=a>{Lines}</div>{Text}", $"<div class=a>{Lines}</div>{Wide}"])
            Assert.Equal(ImageOf(Page(plain, body)), ImageOf(Page(css, body)));
    }

    /// <summary>A length counts as far as it says anything apart from the window.</summary>
    [Theory]
    [InlineData("min-height:max(100vh, 900px)", 900)]
    [InlineData("min-height:calc(900px + 10vh)", 900)]
    [InlineData("min-height:calc(100vh - 60px)", 300)]
    [InlineData("max-height:min(90vh, 60px);overflow:hidden", 60)]
    [InlineData("max-height:max(10vh, 60px);overflow:hidden", 300)]
    [InlineData("height:100vh;min-height:900px", 900)]
    [InlineData("height:100vh;max-height:60px;overflow:hidden", 60)]
    [InlineData("height:100vh;aspect-ratio:2", 400)]
    [InlineData("height:60px;overflow:hidden", 60)]
    public void What_Else_The_Page_Says_Still_Counts(string css, float height)
    {
        using var container = LaidOut(Page($".a{{{css}}}", "<div id=a class=a><div style=\"height:300px\"></div></div>"), new SizeF(800, 0));

        Assert.Equal(height, Box(container, "a").Height, 0.5f);
    }

    /// <summary>The page is styled for a window without an end: nothing is left out or pressed together for a low one.</summary>
    [Theory]
    [InlineData("(min-height: 2000px)", true)]
    [InlineData("(max-height: 2000px)", false)]
    [InlineData("(height < 700px)", false)]
    [InlineData("screen and (min-height: 700px)", true)]
    public void Media_Queries_See_A_Window_Without_An_End(string query, bool matches)
    {
        string html = Page($".a{{height:20px}}@media {query}{{.a{{height:50px}}}}", "<div class=a></div>");

        Assert.Equal(matches ? 50 : 20, ImageOf(html).Height);
    }

    /// <summary>
    /// Other lengths have to be something. They are what they would be in a window 600 pixels high, as are pictures, which have no
    /// content to be as tall as, and boxes that are a square or the like because of the window.
    /// </summary>
    [Theory]
    [InlineData("<div id=a style=\"padding-top:10vh\"></div>", 60)]
    [InlineData("<div id=a style=\"font-size:5vh;height:1em\"></div>", 30)]
    [InlineData("<img id=a style=\"height:5vh;display:block\" src=\"PICTURE\">", 30)]
    [InlineData("<div style=\"height:10vh\"><img id=a style=\"height:50%;display:block\" src=\"PICTURE\"></div>", 30)]
    [InlineData("<div style=\"height:10vh;position:relative\"><img id=a style=\"position:absolute;top:0;height:100%\" src=\"PICTURE\"></div>", 60)]
    [InlineData("<div style=\"height:10vh;position:relative;display:grid\"><img id=a style=\"position:absolute;top:0;height:100%\" src=\"PICTURE\"></div>", 60)]
    [InlineData("<div style=\"display:grid\"><img id=a style=\"position:fixed;top:0;height:100%;display:block\" src=\"PICTURE\"></div>", 600)]
    [InlineData("<iframe id=a style=\"height:50vh;border:0;display:block\"></iframe>", 300)]
    [InlineData("<div id=a style=\"height:50vh;background:url(PICTURE)\"></div>", 300)]
    [InlineData("<div id=a style=\"height:50vh;background:#eee\"></div>", 0)]
    [InlineData("<div id=a style=\"width:50vmin;height:50vmin\"></div>", 300)]
    [InlineData("<div id=a style=\"width:20vh;height:20vh;border-radius:50%\">Text</div>", 120)]
    [InlineData("<div id=a style=\"height:100vh;display:grid;grid-template:1fr 1fr/1fr 1fr\">BACK BACK BACK BACK</div>", 600)]
    [InlineData("<div id=a style=\"height:100vh;display:grid;grid-template:repeat(2,minmax(0,1fr))/1fr\"><div>BACK</div><div style=\"height:100%;background:url(PICTURE)\"></div></div>", 600)]
    [InlineData("<div id=a style=\"min-height:50vh;display:flex\">BACK BACK</div>", 300)]
    [InlineData("<div id=a style=\"height:100vh;display:flex;flex-direction:column\"><div style=\"height:90px\">Text</div>BACK</div>", 600)]
    [InlineData("<div id=a style=\"height:calc(100vh - 100px);position:relative\"><div style=\"position:absolute;inset:0;background:url(PICTURE)\"></div></div>", 500)]
    [InlineData("<div id=a style=\"height:100vh;position:relative\"><div style=\"position:absolute;inset:0;display:flex\">BACK</div></div>", 600)]
    [InlineData("<div id=a style=\"position:fixed;inset:0;background:url(PICTURE)\"></div>", 600)]
    [InlineData("<div id=a style=\"height:100vh;display:flex\"><div style=\"height:90px\">Text</div>BACK</div>", 90)]
    [InlineData("<div id=a style=\"height:100vh;display:flex;flex-direction:column\"><div style=\"height:90px\">Text</div><div style=\"background:url(PICTURE)\"></div></div>", 90)]
    [InlineData("<div id=a style=\"height:100vh;display:flex;align-items:center\"><div style=\"height:90px\">Text</div><div style=\"background:url(PICTURE)\"></div></div>", 90)]
    [InlineData("<div id=a style=\"height:100vh;display:grid;grid-template:repeat(2,minmax(0,1fr))/1fr 1fr\">FULL FULL FULL FULL</div>", 400)]
    public void Pictures_And_Spaces_Are_As_In_A_Usual_Window(string body, float height)
    {
        const string Picture = "data:image/svg+xml,%3Csvg%20xmlns=%22http://www.w3.org/2000/svg%22%20width=%22900%22%20height=%22450%22/%3E";
        body = body.Replace("BACK", "<div style=\"flex:1;background:url(PICTURE)\"></div>").Replace("FULL", "<img style=\"width:100%;height:100%\" src=\"PICTURE\">");
        using var container = LaidOut(Page(string.Empty, body.Replace("PICTURE", Picture)), new SizeF(800, 0));

        Assert.Equal(height, Box(container, "a").Height, 0.5f);
        Assert.True(container.ActualSize.Height <= height + 10, $"The page is {container.ActualSize.Height} pixels tall.");
    }

    /// <summary>
    /// A footer at the end of the window is at the end of the page. The page is as much longer as it takes for the footer not to
    /// lie over the text, unless it has left room for that itself.
    /// </summary>
    /// <param name="space">How far from the end of the page the footer ends.</param>
    /// <param name="padding">The room that the page leaves for the footer.</param>
    [Theory]
    [InlineData("position:fixed;bottom:0", "", 0, 0)]
    [InlineData("position:fixed;bottom:0;left:0;right:0", "", 0, 0)]
    [InlineData("position:fixed;bottom:20px", "", 20, 0)]
    [InlineData("position:fixed;top:calc(100vh - 40px)", "", 0, 0)]
    [InlineData("position:fixed;bottom:0", "padding-bottom:40px", 0, 40)]
    [InlineData("position:fixed;bottom:0", "padding-bottom:70px", 0, 70)]
    [InlineData("position:absolute;bottom:0", "", 0, 0)]
    [InlineData("position:absolute;top:calc(100% - 40px)", "", 0, 0)]
    public void What_Is_At_The_End_Of_The_Window_Is_At_The_End_Of_The_Page(string footer, string body, float space, float padding)
    {
        foreach (string text in (string[])["Some text on a page", Lines])
        {
            using var container = LaidOut(Page($"body{{{body}}}#text{{overflow:hidden}}#foot{{{footer};height:40px}}", $"<div id=text>{text}</div><div id=foot>Footer</div>"));
            var (foot, end) = (Box(container, "foot"), Box(container, "text").Bottom);

            Assert.Empty(WordsThatCannotBeRead(container));
            Assert.Equal(container.ActualSize.Height, foot.Bottom + space, 1f);
            Assert.InRange(foot.Bottom, end + Math.Max(padding, 20), end + Math.Max(padding, 40) + 1);
        }
    }

    /// <summary>
    /// Boxes that have no height of their own to be in, such as a text in the middle of the window, make the box around them as tall
    /// as they need it. A box that is no longer as tall as the window does not cut off or cover anything.
    /// </summary>
    [Theory]
    [InlineData(".a{position:fixed;inset:0;overflow:auto}", "<div class=a>LINES</div>")]
    [InlineData(".a{position:absolute;top:0;left:0;width:100%;height:100%;overflow:hidden}", "<div class=a>LINES</div>")]
    [InlineData(".a{height:100vh;display:flex;flex-direction:column}.m{flex:1;overflow:auto}", "<div class=a><header>Head</header><div class=m>LINES</div><footer>Foot</footer></div>")]
    [InlineData(".a{height:100vh;display:flex;flex-direction:column}.m{flex:1;height:0;overflow:auto}", "<div class=a><header>Head</header><div class=m>LINES</div><footer>Foot</footer></div>")]
    [InlineData(".a{height:100vh;display:grid;grid-template-rows:auto minmax(0,1fr) auto}.m{overflow:auto}", "<div class=a><header>Head</header><div class=m>LINES</div><footer>Foot</footer></div>")]
    [InlineData(".a{display:grid;grid-template-rows:20px calc(100vh - 40px) 20px}.m{overflow:auto}", "<div class=a><header>Head</header><div class=m>LINES</div><footer>Foot</footer></div>")]
    [InlineData(".a{height:100vh;display:flex}.m,.n{overflow:auto}.m{flex:1}", "<div class=a><div class=n>Menu</div><div class=m>LINES</div></div>")]
    [InlineData(".a{height:100vh;display:flex;flex-direction:column}.m{flex:1;position:relative}.p{position:absolute;inset:0;overflow:auto}", "<div class=a><header>Head</header><div class=m><div class=p>LINES</div></div><footer>Foot</footer></div>")]
    [InlineData(".a{position:fixed;inset:0}.h{height:60px}.m{height:calc(100% - 60px);overflow:auto}", "<div class=a><div class=h>Head</div><div class=m>LINES</div></div>")]
    [InlineData(".a{position:fixed;inset:0}.m{height:50%;overflow:auto}", "<div class=a><div class=m>LINES</div><div class=m>Text</div></div>")]
    [InlineData(".s{position:fixed;top:0;left:0;width:90px;height:100vh;overflow:auto}.m{margin-left:100px}", "<div class=s>LINES</div><div class=m>Text</div>")]
    [InlineData(".s{position:sticky;top:0;width:90px;height:100vh;overflow:auto}.a{display:flex}", "<div class=a><div class=s>LINES</div><div>Text</div></div>")]
    [InlineData(".s{position:fixed;top:60px;max-height:80vh;overflow:auto}", "Text<div class=s>LINES</div>")]
    [InlineData(".a{height:100vh;display:flex;align-items:center;justify-content:center}", "<div class=a><h1>Title</h1></div>Text")]
    [InlineData(".a{height:100vh;position:relative}.t{position:absolute;top:50%;left:50%;transform:translate(-50%,-50%)}", "<div class=a><h1 class=t>Title</h1></div>Text")]
    [InlineData(".a{height:100vh;position:relative}.t{position:absolute;top:50%;margin-top:-30px;height:60px}", "<div class=a><div class=t>Title</div></div>Text")]
    [InlineData(".a{height:100vh}.t{position:relative;top:50%;transform:translateY(-50%)}", "<div class=a><div class=t>Title</div></div>Text")]
    [InlineData(".a{height:100vh}.t{position:relative;top:50%;transform:translateY(-50%)}", "<div class=a><nav>Home</nav><div class=t>Title</div></div>Text")]
    [InlineData(".t{position:fixed;inset:0;margin:auto;width:200px;height:60px}", "<div class=t>Title</div>")]
    [InlineData(".a{height:100vh;position:relative;overflow:hidden}.t{position:absolute;top:100px;left:50px}", "<div class=a><div class=t>Title</div></div>Text")]
    [InlineData(".a{height:100vh;position:relative;display:flex;align-items:center}.h{position:absolute;bottom:20px;left:0}", "<div class=a><div>Title</div><div class=h>Scroll</div></div>Text")]
    [InlineData(".a{height:100vh;position:relative}.t{position:absolute;top:50%;transform:translateY(-50%)}.h{position:absolute;bottom:20px}", "<div class=a><div class=t>Title</div><div class=h>Scroll</div></div>Text")]
    [InlineData(".a{height:100vh;position:relative}.t{position:absolute;inset:0;display:flex;align-items:center}", "<div class=a><nav>Home</nav><div class=t><b>Title</b></div></div>Text")]
    [InlineData(".a{height:100vh;position:relative}.t,.u,.v{position:absolute;top:40%}.u{top:55%}.v{top:70%}", "<div class=a><h1 class=t>Title</h1><p class=u>Subtitle</p><p class=v>Button</p></div>Text")]
    [InlineData("body{min-height:100vh;position:relative}.f{position:absolute;bottom:0}", "Text<div class=f>Footer</div>")]
    [InlineData("body{min-height:100vh;position:sticky}.f{position:absolute;bottom:0}", "Text<div class=f>Footer</div>")]
    [InlineData(".a{height:100vh;position:sticky;top:0}.t{position:absolute;top:50%;margin-top:-30px;height:60px}", "<div class=a><div class=t>Title</div></div>Text")]
    [InlineData(".s{position:sticky;top:0}.i{height:100vh}.c{position:absolute;bottom:20px;left:10px}", "<div class=s><div class=c>Caption</div><div class=i>Slide</div></div>Text")]
    [InlineData(".a{height:100vh;position:relative}.t{position:absolute;bottom:0;height:50%}", "<div class=a>Text<div class=t>Caption</div></div>Text")]
    [InlineData(".s{position:relative}.i{height:100vh}.c{position:absolute;bottom:20px;left:10px}", "<div class=s><div class=c>Caption</div><div class=i>Slide</div></div>Text")]
    [InlineData(".a{height:100vh;position:relative}.t{position:absolute;inset:10%;overflow:auto}", "<div class=a><div class=t>LINES</div></div>Text")]
    [InlineData(".d{position:fixed;top:50%;transform:translateY(-50%);background:#fff}", "Text<div class=d>Dialog</div>")]
    [InlineData(".o{position:fixed;inset:0;overflow:auto}.w{display:flex;align-items:flex-end;min-height:100vh}.d{background:#fff}", "Text<div class=o><div class=w><div class=d>Dialog</div></div></div>")]
    [InlineData(".s{height:100vh}.c{margin-top:-100vh}", "<div class=s>Text behind</div><div class=c>LINES</div>")]
    [InlineData(".s{height:50vh}.c{position:relative;top:-10vh}", "<div class=s>Hero</div><div class=c>Card</div>")]
    [InlineData("textarea{height:50vh}", "<textarea>One\nTwo</textarea>")]
    [InlineData(".a{height:100vh;display:grid;grid-template-rows:auto minmax(0,1fr) auto}", "<div class=a><header>Head</header><div>LINES</div><footer>Foot</footer></div>")]
    [InlineData(".a{min-height:100vh;display:grid;grid-template-rows:auto minmax(100px,1fr) 20px}", "<div class=a><header>Head</header><div>LINES</div><footer>Foot</footer></div>")]
    [InlineData(".a{height:100vh;display:grid;grid-template-rows:repeat(3,minmax(0,1fr))}", "<div class=a><div>One</div><div>LINES</div><div>Three</div></div>Text")]
    [InlineData(".a{height:100vh;display:grid;grid-auto-rows:minmax(0,1fr)}", "<div class=a><div>One</div><div>LINES</div><div>Three</div></div>Text")]
    [InlineData("html,body,.a{height:100%}.a{display:grid;grid-template-rows:minmax(0,1fr) auto}p{margin:0}", "<div class=a><div>LINES</div><footer>Foot</footer></div>")]
    [InlineData(".a{position:fixed;inset:0;display:grid;grid-template-rows:auto minmax(0,1fr)}", "<div class=a><header>Head</header><div>LINES</div></div>")]
    [InlineData(".a{height:100vh;display:flex}.m{display:grid;grid-template-rows:auto minmax(0,1fr) auto}p{margin:0}", "<div class=a><nav>Menu</nav><div class=m><b>Head</b><div>LINES</div><b>Foot</b></div></div>")]
    [InlineData(".d{max-height:90dvh;display:grid;grid-template-rows:auto minmax(0,1fr) auto}", "<div class=d><b>Title</b><div>LINES</div><b>Close</b></div>")]
    [InlineData(".o{position:fixed;inset:0;display:flex;align-items:center}.d{display:grid;grid-template-rows:auto minmax(0,1fr) auto}", "<div class=o><div><div class=d><b>Title</b><div>LINES</div><b>Close</b></div></div></div>")]
    public void Nothing_Is_Lost(string css, string body)
    {
        foreach (string doctype in (string[])["<!DOCTYPE html>", ""])
        {
            // As for an image: the first layout finds out how wide the page is.
            string html = doctype + $"<html><head><style>body{{margin:0}}{css}</style></head><body>{body.Replace("LINES", Lines)}</body></html>";
            using var container = LaidOut(html);
            container.MaxSize = new SizeF(800, 0);
            container.PerformLayout();

            Assert.Empty(WordsThatCannotBeRead(container));
            float most = body.Contains("LINES") ? 1700 : 680;
            Assert.True(container.ActualSize.Height < most, $"The page is {container.ActualSize.Height} pixels tall.");
        }
    }

    /// <summary>
    /// Automatic margins put a box into the middle of a window with a height. That needs no more room than the box itself, and the
    /// box lies over nothing that comes after it.
    /// </summary>
    [Theory]
    [InlineData("height:100vh", "inset:0;margin:auto;width:200px;height:60px")]
    [InlineData("height:calc(100vh - 50px)", "inset:0;margin:auto;width:80%;height:60px")]
    [InlineData("min-height:100vh", "inset:0;margin:auto;width:fit-content;height:fit-content")]
    [InlineData("height:100vh", "top:0;bottom:0;width:100%;margin:auto 0;height:60px")]
    [InlineData("height:100vh", "top:50%;width:100%;margin-top:-30px;height:60px")]
    public void A_Box_In_The_Middle_Takes_Only_Its_Own_Room(string window, string box)
    {
        using var container = LaidOut(Page($".a{{{window};position:relative}}.t{{position:absolute;{box}}}",
            "<div id=a class=a><div id=t class=t><div style=\"height:60px\">Title</div></div></div><div id=p>Text</div>"));

        // An image is laid out once more when its width is known.
        for (int layout = 1; layout <= 2; layout++)
        {
            Assert.Equal((0, 60), (Box(container, "t").Top, Box(container, "t").Height));
            Assert.Equal((60, 60), (Box(container, "a").Height, Box(container, "p").Top));
            container.MaxSize = new SizeF(800, 0);
            container.PerformLayout();
        }
    }

    /// <summary>
    /// The page does not get longer for what is not to be seen in a window with a height either: a dialog or a menu that is closed,
    /// transparent, or beside the window.
    /// </summary>
    [Theory]
    [InlineData("position:fixed;inset:0;visibility:hidden")]
    [InlineData("position:fixed;inset:0;opacity:0")]
    [InlineData("position:fixed;inset:0;display:none")]
    [InlineData("position:fixed;top:0;height:100%;display:none")]
    [InlineData("position:absolute;inset:0;display:none")]
    [InlineData("position:absolute;top:0;height:100%;display:none")]
    [InlineData("position:absolute;top:50%;display:none")]
    [InlineData("position:absolute;display:none")]
    [InlineData("position:relative;top:100vh;display:none")]
    [InlineData("height:100vh;display:none")]
    [InlineData("min-height:100vh;display:none")]
    [InlineData("height:5000px;display:none")]
    [InlineData("position:fixed;top:0;left:-300px;width:300px;height:100vh")]
    [InlineData("position:fixed;top:0;left:0;width:300px;height:100vh;transform:translateX(-100%)")]
    [InlineData("position:fixed;top:100%;height:50vh")]
    [InlineData("position:fixed;bottom:0;height:50vh;transform:translateY(100%)")]
    public void Hidden_Boxes_Make_The_Page_No_Longer(string css)
    {
        using var container = LaidOut(Page($".a{{{css}}}", $"<div style=\"height:90px\">Text</div><div class=a>{Lines}</div>"), new SizeF(800, 0));

        Assert.Equal(90, container.ActualSize.Height);
    }

    /// <summary>
    /// The rows of a grid are as tall as what is in them if there is no height that they could share. Its columns, its other rows and
    /// the width of the image are those of a grid with a height.
    /// </summary>
    [Theory]
    [InlineData("", "WORDS")]
    [InlineData("*{box-sizing:border-box}.a{padding:8px}", "WORDS")]
    [InlineData("main{overflow:auto}", "WORDS")]
    [InlineData("main{width:100%;padding:0;border:0}", "<p>WORDS</p>")]
    [InlineData(".a{display:inline-grid}", "WORDS")]
    [InlineData(".a{max-width:500px}", "WORDS")]
    [InlineData(".b{display:flex}.a{flex:1}", "WORDS")]
    [InlineData("", "<img style=\"max-width:100%\" src=\"data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%22900%22 height=%22450%22/%3E\">")]
    [InlineData(".c{display:grid;height:100%;grid-template:minmax(0,1fr) auto/1fr 1fr}", "<div class=c><p>WORDS</p><p>WORDS</p><b>End</b></div>")]
    public void A_Grid_Keeps_Its_Columns(string css, string content)
    {
        content = content.Replace("WORDS", string.Join(' ', Enumerable.Range(1, 300).Select(static i => $"word{i}")));
        string html = Page(".a{height:100vh;display:grid;grid-template:60px minmax(0,1fr) 40px/200px minmax(0,1fr)}header,footer{grid-column:1/3}"
            + $"main{{padding:5px;border:2px solid}}{css}",
            $"<div class=b><div class=a id=a><header id=h>Head</header><nav id=n>Menu</nav><main id=m>{content}</main><footer id=f>Foot</footer></div></div>");
        string[] panes = ["a", "h", "n", "m", "f"];
        using var container = LaidOut(html, new SizeF(800, 0));
        var inEndless = panes.Select(id => Box(container, id)).ToList();
        using var known = LaidOut(html, new SizeF(800, 600));
        var inKnown = panes.Select(id => Box(known, id)).ToList();

        Assert.Empty(WordsThatCannotBeRead(container));
        Assert.Equal(inKnown.Select(static box => (box.Left, box.Width)), inEndless.Select(static box => (box.Left, box.Width)));
        Assert.Equal((60, 40), (inEndless[1].Height, inEndless[4].Height));
        Assert.Equal((inEndless[1].Bottom, inEndless[3].Bottom), (inEndless[3].Top, inEndless[4].Top));
        Assert.Equal(ImageOf(html.Replace("100vh", "600px")).Width, ImageOf(html).Width);

        container.MaxSize = new SizeF(800, 600);
        container.PerformLayout();
        Assert.Equal(inKnown, panes.Select(id => Box(container, id)));

        container.MaxSize = new SizeF(800, 0);
        container.PerformLayout();
        Assert.Equal(inEndless, panes.Select(id => Box(container, id)));
    }

    /// <summary>
    /// If several rows would share the height of the window, each is as tall as what is in it. Without a height, browsers have all of
    /// them as tall as the tallest, and the page would go on for several times as long as its content.
    /// </summary>
    [Theory]
    [InlineData(".a{height:100vh}")]
    [InlineData(".a{height:calc(50vh - 10px)}")]
    [InlineData("html,body,.o,.a{height:100%}")]
    [InlineData(".o{height:100vh}.a{height:50%}")]
    [InlineData(".o{height:100vh;display:flex}.a{flex:1}")]
    [InlineData(".o{height:100vh;display:flex;flex-direction:column}.a{flex:1;min-height:0}")]
    [InlineData(".o{height:100vh;display:flex;flex-direction:column}.a{flex:1;overflow:auto}")]
    [InlineData(".o{height:100vh;display:grid;grid-template-rows:minmax(0,1fr)}")]
    [InlineData(".o{height:100vh;display:grid;grid-template-rows:1fr}.a{overflow:hidden}")]
    [InlineData(".a{position:fixed;inset:0}")]
    [InlineData(".o{height:100vh;position:relative}.a{position:absolute;inset:0}")]
    [InlineData(".o{position:fixed;inset:0;display:flex}.a{flex:1}")]
    public void Rows_That_Share_The_Window_Are_As_Tall_As_What_Is_In_Each(string css)
    {
        foreach (string rows in (string[])[.. RowsThatShare, "grid-template-rows:1fr minmax(calc(5px + 5px),1fr) 1fr"])
        {
            string html = GridOf(rows, css);
            using var container = LaidOut(html, new SizeF(800, 0));
            Assert.Equal((750, 20, 700, 30), HeightsIn(container));

            using var known = LaidOut(html, new SizeF(800, 600));
            container.MaxSize = new SizeF(800, 600);
            container.PerformLayout();
            Assert.Equal(HeightsIn(known), HeightsIn(container));

            container.MaxSize = new SizeF(800, 0);
            container.PerformLayout();
            Assert.Equal((750, 20, 700, 30), HeightsIn(container));
        }
    }

    /// <summary>
    /// A menu beside all the rows of a grid makes the only one that shares the height taller, as in a window of the height of the menu.
    /// The header above it and the footer below it stay as tall as what is in them.
    /// </summary>
    [Theory]
    [InlineData(".a{height:100vh}")]
    [InlineData(".a{min-height:100vh}")]
    [InlineData("html,body,.o,.a{height:100%}")]
    [InlineData(".o{height:100vh;display:flex}.a{flex:1}")]
    [InlineData(".o{height:100vh;display:flex;flex-direction:column}.a{flex:1;min-height:0}")]
    [InlineData(".a{position:fixed;inset:0}")]
    public void A_Single_Row_Gets_What_Is_Left_Beside_A_Menu(string css)
    {
        foreach (string row in (string[])["minmax(0,1fr)", "1fr", "minmax(100px,1fr)", "minmax(min-content,1fr)"])
        {
            string html = Page($".a{{display:grid;grid-template:auto {row} auto/200px 1fr}}#n{{grid-row:1/4}}{css}",
                $"<div class=o><div id=a class=a>{PaneOf("n", 700)}{PaneOf("x", 20)}{PaneOf("y", 40)}{PaneOf("z", 30)}</div></div>");
            using var container = LaidOut(html, new SizeF(800, 0));
            using var known = LaidOut(html, new SizeF(800, 700));

            Assert.Equal((700, 20, 650, 30), HeightsIn(known));
            Assert.Equal((700, 20, 650, 30), HeightsIn(container));
        }
    }

    /// <summary>A grid that goes by its content in any window has all such rows as tall as the tallest here, too.</summary>
    [Theory]
    [InlineData(".a{min-height:100vh}")]
    [InlineData(".o{height:100vh}")]
    [InlineData(".o{min-height:100vh;display:flex}.a{flex:1}")]
    [InlineData(".o{height:100vh;display:flex;align-items:flex-start}.a{flex:1}")]
    [InlineData(".o{height:100vh;display:flex;flex-wrap:wrap}.a{width:100%}")]
    [InlineData(".o{height:100vh;display:flex;flex-direction:column}.a{flex:1}")]
    [InlineData(".o{height:100vh;display:grid;grid-template-rows:1fr}")]
    public void Rows_That_Go_By_Their_Content_Are_As_Tall_As_The_Tallest(string css)
    {
        foreach (string rows in RowsThatShare)
        {
            using var container = LaidOut(GridOf(rows, css), new SizeF(800, 0));
            using var known = LaidOut(GridOf(rows, css), new SizeF(800, 600));

            Assert.Equal((2100, 700, 700, 700), HeightsIn(known));
            Assert.Equal((2100, 700, 700, 700), HeightsIn(container));
        }
    }

    /// <summary>
    /// If such a grid gets a height in the end, as it lies over a longer page, the rows share what is left of that, and those above and
    /// below them stay as they are. None is lower than what is in it, though it would scroll in a window.
    /// </summary>
    [Theory]
    [InlineData(".a{position:fixed;inset:0}", 2000)]
    [InlineData(".a{position:fixed;inset:0}", 1000)]
    [InlineData(".o{position:fixed;inset:0}.a{height:100%}", 2000)]
    [InlineData(".o{position:fixed;inset:0}.a{height:100%}", 1000)]
    public void Rows_Share_The_Height_That_Their_Grid_Gets(string css, float page)
    {
        foreach (string rows in (string[])["auto repeat(2,minmax(0,1fr)) auto", "auto 1fr 1fr auto", "auto minmax(auto,1fr) minmax(min-content,1fr) auto"])
        {
            string html = Page($".a{{display:grid;grid-template-rows:{rows}}}{css}.a>div{{overflow:auto}}",
                $"<div style=\"height:{page}px\"></div><div class=o><div class=a>{PaneOf("h", 20)}{PaneOf("x", 40)}{PaneOf("y", 700)}{PaneOf("f", 30)}</div></div>");
            using var container = LaidOut(html, new SizeF(800, 0));
            float shared = page - 50, most = Math.Max(shared / 2, 700);

            Assert.Equal(page, container.ActualSize.Height);
            Assert.Equal((0, 20), (Box(container, "h").Top, Box(container, "h").Height));
            Assert.Equal((shared - most, most), (Box(container, "x").Height, Box(container, "y").Height));
            Assert.Equal((page - 30, 30), (Box(container, "f").Top, Box(container, "f").Height));
        }
    }

    /// <summary>
    /// This grid lies over a text, which is no more than it does in a usual window if it is as tall as there. Its rows share that
    /// height, and do not make it any taller.
    /// </summary>
    [Fact]
    public void Rows_Share_The_Usual_Height_If_The_Window_Gets_That()
    {
        using var container = LaidOut(
            Page(".a{position:absolute;inset:0;display:grid;grid-auto-rows:minmax(0,1fr)}", $"Text<div id=a class=a>{PaneOf("x", 40)}{PaneOf("y", 480)}</div>"),
            new SizeF(800, 0));

        Assert.Equal((600, 120, 480), (Box(container, "a").Height, Box(container, "x").Height, Box(container, "y").Height));
    }

    /// <summary>A grid over a box that is as tall as in a usual window shares the height of that, as the page says.</summary>
    [Fact]
    public void Rows_Share_The_Height_Of_A_Box_That_The_Window_Leaves_Alone()
    {
        using var container = LaidOut(
            Page(".o{height:100vh;display:flex}.k{flex:1;position:relative}.a{position:absolute;inset:0;display:grid;grid-template-rows:repeat(2,minmax(0,1fr))}",
                $"<div class=o><div class=k><div style=\"height:900px\"></div><div class=a>{PaneOf("x", 20)}{PaneOf("y", 60)}</div></div></div>"),
            new SizeF(800, 0));

        Assert.Equal((450, 450), (Box(container, "x").Height, Box(container, "y").Height));
    }

    private static readonly string[] RowsThatShare =
    [
        "grid-template-rows:repeat(3,minmax(0,1fr))", "grid-auto-rows:minmax(0,1fr)", "grid-template-rows:repeat(3,1fr)", "grid-auto-rows:1fr",
        "grid-template-rows:minmax(0,1fr) 1fr minmax(auto,1fr)", "grid-template-rows:minmax(min-content,1fr) minmax(0px,1.0fr) 1fr",
    ];

    /// <summary>A grid with three rows, of 20, 700 and 30 pixels by what is in them.</summary>
    private static string GridOf(string rows, string css) =>
        Page($".a{{display:grid;{rows}}}{css}", $"<div class=o><div id=a class=a>{PaneOf("x", 20)}{PaneOf("y", 700)}{PaneOf("z", 30)}</div></div>");

    private static string PaneOf(string id, int height) => $"<div id={id}><div style=\"height:{height}px\"></div></div>";

    private static (float Grid, float First, float Second, float Third) HeightsIn(HtmlContainer container) =>
        (Box(container, "a").Height, Box(container, "x").Height, Box(container, "y").Height, Box(container, "z").Height);

    /// <summary>What a least height leaves is for the row that shares it, and the others are as tall as what is in them.</summary>
    [Fact]
    public void A_Row_Takes_What_A_Least_Height_Leaves()
    {
        using var container = LaidOut(
            Page(".a{height:100vh;min-height:300px;display:grid;grid-template-rows:auto minmax(0,1fr) auto}b{height:30px}", "<div class=a><b></b><main id=m>Text</main><b id=f></b></div>"),
            new SizeF(800, 0));

        Assert.Equal((30, 270, 300), (Box(container, "m").Top, Box(container, "f").Top, Box(container, "f").Bottom));
    }

    /// <summary>How wide an image is does not depend on whether the window has a height.</summary>
    [Theory]
    [InlineData(".p{position:absolute;inset:0;width:100%;height:100%;object-fit:cover}", "<div class=a><img class=p src=\"PICTURE\"><div>Hero</div></div>")]
    [InlineData(".p{position:absolute;bottom:0;left:0;height:50%}", "<div class=a><img class=p src=\"PICTURE\"><div>Hero</div></div>")]
    [InlineData(".p{position:absolute;inset:0;margin:auto;width:200px;height:60px}", "<div class=a><div class=p>Title</div></div>")]
    [InlineData(".p{position:fixed;bottom:0;width:100%}", "<div class=a>Text</div><div class=p>A footer that is wider</div>")]
    [InlineData(".a{display:flex;flex-direction:column}.p{margin-top:auto}", "<div class=a>Text<div class=p>A footer that is wider</div></div>")]
    public void The_Width_Is_The_Same_As_In_A_Window_With_A_Height(string css, string body)
    {
        const string Picture = "data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%22600%22 height=%22300%22/%3E";
        string html = Page($".a{{height:100vh;position:relative}}{css}", body.Replace("PICTURE", Picture));

        Assert.Equal(ImageOf(html.Replace("100vh", "600px")).Width, ImageOf(html).Width);
    }

    /// <summary>What the height of the window has nothing to do with is where it always is.</summary>
    [Theory]
    [InlineData("<div class=k><div id=a style=\"position:absolute;bottom:0;height:50%\">Text</div></div>")]
    [InlineData("<div class=k><div id=a style=\"position:absolute;inset:10px;overflow:hidden\">LINES</div></div>")]
    [InlineData("<div class=k><div style=\"position:absolute;inset:0\"><p id=a style=\"height:50%\">Text</p></div></div>")]
    [InlineData("<div class=k><div id=a style=\"position:absolute;top:30px;height:300px\">Text</div></div>")]
    [InlineData("<div class=k style=\"height:auto\">Text<div id=a style=\"position:absolute;top:100%\">LINES</div></div>")]
    [InlineData("<div class=k style=\"display:flex;flex-direction:column\"><div id=a style=\"flex:1;height:0\">LINES</div></div>")]
    [InlineData("<div class=k><div id=a style=\"height:100%\"></div></div>")]
    [InlineData("<div class=k><div style=\"position:absolute;inset:0\"><div id=a style=\"position:absolute;bottom:0;height:50%\">Text</div></div></div>")]
    [InlineData("<div class=k style=\"display:grid;grid-template-rows:20px minmax(0,1fr)\"><div>Head</div><div id=a>LINES</div></div>")]
    [InlineData("<div class=k><div style=\"height:100%;display:grid;grid-template-rows:20px minmax(0,1fr) 20px\"><div>Head</div><div>LINES</div><div id=a>Foot</div></div></div>")]
    [InlineData("<div class=k style=\"height:auto;display:grid;grid-template-rows:20px minmax(0,0fr)\"><div>Head</div><div id=a style=\"min-height:0\">Closed</div></div>")]
    public void Other_Boxes_Stay_As_They_Are(string body)
    {
        body = body.Replace("LINES", Lines);
        using var plain = LaidOut(Page(".k{position:relative;height:200px;width:300px}", body), new SizeF(800, 0));
        using var tall = LaidOut(Page(".w{min-height:100vh}.k{position:relative;height:200px;width:300px}", $"<div class=w>{body}</div>"), new SizeF(800, 0));

        Assert.Equal(Box(plain, "a"), Box(tall, "a"));
        Assert.Equal(plain.ActualSize, tall.ActualSize);
    }

    /// <summary>
    /// Only a page with boxes that wait for the end of the window takes more than one layout, or with a grid whose rows would share
    /// its height.
    /// </summary>
    [Theory]
    [InlineData("", 1)]
    [InlineData("html,body{height:100%}.w{min-height:100vh}.m{max-height:50vh}", 1)]
    [InlineData(".w{height:100vh;display:flex;flex-direction:column}", 1)]
    [InlineData(".w{height:500px;display:grid;grid-template-rows:minmax(0,1fr)}.f{min-height:10vh}", 1)]
    [InlineData(".w{height:100vh;display:grid;grid-template-rows:minmax(0,1fr)}", 2)]
    [InlineData(".w{height:100vh;display:grid;grid-template-rows:1fr 1fr}", 2)]
    [InlineData(".w{height:100vh;display:grid;grid-template-rows:auto 1fr auto}", 1)]
    [InlineData(".w{min-height:100vh;display:grid;grid-template-rows:1fr 1fr}", 1)]
    [InlineData(".f{position:fixed;bottom:0}", 3)]
    public void Other_Pages_Are_Laid_Out_Once(string css, int layouts)
    {
        const string Body = "<div class=w><div class=m><div style=\"position:relative;height:90px\"><div style=\"position:absolute;inset:0\">Card"
            + "<b style=\"position:absolute;bottom:0\">new</b></div></div></div></div><div style=\"display:flex;flex-direction:column\">"
            + "<p style=\"flex:1;height:50px\">Text</p></div><div style=\"display:none;position:absolute;inset:0\">Dialog</div><p class=f>Footer</p>";
        LayoutPassCounter.Enabled = true;
        try
        {
            LayoutPassCounter.Reset();
            using var container = LaidOut(Page(css, Body), new SizeF(800, 0));

            Assert.Equal(layouts, LayoutPassCounter.Passes);
        }
        finally
        {
            LayoutPassCounter.Enabled = false;
        }
    }

    /// <summary>A page without a doctype fills the window in browsers. That is no reason for it to be any taller here.</summary>
    [Theory]
    [InlineData("<p>Some text on a page</p>")]
    [InlineData("<html><body><p>Some text on a page</p></body></html>")]
    [InlineData("<html><body style=\"height:100%\"><p>Some text on a page</p></body></html>")]
    [InlineData("<html style=\"height:100%\"><body style=\"height:100%\"><p>Some text on a page</p></body></html>")]
    public void A_Page_In_Quirks_Mode_Is_As_Tall_As_Its_Content(string html) =>
        Assert.Equal(ImageOf("<!DOCTYPE html><p>Some text on a page</p>"), ImageOf(html));

    /// <summary>A text whose size is a part of one that goes by the window shows, also in the first image that a thread makes.</summary>
    [Fact]
    public void A_Text_That_Goes_By_One_In_The_Size_Of_The_Window_Shows()
    {
        string html = Page("h1{font-size:8vh;margin:0}small{font-size:50%}", "<h1>Title <small>small</small></h1>");
        Size first = default, second = default;
        var thread = new Thread(() => (first, second) = (ImageOf(html), ImageOf(html)));
        thread.Start();
        thread.Join();

        Assert.Equal(second, first);
        Assert.Equal(ImageOf(Page("h1{font-size:48px;margin:0}small{font-size:24px}", "<h1>Title <small>small</small></h1>")), first);
    }

    /// <summary>In a window with a height, and on the pages of a print, these lengths are what they say.</summary>
    [Theory]
    [InlineData(800, 600, 0, 600)]
    [InlineData(800, 300, 0, 300)]
    [InlineData(0, 600, 0, 600)]
    [InlineData(800, 0, 500, 500)]
    [InlineData(800, 500, 500, 500)]
    public void A_Window_With_A_Height_Has_That(float width, float height, float page, float expected)
    {
        string html = Page("#a{height:100vh}#b{min-height:calc(50vh - 10px)}#c{max-height:10vh;overflow:hidden}#d{position:fixed;bottom:0;height:20px}",
            $"<div id=a></div><div id=b></div><div id=c>{Lines}</div><div id=d></div>");
        using var container = LaidOut(html, new SizeF(width, height), page > 0 ? new SizeF(800, page) : default);

        Assert.Equal(expected, Box(container, "a").Height);
        Assert.Equal(expected / 2 - 10, Box(container, "b").Height);
        Assert.Equal(expected / 10, Box(container, "c").Height, 0.01f);
        Assert.Equal(expected - 20, Box(container, "d").Top);
    }

    /// <summary>The same page can be laid out in one window after the other, whether they have a height or not.</summary>
    [Fact]
    public void The_Window_May_Get_A_Height_And_Lose_It()
    {
        string html = Page(".a{height:100vh;position:relative;overflow:hidden}.b{position:absolute;bottom:0;height:50%}.f{position:fixed;bottom:0;height:20px}",
            $"<div id=a class=a>{Text}<div id=b class=b>Text</div></div>{Text}<div id=f class=f>Foot</div>");
        using var container = LaidOut(html, new SizeF(800, 0));
        var (size, a, b, f) = (container.ActualSize, Box(container, "a"), Box(container, "b"), Box(container, "f"));

        container.MaxSize = new SizeF(800, 600);
        container.PerformLayout();
        Assert.Equal(600, Box(container, "a").Height);
        Assert.Equal((300, 300), (Box(container, "b").Top, Box(container, "b").Height));
        Assert.Equal(580, Box(container, "f").Top);

        container.MaxSize = new SizeF(800, 0);
        container.PerformLayout();
        Assert.Equal((size, a, b, f), (container.ActualSize, Box(container, "a"), Box(container, "b"), Box(container, "f")));
        Assert.True(size.Height < 200, $"The page is {size.Height} pixels tall.");
    }
}
