using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// <c>visibility: hidden</c> keeps a box from painting itself and nothing more (CSS 2.1 §11.2): what it holds
/// that is visible paints as it would in a visible box, inside the same clips, transforms and effects.
/// </summary>
/// <remarks>
/// A hidden box took a way of its own through the painter. The text of its lines was dropped whole, and with
/// it whatever its blocks held besides backgrounds: floats, tables, inline blocks. Text was never looked at
/// by itself, so a hidden word in a visible paragraph was painted.
/// </remarks>
public sealed class VisibilityPaintTests
{
    private const string Hidden = "visibility:hidden", Visible = "visibility:visible";

    /// <summary>Every "yes" is painted and no "no" is.</summary>
    [Theory]
    [InlineData("<p style=\"H\">no <span style=\"V\">yes</span> no</p>")]
    [InlineData("<p>yes <span style=\"H\">no</span> yes</p>")]
    [InlineData("<p style=\"H\">no <b>no <i style=\"V\">yes</i></b></p>")]
    [InlineData("<div style=\"H\">no<div style=\"V\">yes</div></div>")]
    [InlineData("<div style=\"H\">no<div style=\"V\">yes<div style=\"H\">no<b style=\"V\">yes</b></div></div></div>")]
    [InlineData("<div style=\"H\">no<div style=\"V;float:right\">yes</div></div>")]
    [InlineData("<div style=\"H\">no<span style=\"V;display:inline-block\">yes</span></div>")]
    [InlineData("<div style=\"H\"><div>no<div style=\"V;position:absolute;top:60px\">yes</div></div></div>")]
    [InlineData("<div style=\"H;display:flex\"><div>no</div><div style=\"V\">yes</div></div>")]
    [InlineData("<table style=\"H\"><tr><td>no</td><td style=\"V\">yes</td></tr></table>")]
    [InlineData("<ul style=\"H;list-style:none\"><li>no</li><li style=\"V\">yes</li></ul>")]
    [InlineData("<style>p::before{content:'yes';V}</style><p style=\"H\">no</p>")]
    [InlineData("<div style=\"H;opacity:0\">no<div style=\"V\">no</div></div>")]
    public void Each_Word_Is_Painted_As_Its_Own_Box_Says(string body)
    {
        using var container = TiledPaint.Lay(Fill(body), 300, 200);

        var words = container.CreateDisplayList().Items.OfType<DrawTextItem>().Select(static item => item.Text).ToList();

        Assert.DoesNotContain("no", words);
        Assert.Equal(body.Split("yes").Length - 1, words.Count(static word => word == "yes"));
    }

    /// <summary>A decoration belongs to the words it is under.</summary>
    [Fact]
    public void A_Hidden_Link_Is_Not_Underlined_And_A_Visible_One_Is()
    {
        using var container = TiledPaint.Lay(Fill("<p style=\"H\"><u>no</u> <u style=\"V\">yes</u></p>"), 300, 200);
        var items = container.CreateDisplayList().Items;

        var word = Assert.Single(items.OfType<DrawTextItem>(), static item => item.Text == "yes").Bounds;
        var line = Assert.Single(items, item => item is FillRectItem or DrawLineItem && item.Bounds.Width > 0).Bounds;
        Assert.InRange(line.Left, word.Left - 1f, word.Left + 1f);
        Assert.InRange(line.Right, word.Right - 1f, word.Right + 1f);
    }

