using static Broiler.HTML.Tests.PageCopies;

namespace Broiler.HTML.Tests;

/// <summary>
/// A list is one where it is pasted as well, and has the bullets and the numbers that it has on the page. What is copied of it is what Chromium 159 puts on
/// the clipboard, but for the number that a part of a list begins with. That is there as in Firefox.
/// </summary>
/// <remarks>
/// A marker that stands inside of its item was a text in the HTML, too, and so it was there twice. An <c>ol</c> was left out if nothing else was copied. Word
/// processors take items without one for bullets.
/// </remarks>
public sealed class CopiedListTests
{
    [Theory]
    [InlineData("<ul style=\"list-style-position: inside\"><li>a</li><li>b <b>c</b></li></ul>")]
    [InlineData("<ol style=\"list-style-position: inside\"><li>a</li><li><p>b</p><p>c</p></li><li></li><li>d</li></ol>")]
    [InlineData("<style>ol { list-style: lower-roman inside }</style><p>a</p><ol start=\"3\"><li>b<ul><li>c</li><li>d</li></ul></li><li>e</li></ol>")]
    [InlineData("<div style=\"list-style: '+ ' inside\"><ul style=\"list-style-type: inherit\"><li>a</li><li>b</li></ul></div>")]
    [InlineData("<ol reversed style=\"list-style-position: inside\"><li>a</li><li value=\"7\">b</li><li>c</li></ol>")]
    [InlineData("<ol type=\"a\"><li>a</li><li>b</li></ol>")]
    [InlineData("<ol><li><p>a</p></li></ol>")]
    [InlineData("<h3 style=\"display: list-item; list-style-position: inside\">a</h3>")]
    [InlineData("<details open><summary>a <b>b</b></summary>c<ul><li>d</li></ul></details>")]
    [InlineData("<details><summary>a</summary>b</details>")]
    [InlineData("<style>summary { list-style: '+ ' inside; text-transform: uppercase }</style><p>a</p><details open><summary>b</summary>c</details>")]
    [InlineData("<style>summary { list-style: disc } summary::marker { content: '+ ' }</style><p>a</p><details open><summary>b</summary>c</details>")]
    [InlineData("<style>summary::marker { content: none }</style><p>a</p><details open><summary>b</summary>c</details>")]
    // What the page itself has before its items stays a text.
    [InlineData("<style>ul { list-style: none } li::before { content: '+ ' }</style><ul><li>a</li><li>b</li></ul>")]
    public void It_Looks_The_Same_Where_It_Is_Pasted(string page) => AssertLooksTheSame(page);

    [Theory]
    // Of several items each one is copied, and also one if all of it is selected. A part of one is only a text.
    [InlineData("<ol><li>a</li><li>b <b>c</b></li><li>d e</li></ol>", "a", "c", "<ol><li>a</li><li>b <b>c</b></li></ol>")]
    [InlineData("<ol><li>a</li><li>b <b>c</b></li><li>d e</li></ol>", "c", "d", "<ol start=\"2\"><li><b>c</b></li><li>d</li></ol>")]
    [InlineData("<ol><li>a</li><li>b <b>c</b></li><li>d e</li></ol>", "b", "c", "<ol start=\"2\"><li>b <b>c</b></li></ol>")]
    [InlineData("<ol><li>a</li><li>b <b>c</b></li><li>d e</li></ol>", "d", "e", "<ol start=\"3\"><li>d e</li></ol>")]
    [InlineData("<ol><li>a</li><li>b <b>c</b></li><li>d e</li></ol>", "e", "e", "e")]
    [InlineData("<ol><li>a</li><li>b <b>c</b></li><li>d e</li></ol>", "c", "c", "<b>c</b>")]
    [InlineData("<ul><li><p>a b</p></li><li><p>c</p></li></ul>", "a", "b", "<ul><li><p>a b</p></li></ul>")]
    [InlineData("<ul><li><p>a b</p></li><li><p>c</p></li></ul>", "b", "b", "<p>b</p>")]
    // The numbers are those of the page.
    [InlineData("<ol start=\"5\"><li>a</li><li>b</li><li>c</li></ol>", "b", "c", "<ol start=\"6\"><li>b</li><li>c</li></ol>")]
    [InlineData("<ol reversed><li>a</li><li>b</li><li>c</li></ol>", "a", "b", "<ol reversed=\"\" start=\"3\"><li>a</li><li>b</li></ol>")]
    [InlineData("<ol><li>a</li><li value=\"7\">b</li><li>c</li></ol>", "b", "c", "<ol><li value=\"7\">b</li><li>c</li></ol>")]
    [InlineData("<ol><li>a</li><li value=\"7\">b</li><li>c</li></ol>", "c", "c", "<ol start=\"8\"><li>c</li></ol>")]
    [InlineData("<ol><li style=\"display: none\">a</li><li>b</li><li>c</li></ol>", "c", "c", "<ol start=\"2\"><li>c</li></ol>")]
    [InlineData("<ul><li>a</li><li>b</li></ul>", "b", "b", "<ul><li>b</li></ul>")]
    // Lists in lists.
    [InlineData("<ol><li>a<ol><li>b</li><li>c</li></ol></li><li>d</li></ol>", "c", "d", "<ol><li><ol start=\"2\"><li>c</li></ol></li><li>d</li></ol>")]
    [InlineData("<ol><li>a<ol><li>b</li><li>c</li></ol></li><li>d</li></ol>", "b", "c", "<ol><li>b</li><li>c</li></ol>")]
    [InlineData("<ol><li>a<ol><li>b</li><li>c</li></ol></li><li>d</li></ol>", "a", "b", "a<ol><li>b</li></ol>")]
    // An element whose marker is selected is copied, to make it again.
    [InlineData("<ol style=\"list-style-position: inside\"><li>a</li><li>b c</li></ol>", "2.", "b", "<ol start=\"2\" style=\"list-style-position: inside;\"><li>b</li></ol>")]
    [InlineData("<ol style=\"list-style-position: inside\"><li>a</li><li>b c</li></ol>", "c", "c", "c")]
    [InlineData("<details open><summary>a b</summary>c</details>", "\u25BC", "c", "<details open=\"\"><summary>a b</summary>c</details>")]
    [InlineData("<details open><summary>a b</summary>c</details>", "\u25BC", "a", "<details open=\"\"><summary>a</summary></details>")]
    [InlineData("<details open><summary>a b</summary>c</details>", "a", "b", "<summary>a b</summary>")]
    [InlineData("<details open><summary>a b</summary>c</details>", "b", "c", "<summary>b</summary>c")]
    public void A_Part_Of_It_Is_What_Is_Selected(string page, string from, string to, string expected)
    {
        using var container = TiledPaint.Lay(page, 400, 300);

        Assert.Equal(expected, FragmentOf(Copy(container, from, to)));
    }
}
