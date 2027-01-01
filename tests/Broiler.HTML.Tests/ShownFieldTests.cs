using System.Drawing;
using Broiler.Dom;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A text field is found where it shows, with the place for the editor of the host, and the text that was typed goes to it: in a
/// dialog that a transform has put in the middle of the window, and not behind one, or in a closed box.
/// </summary>
/// <remarks>
/// It was looked for where layout has it. So nobody could type into a field in such a dialog, and a click on the text below a closed
/// box opened the editor for a field in there.
/// </remarks>
public sealed class ShownFieldTests
{
    private const string NoMargin = "<style>body{margin:0}</style>";
    private const string Middle = "position:fixed;left:50%;top:50%;transform:translate(-50%,-50%);width:200px;height:100px;";
    private const string OnTop = "position:absolute;left:0;top:0;width:200px;height:60px;";
    private const string Closed = "height:0;overflow:hidden;";

    private static string Field(string id, string style = "") =>
        $"<input id=\"{id}\" name=\"mail\" style=\"display:block;box-sizing:border-box;width:100px;height:20px;margin:0;{style}\">";

    private static string Box(string style, string content = "") => $"<div style=\"{style}\">{content}</div>";

    /// <summary>The window is 800 x 600. Layout has each of these fields at another place, and there it is not found.</summary>
    [Theory]
    [InlineData(Middle, 300, 250, 100, 20, 405, 310)]
    [InlineData("position:absolute;left:100px;top:100px;transform:scale(2);transform-origin:0 0;", 100, 100, 200, 40, 105, 145)]
    [InlineData("position:absolute;left:400px;top:100px;transform:rotate(90deg);transform-origin:0 0;", 380, 100, 20, 100, 450, 110)]
    [InlineData("position:absolute;left:10px;top:30px;transform:translate(200px,50px)", 210, 80, 100, 20, 20, 40)]
    [InlineData("width:300px;transform:translate(0,100%)", 0, 20, 100, 20, 5, 5)]
    public void A_Field_In_A_Moved_Box_Can_Be_Typed_Into(string style, int x, int y, int width, int height, int layoutX, int layoutY)
    {
        foreach (string outer in new[] { "", "position:relative;height:100px;transform:translate(40px,30px)" })
        {
            // What is fixed is placed by the window, as Broiler.Layout does not know of the transforms around it.
            if (outer.Length > 0 && style == Middle)
                continue;

            using var page = FieldPage.Of(NoMargin + Box(outer, Box(style, Field("typed"))));
            var place = new RectangleF(x + (outer.Length > 0 ? 40 : 0), y + (outer.Length > 0 ? 30 : 0), width, height);

            Assert.Null(page.Container.GetEditableInputAt(new PointF(layoutX, layoutY)));
            var field = Assert.IsType<FormInputElementData<RectangleF>>(page.Container.GetEditableInputAt(new PointF(place.X + 5, place.Y + 5)));
            Assert.Equal(("typed", place), (field.Id, Whole(field.Rectangle)));
            Assert.Equal(place, page.Bounds("typed"));

            Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(MiddleOf(field.Rectangle), "some text"));
            Assert.Equal("some text", page.Container.FormState.GetEffectiveValue(page.Document.GetElementById("typed")!));
        }
    }

    public static TheoryData<string, string?> Covered => new()
    {
        // In a closed box, and below it. In one that cuts it off.
        { Box(Closed, Field("hidden")) + "<p style=\"margin:0\">text</p>", null },
        { Box(Closed, Field("hidden")) + Field("page"), "page" },
        { Box("height:30px;overflow:hidden", Box("height:30px") + Field("hidden")) + Box("height:40px", "text"), null },
        { Box("clip-path:inset(0 0 100% 0)", Field("hidden")), null },

        // Behind a dialog, with and without a field in that, wherever the dialog is in the page.
        { Field("page") + Box(OnTop + "background:#fff", "Dialog"), null },
        { Field("page") + Box(OnTop + "background:#fff", Field("dialog")), "dialog" },
        { Box(OnTop + "background:#fff;z-index:2", Field("dialog")) + Field("page", "position:relative;z-index:1"), "dialog" },
        { Field("page") + Box(OnTop + "z-index:-1", Field("below")), "page" },

        // Through what hides nothing.
        { Field("page") + Box(OnTop, "Dialog"), "page" },
        { Field("page") + Box(OnTop + "background:#fff;opacity:0", "Dialog"), "page" },
        { Field("page") + Box(OnTop + "background:#fff;visibility:hidden", Field("dialog")), "page" },
        { Field("page") + Box(OnTop + "background:#fff;pointer-events:none", Field("dialog")), "page" },

        // What has faded away still takes clicks, as in browsers.
        { Field("page") + Box(OnTop + "background:#fff;opacity:0", Field("dialog")), "dialog" },

        // A click on the label of a field goes to that, as in browsers.
        { Box("position:relative", Field("page") + "<label for=\"page\" style=\"position:absolute;left:0;top:0;background:#fff\"><b style=\"background:#eee\">Name</b></label>"), "page" },

        // In the step of a form that is in the frame.
        { Box("width:100px;overflow:hidden", Box("display:flex;transform:translateX(-100px)", Box("width:100px;flex:none", Field("one")) + Box("width:100px;flex:none", Field("two")))), "two" },
    };

    [Theory]
    [MemberData(nameof(Covered))]
    public void A_Field_Is_Found_Only_Where_It_Shows(string body, string? found)
    {
        using var page = FieldPage.Of(NoMargin + body);

        Assert.Equal(found, page.Container.GetEditableInputAt(new PointF(10, body.Contains("height:30px") ? 35 : 10))?.Id);
        Assert.Equal(found, page.Container.GetEditableInputAtDocumentPoint(new PointF(10, body.Contains("height:30px") ? 35 : 10))?.Id);
    }

    /// <summary>Two dialogs in the same place have a field of the same name, and one of them is closed. The text goes to the other one.</summary>
    /// <remarks>It went to the last one on the page.</remarks>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_Text_Goes_To_The_Dialog_That_Is_Open(int open)
    {
        string dialogs = string.Concat(Enumerable.Range(0, 2).Select(i => Box(Middle + (i == open ? "" : "opacity:0;pointer-events:none"), Field(""))));
        using var page = FieldPage.Of(NoMargin + dialogs);
        List<DomElement> fields = [.. page.Document.Descendants().OfType<DomElement>().Where(static element => element.LocalName == "input")];
        string[] Values() => [.. fields.Select(page.Container.FormState.GetEffectiveValue)];

        var field = page.Container.GetEditableInputAt(new PointF(310, 260))!;

        // The page can be styled and laid out again while someone types, here in a smaller window.
        page.Container.MaxSize = new SizeF(500, 400);
        page.Container.RestyleDocument();
        page.Container.PerformLayout();
        Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(MiddleOf(field.Rectangle), "typed"));

        Assert.Equal(open == 0 ? ["typed", ""] : ["", "typed"], Values());
    }

    /// <summary>
    /// A page that is parsed again has other elements. The text goes to the field that is the same by its place, its name and its
    /// type, and not to another one.
    /// </summary>
    [Theory]
    [InlineData("mail", "typed")]
    [InlineData("city", "")]
    public void The_Text_Goes_To_The_Same_Field_Of_A_Page_That_Is_Parsed_Again(string name, string expected)
    {
        using var page = FieldPage.Of(NoMargin + Field("") + Box(Middle, Field("")));
        var field = page.Container.GetEditableInputAt(new PointF(310, 260))!;

        page.Container.SetHtmlWithStyleSet($"<!DOCTYPE html><body>{NoMargin}{Field("")}{Box(Middle, Field("").Replace("mail", name))}", null, "about:blank");
        page.Container.PerformLayout();

        Assert.Equal(expected.Length > 0, page.Container.SetEditableInputValueAtDocumentPoint(MiddleOf(field.Rectangle), "typed"));
        page.Container.PerformLayout();
        Assert.Equal(("", expected), (page.Container.GetEditableInputAt(new PointF(10, 10))!.Value, page.Container.GetEditableInputAt(new PointF(310, 260))!.Value));
    }

    /// <summary>A dialog in the top layer belongs to the window. A transform around it does not move it.</summary>
    [Fact]
    public void A_Field_In_The_Top_Layer_Is_In_The_Window()
    {
        using var page = FieldPage.Of(NoMargin + Box(
            "transform:translate(40px,30px)", "<div data-broiler-top-layer=1 style=\"position:fixed;left:200px;top:100px\">" + Field("dialog") + "</div>") + Box("height:2000px"));
        page.Container.ScrollOffset = new PointF(0, -50);

        Assert.Null(page.Container.GetEditableInputAt(new PointF(305, 135)));
        var field = page.Container.GetEditableInputAt(new PointF(205, 105))!;
        Assert.Equal(("dialog", new RectangleF(200, 150, 100, 20)), (field.Id, Whole(field.Rectangle)));
    }

    /// <summary>A host that knows a field by its id finds it in the place that it is told, on a scrolled page as well.</summary>
    [Fact]
    public void The_Place_Of_An_Element_Is_Where_It_Is_Found()
    {
        using var page = FieldPage.Of(
            NoMargin + Box("position:sticky;top:0;height:20px;background:#eee", Field("header")) + Box("transform:translate(300px,200px);width:200px", Field("moved")) + Box("height:2000px"));
        page.Container.ScrollOffset = new PointF(0, -150);

        Assert.Equal((new PointF(0, 150), new PointF(300, 220)), (page.Bounds("header").Location, page.Bounds("moved").Location));
        foreach (string id in new[] { "header", "moved" })
        {
            Assert.Equal(id, page.Container.GetEditableInputAtDocumentPoint(page.Inside(id))?.Id);
            Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(page.Inside(id), "for the " + id));
            Assert.Equal("for the " + id, page.Container.FormState.GetEffectiveValue(page.Document.GetElementById(id)!));
            page.Container.PerformLayout();
        }
    }

    private static PointF MiddleOf(RectangleF place) => new(place.X + place.Width / 2, place.Y + place.Height / 2);

    private static RectangleF Whole(RectangleF place) => new(MathF.Round(place.X, 3), MathF.Round(place.Y, 3), MathF.Round(place.Width, 3), MathF.Round(place.Height, 3));
}
