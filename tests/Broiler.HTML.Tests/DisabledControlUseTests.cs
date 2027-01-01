using System.Drawing;
using Broiler.HTML.Image;
using Broiler.HTML.Image.Adapters;

namespace Broiler.HTML.Tests;

/// <summary>
/// Nobody can type into a field that is disabled or only there to be read, and a disabled button cannot be clicked (HTML §4.10.18.5,
/// §4.10.5.3.3).
/// </summary>
/// <remarks>A host was given the field all the same, and a click on the button sent the form.</remarks>
public sealed class DisabledControlUseTests
{
    private const string Style = " style=\"display:block;box-sizing:border-box;width:100px;height:30px;margin:0\"";

    /// <param name="page">Where the control is, at C. What is after that is for its tag.</param>
    /// <param name="isOpen">Whether it can be used there.</param>
    [Theory]
    [InlineData("C", true)]
    [InlineData("C disabled", false)]
    [InlineData("C disabled=\"false\"", false)]
    [InlineData("<div disabled>C</div>", true)]

    // A group disables all that is in it, but for what is in its first legend.
    [InlineData("<fieldset>C</fieldset>", true)]
    [InlineData("<fieldset disabled>C</fieldset>", false)]
    [InlineData("<fieldset disabled><div><p>C</p></div></fieldset>", false)]
    [InlineData("<fieldset disabled><fieldset>C</fieldset></fieldset>", false)]
    [InlineData("<fieldset disabled><legend>C</legend></fieldset>", true)]
    [InlineData("<fieldset disabled><p>text</p><legend><span>C</span></legend></fieldset>", true)]
    [InlineData("<fieldset disabled><legend>one</legend><legend>C</legend></fieldset>", false)]
    [InlineData("<fieldset disabled><fieldset disabled><legend>C</legend></fieldset></fieldset>", false)]
    public void A_Disabled_Control_Cannot_Be_Used(string page, bool isOpen)
    {
        foreach (string field in new[] { "<input id=\"c\"", "<input id=\"c\" type=\"email\"", "<textarea id=\"c\"" })
        {
            using var typed = Open(page, field);
            var place = MiddleOf(typed.Container.GetElementRectangle("c")!.Value);

            Assert.Equal(isOpen, typed.Container.GetEditableInputAt(place) is not null);
            Assert.Equal(isOpen, typed.Container.GetEditableInputAtDocumentPoint(place) is not null);
            Assert.Equal(isOpen, typed.Container.SetEditableInputValueAtDocumentPoint(place, "text"));
            Assert.Equal(isOpen ? "text" : "", typed.Container.FormState.GetEffectiveValue(typed.Document.GetElementById("c")!));
        }

        foreach (string button in new[] { "<button id=\"c\"", "<input type=\"submit\" id=\"c\"" })
        {
            using var clicked = Open(page, button);

            Assert.Equal(isOpen ? ["/send"] : [], Click(clicked.Container, MiddleOf(clicked.Container.GetElementRectangle("c")!.Value)));
            Assert.Equal(isOpen ? 1 : 0, clicked.Container.GetLinks().Count);
        }
    }

    /// <summary>What can only be read cannot be typed into. That is only for fields with a text, and not for buttons.</summary>
    [Fact]
    public void A_Field_To_Be_Read_Cannot_Be_Typed_Into()
    {
        foreach (string field in new[] { "<input id=\"c\"", "<textarea id=\"c\"" })
        {
            using var page = Open("C readonly", field);

            Assert.Null(page.Container.GetEditableInputAt(new PointF(50, 15)));
            Assert.False(page.Container.SetEditableInputValueAtDocumentPoint(new PointF(50, 15), "text"));
        }

        using var button = Open("C readonly", "<button id=\"c\"");
        Assert.Equal(["/send"], Click(button.Container, new PointF(50, 15)));
    }

    /// <summary>A click on a disabled control does not go to what is behind it, or around it.</summary>
    /// <param name="target">Where the click goes if the button is not disabled, if that matters here.</param>
    [Theory]
    [InlineData("<a href=\"/behind\" style=\"position:absolute;left:0;top:0;width:200px;height:60px\">x</a><div style=\"position:absolute;left:0;top:0\">C ATTRIBUTE</div>", "/send")]
    [InlineData("<a href=\"/around\" style=\"display:block\">C type=\"button\" ATTRIBUTE</a>", "/around")]
    [InlineData("<a href=\"/around\" style=\"display:block\"><b style=\"position:relative;display:block\">C type=\"button\" ATTRIBUTE</b></a>", null)]
    [InlineData("<div style=\"position:relative\"><input id=\"field\"" + Style + "><div style=\"position:absolute;left:0;top:0\">C type=\"button\" ATTRIBUTE</div></div>", "/page")]
    public void A_Disabled_Button_Takes_The_Click(string html, string? target)
    {
        using var open = Open(html.Replace("ATTRIBUTE", ""), "<button id=\"c\"");
        using var closed = Open(html.Replace("ATTRIBUTE", "disabled"), "<button id=\"c\"");

        if (target is not null)
            Assert.Equal([target], Click(open.Container, new PointF(50, 15)));
        Assert.Empty(Click(closed.Container, new PointF(50, 15)));
        Assert.Null(closed.Container.GetLinkAt(new PointF(50, 15)));
        Assert.Null(closed.Container.GetEditableInputAt(new PointF(50, 15)));
    }

