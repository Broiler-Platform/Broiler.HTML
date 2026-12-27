using Broiler.Graphics.Color;
using Broiler.Layout.IR;
using static Broiler.HTML.Tests.TogglePaintTests;

namespace Broiler.HTML.Tests;

/// <summary>
/// Controls that the page leaves to the browser: a slider, a field for files or for a colour, a button with a picture, and the bar of a
/// meter. Sizes and colours are Chromium's. All but the last were drawn as empty fields.
/// </summary>
public sealed class NativeControlTests
{
    private const string Blue = "#0075FF", Ground = "#EFEFEF", White = "#FFFFFF";

    [Theory]
    [InlineData("", 50)]
    [InlineData("value=0", 0)]
    [InlineData("value=100", 100)]
    [InlineData("value=300", 100)]
    [InlineData("value=-3", 0)]
    [InlineData("value=no", 50)]
    [InlineData("min=10 max=20 value=15", 50)]
    [InlineData("min=10 max=5 value=7", 0)]
    [InlineData("value=42 step=10", 40)]
    [InlineData("value=45 step=10", 50)]
    [InlineData("min=0 max=10 value=10 step=4", 80)]
    [InlineData("min=0 max=1 value=0.25", 0)]
    [InlineData("min=0 max=1 value=0.25 step=any", 25)]
    public void A_Slider_Is_Filled_Up_To_Its_Value(string attributes, int percent)
    {
        using var picture = Picture.Of($"<input type=range {attributes} style=\"position:absolute;left:10px;top:10px;margin:0;width:96px\">");

        // The thumb is 16px wide, so its middle goes from 8 to 88.
        int middle = 8 + (percent * 80 / 100);
        Assert.Equal((Blue, Blue), (picture.At(middle, 2), picture.At(middle, 13)));
        Assert.Equal(White, picture.At(middle < 48 ? 88 : 8, 2));
        if (middle > 20)
            Assert.Equal(Blue, picture.At(middle - 10, 8));
        if (middle < 76)
            Assert.Equal(Ground, picture.At(middle + 10, 8));
    }

    [Fact]
    public void A_Slider_Goes_The_Way_Of_The_Text()
    {
        using var rightToLeft = Picture.Of("<input type=range dir=rtl value=20 style=\"position:absolute;left:10px;top:10px;margin:0;width:96px\">");
        Assert.Equal((Ground, Blue), (rightToLeft.At(40, 8), rightToLeft.At(90, 8)));

        using var down = Picture.Of("<input type=range value=20 style=\"position:absolute;left:10px;top:10px;margin:0;height:96px;writing-mode:vertical-lr\">");
        Assert.Equal((Blue, Ground), (down.At(8, 10), down.At(8, 80)));
    }

    [Theory]
    [InlineData("", 129, 16)]
    [InlineData("width:150px;height:23px;padding:2px 5px", 160, 27)]
    [InlineData("border:2px solid red", 133, 20)]
    [InlineData("writing-mode:vertical-lr", 16, 129)]
    public void A_Slider_Has_A_Size_Of_Its_Own(string style, int width, int height)
    {
        using var page = FieldPage.Of($"<input id=field type=range style=\"{style}\">");

        Assert.Equal((width, height), (page.Bounds("field").Width, page.Bounds("field").Height));
    }

    /// <summary>It stands on its line with the edge of its border, and so do a checkbox and what shows a colour in its field.</summary>
    [Theory]
    [InlineData("<input id=field type=range>", 0)]
    [InlineData("<input id=field type=range style=\"height:23px;padding:2px 5px\">", 0)]
    [InlineData("<input id=field type=checkbox>", 0)]
    [InlineData("<input id=field type=radio>", 0)]
    [InlineData("<input id=field type=color>", 6)]
    [InlineData("<img id=field width=20 height=20>", 0)]
    public void It_Stands_On_The_Line(string control, int below)
    {
        using var page = FieldPage.Of($"<div style=\"font:16px Arial\">{control}<span id=mark style=\"display:inline-block;width:5px;height:5px\"></span></div>");

        Assert.Equal(page.Bounds("mark").Bottom + below, page.Bounds("field").Bottom, 0.6);
    }

    [Theory]
    [InlineData("", "Choose File")]
    [InlineData("multiple", "Choose Files")]
    [InlineData("value=secret.txt", "Choose File")]
    public void A_Field_For_Files_Has_A_Button(string attributes, string label)
    {
        using var page = FieldPage.Of($"<input id=field type=file {attributes}>");

        Assert.Equal(label + " No file chosen", string.Join(' ', Lines(page)));
        Assert.Equal(253, page.Bounds("field").Width);
        Assert.Equal(21, page.Bounds("field").Height, 0.1f);
    }

