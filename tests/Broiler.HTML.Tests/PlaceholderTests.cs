using System.Drawing;
using Broiler.CSS.Dom;
using Broiler.Graphics.Color;
using Broiler.HTML.Core.Entities;

namespace Broiler.HTML.Tests;

/// <summary>
/// The text that a field shows while it is empty: its <c>placeholder</c> (HTML §4.10.5.3.10 and §4.10.11), in the style of
/// <c>::placeholder</c>. Measured in Chromium.
/// </summary>
/// <remarks>
/// It was not drawn, so a search box and the fields of a form were empty boxes. That takes a Broiler.CSS that knows the
/// pseudo-element. The one in use when this was written does not, so these tests wait for the next one.
/// </remarks>
public sealed class PlaceholderTests
{
    private static readonly BColor Grey = BColor.FromArgb(255, 117, 117, 117);

    public PlaceholderTests() => Assert.SkipUnless(
        CssStyleEngine.NormalizePseudoElement("::placeholder") is not null, "This Broiler.CSS has no style for a placeholder.");

    [Theory]
    [InlineData("<input placeholder=\"marker\">")]
    [InlineData("<input type=\"text\" value=\"\" placeholder=\"marker\">")]
    [InlineData("<input type=\"search\" placeholder=\"marker\">")]
    [InlineData("<input type=\"url\" placeholder=\"marker\">")]
    [InlineData("<input type=\"tel\" placeholder=\"marker\">")]
    [InlineData("<input type=\"email\" placeholder=\"marker\">")]
    [InlineData("<input type=\"password\" placeholder=\"marker\">")]
    [InlineData("<input type=\"number\" placeholder=\"marker\">")]
    [InlineData("<input type=\"bogus\" placeholder=\"marker\">")]
    [InlineData("<input placeholder=\"mar&#13;&#10;ker\">")]
    [InlineData("<textarea placeholder=\"marker\"></textarea>")]
    [InlineData("<textarea placeholder=\"marker\">\n</textarea>")]
    public void An_Empty_Field_Shows_It(string field)
    {
        using var page = FieldPage.Of(field);

        var text = Assert.Single(page.Texts);
        Assert.Equal("marker", text.Text);
        Assert.Equal(Grey, text.Color);
    }

    [Theory]
    [InlineData("<input placeholder=\"\">")]
    [InlineData("<input placeholder=\"marker\" value=\"x\">")]
    [InlineData("<input placeholder=\"marker\" value=\" \">")]
    [InlineData("<textarea placeholder=\"marker\">x</textarea>")]
    [InlineData("<textarea placeholder=\"marker\"> </textarea>")]
    // The parser drops the first line feed, and the second one is a value.
    [InlineData("<textarea placeholder=\"marker\">\n\n</textarea>")]
    [InlineData("<input type=\"checkbox\" placeholder=\"marker\">")]
    [InlineData("<input type=\"date\" placeholder=\"marker\">")]
    [InlineData("<input type=\"submit\" value=\"\" placeholder=\"marker\">")]
    [InlineData("<select placeholder=\"marker\"></select>")]
    [InlineData("<p placeholder=\"marker\"></p>")]
    public void Nothing_Else_Shows_It(string element)
    {
        using var page = FieldPage.Of(element);

        Assert.DoesNotContain(page.Texts, static text => text.Text == "marker");
    }

    [Theory]
    [InlineData("::placeholder { color: rgb(1, 2, 3) }", 1, 2, 3)]
    [InlineData("::-webkit-input-placeholder { color: rgb(1, 2, 3) }", 1, 2, 3)]
    [InlineData("input { color: rgb(1, 2, 3) }", 117, 117, 117)]
    [InlineData("input { color: rgb(1, 2, 3) } ::placeholder { color: inherit }", 1, 2, 3)]
    [InlineData("input:disabled::placeholder { color: rgb(1, 2, 3) }", 117, 117, 117)]
    [InlineData("body { color: white; background: black }", 117, 117, 117)]
    public void The_Page_Can_Colour_It(string css, int red, int green, int blue)
    {
        using var page = FieldPage.Of($"<style>{css}</style><input placeholder=\"marker\">");

        Assert.Equal(BColor.FromArgb(255, red, green, blue), Assert.Single(page.Texts).Color);
    }

