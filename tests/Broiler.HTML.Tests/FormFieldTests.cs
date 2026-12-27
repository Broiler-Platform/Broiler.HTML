using System.Drawing;
using Broiler.HTML.Core.Entities;

namespace Broiler.HTML.Tests;

/// <summary>
/// A form field that the page gives no size has the one of what is in it, with its padding and its border, as in browsers: a line
/// in an <c>input</c> and a <c>select</c>, and <c>rows</c> lines in a <c>textarea</c>. The numbers are Chromium's.
/// </summary>
/// <remarks>
/// The default style sheet had a height for them, which took the padding in with <c>box-sizing: border-box</c>. The fields of
/// Bootstrap and Tailwind were half as high as in browsers for that, with their text below them. It had a least width, too, which
/// did not count for the box around a field, so fields in the cells of a table lay on each other. And a select showed all of its
/// options side by side.
/// </remarks>
public sealed class FormFieldTests
{
    /// <summary>A line of 24px, and 14px around it.</summary>
    /// <remarks>Browsers have <c>border-box</c> for buttons, selects and search fields by default.</remarks>
    private const string Style = "padding: 6px 12px; border: 1px solid; box-sizing: content-box; font: 16px/24px Arial; appearance: none; ";

    private const string Long = "A long text that is much wider than any field that it could be in, wherever that is";

    private static FieldPage PageOf(string field, string style = Style, string around = "FIELD") =>
        FieldPage.Of(around.Replace("FIELD", field.Replace("ID", $"id=\"f\" style=\"{style}\"")));

    [Theory]
    [InlineData("<input ID>", 1)]
    [InlineData("<input ID value=\"Text\">", 1)]
    [InlineData("<input ID value=\"" + Long + "\">", 1)]
    [InlineData("<input ID placeholder=\"Text\">", 1)]
    [InlineData("<input ID type=\"password\" value=\"Text\">", 1)]
    [InlineData("<input ID type=\"number\" value=\"1\">", 1)]
    [InlineData("<input ID type=\"search\">", 1)]
    [InlineData("<input ID type=\"date\">", 1)]
    [InlineData("<input ID type=\"file\">", 1)]
    [InlineData("<input ID type=\"unknown\">", 1)]
    [InlineData("<input ID type=\"submit\">", 1)]
    [InlineData("<input ID type=\"button\">", 1)]
    [InlineData("<input ID type=\"button\" value=\"One&#10;Two\">", 2)]
    [InlineData("<select ID></select>", 1)]
    [InlineData("<select ID><option>One</option></select>", 1)]
    [InlineData("<textarea ID rows=\"1\"></textarea>", 1)]
    [InlineData("<textarea ID></textarea>", 2)]
    [InlineData("<textarea ID>Text</textarea>", 2)]
    [InlineData("<textarea ID rows=\"0\"></textarea>", 2)]
    [InlineData("<textarea ID rows=\"5\"></textarea>", 5)]
    [InlineData("<textarea ID rows=\"5\">Text</textarea>", 5)]
    [InlineData("<textarea ID rows=\"5\" placeholder=\"Text\"></textarea>", 5)]
    // Browsers scroll in it, and here it grows.
    [InlineData("<textarea ID rows=\"2\">1\n2\n3</textarea>", 3)]
    public void A_Field_Is_As_High_As_Its_Lines(string field, int lines)
    {
        foreach (var sizing in new[] { "content-box", "border-box" })
        {
            using var page = PageOf(field, Style + $"box-sizing: {sizing}");
            // The button for files has a line of the font itself, which is higher than 24px in some.
            Assert.Equal((lines * 24) + 14, page.Bounds("f").Height, field.Contains("file", StringComparison.Ordinal) ? 2f : 0.1f);
        }
    }

    [Theory]
    [InlineData("height: 50px", 64)]
    [InlineData("height: 50px; box-sizing: border-box", 50)]
    [InlineData("min-height: 50px", 64)]
    [InlineData("max-height: 10px", 24)]
    [InlineData("height: auto", 38)]
    [InlineData("line-height: 3", 62)]
    public void The_Page_Can_Give_It_Another_Height(string style, int height)
    {
        foreach (var field in new[] { "<input ID>", "<input ID value=\"Text\">", "<select ID><option>One</option></select>", "<textarea ID rows=\"1\"></textarea>" })
        {
            using var page = PageOf(field, Style + style);
            Assert.Equal(height, page.Bounds("f").Height, 0.1f);
        }
    }

