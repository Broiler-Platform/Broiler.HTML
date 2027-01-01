using System.Drawing;
using System.Reflection;
using Broiler.HTML.Core.Core;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A selection goes on where the mouse is beside the text: between its lines, in a margin, in a column that is shorter than the
/// one beside it. There, the closest line counts, and on that the place of the mouse.
/// </summary>
/// <remarks>
/// <para>
/// It jumped to the end of the line above as soon as the mouse was between two lines. And the line was the last one on the page
/// that starts above the mouse, whatever column or cell that is in, so that often nothing was selected.
/// </para>
/// <para>
/// A character is 10px wide here. Its line is 40px high, and it is in the middle of that and 20px high. The page starts at
/// (20, 20).
/// </para>
/// </remarks>
public sealed class SelectionBesideTextTests : IDisposable
{
    private const string TwoLines = "<p>abcd efgh<br>ijkl mnop</p>";
    private const string TwoParagraphs = "<p>abcd</p><p style=\"margin-top:40px\">efgh</p>";
    private const string Columns = "<div style=\"display:flex;gap:40px\"><div style=\"width:80px\">abcd<br>efgh</div><div style=\"width:80px\">ijkl</div></div>";
    private const string ShiftedColumns = "<div style=\"display:flex;align-items:flex-start;gap:40px\"><div style=\"width:80px\">abcd</div><div style=\"width:80px\">efgh<br>ijkl</div></div>";
    private const string Grid = "<div style=\"display:grid;grid-template-columns:80px 80px;gap:40px\"><div>abcd</div><div>efgh</div><div>ijkl</div><div>mnop</div></div>";
    private const string SetInColumns = "<div style=\"column-count:2;column-gap:40px;width:200px\"><p>abcd<br>efgh</p><p>ijkl</p></div>";
    private const string Table = "<table style=\"border-spacing:20px\"><tr><td>ab<td>cd<tr><td>ef<td style=\"height:120px\">gh</table>";
    private const string Box = "<p>ab <span style=\"display:inline-block;padding:10px\">cd</span> ef</p>";
    private const string Float = "<div style=\"float:left;width:60px\">ab</div><p style=\"margin-left:100px\">cd<br>ef</p>";
    private const string Floats = "<div style=\"float:left;width:80px\">abcd<br>efgh</div><div style=\"float:left;width:80px;margin-left:40px\">ijkl</div>";
    private const string Vertical = "<div style=\"writing-mode:vertical-rl;width:160px;height:100px;margin-left:40px\">abcd efgh<br>ijkl mnop</div>";

    private static readonly string Font = "data:font/ttf;base64," + Convert.ToBase64String(RectangleFont.Build(missing: null,
        [.. " abcdefghijklmnopqrstuvwxyz".Select(static character => new RectangleFont.Glyph(character, 500, 0, 0, 200, 500))]));

    private readonly HtmlContainer _container = TestContent.Container();

    public void Dispose() => _container.Dispose();

    /// <param name="html">The page.</param>
    /// <param name="from">The character that the mouse goes down on, at its left side.</param>
    /// <param name="x">Where the mouse goes from there.</param>
    /// <param name="y">Where the mouse goes from there.</param>
    /// <param name="expected">What is selected then, without its white space.</param>
    [Theory]

    // Between two lines, and above and below the letters of the first and the last one.
    [InlineData(TwoLines, 'c', 83, 57, "cde")]
    [InlineData(TwoLines, 'c', 83, 63, "cdefghijklm")]
    [InlineData(TwoLines, 'k', 43, 23, "cdefghij")]
    [InlineData(TwoLines, 'c', 83, 97, "cdefghijklm")]

    // Between two paragraphs, where the closer one counts, and above and below all of them.
    [InlineData(TwoParagraphs, 'b', 43, 75, "b")]
    [InlineData(TwoParagraphs, 'b', 43, 85, "bcdef")]
    [InlineData(TwoParagraphs, 'g', 43, 10, "abcdef")]
    [InlineData(TwoParagraphs, 'b', 43, 150, "bcdefgh")]
    [InlineData(TwoParagraphs, 'b', 43, 290, "bcdefgh")]