    [Fact]
    public void The_Page_Can_Style_Its_Text_But_Not_Its_Place()
    {
        const string Field = "<input style=\"width: 200px; font-size: 16px\" placeholder=\"marker\">";
        using var plain = FieldPage.Of(Field);
        using var large = FieldPage.Of($"<style>::placeholder {{ font-size: 2em; text-transform: uppercase }}</style>{Field}");
        using var elsewhere = FieldPage.Of(
            "<style>::placeholder { display: none; position: absolute; left: 90px; float: right; margin: 40px; width: 1px; height: 0 }</style>" + Field);

        var (before, after) = (Assert.Single(plain.Texts), Assert.Single(large.Texts));
        Assert.Equal("MARKER", after.Text);
        Assert.InRange(after.Bounds.Height, before.Bounds.Height * 1.8f, before.Bounds.Height * 2.2f);
        Assert.Equal(before.Bounds, Assert.Single(elsewhere.Texts).Bounds);
    }

    // As a page has it that shows a label in the place of the placeholder.
    [Theory]
    [InlineData("color: transparent")]
    [InlineData("opacity: 0")]
    [InlineData("visibility: hidden")]
    public void The_Page_Can_Hide_It(string css)
    {
        using var page = FieldPage.Of($"<style>input {{ border: 0; width: 200px; height: 40px }} ::placeholder {{ {css} }}</style><input id=\"f\" placeholder=\"MMMM\">");

        Assert.Empty(page.InkIn(page.Bounds("f")));
    }

