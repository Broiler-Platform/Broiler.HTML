using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// What is positioned in a link or another inline element, such as a badge or a menu, is placed from the beginning of the element's first line to the end
/// of its last one (CSS 2.1 §10.1), whatever stands on the lines, and whichever blocks are in it.
/// </summary>
/// <remarks>
/// Layout knows neither the blocks nor an element with nothing else in it. The badge of a card that is a link was at the top of the page. All places are
/// those in Chromium with the same font.
/// </remarks>
public sealed class InlineFrameTests
{
    private const int Width = 200, Height = 120;

    /// <summary>What stands in the element: a word and one more, words on two lines, a high one, an icon in a box of its own, and a card and one more.</summary>
    private static readonly Dictionary<char, string> Contents = new()
    {
        ['A'] = Word(40), ['B'] = Word(30), ['W'] = Word(150) + " " + Word(60), ['H'] = Word(20, 36), ['I'] = $"<span style=\"display:inline-block\">{Word(20, 12)}</span>",
        ['C'] = "<div style=\"height:30px\"></div>", ['D'] = "<div style=\"height:12px\"></div>",
    };

    /// <summary>Its first corner, its last one, and below it.</summary>
    private static readonly string[] Places = ["left:0;top:0", "right:0;bottom:0", "left:0;top:100%"];

    /// <param name="content">What is in the element, with a <c>*</c> for the badge.</param>
    /// <param name="atStart">The three places of the badge if the element is the first on its line, 25 pixels down the page.</param>
    /// <param name="behind">The same behind a word 33 pixels wide.</param>
    [Theory]
    [InlineData("*", "0 25, -20 17, 0 25", "33 25, 13 36, 33 44")]
    [InlineData("*C", "0 25, 180 47, 0 55", "33 25, 180 67, 33 75")]
    [InlineData("C*", "0 25, 180 47, 0 55", "33 25, 180 67, 33 75")]
    [InlineData("*CD", "0 25, 180 59, 0 67", "33 25, 180 79, 33 87")]
    [InlineData("C*D", "0 25, 180 59, 0 67", "33 25, 180 79, 33 87")]
    [InlineData("*A", "0 25, 20 36, 0 44", "33 25, 53 36, 33 44")]
    [InlineData("A*", "0 25, 20 36, 0 44", "33 25, 53 36, 33 44")]
    [InlineData("A*B", "0 25, 50 36, 0 44", "33 25, 83 36, 33 44")]
    [InlineData("*AC", "0 25, 180 67, 0 75", "33 25, 180 67, 33 75")]
    [InlineData("AC*", "0 25, 180 67, 0 75", "33 25, 180 67, 33 75")]
    [InlineData("CA*", "0 25, 20 66, 0 74", "33 25, 20 86, 33 94")]
    [InlineData("<i>*</i>C", "0 25, 180 47, 0 55", "33 25, 180 67, 33 75")]
    [InlineData("<i>*</i>", "0 25, -20 17, 0 25", "33 25, 13 36, 33 44")]
    [InlineData("<div style=\"height:30px\">*</div>", "0 25, 180 47, 0 55", "33 25, 180 67, 33 75")]
    [InlineData(" * ", "0 25, -20 17, 0 25", "33 25, 13 36, 33 44")]
    [InlineData("*<div style=\"display:none\">x</div>", "0 25, -20 17, 0 25", "33 25, 13 36, 33 44")]
    [InlineData("W*", "0 25, 40 56, 0 64", "33 25, 40 56, 33 64")]
    [InlineData("*<br>A", "0 25, 20 56, 0 64", "33 25, 20 56, 33 64")]
    [InlineData("<b><i>A</i></b>*C", "0 25, 180 67, 0 75", "33 25, 180 67, 33 75")]
    [InlineData("*H", "0 48, 0 58, 0 66", "33 48, 33 58, 33 66")]
    [InlineData("H*", "0 48, 0 58, 0 66", "33 48, 33 58, 33 66")]
    [InlineData("*I", "0 25, 0 36, 0 44", "33 25, 33 36, 33 44")]
    [InlineData(" *A", "0 25, 20 36, 0 44", "33 25, 62 36, 33 44")]
    [InlineData("<span style=\"display:inline-block\">*<div>A</div></span>", "0 25, 20 36, 0 44", "33 25, 53 36, 33 44")]
    public void It_Is_All_Of_The_Element(string content, string atStart, string behind)
    {
        AssertPlaces("<div style=\"height:25px\"></div>*", "position:relative", content, atStart);
        AssertPlaces($"<div style=\"height:25px\"></div>{Word(33)}*", "position:relative", content, behind);
    }

