using Broiler.CSS;
using Broiler.HTML.Core.Utils;

namespace Broiler.HTML.Tests;

/// <summary>The markers of list items, and the counter styles that a page defines for them. The expected texts are those of Chromium 159.</summary>
public sealed class CounterStyleTests
{
    [Theory]
    [InlineData("system: cyclic; symbols: '*' '+'; suffix: ' '", "* + * + ")]
    [InlineData("system: fixed; symbols: A B", "A. B. 3. 4. ")]
    [InlineData("system: fixed 2; symbols: A B", "1. A. B. 4. ")]
    [InlineData("symbols: a b", "a. b. aa. bb. ")]
    [InlineData("system: alphabetic; symbols: a b", "a. b. aa. ab. ")]
    [InlineData("system: numeric; symbols: '0' '1' '2'", "1. 2. 10. 11. ")]
    [InlineData("system: additive; additive-symbols: 3 c, 1 a", "a. aa. c. ca. ")]
    [InlineData("system: additive; additive-symbols: 'b' 2; fallback: lower-roman", "i. b. iii. bb. ")]
    [InlineData("system: extends lower-roman; prefix: '('; suffix: ') '", "(i) (ii) (iii) (iv) ")]
    [InlineData("system: extends lower-roman", "i. ii. iii. iv. ")]
    [InlineData("system: extends disc", "\u2022 \u2022 \u2022 \u2022 ")]
    [InlineData("system: extends unknown", "1. 2. 3. 4. ")]
    [InlineData("system: extends decimal; pad: 3 '0'", "001. 002. 003. 004. ")]
    [InlineData("system: cyclic; symbols: x; range: 1 1, 3 infinite; fallback: upper-alpha", "x. B. x. x. ")]
    [InlineData("system: cyclic; symbols: '\\2192'; suffix: ''", "\u2192\u2192\u2192\u2192")]
    [InlineData("system: bogus; symbols: a", "a. aa. aaa. aaaa. ")]
    // These define nothing.
    [InlineData("system: cyclic", "1. 2. 3. 4. ")]
    [InlineData("system: numeric; symbols: a", "1. 2. 3. 4. ")]
    [InlineData("system: extends disc; symbols: a", "1. 2. 3. 4. ")]
    [InlineData("system: additive; additive-symbols: 1 a, 3 c", "1. 2. 3. 4. ")]
    public void A_Page_Can_Define_A_Style(string rule, string expected)
    {
        var styles = Styles($"@counter-style own {{ {rule} }}");

        Assert.Equal(expected, string.Concat(Enumerable.Range(1, 4).Select(number => styles.MarkerOf(number, "own"))));
    }

    [Theory]
    [InlineData("system: numeric; symbols: '0' '1' '2'; pad: 4 '0'; negative: '[' ']'; suffix: ''", "[01]")]
    [InlineData("system: extends decimal", "-1. ")]
    [InlineData("system: cyclic; symbols: a b c", "b. ")]
    [InlineData("system: alphabetic; symbols: a b", "-1. ")]
    public void A_Number_Can_Be_Negative(string rule, string expected) => Assert.Equal(expected, Styles($"@counter-style own {{ {rule} }}").MarkerOf(-1, "own"));

    /// <summary>Whatever a page writes, the text ends.</summary>
    [Theory]
    [InlineData("@counter-style own { system: extends other } @counter-style other { system: extends own }")]
    [InlineData("@counter-style own { system: fixed; symbols: a; fallback: other } @counter-style other { system: fixed; symbols: b; fallback: own }")]
    [InlineData("@counter-style own { symbols: a }")]
    [InlineData("@counter-style own { system: additive; additive-symbols: 1 a }")]
    [InlineData("@counter-style own { system: extends decimal; pad: 2000000000 a }")]
    public void A_Style_Without_An_End_Is_Decimal(string sheet) => Assert.Equal("2000000000. ", Styles(sheet).MarkerOf(2000000000, "own"));

