using System.Drawing;
using Broiler.HTML.Image;
using Broiler.HTML.Image.Adapters;

namespace Broiler.HTML.Tests;

/// <summary>
/// A click on a label goes to what that is for: someone can type into its field, or its button is pressed (HTML §4.10.4). If several
/// elements lie around each other, the innermost one that does something with a click gets it. All of this is as in Chromium 159.
/// </summary>
/// <remarks>Nothing happened, or the click went to a field or a link behind the label, or to a link around it.</remarks>
public sealed class LabelClickTests
{
    private const string Field = "<input id=f>", Other = "<input id=g>", OnTop = "position:absolute;left:0;top:0;width:200px;height:40px;";

    /// <param name="body">What is clicked is #at.</param>
    /// <param name="done">What the click does: a text can go into a field, a button is pressed, which may send a form, or a link is followed.</param>
    [Theory]

    // It is for the control that it names, or else for the first one in it.
    [InlineData($"<label id=at for=f>Name</label>{Field}", "field f")]
    [InlineData($"{Field}<label id=at for=f>Name</label>", "field f")]
    [InlineData($"<label id=at>Name {Field}{Other}</label>", "field f")]
    [InlineData("<label id=at>Name <input type=hidden><b><textarea id=f></textarea></b></label>", "field f")]
    [InlineData($"<label id=at for=g>Name {Field}</label>{Other}", "field g")]
    [InlineData($"<label id=at for=f>Name</label>{Field}<textarea id=f name=second></textarea>", "field f")]
    [InlineData($"<label id=at>Name</label>{Field}", "")]
    [InlineData($"<label id=at for=x>Name {Field}</label>", "")]
    [InlineData($"<label id=at for=''>Name {Field}</label>", "")]
    [InlineData($"<label id=at for=F>Name</label>{Field}", "")]
    [InlineData($"<label id=at for=f>Name</label><div id=f></div>{Field}", "")]
    [InlineData($"<label id=at>Name <input type=checkbox>{Field}</label>", "")]
    [InlineData("<label id=at for=f>Name</label><input id=f disabled>", "")]
    [InlineData("<label id=at for=f>Name</label><input id=f readonly>", "")]

    // Or for a button.
    [InlineData("<form action='/send'><label id=at for=b>Name</label><button id=b>Go</button></form>", "button b /send")]
    [InlineData("<form action='/send'><label id=at>Name <input type=submit id=b></label></form>", "button b /send")]
    [InlineData("<form action='/send'><label id=at for=b>Name</label><input type=image id=b></form>", "button b /send")]
    [InlineData("<form action='/send'><label id=at for=b>Name</label><button id=b disabled>Go</button></form>", "")]
    [InlineData("<label id=at for=b>Name</label><button type=button id=b>Go</button>", "button b")]

    // A click on something in it is for that, if it takes any.
    [InlineData($"<label for=f>Your <b id=at>name</b></label>{Field}", "field f")]
    [InlineData($"<label for=f>I accept <a id=at>the terms</a></label>{Field}", "field f")]
    [InlineData($"<label for=f>I accept <a id=at href='/terms'>the terms</a></label>{Field}", "link /terms")]
    [InlineData($"<label for=f>I accept <a href='/terms'><b id=at style='position:relative'>the terms</b></a></label>{Field}", "link /terms")]
    [InlineData($"<label for=f>Name <button type=button id=at>?</button></label>{Field}", "button at")]
    [InlineData($"<label for=f>Name <button type=button id=at disabled>?</button></label>{Field}", "")]
    [InlineData($"<label for=f>Name <textarea id=at></textarea></label>{Field}", "field at")]
    [InlineData($"<label for=f>Name <select id=at><option>one</select></label>{Field}", "")]
    [InlineData($"<label for=f>Name <label id=at for=g>other</label></label>{Field}{Other}", "field g")]
    [InlineData($"<label for=f>Name <label id=at>other</label></label>{Field}", "")]