    /// <summary>HTML §15.5: the size that a page gives a button, a select or a search field has the border and the padding in it.</summary>
    [Theory]
    [InlineData("<button ID>Text</button>", true)]
    [InlineData("<input ID type=\"submit\">", true)]
    [InlineData("<input ID type=\"reset\">", true)]
    [InlineData("<input ID type=\"button\" value=\"Text\">", true)]
    [InlineData("<input ID type=\"search\">", true)]
    [InlineData("<select ID><option>One</option></select>", true)]
    [InlineData("<select ID size=\"2\"><option>One</option></select>", true)]
    [InlineData("<input ID>", false)]
    [InlineData("<input ID type=\"password\">", false)]
    [InlineData("<input ID type=\"date\">", false)]
    [InlineData("<textarea ID></textarea>", false)]
    public void Its_Size_Has_The_Border_In_It_Or_Not(string field, bool isBorderBox)
    {
        const string size = "width: 100px; height: 40px; border: 5px solid; padding: 2px 3px; ";
        using var page = PageOf(field, size);
        Assert.Equal(isBorderBox ? new SizeF(100, 40) : new SizeF(116, 54), page.Bounds("f").Size);

        using var other = PageOf(field, size + "box-sizing: content-box");
        Assert.Equal(new SizeF(116, 54), other.Bounds("f").Size);
    }

    [Theory]
    [InlineData("size")]
    [InlineData("strict")]
    public void Size_Containment_Leaves_It_Its_Line(string contain)
    {
        foreach (var field in new[] { "<input ID>", "<input ID value=\"Text\">", "<select ID></select>", "<select ID><option>Text</option></select>", "<textarea ID rows=\"1\">Text</textarea>" })
        {
            using var page = PageOf(field, Style + $"appearance: auto; contain: {contain}");
            using var other = PageOf(field.Replace("<option>Text</option>", string.Empty), Style + "appearance: auto");
            Assert.Equal(other.Bounds("f").Size, page.Bounds("f").Size);
        }
    }

    // It is only the box around the field that this is about. What is in the field is no item of a grid, and no cell.
    [Theory]
    [InlineData("block")]
    [InlineData("flex")]
    [InlineData("inline-flex")]
    [InlineData("flex; flex-direction: column; align-items: flex-end")]
    [InlineData("grid")]
    [InlineData("inline-grid")]
    [InlineData("inline")]
    [InlineData("inline-block")]
    [InlineData("table")]
    [InlineData("table-cell; float: left")]
    [InlineData("list-item")]
    [InlineData("block; position: absolute")]
    public void Its_Display_Does_Not_Count(string display)
    {
        foreach (var field in new[] { "<input ID value=\"Text\">", "<select ID><option>Text</option></select>", "<textarea ID rows=\"1\">Text</textarea>", "<input ID type=\"submit\" value=\"Text\">" })
        {
            using var page = PageOf(field, Style + $"width: 200px; text-align: left; display: {display}");

            var bounds = page.Bounds("f");
            Assert.Equal(new SizeF(226, 38), bounds.Size);
            var text = Assert.Single(page.Texts).Bounds;
            Assert.Equal(bounds.Left + 13, text.Left, 0.6f);
            Assert.InRange(text.Top, bounds.Top + 6, bounds.Top + 14);
        }
    }

    [Theory]
    [InlineData("<input ID>")]
    [InlineData("<input ID value=\"Text\">")]
    [InlineData("<input ID type=\"submit\">")]
    [InlineData("<select ID><option>One</option></select>")]
    public void Without_A_Style_Its_Line_Is_As_High_As_Its_Font_Makes_It(string field)
    {
        using var normal = PageOf(field, string.Empty);
        using var inHighLines = PageOf(field, string.Empty, "<div style=\"line-height: 60px\">FIELD</div>");
        using var inLowLine = PageOf(field, "line-height: 5px");

        var height = normal.Bounds("f").Height;
        Assert.InRange(height, 18, 22);
        Assert.Equal(height, inHighLines.Bounds("f").Height, 0.1f);
        Assert.Equal(height, inLowLine.Bounds("f").Height, 0.1f);
    }