    [Theory]
    [InlineData("font:16px Arial", 303, 24)]
    [InlineData("font:20px Arial", 379, 29)]
    [InlineData("line-height:40px", 253, 40)]
    [InlineData("width:210px;height:23px;padding:2px 5px;border:2px solid", 224, 31)]
    public void A_Field_For_Files_Is_As_Large_As_What_It_Shows(string style, float width, float height)
    {
        using var page = FieldPage.Of($"<input id=field type=file style=\"{style}\">");

        Assert.Equal(width, page.Bounds("field").Width);
        // Without Arial, a line of the font there can be higher.
        Assert.Equal(Math.Max(height, page.Texts.Max(static text => ((Broiler.Graphics.Adapters.BFont)text.FontHandle!).LineSpacing)), page.Bounds("field").Height, 1.01);
    }

    /// <summary>What the page does with the field is not what it does with the button.</summary>
    [Fact]
    public void The_Button_Is_Not_The_Field()
    {
        using var picture = Picture.Of("<input type=file style=\"position:absolute;left:10px;top:10px;width:210px;height:23px;padding:2px 5px;background:#fff3bf\">");

        Assert.Equal("#FFF3BF", picture.At(2, 10));
        Assert.Equal(Ground, picture.At(8, 6));
        Assert.Equal("#FFF3BF", picture.At(50, 26));
    }

    [Theory]
    [InlineData("value=#2f9e44", "#2F9E44")]
    [InlineData("", "#000000")]
    [InlineData("value=red", "#000000")]
    [InlineData("value='#12345;'", "#000000")]
    public void A_Field_For_A_Colour_Shows_It(string attributes, string colour)
    {
        using var picture = Picture.Of($"<input type=color {attributes} style=\"position:absolute;left:10px;top:10px;margin:0\">");

        Assert.Equal((Ground, colour, Ground), (picture.At(2, 13), picture.At(25, 13), picture.At(47, 13)));
        Assert.Equal(Ground, picture.At(25, 3));
    }

    /// <summary>A picture that cannot be shown gives way to a text, and there always is one.</summary>
    [Theory]
    [InlineData("alt='Send it'", "Send it")]
    [InlineData("title=Tip", "Tip")]
    [InlineData("value=Val", "Val")]
    [InlineData("", "Submit")]
    public void A_Button_Without_Its_Picture_Has_A_Text(string attributes, string text)
    {
        using var page = FieldPage.Of($"<input type=image {attributes}>");

        Assert.Equal(text, string.Join(' ', Lines(page)));
    }

    [Fact]
    public void A_Button_Shows_Its_Picture()
    {
        const string Source = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='30' height='20'%3E%3Crect width='30' height='20' fill='%23ff0000'/%3E%3C/svg%3E";
        using var picture = Picture.Of($"<input type=image src=\"{Source}\" style=\"position:absolute;left:10px;top:10px\">");
        using var page = FieldPage.Of($"<input id=field type=image src=\"{Source}\">");

        Assert.Equal(("#FF0000", White), (picture.At(15, 10), picture.At(32, 10)));
        Assert.Equal((30f, 20f), (page.Bounds("field").Width, page.Bounds("field").Height));
        Assert.Empty(page.Texts);
    }

    /// <summary>HTML §4.10.14, "The regions of the gauge".</summary>
    [Theory]
    [InlineData("value=.5", "#107C10")]
    [InlineData("low=30 high=70 max=100 optimum=80 value=80", "#107C10")]
    [InlineData("low=30 high=70 max=100 optimum=80 value=70", "#107C10")]
    [InlineData("low=30 high=70 max=100 optimum=80 value=65", "#FFB900")]
    [InlineData("low=30 high=70 max=100 optimum=80 value=20", "#D83B01")]
    [InlineData("low=30 high=70 max=100 optimum=10 value=20", "#107C10")]
    [InlineData("low=30 high=70 max=100 optimum=10 value=50", "#FFB900")]
    [InlineData("low=30 high=70 max=100 optimum=10 value=80", "#D83B01")]
    [InlineData("low=30 high=70 max=100 value=50", "#107C10")]
    [InlineData("low=30 high=70 max=100 value=20", "#FFB900")]
    [InlineData("low=30 high=70 max=100 value=80", "#FFB900")]
    public void A_Meter_Says_How_Good_Its_Value_Is(string attributes, string colour)
    {
        using var page = FieldPage.Of($"<meter {attributes}></meter>");

        Assert.Contains(page.Container.CreateDisplayList().Items.OfType<FillRectItem>(), item => HexOf(item.Color) == colour);
    }

    private static string HexOf(BColor color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static string[] Lines(FieldPage page) => [.. page.Texts.OrderBy(static text => text.Bounds.X).Select(static text => text.Text.Trim())];
}