    // It comes before a link or a button around it, if it is for anything.
    [InlineData($"<a href='/link'><label id=at for=f>Name</label></a>{Field}", "field f")]
    [InlineData("<a href='/link'><label id=at for=f>Name</label></a><input id=f disabled>", "")]
    [InlineData("<a href='/link'><label id=at>Name</label></a>", "link /link")]
    [InlineData($"<form action='/send'><button id=b><label id=at for=f>Name</label></button></form>{Field}", "field f")]
    [InlineData("<form action='/send'><button id=b><label id=at>Name</label></button></form>", "button b /send")]
    public void A_Click_On_A_Label_Goes_To_What_It_Is_For(string body, string done) => Assert.Equal(done, Click(body));

    /// <summary>Layout breaks a label around a block in it, and one with <c>display: contents</c> has no box.</summary>
    [Theory]
    [InlineData($"<label for=f>Your <div id=at>name</div> here</label>{Field}", "field f")]
    [InlineData($"<label id=at for=f>Your <div>name</div> here</label>{Field}", "field f")]
    [InlineData($"<label>Your <div>name <b id=at>here</b> {Field}</div></label>", "field f")]
    [InlineData($"<label for=f>I accept <a href='/terms'>the <div id=at>terms</div></a></label>{Field}", "link /terms")]
    [InlineData($"<label for=f style='display:contents'><b id=at>Name</b></label>{Field}", "field f")]
    [InlineData($"<label for=f style='display:contents'><i style='display:contents'><b>Your <div id=at>name</div></b></i></label>{Field}", "field f")]
    [InlineData($"<label for=f style='display:contents'>I accept <a id=at href='/terms'>the terms</a></label>{Field}", "link /terms")]
    [InlineData("<label for=f style='display:contents'>Name <textarea id=at></textarea></label><input id=f>", "field at")]
    [InlineData($"<label for=f style='display:contents'>Name <label id=at for=g>other</label></label>{Field}{Other}", "field g")]
    [InlineData($"<label for=f><b id=at style='position:absolute;left:300px;top:200px'>Name</b></label>{Field}", "field f")]
    [InlineData($"<label for=f><b id=at style='pointer-events:none'>Name</b></label>{Field}", "field f")]
    [InlineData($"<label id=at for=f style='pointer-events:none'>Name</label>{Field}", "")]
    public void All_That_Is_In_A_Label_Belongs_To_It(string body, string done) => Assert.Equal(done, Click(body));

    /// <summary>The text has no element of its own here. This is how some forms place their labels and fields in a grid.</summary>
    [Fact]
    public void A_Text_In_A_Label_Without_A_Box_Belongs_To_It()
    {
        using var page = FieldPage.Of(
            "<style>body{margin:0}</style><div style=\"display:grid;grid-template-columns:100px 200px\"><label style=\"display:contents\">Name <input id=\"f\"></label></div>");

        Assert.Equal("field f", Click(page.Container, new PointF(10, 10)));
    }

    /// <summary>A label that is a block can be clicked beside its text, and one that is not cannot.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("display:block", "field f")]
    [InlineData("display:flex", "field f")]
    [InlineData("display:inline-block;width:300px", "field f")]
    [InlineData("padding:0 200px", "field f")]
    public void A_Label_Is_Clicked_Where_Its_Box_Is(string style, string done)
    {
        using var page = FieldPage.Of($"<style>body{{margin:0}}</style><label for=\"f\" style=\"{style}\">Name</label><p><input id=\"f\"></p>");

        Assert.Equal(done, Click(page.Container, new PointF(250, 10)));
    }

