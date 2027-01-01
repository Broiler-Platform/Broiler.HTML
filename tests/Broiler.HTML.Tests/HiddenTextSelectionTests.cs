using System.Drawing;
using System.Reflection;
using Broiler.HTML.Core.Core;
using Broiler.HTML.Image;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Orchestration;

namespace Broiler.HTML.Tests;

/// <summary>
/// Only text that shows can be selected with the mouse: what is on top, as in a menu, and not what a box cuts off or a closed one
/// holds. And it can be selected where it shows, also if a transform has moved it there.
/// </summary>
/// <remarks>
/// <para>
/// The mouse found the first word of the page that layout has at its place. So a drag over the text below a closed answer, or one
/// over a menu or a dialog, often selected something else, which nobody could see.
/// </para>
/// <para>
/// A character is 10px wide here. Its line is 40px high, and it is in the middle of that and 20px high. The page starts at
/// (20, 20).
/// </para>
/// </remarks>
public sealed class HiddenTextSelectionTests : IDisposable
{
    private const string Lines = "<p>abcd<br>efgh<br>ijkl</p>";
    private const string Menu = "position:absolute;left:20px;top:60px;width:100px;height:40px;";
    private const string CutOff = "<div style=\"height:40px;overflow:hidden\">abcd<br>efgh</div><p>ijkl</p>";
    private const string CutOffAtTheSide = "<div style=\"display:flex\"><div style=\"width:44px;flex:none;overflow:hidden;white-space:nowrap\">abcdefgh</div><div>ijkl</div></div>";
    private const string Closed = "<p>abcd</p><div style=\"height:0;overflow:hidden\"><p>efgh</p></div><p>ijkl</p>";
    private const string Moved = "<div style=\"transform:translate(100px,40px);width:80px\">abcd</div><p>efgh</p>";
    private const string Slides = "<div style=\"width:80px;overflow:hidden\"><div style=\"display:flex;transform:translateX(-80px)\">"
        + "<div style=\"width:80px;flex:none\">abcd</div><div style=\"width:80px;flex:none\">efgh</div><div style=\"width:80px;flex:none\">ijkl</div></div></div><p>mnop</p>";
    private const string CutAway = "<div style=\"clip-path:CLIP\">abcd<br>efgh</div><p style=\"margin-top:-40px\">ijkl</p>";
    private const string Dialog = Lines + "<div style=\"position:fixed;left:50%;top:80px;transform:translate(-50%,-50%);width:100px;height:40px;background:#eee\">xyz</div>";

    private static readonly string Font = "data:font/ttf;base64," + Convert.ToBase64String(RectangleFont.Build(missing: null,
        [.. " abcdefghijklmnopqrstuvwxyz".Select(static character => new RectangleFont.Glyph(character, 500, 0, 0, 200, 500))]));

    private readonly HtmlContainer _container = TestContent.Container();

    public void Dispose() => _container.Dispose();

    /// <summary>The mouse goes from one place to another, and selects what shows there. All text is without its white space.</summary>
    [Theory]