    // That is so for a button as long as it looks like one of the browser, and for a select until the page draws it.
    [Theory]
    [InlineData("<input ID type=\"submit\">", "", false)]
    [InlineData("<input ID type=\"submit\">", "border-color: red", true)]
    [InlineData("<input ID type=\"submit\">", "background-color: white", true)]
    [InlineData("<input ID type=\"submit\">", "background-image: linear-gradient(red, blue)", true)]
    [InlineData("<input ID type=\"submit\">", "appearance: none", true)]
    [InlineData("<select ID><option>One</option></select>", "", false)]
    [InlineData("<select ID><option>One</option></select>", "border-color: red; background: white", false)]
    [InlineData("<select ID><option>One</option></select>", "appearance: none", true)]
    [InlineData("<input ID>", "", true)]
    public void A_Button_And_A_Select_Do_Not_Take_A_Line_Height(string field, string style, bool takesIt)
    {
        using var normal = PageOf(field, style);
        using var high = PageOf(field, "line-height: 60px;" + style);

        Assert.InRange(normal.Bounds("f").Height, 18, 22);
        Assert.Equal(takesIt ? 64 : normal.Bounds("f").Height, high.Bounds("f").Height, 0.1f);
    }

    [Theory]
    [InlineData("height: 100px")]
    [InlineData("min-height: 100px")]
    [InlineData("height: 100px; box-sizing: border-box; padding: 0 12px 0 40px")]
    [InlineData("height: 10px; padding: 30px")]
    [InlineData("height: 100px; width: 100%; margin-bottom: 20px")]
    public void The_Text_Is_In_The_Middle(string style)
    {
        foreach (var field in new[] { "<input ID value=\"Text\">", "<input ID type=\"submit\" value=\"Text\">", "<select ID><option>Text</option></select>" })
        {
            using var page = PageOf(field, Style + style);

            RectangleF bounds = page.Bounds("f"), text = Assert.Single(page.Texts).Bounds;
            Assert.Equal(bounds.Top + (bounds.Height / 2), text.Top + (text.Height / 2), 1.5f);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("height: 60px")]
    [InlineData("padding: 30px 10px 5px")]
    [InlineData("margin: 10px 0 30px")]
    public void It_Stands_On_The_Line_With_Its_Text(string style)
    {
        foreach (var field in new[] { "<input ID value=\"Text\">", "<input ID type=\"submit\" value=\"Text\">", "<select ID><option>Text</option></select>" })
        {
            using var page = PageOf(field, Style + style, "<p style=\"font: 16px/24px Arial\">Name FIELD</p>");
            Assert.Equal(page.Texts[0].Bounds.Top, page.Texts[1].Bounds.Top, 0.6f);
        }

        using var empty = PageOf("<input ID>", Style + style, "<p style=\"font: 16px/24px Arial\">Name FIELD</p>");
        using var other = PageOf("<input ID value=\"Text\">", Style + style, "<p style=\"font: 16px/24px Arial\">Name FIELD</p>");
        Assert.Equal(other.Bounds("f"), empty.Bounds("f"));
        Assert.Equal(other.Texts[0].Bounds, empty.Texts[0].Bounds);
    }

    [Theory]
    [InlineData("<textarea ID></textarea>")]
    [InlineData("<textarea ID>Text</textarea>")]
    public void A_Text_Area_Stands_On_The_Line_With_Its_Edge(string field)
    {
        using var page = PageOf(field, around: "<p>FIELD<b id=\"b\" style=\"display: inline-block; width: 9px; height: 9px\"></b></p>");

        Assert.Equal(page.Bounds("b").Bottom, page.Bounds("f").Bottom, 0.1f);
    }

    [Theory]
    [InlineData("<div>FIELD</div>NEXT")]
    [InlineData("<p style=\"margin: 0\">Name FIELD</p>NEXT")]
    [InlineData("<form><b style=\"display: block\">Name</b>FIELD</form>NEXT")]
    [InlineData("<ul style=\"margin: 0\"><li>FIELD</li></ul>NEXT")]
    [InlineData("<div>FIELD NEXT</div>")]
    [InlineData("<div>FIELD<br><i id=\"n\">Next</i></div>")]
    [InlineData("<div style=\"display: flex\"><div>FIELD</div></div>NEXT")]
    [InlineData("<div style=\"overflow: hidden\">FIELD</div>NEXT")]
    public void Its_Lower_Margin_Is_Free(string around)
    {
        foreach (var field in new[] { "<input ID>", "<input ID value=\"Text\">", "<select ID><option>One</option></select>", "<input ID type=\"submit\">", "<textarea ID></textarea>", "<textarea ID>Text</textarea>" })
        {
            foreach (var style in new[] { "margin: 10px 0 30px", "margin: 10px 0 30px; width: 100%; box-sizing: border-box" })
            {
                using var page = PageOf(field, Style + style, around.Replace("NEXT", "<div id=\"n\">Next</div>"));

                // A text area stands on its line with its edge, and the line goes on below that by a few pixels.
                Assert.InRange(page.Bounds("n").Top - page.Bounds("f").Bottom, 30, field.StartsWith("<textarea") ? 35 : 30.6);
            }
        }
    }

    // The numbers are Chromium's for 16px Arial.
    [Theory]
    [InlineData("<input ID type=\"date\">", 133)]
    [InlineData("<input ID type=\"time\">", 105)]
    [InlineData("<input ID type=\"datetime-local\">", 215)]
    [InlineData("<input ID type=\"month\">", 161)]
    [InlineData("<input ID type=\"week\">", 150)]
    [InlineData("<input ID type=\"file\">", 303)]
    [InlineData("<input ID type=\"number\" size=\"5\">", 207)]
    [InlineData("<input ID type=\"email\" size=\"5\">", 68)]
    [InlineData("<input ID>", 207)]
    [InlineData("<input ID value=\"" + Long + "\">", 207)]
    [InlineData("<input ID size=\"2\">", 40)]
    [InlineData("<input ID size=\"2\" type=\"password\" value=\"" + Long + "\">", 40)]
    [InlineData("<input ID size=\"10\">", 114)]
    [InlineData("<input ID size=\"50\">", 485)]
    [InlineData("<input ID size=\"0\">", 207)]
    [InlineData("<textarea ID></textarea>", 201)]
    [InlineData("<textarea ID>Text</textarea>", 201)]
    [InlineData("<textarea ID cols=\"10\"></textarea>", 108)]
    [InlineData("<textarea ID cols=\"40\"></textarea>", 386)]
    public void A_Field_Is_As_Wide_As_So_Many_Characters(string field, int width)
    {
        foreach (var around in new[] { "FIELD", "<div style=\"display: flex; flex-direction: column; align-items: start\">FIELD</div>", "<div style=\"float: left\">FIELD</div>", "<table><tr><td>FIELD</td></tr></table>" })
        {
            using var page = PageOf(field, Style, around);
            Assert.InRange(page.Bounds("f").Width, width + 26 - 2, width + 26 + 2);
        }
    }

    [Theory]
    [InlineData("width: 40px", 66)]
    [InlineData("width: 40px; box-sizing: border-box", 40)]
    [InlineData("max-width: 40px", 66)]
    [InlineData("min-width: 700px", 726)]
    [InlineData("width: 100%; box-sizing: border-box", 784)]
    public void The_Page_Can_Give_It_Another_Width(string style, int width)
    {
        foreach (var field in new[] { "<input ID>", "<input ID value=\"" + Long + "\">", "<textarea ID></textarea>", "<select ID><option>" + Long + "</option></select>" })
        {
            using var page = PageOf(field, Style + style);
            Assert.Equal(width, page.Bounds("f").Width, 0.1f);
        }
    }

    // It goes to the next line as it is. Browsers do not make it narrower than its text, and do not break that.
    [Theory]
    [InlineData("<input ID type=\"submit\" value=\"A text of some words\">", "", 0)]
    [InlineData("<input ID type=\"submit\" value=\"One&#10;A text of some words&#10;Two\">", "", 0)]
    [InlineData("<select ID><option>A text of some words</option></select>", "", 0)]
    [InlineData("<select ID><option>A text of some words</option></select>", "appearance: auto", 20)]
    [InlineData("<select ID><option selected>One</option><option>A text of some words</option><option>Two</option></select>", "", 0)]
    public void At_The_End_Of_A_Line_It_Is_As_Wide_As_Its_Text(string field, string style, int arrow)
    {
        using var text = FieldPage.Of("<span id=\"n\" style=\"font: 16px Arial\">A text of some words</span>");
        var width = text.Bounds("n").Width + 26 + arrow;

        foreach (var around in new[] { "FIELD", "<div style=\"width: 200px\">Some words before it FIELD</div>", "<div style=\"width: 40px\">FIELD</div>", "<div style=\"float: left\"><div style=\"width: 40px\">FIELD</div></div>" })
        {
            using var page = PageOf(field, Style + style, around);

            var bounds = page.Bounds("f");
            Assert.Equal(width, bounds.Width, 0.1f);
            Assert.All(page.Texts.Where(item => item.Bounds.Top > bounds.Top), item => Assert.InRange(item.Bounds.Bottom, bounds.Top, bounds.Bottom));
        }
    }

    // It is as wide as the widest option all the same.
    [Theory]
    [InlineData("<option>One</option><option>Two</option>", "One")]
    [InlineData("<option>One</option><option selected>Two</option><option>Three</option>", "Two")]
    [InlineData("\n<optgroup label=\"A\">\n<option> One </option>\n<option selected> Two </option>\n</optgroup>\n", "Two")]
    [InlineData("<option hidden>One</option><option>Two</option>", "One")]
    [InlineData("<option style=\"display: none\">One</option><option>Two</option>", "One")]
    [InlineData("<optgroup label=\"A\" style=\"display: none\"><option>One</option></optgroup><option>Two</option>", "One")]
    [InlineData("<option label=\"Two\">One</option>", "Two")]
    [InlineData("<option style=\"font-size: 40px; line-height: 90px\">One</option>", "One")]
    [InlineData("Text<option>One</option>", "One")]
    [InlineData("<option></option><option>Two</option>", "")]
    [InlineData("", "")]
    [InlineData("\n", "")]
    public void A_Select_Shows_The_Option_That_Is_Selected(string options, string shown)
    {
        using var page = PageOf($"<select ID>{options}</select>", around: "<p style=\"font: 16px/24px Arial\">Name FIELD</p>");
        using var other = PageOf("<select ID><option>One</option></select>", around: "<p style=\"font: 16px/24px Arial\">Name FIELD</p>");

        Assert.Equal(shown, string.Concat(page.Texts.Skip(1).Select(static text => text.Text)));
        Assert.Equal(other.Bounds("f").Top, page.Bounds("f").Top);
        Assert.Equal(other.Bounds("f").Height, page.Bounds("f").Height);
        Assert.Equal(other.Texts[0].Bounds, page.Texts[0].Bounds);
        Assert.Equal(options.Split("<option").Length, page.Container.GetHtml(HtmlGenerationStyle.None).Split("<option").Length);
    }

    [Theory]
    [InlineData(2, "")]
    [InlineData(4, "")]
    [InlineData(9, "")]
    [InlineData(4, "display: inline")]
    [InlineData(4, "display: inline-flex")]
    [InlineData(4, "display: flex; float: left")]
    public void A_List_Has_A_Row_For_Each_Option(int size, string style)
    {
        using var page = PageOf($"<select ID size=\"{size}\"><option>One</option><option selected>Two</option><option>Three</option></select>", "padding: 0; border: 0; font: 20px/60px monospace;" + style);

        var bounds = page.Bounds("f");
        double row = RowOf(page);
        Assert.Equal(size * row, bounds.Height, 0.1);
        Assert.Equal(["One", "Two", "Three"], page.Texts.Select(static text => text.Text));
        Assert.Equal([0, (int)row, (int)(2 * row)], page.Texts.Select(text => (int)Math.Round(text.Bounds.Top - page.Texts[0].Bounds.Top)));
        Assert.Equal(page.Texts[2].Bounds.Width + 4, bounds.Width, 0.6f);
        Assert.Equal(2, page.Texts[2].Bounds.Left - bounds.Left, 0.6f);
        Assert.Empty(page.InkIn(new RectangleF(0, bounds.Bottom, 400, 200)));
    }

    /// <summary>How high an option is at 20px: 25px, or 1px more than a line of the font if that is higher than 1.2em.</summary>
    private static double RowOf(FieldPage page) =>
        Math.Max(24, ((Broiler.Graphics.Adapters.BFont)page.Texts[0].FontHandle!).LineSpacing) + 1;

    [Fact]
    public void A_List_Has_Its_Rows_Without_An_Option_And_Leaves_Out_A_Hidden_One()
    {
        using var empty = PageOf("<select ID size=\"4\"></select>", "padding: 0; border: 0; font: 20px Arial");
        using var page = PageOf("<select ID size=\"4\">Text<option>One</option><option style=\"display: none\">A long one</option><optgroup label=\"A\"><option>Three</option></optgroup></select>", "padding: 0; border: 0; font: 20px Arial");

        double row = RowOf(page);
        Assert.Equal(4 * row, empty.Bounds("f").Height, 0.1);
        Assert.Equal(["One", "A", "Three"], page.Texts.Select(static text => text.Text));
        Assert.Equal(2 * row, page.Texts[2].Bounds.Top - page.Texts[0].Bounds.Top, 0.6);
        Assert.Equal(page.Texts[2].Bounds.Width + 4 + 18, page.Bounds("f").Width, 0.6f);
    }

    [Theory]
    [InlineData("")]
    [InlineData("text-transform: uppercase")]
    public void A_Select_Has_No_Other_Padding_By_Itself(string style)
    {
        using var page = PageOf("<select ID><option>One</option></select>", style);

        RectangleF bounds = page.Bounds("f"), text = Assert.Single(page.Texts).Bounds;
        Assert.Equal(5, text.Left - bounds.Left, 0.6f);
        Assert.Equal(17, bounds.Right - text.Right, 0.6f);
    }

    [Theory]
    [InlineData("ltr", 4, 16)]
    [InlineData("rtl", 16, 4)]
    public void A_Select_Has_A_Place_For_Its_Arrow(string direction, int left, int right)
    {
        using var page = PageOf("<select ID><option>One</option></select>", $"direction: {direction}; padding: 0; border: 0; font: 16px Arial");

        RectangleF bounds = page.Bounds("f"), text = Assert.Single(page.Texts).Bounds;
        Assert.Equal(left, text.Left - bounds.Left, 0.6f);
        Assert.Equal(right, bounds.Right - text.Right, 0.6f);
    }

    // As browsers have it for all that has no position.
    [Theory]
    [InlineData("<input ID value=\"MMMMMMM\">")]
    [InlineData("<input ID type=\"submit\" value=\"MMMMMMM\">")]
    [InlineData("<select ID><option>MMMMMMM</option></select>")]
    [InlineData("<textarea ID>MMMMMMM</textarea>")]
    public void A_Menu_Over_It_Covers_All_Of_It(string field)
    {
        const string Style = "border: 0; background: white; color: black; font: 16px/24px Arial";
        using var without = PageOf(field, Style, "<p>FIELD</p>");
        using var page = PageOf(field, Style, "<div style=\"position: absolute; left: 0; top: 0; width: 400px; height: 200px; background: white\"></div><p>FIELD</p>");

        Assert.NotEmpty(without.InkIn(without.Bounds("f")));
        Assert.Empty(page.InkIn(page.Bounds("f")));
    }

    [Theory]
    [InlineData("<table><tr><td>FIELD</td><td id=\"n\">Next</td></tr></table>")]
    [InlineData("<span style=\"display: inline-block\">FIELD</span><span id=\"n\" style=\"display: inline-block\">Next</span>")]
    [InlineData("<div style=\"float: left\">FIELD</div><div id=\"n\" style=\"float: left\">Next</div>")]
    [InlineData("<div style=\"display: flex\"><div>FIELD</div><div id=\"n\">Next</div></div>")]
    public void What_Is_Beside_It_Does_Not_Lie_On_It(string around)
    {
        foreach (var field in new[] { "<input ID>", "<input ID value=\"Text\">", "<textarea ID></textarea>", "<textarea ID>Text</textarea>", "<select ID><option>One</option></select>" })
        {
            using var page = PageOf(field, string.Empty, around);
            Assert.True(page.Bounds("n").Left >= page.Bounds("f").Right - 0.1, $"{field}: {page.Bounds("f")}, {page.Bounds("n")}");
        }
    }

    [Theory]
    [InlineData("<input ID value=\"MMMMMMMMMMMMMMMM\">")]
    [InlineData("<input ID type=\"submit\" value=\"MMMMMMMMMMMMMMMM\">")]
    [InlineData("<select ID><option>MMMMMMMMMMMMMMMM</option></select>")]
    public void A_Long_Text_Ends_Before_The_Padding(string field)
    {
        using var page = PageOf(field, "position: absolute; left: 10px; top: 10px; width: 60px; padding: 30px; border: 0; box-sizing: content-box; background: white; appearance: none; font: 16px/24px Arial");

        var bounds = page.Bounds("f");
        Assert.Equal(new RectangleF(10, 10, 120, 84), bounds);
        Assert.NotEmpty(page.InkIn(new RectangleF(bounds.Right - 50, bounds.Top, 20, bounds.Height)));
        Assert.Empty(page.InkIn(new RectangleF(bounds.Right - 29, bounds.Top, 200, bounds.Height)));
        Assert.Empty(page.InkIn(new RectangleF(0, bounds.Bottom + 1, 400, 200)));
    }

    [Theory]
    [InlineData("<input ID>")]
    [InlineData("<input ID style=\"writing-mode: vertical-rl\">")]
    public void Typing_Does_Not_Change_Its_Size(string field)
    {
        using var page = PageOf(field);
        var bounds = page.Bounds("f");

        foreach (var typed in new[] { "a", Long, "b", string.Empty, "c" })
        {
            Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(page.Inside("f"), typed));
            page.Container.PerformLayout();

            Assert.Equal(bounds, page.Bounds("f"));
            Assert.Equal(typed.Replace(" ", string.Empty), string.Concat(page.Texts.Select(static text => text.Text)).Replace(" ", string.Empty));
        }
    }