    /// <summary>An element that ends with a card ends at the beginning of the next line, if there is something on that.</summary>
    /// <param name="page">What is around the element.</param>
    [Theory]
    [InlineData("*B", "*C", "0 25, -20 66, 0 74")]
    [InlineData("*B", "A*C", "0 25, -20 86, 0 94")]
    [InlineData("*B", "*CA", "0 25, 20 66, 0 74")]
    [InlineData("*<br>B", "*CA", "0 25, 20 66, 0 74")]
    [InlineData("*B", "A*<br>", "0 25, 20 36, 0 44")]
    [InlineData("*DB", "*C", "0 25, 180 47, 0 55")]
    [InlineData("*D", "*C", "0 25, 180 47, 0 55")]
    public void It_Ends_Where_The_Text_Goes_On(string page, string content, string places) =>
        AssertPlaces($"<div style=\"height:25px\"></div>{page}", "position:relative", content, places);

    /// <summary>A block that is a part of the height of the box stands in there itself, and not in a copy of the element.</summary>
    [Fact]
    public void It_Is_Around_A_Part_Of_The_Height() =>
        AssertPlaces("<div style=\"height:80px\">*</div>", "position:relative", "A*<div style=\"height:50%\"></div>", "0 0, 180 52, 0 60");

    /// <summary>Lines are aligned after layout has filled them. The blank in front of the badge belongs to the element.</summary>
    [Theory]
    [InlineData("right", "*", "200 25, 180 36, 200 44")]
    [InlineData("right", " *A", "150 25, 180 36, 150 44")]
    [InlineData("right", "A*", "160 25, 180 36, 160 44")]
    [InlineData("center", "*", "117 25, 97 36, 117 44")]
    [InlineData("center", " *A", "92 25, 122 36, 92 44")]
    [InlineData("center", "*A", "97 25, 117 36, 97 44")]
    public void It_Is_Where_The_Line_Is(string align, string content, string places) =>
        AssertPlaces($"<div style=\"height:25px\"></div><div style=\"text-align:{align}\">{Word(33)}*</div>", "position:relative", content, places);

    /// <summary>The padding of the element belongs to it, but its border and its margin do not.</summary>
    [Theory]
    [InlineData("border:2px solid;padding:3px 5px", "A*", "2 22, 32 39, 2 47")]
    [InlineData("border:2px solid;padding:3px 5px", "A*<br>A", "2 22, 25 59, 2 67")]
    [InlineData("border:2px solid;padding:3px 5px", "A*CA", "2 22, 25 89, 2 97")]
    [InlineData("border:2px solid;padding:3px 5px;left:9px;top:4px", "A*", "11 26, 41 43, 11 51")]
    [InlineData("border:2px solid;padding:3px 5px;left:9px;top:4px", "A*CA", "11 26, 34 93, 11 101")]
    [InlineData("margin:0 7px", "A*CA", "7 25, 20 86, 7 94")]
    public void It_Is_Inside_The_Border(string style, string content, string places) =>
        AssertPlaces("<div style=\"height:25px\"></div>*", $"position:relative;{style}", content, places);