    /// <summary>A label takes the click from what is behind it. What is on the label takes it from that, if it can be seen or clicked itself.</summary>
    [Theory]
    [InlineData($"<a href='/link' style='{OnTop}'>x</a><label id=at for=f style='position:absolute;left:0;top:9px'>Name</label><p style='margin-top:60px'>{Field}</p>", "field f")]
    [InlineData($"<a href='/link' style='{OnTop}'>x</a><label id=at style='position:absolute;left:0;top:9px'><input type=checkbox>Name</label>", "")]
    [InlineData($"<form action='/send'><button id=b style='{OnTop}'>x</button><label id=at for=f style='position:absolute;left:0;top:9px'>Name</label></form><p style='margin-top:60px'>{Field}</p>", "field f")]
    [InlineData($"<input id=g style='{OnTop}'><label id=at for=f style='position:absolute;left:0;top:9px'>Name</label><p style='margin-top:60px'>{Field}</p>", "field f")]
    [InlineData($"<input id=g style='{OnTop}'><label id=at style='position:absolute;left:0;top:9px'>Name</label>", "")]
    [InlineData($"<input id=g style='{OnTop}'><label id=at style='position:absolute;left:0;top:9px;pointer-events:none'>Name</label>", "field g")]
    [InlineData($"<label id=at for=f>Name</label><div style='{OnTop}background:#fff'></div><p style='margin-top:60px'>{Field}</p>", "")]
    [InlineData($"<label id=at for=f>Name</label><div style='{OnTop}position:fixed'></div><p style='margin-top:60px'>{Field}</p>", "")]
    [InlineData($"<label id=at for=f>Name</label><a href='/link' style='{OnTop}'></a><p style='margin-top:60px'>{Field}</p>", "link /link")]
    [InlineData($"<label id=at for=f>Name</label><a href='/link' style='{OnTop}opacity:0'></a><p style='margin-top:60px'>{Field}</p>", "link /link")]
    [InlineData($"<label id=at for=f>Name</label><input id=g style='{OnTop}opacity:0'><p style='margin-top:60px'>{Field}</p>", "field g")]
    public void A_Click_Goes_To_What_Is_On_Top(string body, string done) => Assert.Equal(done, Click(body));

    /// <summary>A field that is not shown at all takes no text, but may be cut off or elsewhere. A button is pressed even so.</summary>
    [Theory]
    [InlineData("<input id=f style='display:none'>", "")]
    [InlineData("<input id=f style='visibility:hidden'>", "")]
    [InlineData("<details><summary>x</summary><input id=f></details>", "")]
    [InlineData("<details open><summary>x</summary><input id=f></details>", "field f")]
    [InlineData("<div style='height:0;overflow:hidden'><input id=f></div>", "field f")]
    [InlineData("<input id=f style='position:absolute;left:-999px'>", "field f")]
    [InlineData("<input id=f style='opacity:0'>", "field f")]
    [InlineData("<div style='height:2000px'></div><input id=f>", "field f")]
    [InlineData("<form action='/send'><input type=submit id=f hidden></form>", "button f /send")]
    [InlineData("<form action='/send'><button id=f style='display:none'>Go</button></form>", "button f /send")]
    [InlineData("<form action='/send'><div style='display:none'><button id=f>Go</button></div></form>", "button f /send")]
    [InlineData("<form action='/send'><button id=f style='visibility:hidden'>Go</button></form>", "button f /send")]
    public void What_A_Label_Is_For_Can_Be_Hidden(string control, string done) => Assert.Equal(done, Click("<label id=at for=f>Name</label>" + control));

    [Theory]

    // A button that does nothing by itself leaves the click to the link around it.
    [InlineData("<a href='/link'><button type=button id=at>Go</button></a>", "link /link")]
    [InlineData("<a href='/link'><b style='position:relative'><button type=button id=at>Go</button></b></a>", "link /link")]
    [InlineData("<a href='/link'><button id=at>Go</button></a>", "link /link")]
    [InlineData("<form action='/send'><a href='/link'><button id=at>Go</button></a></form>", "button at /send")]
    [InlineData("<form action='/send'><a href='/link'><button type=reset id=at>Go</button></a></form>", "button at")]
    [InlineData("<form action='/send'><button id=b><a id=at href='/link'>Go</a></button></form>", "link /link")]
    [InlineData("<a href='/link'><select id=at><option>one</select></a>", "link /link")]
    [InlineData("<a href='/link'><input type=checkbox id=at></a>", "")]
    [InlineData("<a href='/link'><input id=at disabled></a>", "")]
    [InlineData("<form action='/send'><input type=image id=at style='width:40px;height:20px'></form>", "button at /send")]
    public void The_Innermost_Element_That_Does_Something_Gets_The_Click(string body, string done) => Assert.Equal(done, Click(body));