    [Theory]
    [InlineData("height: 60px")]
    [InlineData("height: 60px; line-height: 10px")]
    [InlineData("height: 60px; line-height: 200px")]
    [InlineData("height: 60px; font-size: 30px")]
    [InlineData("height: 20px; padding: 30px 8px")]
    [InlineData("height: 60px; padding: 10px; box-sizing: border-box")]
    // The line that a text would have is higher than the field.
    [InlineData("height: 10px; padding: 25px; line-height: 50px")]
    // It is as high as a line then, which it was not with nothing in it.
    [InlineData("height: auto; padding: 20px")]
    [InlineData("height: 100%; padding: 20px")]
    public void In_An_Input_It_Is_In_The_Middle_Of_The_Height(string style)
    {
        using var page = FieldPage.Of($"<input id=\"f\" style=\"width: 200px; {style}\" placeholder=\"marker\">");

        var (field, text) = (page.Bounds("f"), Assert.Single(page.Texts).Bounds);
        Assert.InRange(field.Height, 57, 84);
        Assert.Equal(field.Top + (field.Height / 2), text.Top + (text.Height / 2), 1f);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    public void In_A_Text_Area_It_Begins_At_The_Top_And_Takes_Several_Lines(string content)
    {
        using var page = FieldPage.Of(
            $"<textarea id=\"f\" style=\"width: 200px; height: 90px; padding: 10px; border: 1px solid\" placeholder=\"one&#13;&#10;two\">{content}</textarea>");

        var field = page.Bounds("f");
        Assert.Equal(["one", "two"], page.Texts.Select(static text => text.Text));
        var (one, two) = (page.Texts[0].Bounds, page.Texts[1].Bounds);
        Assert.Equal((field.Left + 11, field.Left + 11), (one.Left, two.Left));
        Assert.Equal(field.Top + 11, one.Top, 1f);
        Assert.Equal(one.Bottom, two.Top, 1f);
    }

    [Theory]
    [InlineData("text-align: left", 0f)]
    [InlineData("text-align: center", 0.5f)]
    [InlineData("text-align: right", 1f)]
    [InlineData("direction: rtl", 1f)]
    public void It_Is_Where_The_Text_Of_The_Field_Would_Be(string style, float share)
    {
        foreach (var field in new[] { "<input id=\"f\" STYLE placeholder=\"marker\">", "<textarea id=\"f\" STYLE placeholder=\"marker\"></textarea>" })
        {
            using var page = FieldPage.Of(field.Replace("STYLE", $"style=\"width: 300px; padding: 0 20px; border: 0; {style}\""));

            var (box, text) = (page.Bounds("f"), Assert.Single(page.Texts).Bounds);
            Assert.Equal(box.Left + 20 + ((300 - text.Width) * share), text.Left, 1f);
        }
    }

    [Fact]
    public void An_Input_Shows_All_Of_Its_Spaces()
    {
        using var page = FieldPage.Of("<input placeholder=\"marker\"><br><input placeholder=\"       marker\">");

        Assert.InRange(page.Texts[1].Bounds.Left - page.Texts[0].Bounds.Left, 15, 40);
    }

    [Theory]
    [InlineData("<p>a FIELD b</p>")]
    [InlineData("<p style=\"display: flex\">FIELD<b>b</b></p>")]
    [InlineData("<div style=\"display: inline-block\">FIELD</div> b")]
    [InlineData("<fieldset style=\"float: left\"><legend>a</legend>FIELD</fieldset>b")]
    public void A_Field_Is_As_Large_With_It_As_Without(string body)
    {
        foreach (var field in new[]
                 {
                     "<input id=\"f\">", "<input id=\"f\" style=\"height: 40px\">", "<input id=\"f\" style=\"max-width: 80px; padding: 9px\">",
                     "<input id=\"f\" style=\"box-sizing: border-box; padding: 9px\">", "<input id=\"f\" style=\"line-height: 3\">",
                     "<textarea id=\"f\"></textarea>", "<textarea id=\"f\" style=\"width: 90px; height: 90px\"></textarea>",
                 })
        {
            var (without, with) = (
                FieldPage.Of(body.Replace("FIELD", field) + "<p id=\"end\">c</p>"),
                FieldPage.Of(body.Replace("FIELD", field.Replace("id=", "placeholder=\"A text that is wider than each of the fields\" id=")) + "<p id=\"end\">c</p>"));
            using (without)
            using (with)
            {
                Assert.True(with.Texts.Count > without.Texts.Count);
                Assert.Equal(without.Bounds("f"), with.Bounds("f"));
                Assert.Equal(without.Bounds("end"), with.Bounds("end"));
            }
        }
    }

    // A page is as long as what is in it, whether one can see that or not.
    [Theory]
    [InlineData("<textarea style=\"min-width: 0; width: 60px; height: 40px\" ATTRIBUTE></textarea>")]
    [InlineData("<textarea style=\"min-width: 0; width: 60px\" ATTRIBUTE></textarea>")]
    public void A_Page_Is_As_Long_With_It_As_Without(string area)
    {
        using var without = FieldPage.Of(area);
        using var with = FieldPage.Of(area.Replace("ATTRIBUTE", "placeholder=\"MMM MMM MMM MMM MMM MMM MMM\""));

        Assert.Equal(without.Container.ActualSize, with.Container.ActualSize);
    }

    // In a window that is as tall as the page, no field has a height of it, and a box at the end of it is below all the others.
    [Theory]
    [InlineData("<textarea id=\"f\" style=\"min-width: 0; width: 60px; height: 10vh\" ATTRIBUTE></textarea>")]
    [InlineData("<div style=\"position: relative; height: 100vh\"><textarea id=\"f\" style=\"min-width: 0; width: 60px\" ATTRIBUTE></textarea><b style=\"position: absolute; left: 0; bottom: 0\">end</b></div>")]
    public void A_Window_Is_As_Tall_With_It_As_Without(string body)
    {
        using var without = FieldPage.Of(body, height: 0);
        using var with = FieldPage.Of(body.Replace("ATTRIBUTE", "placeholder=\"MMM MMM MMM MMM MMM MMM MMM MMM MMM MMM\""), height: 0);

        Assert.Equal(without.Bounds("f"), with.Bounds("f"));
        Assert.Equal(without.Container.ActualSize, with.Container.ActualSize);
    }

    // A cell measures what is in it like that, too. So the line of an input has to be no higher than its text.
    [Fact]
    public void An_Input_Stays_In_The_Middle_Of_A_Table_Cell()
    {
        const string Cell = "<table><tr><td style=\"height: 90px\"><input id=\"f\" STYLE><td>b</table>";
        using var without = FieldPage.Of(Cell.Replace("STYLE", "style=\"line-height: 60px\""));
        using var with = FieldPage.Of(Cell.Replace("STYLE", "style=\"line-height: 60px\" placeholder=\"marker\""));

        Assert.Equal(without.Bounds("f"), with.Bounds("f"));
    }

    [Theory]
    [InlineData("<input id=\"f\" style=\"width: 60px\" placeholder=\"MMMMMMMMMMMMMMMMMMMM\">")]
    [InlineData("<input id=\"f\" style=\"width: 60px; height: 12px; font-size: 60px\" placeholder=\"MMM\">")]
    [InlineData("<textarea id=\"f\" style=\"min-width: 0; width: 60px; height: 40px\" placeholder=\"MMM MMM MMM MMM MMM MMM MMM\"></textarea>")]
    [InlineData("<textarea id=\"f\" style=\"min-width: 0; width: 60px\" placeholder=\"MMM MMM MMM MMM MMM MMM MMM\"></textarea>")]
    public void What_Does_Not_Fit_Is_Cut_Off(string field)
    {
        using var page = FieldPage.Of(field);

        var box = page.Bounds("f");
        Assert.NotEmpty(page.InkIn(RectangleF.Inflate(box, -2, -2)));
        Assert.Empty(page.InkIn(new RectangleF(box.Right + 1, 0, 200, 300)));
        Assert.Empty(page.InkIn(new RectangleF(0, box.Bottom + 1, 400, 200)));
    }

    // As browsers have it for all that has no position.
    [Theory]
    [InlineData("<input id=\"f\" placeholder=\"MMMMMMM\" style=\"border: 0\">")]
    [InlineData("<textarea id=\"f\" placeholder=\"MMMMMMM\" style=\"border: 0\"></textarea>")]
    public void A_Menu_Over_The_Field_Covers_It(string field)
    {
        using var without = FieldPage.Of($"<p>{field}</p>");
        using var page = FieldPage.Of($"<div style=\"position: absolute; left: 0; top: 0; width: 400px; height: 200px; background: white\"></div><p>{field}</p>");

        Assert.NotEmpty(without.InkIn(without.Bounds("f")));
        Assert.Empty(page.InkIn(page.Bounds("f")));
    }

    [Fact]
    public void A_Low_Line_Does_Not_Cut_It()
    {
        using var low = FieldPage.Of("<input id=\"f\" placeholder=\"MMM\" style=\"border: 0; line-height: 4px\">");
        using var normal = FieldPage.Of("<input id=\"f\" placeholder=\"MMM\" style=\"border: 0\">");

        Assert.NotEmpty(normal.InkIn(normal.Bounds("f")));
        Assert.Equal(normal.InkIn(normal.Bounds("f")), low.InkIn(low.Bounds("f")));
    }

    // The text of the field would run down.
    [Theory]
    [InlineData("<input id=\"f\" placeholder=\"MMMMMMM\" style=\"border: 0; writing-mode: vertical-rl\">")]
    [InlineData("<textarea id=\"f\" placeholder=\"MMMMMMM\" style=\"border: 0; writing-mode: vertical-rl\"></textarea>")]
    public void It_Runs_As_The_Text_Of_The_Field_Would(string field)
    {
        using var page = FieldPage.Of(field);

        var ink = page.InkIn(page.Bounds("f"));
        Assert.InRange(ink.Max(static point => point.Y) - ink.Min(static point => point.Y), 60, 100);
        Assert.InRange(ink.Max(static point => point.X) - ink.Min(static point => point.X), 8, 16);
    }

    // Component libraries make a field a flex container. For what is in it, that does not count.
    [Theory]
    [InlineData("flex")]
    [InlineData("inline-flex")]
    [InlineData("grid")]
    [InlineData("table")]
    public void It_Shows_Whatever_The_Display_Of_The_Field_Is(string display)
    {
        foreach (var field in new[] { "<input FIELD>", "<textarea FIELD></textarea>" })
        {
            using var page = FieldPage.Of(field.Replace("FIELD", $"id=\"f\" placeholder=\"MMM\" style=\"border: 0; width: 200px; height: 30px; display: {display}\""));
            Assert.NotEmpty(page.InkIn(page.Bounds("f")));
        }
    }

    // In browsers, the text of an input ends before the padding, and that of a text area goes on in it.
    [Fact]
    public void The_Padding_Is_Free_In_An_Input_Only()
    {
        using var page = FieldPage.Of(
            "<input id=\"a\" style=\"position: absolute; left: 10px; top: 10px; width: 100px; padding: 30px; border: 0\" placeholder=\"MMMMMMMMMMMMMMMMMMMM\">" +
            "<textarea id=\"b\" style=\"position: absolute; left: 10px; top: 200px; min-width: 0; width: 20px; height: 40px; padding: 30px; border: 0\" placeholder=\"M M M M M M M M\"></textarea>");
        RectangleF input = page.Bounds("a"), textArea = page.Bounds("b");

        Assert.NotEmpty(page.InkIn(new RectangleF(input.Right - 60, input.Top, 30, input.Height)));
        Assert.Empty(page.InkIn(new RectangleF(input.Right - 29, input.Top, 200, input.Height)));
        Assert.NotEmpty(page.InkIn(new RectangleF(textArea.Left, textArea.Bottom - 25, textArea.Width, 24)));
        Assert.Empty(page.InkIn(new RectangleF(textArea.Left, textArea.Bottom + 1, textArea.Width, 200)));
    }

    // With a position of its own, a field would be drawn over an icon that is moved onto it.
    [Fact]
    public void An_Icon_On_The_Field_Stays_On_It()
    {
        using var page = FieldPage.Of(
            "<input id=\"f\" style=\"width: 200px; height: 30px; border: 0; background: white\" placeholder=\"Search\">" +
            "<b id=\"icon\" style=\"display: inline-block; margin-left: -60px; font-size: 24px\">MM</b>");

        Assert.NotEmpty(page.InkIn(RectangleF.Intersect(page.Bounds("icon"), page.Bounds("f"))));
    }

    [Theory]
    [InlineData("<input id=\"f\" placeholder=\"marker\">")]
    [InlineData("<textarea id=\"f\" placeholder=\"marker\"></textarea>")]
    public void It_Gives_Way_To_What_Is_Typed_And_Comes_Back(string field)
    {
        using var page = FieldPage.Of(field);
        Assert.Equal(string.Empty, page.Container.GetEditableInputAt(page.Inside("f"))!.Value);

        foreach (var (typed, shown) in new[] { ("a", "a"), ("ab", "ab"), ("", "marker"), ("c", "c") })
        {
            Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(page.Inside("f"), typed));
            page.Container.PerformLayout();

            Assert.Equal(shown, Assert.Single(page.Texts).Text);
            Assert.Equal(typed, page.Container.GetEditableInputAt(page.Inside("f"))!.Value);
        }
    }