    /// <summary>
    /// The margin of a card is in front of its link if a block is beside that, and in the link if not (CSS 2.1 §8.3.1): then a badge is above the card. It
    /// is the same for a badge behind the card and for one in it.
    /// </summary>
    [Theory]
    [InlineData("*", "5 5, 175 37, 5 45")]
    [InlineData("*A", "5 5, -15 56, 5 64")]
    [InlineData("*A<br>", "5 5, -15 56, 5 64")]
    [InlineData("*C", "5 15, 175 37, 5 45")]
    [InlineData("C*", "5 45, 175 67, 5 75")]
    [InlineData("C*A", "5 45, -15 86, 5 94")]
    [InlineData("C *C", "5 45, 175 67, 5 75")]
    [InlineData("C<br>*", "5 55, 175 87, 5 95")]
    [InlineData("A<br>*C", "5 25, 175 57, 5 65")]
    [InlineData("CA*", "45 35, 175 87, 45 95")]
    [InlineData("<b>C</b>*", "5 35, 175 67, 5 75")]
    [InlineData("*<b>C</b>", "5 5, 175 37, 5 45")]
    [InlineData("<p></p>*", "5 21, 175 43, 5 51")]
    [InlineData("<div style=\"display:none\">x</div>*", "5 5, 175 37, 5 45")]
    [InlineData("<b style=\"float:left;width:9px;height:9px\"></b>*C", "14 15, 175 37, 14 45")]
    public void The_Margin_Of_A_Card_Is_In_Front_Of_Its_Link_Beside_A_Block(string page, string places)
    {
        AssertPlaces($"<div style=\"padding:5px\">{page}</div>", "position:relative", "<div style=\"margin-top:10px;height:30px\"></div>*", places);
        AssertPlaces($"<div style=\"padding:5px\">{page}</div>", "position:relative", "<div style=\"margin-top:10px;height:30px\">*</div>", places);
    }

    /// <summary>It is as far up or down as the text of the element is, as in a footnote.</summary>
    [Theory]
    [InlineData("ab<sup>*</sup>", "19 27, 23 34, 19 42")]
    [InlineData("ab<sup><b>*</b></sup>", "19 27, 23 34, 19 42")]
    [InlineData("ab<sub>*</sub>", "19 32, 23 39, 19 47")]
    [InlineData("ab<span style=\"vertical-align:6px\">*</span>", "19 25, 28 36, 19 44")]
    public void It_Is_Raised_With_The_Text(string page, string places) =>
        AssertPlaces($"<div style=\"height:25px\"></div>{page}", "position:relative", "abc*", places);

    /// <summary>An inline block that the element is in is put on its line later. Here that is beside a high word.</summary>
    [Theory]
    [InlineData("<div style=\"display:inline-block\">*</div>", "*", "9 60, -11 52, 9 60")]
    [InlineData("<div style=\"display:inline-block\">*</div>", "abcd*", "9 47, 27 57, 9 65")]
    [InlineData("<div style=\"display:inline-block\">x<div>x</div>*</div>", "abcd*", "9 47, 27 57, 9 65")]
    public void It_Is_On_The_Line_Of_An_Inline_Block(string page, string content, string places) =>
        AssertPlaces(Word(9, 60) + page, "position:relative", content, places);

    /// <summary>What is fixed is placed in the window, whatever is around it.</summary>
    [Fact]
    public void What_Is_Fixed_Is_Not_In_It() =>
        Assert.Equal(PointF.Empty, PlaceOf($"<div style=\"height:25px\"></div><a style=\"position:relative\">{Word(40)}<b id=p style=\"position:fixed;left:0;top:0;width:9px;height:9px\"></b></a>").Location);

    /// <summary>What stands beside the element does not matter to it. Layout puts the text too low beside an icon in a box, and the badge is with the text.</summary>
    [Fact]
    public void It_Stays_With_The_Text()
    {
        using var container = LaidOut($"<a style=\"position:relative\">abc{Badge("left:0;top:0")}</a><span style=\"display:inline-block\">{Word(20, 30)}</span>", Width);

        Assert.Equal(container.CreateDisplayList().Items.OfType<DrawTextItem>().Single().Bounds.Top, container.GetElementRectangle("p")!.Value.Top, 1f);
    }

    /// <summary>What moves the element moves the badge.</summary>
    [Theory]
    [InlineData("*C", "9 29, 189 51, 9 59")]
    [InlineData("A*", "9 29, 29 40, 9 48")]
    [InlineData("AC*", "9 29, 189 71, 9 79")]
    [InlineData("*<br>A", "9 29, 29 60, 9 68")]
    public void It_Moves_With_The_Element(string content, string places) =>
        AssertPlaces("<div style=\"height:25px\"></div>*", "position:relative;left:9px;top:4px", content, places);

