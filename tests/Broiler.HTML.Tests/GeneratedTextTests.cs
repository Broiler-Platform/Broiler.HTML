using Broiler.HTML.Core.Utils;

namespace Broiler.HTML.Tests;

/// <summary>The texts that <c>content</c> puts together from strings, attributes, counters and quotation marks.</summary>
public sealed class GeneratedTextTests
{
    [Theory]
    [InlineData("attr(title)", "T")]
    [InlineData("\"[\" attr(title) \"]\"", "[T]")]
    [InlineData("\"a\" attr(data-none) \"b\"", "ab")]
    [InlineData("attr(data-none, \"other\")", "other")]
    [InlineData("\"\\201C\" 'x\\'y'", "\u201Cx'y")]
    [InlineData("\"attr(title) counter(n)\"", "attr(title)counter(n)")]
    [InlineData("\"shown\" / \"spoken\"", "shown")]
    [InlineData("counter(none) \".\"", "0.")]
    [InlineData("open-quote \"a\" open-quote \"b\" close-quote close-quote", "\u201Ca\u2018b\u2019\u201D")]
    [InlineData("no-open-quote open-quote \"b\" close-quote", "\u2018b\u2019")]
    [InlineData("close-quote \"b\"", "b")]
    public void The_Parts_Are_One_Text(string content, string expected)
    {
        Assert.Equal(expected, TextOf($"p::before{{content:{content}}}", "<p title=\"T\"></p>"));
    }

    [Fact]
    public void Quotation_Marks_Can_Be_The_Pages_Own()
    {
        Assert.Equal("<a[b]>", TextOf("body{quotes:'<' '>' '[' ']'} p::before{content:open-quote 'a' open-quote 'b' close-quote close-quote}", "<p></p>"));
    }

    [Fact]
    public void Counters_Count_In_The_Order_Of_The_Page()
    {
        const string Style = "div{counter-reset:n} p{counter-increment:n} p::before{content:counter(n) '.'} p::after{content:'/' counters(n, '-', upper-roman) ';'}";

        // A list in a list has a counter of its own, and the one around it goes on after it.
        Assert.Equal("1./I;1./I-I;2./I-II;2./II;", TextOf(Style, "<div><p></p><section><div><p></p><p></p></div></section><p></p></div>"));
    }

    [Fact]
    public void A_Counter_Is_Increased_By_What_Is_Seen()
    {
        Assert.Equal("1,2,", TextOf("p{counter-increment:n} p::before{content:counter(n) ','}", "<p></p><p style=\"display:none\"></p><p></p>"));
    }

    [Fact]
    public void Counters_Can_Be_Set_In_The_Style_Of_An_Element()
    {
        Assert.Equal(
            "8,3,",
            TextOf("p::before{content:counter(n) ','}", "<p style=\"counter-reset:n 5;counter-increment:n 3\"></p><p style=\"counter-set:n 3\"></p>"));
    }

    /// <summary>The items of a list count without the page asking for it.</summary>
    [Theory]
    [InlineData("<ol><li></li><li></li></ol>", "1,2,")]
    [InlineData("<ol start=\"4\"><li></li><li value=\"9\"></li><li></li></ol>", "4,9,10,")]
    [InlineData("<ol reversed><li></li><li></li></ol>", "2,1,")]
    [InlineData("<ol><li><details><summary style=\"list-style:none\"></summary></details></li><li></li></ol>", "1,2,")]
    public void The_Items_Of_A_List_Count(string list, string expected)
    {
        Assert.Equal(expected, TextOf("li{list-style-type:none} li::before{content:counter(list-item) ','}", list));
    }

    [Theory]
    [InlineData(3, "decimal", "3")]
    [InlineData(-3, "lower-roman", "-3")]
    [InlineData(4, "lower-roman", "iv")]
    [InlineData(4, "UPPER-ROMAN", "IV")]
    [InlineData(4000, "upper-roman", "4000")]
    [InlineData(27, "lower-alpha", "aa")]
    [InlineData(0, "lower-alpha", "0")]
    [InlineData(7, "decimal-leading-zero", "07")]
    [InlineData(17, "decimal-leading-zero", "17")]
    [InlineData(7, "disc", "\u2022")]
    [InlineData(-7, "disclosure-closed", "\u25BA")]
    [InlineData(7, "none", "")]
    [InlineData(7, "unknown", "7")]
    public void A_Counter_Has_The_Text_Of_Its_Style(int value, string style, string expected)
    {
        Assert.Equal(expected, CounterText.Of(value, style));
    }

    private static string TextOf(string style, string body)
    {
        using var page = FieldPage.Of($"<style>{style}</style>{body}");
        return string.Concat(page.Texts.Select(static text => text.Text)).Replace(" ", string.Empty);
    }
}