    // In an empty line, which is one of its own.
    [InlineData("<p>abcd<br><br>efgh</p>", 'b', 33, 70, "bcd")]
    [InlineData("<p>abcd<br><br>efgh</p>", 'b', 33, 90, "bcd")]
    [InlineData("<p>abcd<br><br>efgh</p>", 'g', 33, 90, "ef")]
    [InlineData("<pre style=\"margin:0;font:inherit\">abcd\n\nefgh</pre>", 'b', 33, 90, "bcd")]

    // At the left and the right of a line.
    [InlineData(TwoLines, 'k', 5, 80, "ij")]
    [InlineData(TwoLines, 'c', 290, 40, "cdefgh")]
    [InlineData(TwoLines, 'c', 5, 97, "cdefgh")]

    // In a column, between two columns, and below a short one.
    [InlineData(Columns, 'b', 53, 58, "bc")]
    [InlineData(Columns, 'b', 110, 30, "bcd")]
    [InlineData(Columns, 'b', 130, 30, "bcdefgh")]
    [InlineData(Columns, 'j', 150, 90, "jkl")]
    [InlineData(Columns, 'k', 290, 90, "kl")]
    [InlineData(ShiftedColumns, 'b', 43, 75, "bcd")]
    [InlineData(Grid, 'f', 163, 75, "f")]
    [InlineData(Grid, 'f', 163, 85, "fghijklmn")]
    [InlineData(Grid, 'f', 43, 85, "fghij")]
    [InlineData(SetInColumns, 'b', 53, 58, "bc")]
    [InlineData(SetInColumns, 'j', 150, 90, "jkl")]
    [InlineData(SetInColumns, 'b', 153, 57, "bcdefghi")]
    [InlineData(Floats, 'b', 53, 58, "bc")]
    [InlineData(Floats, 'j', 150, 90, "jkl")]

    // In a table, at the right and the left of its rows, and in a cell whose text is in its middle.
    [InlineData(Table, 'a', 290, 60, "abcd")]
    [InlineData(Table, 'a', 290, 160, "abcdefgh")]
    [InlineData(Table, 'h', 5, 160, "efg")]
    [InlineData(Table, 'a', 53, 142, "abcde")]
    [InlineData(Table, 'a', 53, 105, "abcd")]
    [InlineData(Table, 'a', 53, 215, "abcdef")]

    // Around a box in a line, beside text that floats, and in a menu that is on top of the text.
    [InlineData(Box, 'a', 290, 50, "abcdef")]
    [InlineData(Box, 'f', 5, 50, "abcde")]
    [InlineData(Box, 'a', 75, 24, "ab")]
    [InlineData(Box, 'f', 95, 75, "e")]
    [InlineData(Float, 'e', 110, 30, "cd")]
    [InlineData(Float, 'c', 290, 75, "cdef")]
    [InlineData("<div style=\"position:absolute;left:100px;top:20px;width:100px;height:80px\">xy</div>" + TwoLines, 'x', 180, 64, "xy")]
    [InlineData("<div style=\"position:absolute;left:20px;top:20px;width:100px;height:80px;visibility:hidden\">xy</div>" + TwoLines, 'c', 83, 63, "cdefghijklm")]
    [InlineData("<div style=\"position:absolute;left:20px;top:20px;width:100px;height:80px;pointer-events:none\">xy</div>" + TwoLines, 'c', 83, 63, "cdefghijklm")]

    // A page that is higher than its body, and text that only comes after an empty column.
    [InlineData("<style>html,body{height:60px}</style>" + TwoLines + TwoParagraphs, 'c', 83, 63, "cdefghijklm")]
    [InlineData("<div style=\"display:flex\"><div style=\"width:80px\"></div><div>abcd</div></div>", 'c', 30, 50, "ab")]

    // In vertical text from right to left, a line is a column. The first one is 40px wide at the right.
    [InlineData(Vertical, 'c', 183, 83, "cde")]
    [InlineData(Vertical, 'c', 177, 83, "cdefghijklm")]
    [InlineData(Vertical, 'k', 250, 43, "abcdefghij")]
    [InlineData(Vertical, 'c', 90, 43, "cdefghijklmnop")]
    public void The_Closest_Text_Counts(string html, char from, float x, float y, string expected)
    {
        PointF start = Open(html, from);
        Drag(start, new PointF(x, y));

        Assert.Equal(expected, SelectedText());
    }