    /// <summary>The field on top of another one is disabled. Then the text goes to neither.</summary>
    [Fact]
    public void A_Disabled_Field_Hides_The_One_Behind_It()
    {
        using var page = FieldPage.Of(
            "<style>body{margin:0}</style><input id=\"behind\"" + Style + "><input id=\"c\" disabled style=\"position:absolute;left:0;top:0;width:100px;height:30px\">");

        Assert.Null(page.Container.GetEditableInputAt(new PointF(50, 15)));
        Assert.False(page.Container.SetEditableInputValueAtDocumentPoint(new PointF(50, 15), "text"));
    }

    /// <summary>A field can be disabled while someone types into it, as by a script. What was typed stays in it.</summary>
    [Fact]
    public void What_Was_Typed_Before_Stays()
    {
        using var page = Open("C", "<input id=\"c\"");
        var field = page.Container.GetEditableInputAt(new PointF(50, 15))!;
        var element = page.Document.GetElementById("c")!;
        element.SetAttribute("disabled", "");
        page.Container.RestyleDocument();
        page.Container.PerformLayout();

        Assert.Null(page.Container.GetEditableInputAt(new PointF(50, 15)));
        Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(MiddleOf(field.Rectangle), "text"));
        Assert.Equal("text", page.Container.FormState.GetEffectiveValue(element));
    }

    /// <summary>The mouse pointer is a hand on a button, and the usual one on a disabled button, and not the one for text.</summary>
    [Theory]
    [InlineData("C", GraphicsCursor.Hand)]
    [InlineData("C disabled", GraphicsCursor.Default)]
    public void The_Cursor_Shows_Whether_A_Button_Can_Be_Clicked(string html, object cursor)
    {
        using var page = Open(html, "<button id=\"c\"");
        var shown = new List<GraphicsCursor>();
        var place = MiddleOf(page.Container.GetElementRectangle("c")!.Value);
        page.Container.HtmlContainerInt.HandleMouseMove(new ControlAdapter(place, leftMouseButton: false, rightMouseButton: false, cursorChanged: shown.Add), place);

        Assert.Equal([(GraphicsCursor)cursor], shown);
    }

    /// <summary>A menu that is fixed to the window can be longer than the page, and the mouse pointer changes there as well.</summary>
    [Fact]
    public void The_Cursor_Changes_Below_The_End_Of_The_Page()
    {
        using var page = FieldPage.Of(
            $"<style>body{{margin:0}}</style><div style=\"position:fixed;left:0;top:0\"><button{Style}>One</button><button disabled{Style}>Two</button></div>");
        var shown = new List<GraphicsCursor>();
        foreach (var place in new[] { new PointF(50, 15), new PointF(50, 45) })
            page.Container.HtmlContainerInt.HandleMouseMove(new ControlAdapter(place, leftMouseButton: false, rightMouseButton: false, cursorChanged: shown.Add), place);

        Assert.True(page.Container.ActualSize.Height < 30);
        Assert.Equal([GraphicsCursor.Hand, GraphicsCursor.Default], shown);
    }

    /// <summary>A script can lock a field at any time, and open it again.</summary>
    [Theory]
    [InlineData("disabled")]
    [InlineData("readonly")]
    public void A_Script_Can_Lock_A_Field(string attribute)
    {
        using var page = Open("C", "<input id=\"c\"");
        var element = page.Document.GetElementById("c")!;

        element.SetAttribute(attribute, "");
        page.Container.PerformLayout();
        Assert.Null(page.Container.GetEditableInputAt(new PointF(50, 15)));

        element.RemoveAttribute(attribute);
        page.Container.PerformLayout();
        Assert.NotNull(page.Container.GetEditableInputAt(new PointF(50, 15)));
    }

    private static FieldPage Open(string html, string control)
    {
        int at = html.IndexOf('C', StringComparison.Ordinal), end = html.IndexOf('<', at);
        string attributes = end < 0 ? html[(at + 1)..] : html[(at + 1)..end], rest = end < 0 ? "" : html[end..];
        string close = control.StartsWith("<button", StringComparison.Ordinal) ? "Send</button>" : control.StartsWith("<textarea", StringComparison.Ordinal) ? "</textarea>" : "";
        return FieldPage.Of($"<style>body,fieldset,legend,p{{margin:0;padding:0;border:0}}</style><form action=\"/send\">{html[..at]}{control}{Style}{attributes}>{close}{rest}</form>");
    }

    private static List<string> Click(HtmlContainer container, PointF place)
    {
        container.BaseUrl = "https://example.test/page";
        var clicked = new List<string>();
        container.LinkClicked += (_, e) =>
        {
            e.Handled = true;
            clicked.Add(new Uri(e.Link).AbsolutePath);
        };
        container.HandleMouseDown(place);
        container.HandleMouseUp(place);
        return clicked;
    }

    private static PointF MiddleOf(RectangleF place) => new(place.X + place.Width / 2, place.Y + place.Height / 2);
}