    /// <summary>
    /// Nothing of the hidden box itself shows, neither its background nor its border, shadow, outline or picture.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"H;width:60px;height:30px;background:red;border:4px solid red;outline:3px solid red;box-shadow:0 0 0 5px red\"></div>")]
    [InlineData("<span style=\"H;background:red;border:4px solid red;outline:3px solid red\">no</span>")]
    [InlineData("<svg style=\"H\" width=\"60\" height=\"30\"><rect width=\"60\" height=\"30\" fill=\"red\"/></svg>")]
    [InlineData("<table style=\"H\"><colgroup style=\"background:red\"><col></colgroup><tr style=\"background:red\"><td>no</td></tr></table>")]
    [InlineData("<div style=\"H;height:30px;background:linear-gradient(red,red);transform:rotate(9deg);filter:invert(1);opacity:.5\"></div>")]
    public void Nothing_Of_The_Hidden_Box_Itself_Is_Painted(string body)
    {
        using var container = TiledPaint.Lay(Fill(body), 120, 80);
        using var paint = TiledPaint.Of(container, 120, 80, tiles: 1);

        for (int y = 0; y < 80; y++)
        {
            for (int x = 0; x < 120; x++)
                Assert.Equal(BColor.White, paint.Image.GetPixel(x, y));
        }
    }

    /// <summary>The visible content of a hidden box is where, and as, it is in a visible one.</summary>
    [Theory]
    [InlineData("transform:translate(30px,10px)")]
    [InlineData("transform:rotate(20deg)")]
    [InlineData("opacity:.5")]
    [InlineData("filter:invert(1)")]
    [InlineData("mix-blend-mode:multiply")]
    [InlineData("overflow:hidden;width:20px;height:12px")]
    [InlineData("clip-path:inset(0 0 10px 0);width:60px")]
    [InlineData("position:relative;left:12px;opacity:.5")]
    public void Its_Effects_Apply_To_The_Visible_Content(string style)
    {
        const string content = "<div style=\"V;width:60px;height:30px;background:#c6f\"></div>";

        var expected = Pixels($"<div style=\"margin:20px;{style}\">{content}</div>");

        Assert.Equal(expected, Pixels($"<div style=\"margin:20px;H;{style}\">{content}</div>"));
        Assert.NotEqual(expected, Pixels($"<div style=\"margin:20px\">{content}</div>"));

        static byte[] Pixels(string body)
        {
            using var container = TiledPaint.Lay(Fill($"<div style=\"background:#ff0;height:120px;padding-top:1px\">{body}</div>"), 160, 120);
            using var paint = TiledPaint.Of(container, 160, 120, tiles: 1);
            return paint.Image.PixelBytes.ToArray();
        }
    }

    /// <summary>What is painted can be selected and copied, and what is not cannot.</summary>
    [Fact]
    public void Only_Visible_Words_Are_Selected()
    {
        using var container = TiledPaint.Lay(
            Fill("<p style=\"H\">no <span style=\"V\">yes</span> no</p><p>yes <span style=\"H\">no</span> yes</p>"), 300, 200);

        foreach (var word in Words(container.LatestFragmentTree!))
            Assert.Equal(word.Text == "yes", container.HasSelectableTextAt(new PointF(word.X + word.Width / 2, word.Y + word.Height / 2)));

        container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);

        Assert.Equal(["yes", "yes", "yes"], container.GetSelectedText()!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(3, container.CreateDisplayList().Items.OfType<FillRectItem>().Count());

        static IEnumerable<InlineFragment> Words(Fragment fragment) =>
            (fragment.Lines ?? []).SelectMany(static line => line.Inlines).Where(static word => word.Text is "yes" or "no")
                .Concat(fragment.Children.SelectMany(Words));
    }

    /// <summary>A visible field in a hidden box takes a click; a hidden one in a visible box does not.</summary>
    [Theory]
    [InlineData(Hidden, Visible, true)]
    [InlineData(Visible, Hidden, false)]
    public void Only_A_Visible_Field_Takes_A_Click(string outer, string inner, bool takesClick)
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"{outer}\"><input style=\"{inner};display:block;width:80px;height:20px\" value=\"text\"></div>", 300, 200);

        Assert.Equal(takesClick, container.GetEditableInputAtDocumentPoint(new PointF(40, 10)) is not null);
    }

    private static string Fill(string body) => body
        .Replace("\"H", "\"" + Hidden).Replace(";H", ";" + Hidden)
        .Replace("\"V", "\"" + Visible).Replace(";V", ";" + Visible);
}