    [Theory]
    [InlineData("@counter-style decimal { system: cyclic; symbols: Z }", "decimal", "1. ")]
    [InlineData("@counter-style DISC { system: cyclic; symbols: Z }", "disc", "\u2022 ")]
    [InlineData("@counter-style lower-roman { system: cyclic; symbols: Z }", "LOWER-ROMAN", "Z. ")]
    [InlineData("@counter-style own { system: cyclic; symbols: Z }", "OWN", "1. ")]
    [InlineData("@counter-style own { system: cyclic; symbols: Y } @counter-style own { system: cyclic; symbols: Z }", "own", "Z. ")]
    [InlineData("@counter-style own { system: cyclic; symbols: Y } @layer { @counter-style own { system: cyclic; symbols: Z } }", "own", "Y. ")]
    [InlineData("@media print { @counter-style own { system: cyclic; symbols: Z } }", "own", "1. ")]
    [InlineData("", "hiragana", "\u3042\u3001")]
    [InlineData("", "upper-roman", "I. ")]
    [InlineData("", "Disclosure-Open", "\u25BC ")]
    [InlineData("@counter-style disclosure-closed { system: cyclic; symbols: Z }", "disclosure-closed", "\u25BA ")]
    [InlineData("", "unknown", "1. ")]
    public void A_Name_Stands_For_One_Style(string sheet, string name, string expected) => Assert.Equal(expected, Styles(sheet).MarkerOf(1, name));

    [Theory]
    [InlineData("list-style-type: own", "<ol><li>a</li><li>b</li></ol>", "* * ")]
    [InlineData("list-style: own inside", "<ol><li>a</li><li>b</li></ol>", "**")]
    [InlineData("list-style-type: 'x '", "<ul><li>a</li></ul>", "x ")]
    [InlineData("list-style-type: disclosure-closed", "<ul><li>a</li></ul>", "\u25BA ")]
    [InlineData("list-style: inside \"- - \"", "<ul><li>a</li></ul>", "--")]
    [InlineData("list-style-type: decimal", "<ol><li>a</li><li value=\"7\">b</li><li>a</li></ol>", "1. 7. 8. ")]
    [InlineData("list-style-type: decimal", "<ol reversed><li>a</li><li value=\"7\">b</li><li>a</li></ol>", "3. 7. 6. ")]
    [InlineData("list-style: lower-roman inside", "<ol start=\"3\"><li>a</li><li value=\"x\">b</li></ol>", "iii.iv.")]
    public void A_List_Has_Its_Markers(string style, string list, string expected) =>
        Assert.Equal(expected, MarkersOf($"<style>@counter-style own {{ system: cyclic; symbols: '*'; suffix: ' ' }} ol, ul {{ {style} }}</style>{list}"));

    /// <summary>A list without numbers has bullets, whatever is around it.</summary>
    [Theory]
    [InlineData("ul")]
    [InlineData("menu")]
    [InlineData("dir")]
    public void A_List_Inherits_No_Style(string list) =>
        Assert.Equal("\u2022", MarkersOf($"<div style=\"list-style-type: square\"><{list}><li>a</li></{list}></div>"));

    [Fact]
    public void A_Counter_In_The_Content_Can_Have_A_Style_Of_The_Page() =>
        Assert.Equal("*!", MarkersOf("<style>@counter-style own { system: cyclic; symbols: '*' } p::before { content: counter(n, own) '!' }</style><p>a</p>"));

    [Fact]
    public void A_Style_Can_Be_For_A_Medium()
    {
        const string Rules = "@media screen { @counter-style own { system: cyclic; symbols: '*'; suffix: ' ' } } @media (max-width: 1px) { @counter-style own { system: cyclic; symbols: '+' } }";

        Assert.Equal("* ", MarkersOf($"<style>{Rules} ol {{ list-style-type: own }}</style><ol><li>a</li></ol>"));
    }

    private static CounterStyles Styles(string sheet) =>
        CounterStyles.Of(new CssParser().ParseStyleSheet(sheet), static rule => !rule.Name.Equals("media", StringComparison.OrdinalIgnoreCase));

    /// <summary>What the page shows besides the letters in its elements. The spaces of a marker inside are texts of their own, and left out.</summary>
    private static string MarkersOf(string html)
    {
        using var page = FieldPage.Of(html);
        return string.Concat(page.Texts.Select(static text => text.Text).Where(static text => text is not ("a" or "b")));
    }
}