    // On a menu, wherever that is in the page, and on the text beside it.
    [InlineData($"<div style=\"{Menu}background:#eee\">xy</div>{Lines}", 31, 80, 100, 80, "y")]
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee\">xy</div>", 31, 80, 100, 80, "y")]
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee\">xy</div>", 95, 80, 31, 80, "y")]
    [InlineData($"<div style=\"{Menu}z-index:-1\">xy</div><p>ab<br>&nbsp;<br>cd</p>", 31, 80, 41, 80, "y")]
    [InlineData($"<div style=\"{Menu}z-index:-1\">xy</div><p style=\"background:#eee\">ab<br>efgh<br>cd</p>", 31, 80, 51, 80, "fg")]
    [InlineData($"<div style=\"{Menu}z-index:2;background:#eee\">xy</div>{Lines}<div style=\"{Menu}z-index:1;background:#eee\">uv</div>", 31, 80, 100, 80, "y")]
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee\">xy</div>", 31, 40, 31, 120, "bcdefghi")]

    // Through what nobody can see, or what lets the mouse through. And through one without a background, as the text shows through that.
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee;opacity:0\">xy</div>", 31, 80, 51, 80, "fg")]
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee;opacity:0\"><b style=\"position:relative\">xy</b></div>", 31, 80, 51, 80, "fg")]
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee;visibility:hidden\">xy</div>", 31, 80, 51, 80, "fg")]
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee;pointer-events:none\">xy</div>", 31, 80, 51, 80, "fg")]
    [InlineData($"{Lines}<div style=\"{Menu}\"></div>", 31, 80, 51, 80, "fg")]
    [InlineData($"{Lines}<div style=\"{Menu}position:fixed\"></div>", 31, 80, 51, 80, "fg")]

    // Below and beside text that is cut off. There, the text ends where it is cut off.
    [InlineData(CutOff, 31, 80, 51, 80, "jk")]
    [InlineData(CutOff, 31, 40, 51, 80, "bcdefghijk")]
    [InlineData(CutOffAtTheSide, 81, 40, 290, 40, "kl")]
    [InlineData("<p style=\"width:44px;overflow:hidden;white-space:nowrap\">abcdefgh</p>", 31, 40, 290, 40, "bcd")]
    [InlineData("<p style=\"width:44px;overflow:hidden;white-space:nowrap\">abcdefgh</p>", 31, 40, 31, 290, "bcd")]
    [InlineData("<p dir=rtl style=\"width:44px;overflow:hidden;white-space:nowrap\">abcdefgh</p>", 51, 40, 51, 5, "efg")]
    [InlineData("<div style=\"height:60px;overflow:hidden\">abcd<br>efgh<br>ijkl</div>", 31, 40, 31, 290, "bcdefgh")]
    [InlineData("<div style=\"height:60px;overflow:hidden\">abcd<br>efgh<br>ijkl</div>", 31, 40, 31, 105, "bcdefgh")]

    // In a closed box. Its text is not in a selection that goes across it, either.
    [InlineData(Closed, 31, 80, 51, 80, "jk")]
    [InlineData(Closed, 31, 40, 51, 80, "bcdijk")]
    [InlineData(Closed, 51, 80, 31, 40, "bcdijk")]
    [InlineData("<p>abcd</p><div style=\"height:0;overflow:hidden;position:relative\"><p style=\"position:absolute\">efgh</p></div><p>ijkl</p>", 31, 40, 51, 80, "bcdijk")]
    [InlineData("<p>abcd</p><div style=\"height:0;overflow:hidden\"><p style=\"position:absolute;left:100px\">efgh</p></div><p>ijkl</p>", 31, 40, 51, 80, "bcdefghijk")]
    [InlineData("<p>abcd</p><div style=\"height:0\"><p>efgh</p></div>", 31, 80, 51, 80, "fg")]

    // Where a transform has moved it to, and not where it was before.
    [InlineData(Moved, 131, 80, 151, 80, "bc")]
    [InlineData(Moved, 31, 80, 51, 80, "fg")]
    [InlineData(Moved, 131, 80, 290, 80, "bcd")]
    [InlineData("<div style=\"transform:scale(2);transform-origin:0 0;width:80px\">abcd</div>", 41, 60, 81, 60, "bc")]
    [InlineData("<div style=\"transform:rotate(90deg);transform-origin:0 0;position:absolute;left:100px;top:0\">abcd</div>", 80, 11, 80, 31, "bc")]
    [InlineData("<div style=\"position:relative;left:100px;top:40px;background:#eee;width:80px\">abcd</div><p>efghijklmnopqrst</p>", 131, 80, 151, 80, "bc")]
    [InlineData(Dialog, 111, 80, 290, 80, "ijklx")]
    [InlineData(Dialog, 111, 80, 195, 95, "yz")]
    [InlineData(Dialog, 31, 80, 51, 80, "fg")]

    // In a row of slides, of which one is in the frame.
    [InlineData(Slides, 31, 40, 51, 40, "fg")]
    [InlineData(Slides, 31, 40, 290, 40, "fgh")]
    [InlineData(Slides, 31, 80, 5, 40, "efghijklm")]

    // What a clip-path cuts away.
    [InlineData(CutAway, 31, 80, 51, 80, "jk", "inset(0 0 40px 0)")]
    [InlineData(CutAway, 31, 80, 51, 80, "jk", "polygon(0 0, 100% 0, 100% 50%, 0 50%)")]
    [InlineData(CutAway, 31, 40, 51, 40, "bc", "polygon(0 0, 100% 0, 100% 50%, 0 50%)")]
    [InlineData(CutAway, 31, 80, 51, 80, "jk", "circle(40px at 20px 0)")]
    public void Only_What_Shows_Is_Selected(string html, float fromX, float fromY, float x, float y, string expected, string clip = "")
    {
        Open(html.Replace("CLIP", clip));
        Drag(new PointF(fromX, fromY), new PointF(x, y));

        Assert.Equal(expected, SelectedText());
    }

    /// <summary>A host shows by this where there is text to select.</summary>
    [Theory]
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee\">xy</div>", 31, 80, true)]
    [InlineData($"{Lines}<div style=\"{Menu}background:#eee\">xy</div>", 55, 80, false)]
    [InlineData($"{Lines}<div style=\"{Menu}background:linear-gradient(red,blue)\"></div>", 31, 80, false)]
    [InlineData($"{Lines}<svg style=\"{Menu}\"></svg>", 31, 80, false)]
    [InlineData($"{Lines}<div style=\"{Menu}\"><div style=\"height:20px;background:#eee\"></div></div>", 31, 75, false)]
    [InlineData($"{Lines}<div style=\"{Menu}\"><div style=\"height:20px;background:#eee\"></div></div>", 31, 85, true)]
    [InlineData("<div style=\"height:40px;overflow:hidden\">abcd<br>efgh</div>", 31, 80, false)]
    [InlineData(Moved, 31, 40, false)]
    [InlineData(Moved, 131, 80, true)]
    [InlineData(CutAway, 31, 40, false)]
    public void Text_Is_Found_Only_Where_It_Shows(string html, float x, float y, bool isFound)
    {
        Open(html.Replace("CLIP", "inset(0 0 100% 0)"));

        Assert.Equal(isFound, _container.HasSelectableTextAt(new PointF(x, y)));
    }

    /// <summary>All of the page is selected without the closed boxes on it, and copied so.</summary>
    [Fact]
    public void Closed_Boxes_Are_Not_Copied()
    {
        Open(Closed);
        _container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);

        Assert.Equal("abcdijkl", SelectedText());
        object? handler = typeof(HtmlContainerInt).GetField("_selectionHandler", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_container.HtmlContainerInt);
        string copy = Assert.IsType<string>(Assert.IsAssignableFrom<ISelectionHandler>(handler).GetSelectedHtml());
        Assert.Contains("ijkl", copy);
        Assert.DoesNotContain("efgh", copy);
    }

    /// <summary>A header that sticks to the window hides the page behind it. The page goes on beside it, and a drag from it goes on when the page is scrolled.</summary>
    [Fact]
    public void A_Header_Hides_The_Page_Behind_It()
    {
        Open("<div style=\"position:sticky;top:0;width:100px;background:#eee\">xy</div><p>" + string.Join("<br>", Enumerable.Range(0, 20).Select(static _ => "abcdefghijklmnop")) + "</p>");
        _container.ScrollOffset = new PointF(0, -100);

        // The fourth line is behind the header, half of it.
        Drag(new PointF(31, 20), new PointF(51, 20));
        Assert.Equal("y", SelectedText());
        Assert.False(_container.HasSelectableTextAt(new PointF(61, 15)));
        Drag(new PointF(131, 15), new PointF(151, 15));
        Assert.Equal("lm", SelectedText());

        _container.HandleMouseDown(new PointF(31, 20));
        _container.ScrollOffset = new PointF(0, -200);
        _container.HandleMouseMove(new PointF(51, 20), leftButton: true);
        Assert.Equal("y", SelectedText());
    }

    /// <summary>The mouse shows that there is a link in such a header, and on text.</summary>
    [Fact]
    public void The_Cursor_Goes_By_What_Shows()
    {
        Open("<div style=\"position:sticky;top:0;width:100px;background:#eee\">xy <a href=\"/next\">link</a></div>" + Lines + "<div style=\"height:900px\"></div>");
        _container.ScrollOffset = new PointF(0, -60);

        Assert.Equal((GraphicsCursor.IBeam, GraphicsCursor.Hand, GraphicsCursor.Default, GraphicsCursor.IBeam), (At(25, 20), At(55, 20), At(110, 20), At(25, 60)));

        GraphicsCursor At(float x, float y)
        {
            GraphicsCursor cursor = default;
            _container.HtmlContainerInt.HandleMouseMove(new ControlAdapter(new PointF(x, y), leftMouseButton: false, rightMouseButton: false, cursorChanged: shown => cursor = shown), new PointF(x, y));
            return cursor;
        }
    }

    private void Open(string html)
    {
        string family = "Letters" + Guid.NewGuid().ToString("N")[..8];
        _container.MaxSize = new SizeF(300, 300);
        Assert.Empty(TestContent.Render(_container, $$"""
            <!DOCTYPE html><html><head><meta charset="utf-8"><style>
            @font-face { font-family: "{{family}}"; src: url({{Font}}); }
            body { margin: 20px; font: 20px/40px {{family}}; }
            p { margin: 0; }
            </style></head><body>{{html}}</body></html>
            """, "https://example.test/"));
    }

    private void Drag(PointF from, PointF to)
    {
        _container.HandleMouseDown(from);
        _container.HandleMouseMove(to, leftButton: true);
        _container.HandleMouseUp(to);
    }

    private string SelectedText() => string.Concat((_container.GetSelectedText() ?? "").Where(static character => !char.IsWhiteSpace(character)));
}
