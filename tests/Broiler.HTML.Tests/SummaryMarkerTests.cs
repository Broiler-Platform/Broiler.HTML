using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The triangle of a <c>summary</c> is its list marker. A page can take it away or have something else there, and only the first <c>summary</c> in a
/// <c>details</c> is a list item. All markers are where Chromium 159 has them.
/// </summary>
/// <remarks>It was drawn in front of each <c>summary</c> in a <c>details</c>, whatever the page said about it.</remarks>
public sealed class SummaryMarkerTests
{
    private const int Left = 100, LineHeight = 40;

    /// <summary>What stands before the <c>|</c> is outside of the <c>summary</c>.</summary>
    [Theory]
    [InlineData("", "|\u25BA one")]
    [InlineData("summary { list-style: none }", "|one")]
    [InlineData("summary { list-style-type: none }", "|one")]
    [InlineData("summary { display: block }", "|one")]
    [InlineData("summary { display: flex }", "|one")]
    [InlineData("summary { list-style: '+ ' }", "+|one")]
    [InlineData("summary::marker { content: '' }", "|one")]
    // The same said in other ways.
    [InlineData("* { list-style: none }", "|one")]
    [InlineData("summary { all: unset }", "|one")]
    [InlineData("summary::marker { content: none }", "|one")]
    [InlineData("summary { list-style: '+ ' } summary::marker { content: '' }", "|one")]
    // Something else is there, in the element as long as the page does not say where.
    [InlineData("summary { list-style-type: '+ ' }", "|+ one")]
    [InlineData("summary { list-style-type: 'more '; text-transform: uppercase }", "|more ONE")]
    [InlineData("summary { list-style-type: disc }", "|\u2022 one")]
    [InlineData("summary { list-style: disc }", "\u2022|one")]
    [InlineData("summary { list-style-type: Disclosure-Open }", "|\u25BC one")]
    [InlineData("summary::marker { content: '+ ' }", "|+ one")]
    [InlineData("summary { list-style-position: outside }", "\u25BA|one")]
    [InlineData("summary { list-style-position: outside } summary::marker { content: '+ ' }", "+|one")]
    // These say nothing about it.
    [InlineData("details { list-style: none }", "|\u25BA one")]
    [InlineData("summary { display: list-item; list-style-position: INSIDE }", "|\u25BA one")]
    [InlineData("summary::marker, summary::-webkit-details-marker { display: none }", "|\u25BA one")]
    [InlineData("@media print { summary { list-style: none } }", "|\u25BA one")]
    public void The_Page_Says_What_It_Is(string style, string expected) =>
        Assert.Equal(expected, Shown($"<style>{style}</style><details><summary>one</summary>two</details>"));

    [Theory]
    [InlineData("<details open><summary>one</summary>two</details>", "|\u25BC one", "|two")]
    [InlineData("<details open><summary>one</summary><summary>two</summary></details>", "|\u25BC one", "|two")]
    [InlineData("<details open><div><summary>one</summary></div>two</details>", "|one", "|two")]
    [InlineData("<summary>one</summary>", "|one")]
    // A page can show a triangle of its own next to it, and the items in a list have their own bullets.
    [InlineData("<details><summary>\u25BA <b>one</b></summary></details>", "|\u25BA \u25BA one")]
    [InlineData("<details><summary><ul style=\"margin:0;padding:0\"><li>one</ul></summary></details>", "|\u25BA", "|\u2022 one")]
    public void Only_The_First_Summary_Has_One(string page, params string[] expected) => Assert.Equal(string.Join('\n', expected), Shown(page));

    /// <summary>Without such a style, it looks as if the triangle were a part of the text.</summary>
    [Theory]
    [InlineData("<details><summary>one</summary>two</details>", "<div>\u25BA one</div>")]
    [InlineData("<details open><summary>\n one <b>two</b></summary>three</details>", "<div>\u25BC one <b>two</b></div><div>three</div>")]
    [InlineData("<details><summary><h3>one</h3></summary></details>", "<div>\u25BA <h3>one</h3></div>")]
    public void It_Is_The_First_Text_In_It(string page, string expected) => ShownBoxes.AssertAlike(expected, page);

    /// <summary>What is on the lines of a page, from left to right.</summary>
    private static string Shown(string page)
    {
        using var container = TiledPaint.Lay($"<div style=\"margin-left:{Left}px;line-height:{LineHeight}px\">{page}</div>", 400, 300);
        var texts = container.CreateDisplayList().Items.OfType<DrawTextItem>().Where(static text => text.Text.Trim().Length > 0);

        // By the middle of the text, as a triangle can come from another font than the letters.
        return string.Join('\n', texts.GroupBy(static text => (int)((text.Bounds.Top + text.Bounds.Bottom) / 2 / LineHeight)).OrderBy(static line => line.Key).Select(static line =>
            $"{Texts(line.Where(static text => text.Bounds.Left < Left - 1))}|{Texts(line.Where(static text => text.Bounds.Left >= Left - 1))}"));
    }

    private static string Texts(IEnumerable<DrawTextItem> line) =>
        string.Join(' ', line.OrderBy(static text => text.Bounds.Left).Select(static text => text.Text.Trim()));
}