    [Fact]
    public void It_Follows_The_Document()
    {
        using var page = FieldPage.Of("<input id=\"f\" placeholder=\"one\">");
        var field = page.Document.GetElementById("f")!;

        field.SetAttribute("placeholder", "two");
        page.Container.PerformLayout();
        Assert.Equal("two", Assert.Single(page.Texts).Text);

        field.SetAttribute("value", "three");
        page.Container.PerformLayout();
        Assert.Equal("three", Assert.Single(page.Texts).Text);
    }

    [Fact]
    public void It_Is_No_Content_Of_The_Page()
    {
        using var page = FieldPage.Of("<p>before</p><input placeholder=\"marker\"><textarea placeholder=\"marker\"></textarea><p>after</p>");

        var html = page.Container.GetHtml(HtmlGenerationStyle.None);
        Assert.Equal(3, html.Split("marker").Length);
        Assert.Equal(3, html.Split("placeholder=\"marker\"").Length);
        Assert.Contains("></textarea>", html);
    }

    [Fact]
    public void Nobody_Can_Select_It()
    {
        using var page = FieldPage.Of("<p>before</p><p><input id=\"f\" placeholder=\"marker\"></p><p>after</p>");
        PointF Middle(string text)
        {
            var bounds = Assert.Single(page.Texts, item => item.Text == text).Bounds;
            return new PointF(bounds.Left + (bounds.Width / 2), bounds.Top + (bounds.Height / 2));
        }

        Assert.True(page.Container.HasSelectableTextAt(Middle("before")));
        Assert.False(page.Container.HasSelectableTextAt(Middle("marker")));

        page.Container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);
        Assert.Equal(["before", "after"], Selected());

        page.Container.HandleMouseDown(Middle("before"));
        page.Container.HandleMouseMove(Middle("after"), leftButton: true);
        page.Container.HandleMouseUp(Middle("after"));
        Assert.Equal(["ore", "af"], Selected());

        string[] Selected() => page.Container.GetSelectedText()!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }
}