    [Theory]
    [InlineData("<input ID>", "", 28, 264)]
    [InlineData("<input ID value=\"Text\">", "", 28, 264)]
    [InlineData("<input ID value=\"" + Long + "\">", "", 28, 264)]
    [InlineData("<input ID value=\"Text\">", "height: 100px", 28, 104)]
    [InlineData("<input ID value=\"Text\">", "width: 60px; height: 100px", 64, 104)]
    [InlineData("<textarea ID rows=\"3\"></textarea>", "", 76, 252)]
    [InlineData("<textarea ID rows=\"3\">Text</textarea>", "", 76, 252)]
    [InlineData("<textarea ID rows=\"3\">Text</textarea>", "width: 100px", 104, 252)]
    public void With_Vertical_Text_Its_Lines_Are_Beside_Each_Other(string field, string style, int width, int height)
    {
        using var page = PageOf(field, "writing-mode: vertical-rl; padding: 2px; border: 0; font: 20px/24px Arial;" + style);

        var bounds = page.Bounds("f");
        Assert.Equal(width, bounds.Width, 1f);
        Assert.Equal(height, bounds.Height, 1f);
    }

    [Fact]
    public void Copied_Text_Has_It_In_Its_Line()
    {
        using var page = FieldPage.Of(
            "<p>Name <input value=\"Ada\"> and <input> or <input placeholder=\"hint\"> then <select><option>One</option></select> <input type=\"submit\" value=\"Go\"></p><input style=\"display: block\" value=\"Own\"><p>End</p>");
        page.Container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);

