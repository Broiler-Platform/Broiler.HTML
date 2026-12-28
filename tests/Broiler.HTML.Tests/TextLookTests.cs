using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;
using static Broiler.HTML.Tests.TogglePaintTests;

namespace Broiler.HTML.Tests;

/// <summary>Small capitals, and lines under a text that are not straight.</summary>
public sealed class TextLookTests
{
    [Theory]
    [InlineData("small-caps", "", "Ab cD 1", "A|B|C|D|1")]
    [InlineData("small-caps", "", "ABC 1", "ABC|1")]
    [InlineData("small-caps", "", "A\u0308a\u0308", "A\u0308|A\u0308")]
    [InlineData("all-small-caps", "", "Ab", "AB")]
    [InlineData("small-caps", "text-transform:uppercase", "Ab", "AB")]
    [InlineData("small-caps", "text-transform:capitalize", "ab cd", "A|B|C|D")]
    [InlineData("small-caps", "text-transform:lowercase", "AB", "AB")]
    [InlineData("normal", "", "Ab", "Ab")]
    public void Small_Letters_Are_Small_Capitals(string variant, string style, string text, string expected)
    {
        using var page = FieldPage.Of($"<div style=\"font:20px Arial;font-variant:{variant};{style}\">{text}</div>");

        Assert.Equal(expected, string.Join('|', page.Texts.Select(static item => item.Text.Trim())));
    }

    /// <summary>They are smaller than the others, stand on the same line, and do not break a word or make a line higher.</summary>
    [Fact]
    public void Small_Capitals_Go_On_In_The_Word()
    {
        using var page = FieldPage.Of("""
            <div id=small style="font:20px/30px Arial;font-variant:small-caps;width:60px">Ab cdefg hijkl</div>
            <div id=normal style="font:20px/30px Arial;width:60px">Ab cdefg hijkl</div>
            """);

        Assert.Equal(page.Bounds("normal").Height, page.Bounds("small").Height);
        var texts = page.Texts;
        Assert.Equal(0.7, SizeOf(texts[1]) / SizeOf(texts[0]), 0.02);

        static double SizeOf(DrawTextItem text) => ((Broiler.Graphics.Text.ILayoutFont)text.FontHandle!).Size;
    }

    [Theory]
    [InlineData("dfn", "<dfn>x</dfn>", null)]
    [InlineData("abbr", "<abbr title=t>x</abbr>", "dotted")]
    [InlineData("abbr", "<abbr>x</abbr>", "")]
    [InlineData("acronym", "<acronym title=t>x</acronym>", "dotted")]
    public void Elements_Have_The_Look_Of_The_Standard(string name, string html, string? line)
    {
        using var page = FieldPage.Of(html);
        var style = Find(page.Container.LatestFragmentTree!, name).Style;

        if (line is null)
            Assert.Equal("italic", style.FontStyle);
        else
            Assert.Equal(line, string.Concat(page.Container.CreateDisplayList().Items.OfType<DrawLineItem>().Select(static item => item.DashStyle)));

        static Fragment Find(Fragment fragment, string name) => Search(fragment, name) ?? throw new InvalidOperationException($"No {name}.");
        static Fragment? Search(Fragment fragment, string name) =>
            fragment.Style.TagName == name ? fragment : fragment.Children.Select(child => Search(child, name)).FirstOrDefault(static found => found is not null);
    }

    /// <summary>The wave goes away from the text, and is one line in the list of what is drawn.</summary>
    [Fact]
    public void A_Wavy_Line_Has_Waves()
    {
        const string Style = "position:absolute;left:10px;top:10px;font:40px/40px Arial;color:transparent;text-decoration:underline wavy #ff0000";
        using var picture = Picture.Of($"<span style=\"{Style}\">aaaaa</span>");

        // Of each column of pixels, where the line is.
        var rows = Enumerable.Range(2, 80).Select(x => Enumerable.Range(20, 40).Where(y => picture.At(x, y) != "#FFFFFF").DefaultIfEmpty(-1).Average()).ToArray();
        Assert.All(rows, static row => Assert.True(row > 0));
        Assert.InRange(rows.Max() - rows.Min(), 4, 10);

        double middle = (rows.Max() + rows.Min()) / 2;
        int crossings = rows.Zip(rows.Skip(1)).Count(pair => pair.First < middle != pair.Second < middle);
        Assert.InRange(crossings, 6, 14);
    }

    [Fact]
    public void The_Parts_Of_A_Wave_Fit_Together()
    {
        var line = new DrawLineItem { Start = new(3, 10), End = new(50, 10), Width = 2, DashStyle = "wavy" };
        var parts = DecorationWave.PartsOf(line).ToArray();

        Assert.Equal(3f, parts[0][0].X, 1.5);
        Assert.Equal(50f, parts[^1][1].X, 1.5);
        Assert.All(parts.Zip(parts.Skip(1)), static pair => Assert.Equal((pair.First[1], pair.First[2]), (pair.Second[0], pair.Second[3])));
        Assert.Empty(DecorationWave.PartsOf(new DrawLineItem { Start = new(3, 10), End = new(3, 10), Width = 2, DashStyle = "wavy" }));
    }
}
