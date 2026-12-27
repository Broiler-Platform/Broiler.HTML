using System.Drawing;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>A <c>&lt;select multiple&gt;</c> shows its options, and looks as the page says.</summary>
public sealed class ListBoxTests
{
    private const string Options = "<option selected>One<option>Two words<option selected>Three";

    [Fact]
    public void It_Shows_Its_Options_Below_One_Another()
    {
        using var page = FieldPage.Of($"<select id=\"f\" multiple>{Options}</select>");

        var texts = page.Texts;
        Assert.Equal(["One", "Two", "words", "Three"], texts.SelectMany(static text => text.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
        Assert.Equal(17f, texts[^1].Origin.Y - texts[^2].Origin.Y, 0.5f);
        Assert.Equal(34f, texts[^1].Origin.Y - texts[0].Origin.Y, 0.5f);
    }

    /// <summary>What the page says of its size, its ground, its border and its place on the line holds.</summary>
    [Fact]
    public void It_Has_The_Look_The_Page_Gives_It()
    {
        const string Look = "width:80px;height:60px;box-sizing:border-box;background:rgb(0,0,255);border:5px solid rgb(255,0,0);vertical-align:top";

        ShownBoxes.AssertAlike(
            $"<div style=\"font-size:0\"><i style=\"display:inline-block;{Look}\"></i></div>",
            $"<div style=\"font-size:0\"><select multiple style=\"margin:0;border-radius:0;{Look}\"></select></div>");
    }

    /// <summary>Each selected option has a ground of its own, and the others have none.</summary>
    [Fact]
    public void It_Marks_All_That_Are_Selected()
    {
        using var bitmap = TestContent.Paint(
            $"<select multiple style=\"position:absolute;left:0;top:0;width:100px;margin:0\">{Options}</select>", 200, 120);

        var one = bitmap.GetPixel(90, 9);
        Assert.NotEqual(one, bitmap.GetPixel(90, 26));
        Assert.Equal(one, bitmap.GetPixel(90, 43));
        Assert.Equal(Broiler.Graphics.Color.BColor.White, bitmap.GetPixel(90, 26));
    }

    [Fact]
    public void It_Shows_The_Labels_Of_Groups_And_Options()
    {
        using var page = FieldPage.Of("<select multiple><optgroup label=\"Group\"><option label=\"Shown\">Text</optgroup><option>Other</select>");

        var texts = page.Texts;
        Assert.Equal(["Group", "Shown", "Other"], texts.Select(static text => text.Text.Trim()));
        Assert.True(texts[1].Origin.X > texts[0].Origin.X + 10);
        Assert.Equal(texts[0].Origin.X, texts[2].Origin.X, 0.5f);
    }

    [Fact]
    public void It_Shows_No_More_Than_It_Has_Rows_For()
    {
        using var few = FieldPage.Of("<select id=\"f\" multiple size=\"2\"><option>a<option>b<option>c<option>d</select>");

        Assert.Equal(36f, few.Bounds("f").Height, 0.5f);
        var box = few.Bounds("f");
        Assert.Empty(few.InkIn(new RectangleF(box.X, box.Bottom + 1, box.Width, 60)));
    }
}