    /// <summary>So does what moves another element around it.</summary>
    [Theory]
    [InlineData("left:9px;top:4px", "*C", "14 35, 194 57, 14 65")]
    [InlineData("left:9px;top:4px", "A*", "14 35, 34 46, 14 54")]
    [InlineData("left:9px;top:4px", "A*CA", "14 35, 34 96, 14 104")]
    [InlineData("", "A*", "5 31, 25 42, 5 50")]
    [InlineData("", "A*CA", "5 31, 25 92, 5 100")]
    public void It_Moves_With_The_Element_Around_It(string style, string content, string places) =>
        AssertPlaces("<div style=\"height:25px\"></div><b style=\"position:relative;left:5px;top:6px\">*</b>", $"position:relative;{style}", content, places);

    /// <summary>So does what is around it, after that has been laid out.</summary>
    [Theory]
    [InlineData("*C", "25 45, 155 67, 25 75")]
    [InlineData("A*", "25 50, 45 61, 25 69")]
    [InlineData("C*D", "25 39, 155 73, 25 81")]
    public void It_Moves_With_What_Is_Around_It(string content, string places) => AssertPlaces(
        "<div style=\"display:flex;height:120px;align-items:center;justify-content:center\"><div style=\"width:150px\">*</div></div>", "position:relative", content, places);

    /// <summary>A badge that the page does not give a place across is where it stands, and a picture is as wide as a part of the element.</summary>
    [Fact]
    public void One_Of_Both_May_Be_Open()
    {
        const string picture = "<img id=p src=\"data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2220%22 height=%2210%22/%3E\" style=\"position:absolute;{0}\">";

        Assert.Equal(new RectangleF(49, 35, 20, 10), Rounded(PlaceOf("<div style=\"height:25px\"></div>" + $"<a style=\"position:relative;left:9px;top:4px\">{Contents['A']}{string.Format(picture, "top:5px")}{Contents['C']}</a>")));
        Assert.Equal(new RectangleF(100, 25, 100, 50), Rounded(PlaceOf("<div style=\"height:25px\"></div>" + $"<a style=\"position:relative\">{string.Format(picture, "right:0;top:0;width:50%")}{Contents['C']}</a>")));
        Assert.Equal(new RectangleF(100, 45, 75, 38), Rounded(PlaceOf(
            "<div style=\"display:flex;height:120px;align-items:center;justify-content:center\"><div style=\"width:150px\">" + $"<a style=\"position:relative\">{Contents['C']}{string.Format(picture, "right:0;top:0;width:50%")}</a></div></div>")));
        Assert.Equal(new RectangleF(90, 35, 20, 10), Rounded(PlaceOf("<div style=\"height:25px\"></div>" + $"<a style=\"position:relative\">{Contents['C']}{string.Format(picture, "left:0;right:0;top:0;bottom:0;margin:auto")}</a>")));
    }

    /// <summary>The page can be laid out again, in a window that is less wide.</summary>
    [Fact]
    public void It_Is_Found_Again()
    {
        using var container = LaidOut($"{Word(150)} {Word(60)}<a style=\"position:relative\">{Badge("right:0;bottom:0")}{Contents['C']}</a>", 300);
        Assert.Equal(new PointF(280, 42), Rounded(container.GetElementRectangle("p")!.Value).Location);

        container.MaxSize = new SizeF(Width, Height);
        container.PerformLayout();
        Assert.Equal(new PointF(180, 62), Rounded(container.GetElementRectangle("p")!.Value).Location);
    }

    private const string Anchor = "<div style=\"position:absolute;left:10px;top:4px;width:20px;height:6px;anchor-name:--a\"></div>";