    /// <summary>A host writes the text back to where it was told that the field is. It can also do that by the place of the click.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Text_Goes_To_The_Field_Of_The_Label(bool asks)
    {
        using var page = FieldPage.Of($"<style>body{{margin:0}}</style><label for=\"f\">Name</label> {Other}<p>{Field}</p>");
        var place = new PointF(5, 10);
        if (asks)
        {
            var field = page.Container.GetEditableInputAt(place)!;
            Assert.Equal(page.Container.GetElementRectangle("f"), field.Rectangle);
            Assert.Equal(field.Rectangle, page.Container.GetEditableInputAtDocumentPoint(place)?.Rectangle);
            place = new PointF(field.Rectangle.X + field.Rectangle.Width / 2, field.Rectangle.Y + field.Rectangle.Height / 2);
        }

        Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(place, "text"));
        Assert.Equal("text", page.Container.FormState.GetEffectiveValue(page.Document.GetElementById("f")!));
    }

    /// <summary>Whoever selects the text of a label does not press its button.</summary>
    [Fact]
    public void Selecting_The_Text_Is_No_Click()
    {
        using var page = FieldPage.Of("<style>body{margin:0}</style><label for=\"b\">Name of the button</label><button id=\"b\">Go</button>");
        int pressed = 0;
        page.Container.LinkClicked += (_, e) => (e.Handled, pressed) = (true, pressed + 1);

        page.Container.HandleMouseDown(new PointF(2, 10));
        page.Container.HandleMouseMove(new PointF(60, 10), leftButton: true);
        page.Container.HandleMouseUp(new PointF(60, 10));

        Assert.NotEqual("", page.Container.GetSelectedText());
        Assert.Equal(0, pressed);
    }

    /// <summary>A menu that is fixed to the window can be longer than the page.</summary>
    [Fact]
    public void A_Label_Below_The_End_Of_The_Page_Can_Be_Clicked()
    {
        using var page = FieldPage.Of(
            "<style>body{margin:0}</style><div style=\"position:fixed;left:0;top:100px\"><label id=\"at\" for=\"b\">Name</label><button id=\"b\" type=\"button\">Go</button></div>");

        Assert.True(page.Container.ActualSize.Height < 100);
        Assert.Equal("button b", Click(page.Container, new PointF(5, 110)));
    }

    /// <summary>The mouse pointer is a hand on the label of a button, and not on that of a field, even with a link behind it.</summary>
    [Theory]
    [InlineData("<button id=f>Go</button>", GraphicsCursor.Hand)]
    [InlineData("<input id=f>", GraphicsCursor.IBeam)]
    public void The_Cursor_Shows_What_A_Click_Does(string control, object cursor)
    {
        using var page = FieldPage.Of(
            $"<style>body{{margin:0}}</style><a href=\"/link\" style=\"{OnTop}\"></a><label for=\"f\" style=\"position:absolute;left:0;top:0\">Name</label><p style=\"margin-top:60px\">{control}</p>");
        var shown = new List<GraphicsCursor>();
        var place = new PointF(5, 10);
        page.Container.HtmlContainerInt.HandleMouseMove(new ControlAdapter(place, leftMouseButton: false, rightMouseButton: false, cursorChanged: shown.Add), place);

        Assert.Equal([(GraphicsCursor)cursor], shown);
        Assert.NotEqual("/link", page.Container.GetLinkAt(place));
    }

    private static string Click(string body)
    {
        using var page = FieldPage.Of("<style>body{margin:0}</style>" + body);
        var place = page.Container.GetElementRectangle("at")!.Value;
        return Click(page.Container, new PointF(place.X + 5, place.Y + place.Height / 2));
    }

    private static string Click(HtmlContainer container, PointF place)
    {
        container.BaseUrl = "https://example.test/page";
        var done = new List<string>();
        if (container.GetEditableInputAt(place) is { } field)
            done.Add("field " + field.Id);

        container.LinkClicked += (_, e) =>
        {
            e.Handled = true;
            string target = new Uri(e.Link).AbsolutePath;
            done.Add(e.Attributes.ContainsKey("href") ? "link " + target : ("button " + e.Attributes["id"] + " " + target).Replace(" /page", ""));
        };
        container.HandleMouseDown(place);
        container.HandleMouseUp(place);
        return string.Join(", ", done);
    }
}