    /// <summary>A click that trembles a little selects nothing, and so does the mouse while it goes by far from all letters.</summary>
    [Theory]
    [InlineData(TwoLines, 30, 200, 80, 220)]
    [InlineData(TwoLines, 200, 40, 280, 45)]
    [InlineData(Columns, 200, 70, 150, 95)]
    public void Nothing_Is_Selected_Where_Nothing_Is(string html, float fromX, float fromY, float x, float y)
    {
        Open(html, 'a');
        Drag(new PointF(fromX, fromY), new PointF(x, y));

        Assert.Equal("", SelectedText());
    }

    /// <summary>A selection that ends before a line or starts behind one has nothing of that line. So its paragraph is not in the copy.</summary>
    /// <remarks>An empty one was, if the mouse went up.</remarks>
    [Theory]
    [InlineData(TwoParagraphs, 'c', 5, 120, 1, "cd")]
    [InlineData(TwoParagraphs, 'g', 290, 40, 1, "ef")]
    [InlineData(TwoParagraphs, 'c', 43, 120, 2, "cdef")]
    [InlineData("<p>abcd</p><p style=\"margin-top:40px\">\n  <b>efgh</b>\n</p>", 'c', 5, 120, 1, "cd")]
    public void A_Line_Of_Which_Nothing_Is_Selected_Is_Not_Copied(string html, char from, float x, float y, int paragraphs, string expected)
    {
        PointF start = Open(html, from);
        Drag(start, new PointF(x, y));

        Assert.Equal(expected, SelectedText());
        object? handler = typeof(HtmlContainerInt).GetField("_selectionHandler", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_container.HtmlContainerInt);
        string copy = Assert.IsType<string>(Assert.IsAssignableFrom<ISelectionHandler>(handler).GetSelectedHtml());
        Assert.Equal(paragraphs, copy.Split("<p").Length - 1);
    }

    /// <summary>The mouse may leave the page while its button is down. Then the selection goes on to the end of the text.</summary>
    [Theory]
    [InlineData(43, 1000, "cdefghijklmnop")]
    [InlineData(1000, 40, "cdefgh")]
    [InlineData(-50, 80, "cdefgh")]
    [InlineData(43, -50, "ab")]
    public void A_Drag_Can_Leave_The_Page(float x, float y, string expected)
    {
        PointF start = Open(TwoLines, 'c');
        Drag(start, new PointF(x, y));
        Assert.Equal(expected, SelectedText());

        // Without the button, it is not a drag.
        _container.HandleMouseMove(new PointF(43, 40), leftButton: false);
        Assert.Equal(expected, SelectedText());
    }

    /// <summary>Lays out a page, and gives the place just behind the left side of a character.</summary>
    private PointF Open(string html, char character)
    {
        string family = "Letters" + Guid.NewGuid().ToString("N")[..8];
        _container.MaxSize = new SizeF(300, 300);
        Assert.Empty(TestContent.Render(_container, $$"""
            <!DOCTYPE html><html><head><meta charset="utf-8"><style>
            @font-face { font-family: "{{family}}"; src: url({{Font}}); }
            body { margin: 20px; font: 20px/40px {{family}}; }
            p { margin: 0; }
            td { padding: 0; width: 60px; }
            </style></head><body>{{html}}</body></html>
            """, "https://example.test/"));

        DrawTextItem item = _container.CreateDisplayList().Items.OfType<DrawTextItem>().First(item => item.Text.Contains(character));
        float before = (item.Text.IndexOf(character) * 10) + 1;
        return item.GlyphRotationDeg == 0
            ? new PointF(item.Bounds.Left + before, item.Bounds.Top + 10)
            : new PointF(item.Bounds.Left + 10, item.Bounds.Top + before);
    }

    private void Drag(PointF from, PointF to)
    {
        _container.HandleMouseDown(from);
        _container.HandleMouseMove(to, leftButton: true);
        _container.HandleMouseUp(to);
    }

    private string SelectedText() => string.Concat((_container.GetSelectedText() ?? "").Where(static character => !char.IsWhiteSpace(character)));
}