        string[] lines = [.. page.Container.GetSelectedText()!.Split('\n').Select(static line => string.Join(' ', line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))).Where(static line => line.Length > 0)];
        Assert.Equal(["Name Ada and or then Go", "Own", "End"], lines);
    }

    [Theory]
    [InlineData("<input ID type=\"checkbox\">", 13, 13, 0)]
    [InlineData("<input ID type=\"radio\">", 13, 13, 0)]
    [InlineData("<input ID type=\"range\">", 129, 16, 0)]
    [InlineData("<input ID type=\"color\">", 50, 27, -6)]
    public void One_Without_A_Line_Has_A_Size_Of_Its_Own(string field, int width, int height, int below)
    {
        using var page = PageOf(field, string.Empty, "<p>FIELD<b id=\"b\" style=\"display: inline-block; width: 9px; height: 9px\"></b></p>");

        Assert.Equal(new SizeF(width, height), page.Bounds("f").Size);
        Assert.Equal(page.Bounds("b").Bottom - below, page.Bounds("f").Bottom, 0.1f);
    }

    [Theory]
    [InlineData("<input ID type=\"hidden\" value=\"Text\">", "")]
    [InlineData("<input ID value=\"Text\">", "display: none")]
    [InlineData("<select ID><option>One</option></select>", "display: none")]
    [InlineData("<textarea ID>Text</textarea>", "display: none")]
    public void A_Hidden_One_Is_Not_There(string field, string style)
    {
        using var page = PageOf(field, style, "<p>FIELD<b id=\"b\">End</b></p>");
        using var without = FieldPage.Of("<p><b id=\"b\">End</b></p>");

        Assert.Equal("End", Assert.Single(page.Texts).Text);
        Assert.Equal(without.Bounds("b"), page.Bounds("b"));
    }
}