    /// <summary>
    /// A box with its place, and maybe its size, from an anchor in the same element. The anchor is laid out again when all is where it stays, and
    /// the box, which goes by it, had no size after that.
    /// </summary>
    [Theory]
    [InlineData("position-area:bottom right;place-self:stretch", "30 35 30 9")]
    [InlineData("position-area:bottom left;place-self:stretch", "0 35 10 9")]
    [InlineData("position-area:bottom right;width:100%;height:100%", "30 35 30 9")]
    [InlineData("position-area:bottom right;width:12px;height:8px", "30 35 12 8")]
    [InlineData("left:anchor(right);top:anchor(bottom);width:12px;height:8px", "30 35 12 8")]
    public void A_Box_In_It_Goes_By_An_Anchor(string style, string expected)
    {
        string box = $"<div id=p style=\"position:absolute;position-anchor:--a;{style}\"></div>";
        AssertAnchored($"<div style=\"height:25px\"></div><a style=\"position:relative\">{Word(60)}{Anchor}{box}</a>", expected);
    }

    /// <summary>Boxes that are anchored elsewhere are placed once more with those in an element, and stay as they are.</summary>
    [Theory]
    [InlineData("position-area:bottom right;place-self:stretch;padding:10%")]
    [InlineData("position-area:bottom right;place-self:stretch;margin:5%")]
    [InlineData("position-area:bottom right;width:50%;height:20px;padding:5%")]
    [InlineData("position-area:right;padding:10%")]
    public void An_Anchored_Box_Elsewhere_Stays(string style)
    {
        string page = $"<div style=\"position:relative;width:100px;height:60px\">{Anchor}<div id=p style=\"position:absolute;position-anchor:--a;{style}\"></div></div>";
        var alone = AnchoredPlaceOf(page);
        Assert.Equal(alone, AnchoredPlaceOf(page + $"<a style=\"position:relative\">{Word(60)}<b style=\"position:absolute;left:0;top:0\">x</b></a>"));
    }

    private static void AssertAnchored(string body, string expected)
    {
        var found = AnchoredPlaceOf(body);
        float[] wanted = [.. expected.Split(' ').Select(float.Parse)];
        float[] places = [found.X, found.Y, found.Width, found.Height];
        Assert.True(places.Zip(wanted).All(static pair => Math.Abs(pair.First - pair.Second) <= 1.1), $"The box is at {found} instead of {expected}.");
    }

    private static RectangleF AnchoredPlaceOf(string body)
    {
        using var container = new HtmlContainer { MaxSize = new SizeF(Width, Height), PlacesAnchoredBoxes = true };
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><html><body style=\"margin:0;font:16px/20px monospace\">{body}</body></html>");
        container.PerformLayout();
        return container.GetElementRectangle("p")!.Value;
    }

    private static void AssertPlaces(string page, string style, string content, string places)
    {
        foreach (var (place, expected) in Places.Zip(places.Split(", ")))
        {
            var found = PlaceOf(Filled(page).Replace("*", $"<a style=\"{style}\">{Filled(content).Replace("*", Badge(place))}</a>"));
            int[] wanted = [.. expected.Split(' ').Select(int.Parse)];

            Assert.True(
                Math.Abs(found.X - wanted[0]) <= 1.1 && Math.Abs(found.Y - wanted[1]) <= 1.1, $"With {place}, the badge is at {found.X} {found.Y} instead of {expected}.");
        }
    }

    private static string Filled(string text) => string.Concat(text.Select(static part => Contents.GetValueOrDefault(part, part.ToString())));

    private static string Word(int width, int height = 10) => $"<i style=\"display:inline-block;width:{width}px;height:{height}px\"></i>";

    private static string Badge(string place) => $"<div id=p style=\"position:absolute;width:20px;height:8px;{place}\"></div>";

    private static RectangleF Rounded(RectangleF place) => Rectangle.Round(place);

    private static RectangleF PlaceOf(string body)
    {
        using var container = LaidOut(body, Width);
        return container.GetElementRectangle("p")!.Value;
    }

    private static HtmlContainer LaidOut(string body, int width)
    {
        var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(width, Height) };
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><html><body style=\"margin:0;font:16px/20px 'Courier New','Liberation Mono',monospace\">{body}</body></html>");
        container.PerformLayout();
        return container;
    }
}
