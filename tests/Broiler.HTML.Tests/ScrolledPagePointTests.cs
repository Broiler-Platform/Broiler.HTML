using System.Drawing;
using Broiler.HTML.Image;
using static Broiler.HTML.Tests.PositionedBoxTests;
using static Broiler.HTML.Tests.ScrolledPageTests;

namespace Broiler.HTML.Tests;

/// <summary>
/// What a host finds at a point of a window on a scrolled page: what shows there (<see cref="ScrolledPageTests"/>). In a
/// header that sticks to the window, or in one that is fixed in it, that is not what the page has there.
/// </summary>
/// <remarks>
/// A click on such a header followed the link behind it, text could not be typed into a field in it, and what was selected was
/// the text behind it, too.
/// </remarks>
public sealed class ScrolledPagePointTests
{
    private const string Fixed = "position:fixed;left:0;top:0;";

    /// <summary>A click goes to the link that shows, in the header and the menu as well, and not to what is behind them.</summary>
    [Fact]
    public void Their_Links_Are_Where_They_Show()
    {
        static string Link(string to, string size) => $"<a href=\"/{to}\" style=\"display:block;width:{size.Split('x')[0]}px;height:{size.Split('x')[1]}px\"></a>";
        using var container = Lay(
            Tall(60) + Sticky("top:0", content: Link("header", "100x20")) + Tall(80) + Anchor() +
            Popover("position-area:bottom span-right", content: Link("menu", "60x30")) + Link("page", "200x900"));

        string? At(float x, float y) => container.GetLinkAt(new PointF(x, y));

        Assert.Equal("/header", At(10, 70));
        container.ScrollOffset = new PointF(0, -130);
        Assert.Equal(("/header", null, "/menu", "/page"), (At(10, 10), At(150, 10), At(30, 60), At(150, 60)));
        container.ScrollOffset = new PointF(0, -170);
        Assert.Equal(("/header", "/menu", "/page"), (At(10, 10), At(30, 30), At(150, 30)));
    }

    /// <summary>A link that sticks where the box around it cuts it off is not there, however far that has gone on.</summary>
    [Fact]
    public void A_Link_That_Is_Cut_Off_Is_Not_There()
    {
        using var container = Lay(
            Tall(60) + "<div style=\"overflow:clip;height:50px\"><div>" +
            Sticky("top:0", content: "<a href=\"/header\" style=\"display:block;height:20px\"></a>") + Tall(300) + "</div></div>" + Tall(900));
        container.ScrollOffset = new PointF(0, -100);

        Assert.Equal(("/header", null), (container.GetLinkAt(new PointF(10, 5)), container.GetLinkAt(new PointF(10, 15))));
    }

    /// <summary>
    /// A header hides the links that go by behind it, also where it has none itself. It does not where it lets clicks
    /// through.
    /// </summary>
    [Theory]
    [InlineData("position:sticky;top:0", null)]
    [InlineData("position:fixed;top:0", null)]
    [InlineData("position:sticky;top:0;pointer-events:none", "/page")]
    [InlineData("position:fixed;top:0;pointer-events:none", "/page")]
    [InlineData("position:sticky;top:0;visibility:hidden", "/page")]
    [InlineData("position:sticky;top:0;z-index:-1", "/page")]
    public void A_Header_Hides_The_Links_Behind_It(string header, string? link)
    {
        using var container = Lay(Box("200x20", "#36c", header) + "<a href=\"/page\" style=\"display:block;height:900px\"></a>");
        container.ScrollOffset = new PointF(0, -100);

        Assert.Equal(link, container.GetLinkAt(new PointF(150, 10)));
        Assert.Equal("/page", container.GetLinkAt(new PointF(150, 30)));

        var clicked = new List<string>();
        container.LinkClicked += (_, e) =>
        {
            e.Handled = true;
            clicked.Add(new Uri(e.Link).AbsolutePath);
        };
        container.HandleMouseDown(new PointF(150, 10));
        container.HandleMouseUp(new PointF(150, 10));

        Assert.Equal(link is null ? [] : [link], clicked);
    }

    /// <summary>Has a host write a text back, and lay the page out again, which it is asked for then.</summary>
    private static void WriteBack(HtmlContainer container, PointF onPage, string text)
    {
        Assert.True(container.SetEditableInputValueAtDocumentPoint(onPage, text));
        container.PerformLayout();
    }

    /// <summary>
    /// A field in a header is where it shows, for the host to put its editor there, and is written back to wherever the page
    /// has been scrolled to since. One behind the header is not there.
    /// </summary>
    [Theory]
    [InlineData("position:sticky;top:0;height:20px;background:#36c")]
    [InlineData(Fixed + "width:200px;height:20px;background:#36c")]
    public void A_Field_In_A_Header_Can_Be_Typed_Into(string header)
    {
        const string field = "<input id=\"{0}\" style=\"display:block;width:50px;min-width:0;height:12px;border:0;padding:0;margin:0 0 0 {1}px\">";
        using var container = Lay(
            $"<div style=\"{header}\">{string.Format(field, "search", 10)}</div>" +
            string.Concat(Enumerable.Range(0, 40).Select(i => string.Format(field, "page" + i, 100))) + Tall(900));
        container.ScrollOffset = new PointF(0, -100);

        var search = container.GetEditableInputAt(new PointF(20, 5))!;
        Assert.Equal(("search", new PointF(10, 100)), (search.Id, search.Rectangle.Location));
        Assert.Null(container.GetEditableInputAt(new PointF(125, 5)));
        Assert.StartsWith("page", container.GetEditableInputAt(new PointF(125, 60))!.Id);

        _ = container.GetEditableInputAt(new PointF(20, 5));
        container.ScrollOffset = new PointF(0, -200);
        WriteBack(container, new PointF(35, 106), "typed");
        Assert.Equal("typed", container.GetEditableInputAt(new PointF(20, 5))!.Value);
    }

    /// <summary>
    /// Who goes from one field to the next has the first one written back when the host has already asked for the next. That
    /// may be where the first one was, once the page has been scrolled.
    /// </summary>
    [Fact]
    public void The_Text_Goes_To_The_Field_That_It_Was_Typed_Into()
    {
        const string field = "<input id=\"{0}\" style=\"display:block;width:50px;height:{1}px;border:0;padding:0;margin:0\">";
        using var container = Lay(
            "<div style=\"position:sticky;top:0;height:20px;background:#36c\">" + string.Format(field, "search", 12) + "</div>" + Tall(80) +
            string.Format(field, "name", 16) + Tall(900));
        container.ScrollOffset = new PointF(0, -100);
        var search = container.GetEditableInputAt(new PointF(20, 5))!;

        container.ScrollOffset = new PointF(0, -50);
        var name = container.GetEditableInputAt(new PointF(20, 55))!;
        Assert.Equal(("search", 100f), (search.Id, search.Rectangle.Y));
        Assert.Equal(("name", 100f), (name.Id, name.Rectangle.Y));

        WriteBack(container, MiddleOf(search.Rectangle), "typed first");
        WriteBack(container, MiddleOf(name.Rectangle), "typed next");

        Assert.Equal("typed first", container.GetEditableInputAt(new PointF(20, 5))!.Value);
        Assert.Equal("typed next", container.GetEditableInputAt(new PointF(20, 55))!.Value);

        static PointF MiddleOf(RectangleF rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    /// <summary>
    /// A fixed header lies where the page begins, as far as layout goes. So layout has the first field of the page where it has
    /// the one in the header, and only one of them shows.
    /// </summary>
    [Fact]
    public void A_Field_On_The_Page_Is_Not_Taken_For_The_One_In_The_Header()
    {
        const string field = "<input id=\"{0}\" style=\"display:block;width:50px;height:12px;border:0;padding:0;margin:0\">";
        using var container = Lay(
            $"<div style=\"{Fixed}width:200px;height:20px;background:#36c;z-index:1\">{string.Format(field, "search")}</div>" + string.Format(field, "first") + Tall(900));
        Assert.Equal("search", container.GetEditableInputAt(new PointF(20, 5))!.Id);

        container.ScrollOffset = new PointF(0, -100);
        var search = container.GetEditableInputAt(new PointF(20, 5))!;
        Assert.Equal(("search", 100f), (search.Id, search.Rectangle.Y));
        WriteBack(container, new PointF(search.Rectangle.X + 5, 105), "typed");

        Assert.Equal("typed", container.GetEditableInputAt(new PointF(20, 5))!.Value);
        Assert.NotEqual("typed", container.GetEditableInputAtDocumentPoint(new PointF(20, 5))!.Value);
    }

    /// <summary>A host puts its controls where the elements show that they are for.</summary>
    [Fact]
    public void An_Element_Is_Where_It_Shows()
    {
        const string control = "<i id=\"{0}\" style=\"display:block;width:10px;height:10px\"></i>";
        using var container = Lay(
            Box("200x20", "#ddd", Fixed, string.Format(control, "fixed")) + Tall(60) + Sticky("top:20px", content: string.Format(control, "header")) + Tall(40) +
            Anchor() + Popover("position-area:bottom span-right;position-try-fallbacks:flip-block", content: string.Format(control, "menu")) + string.Format(control, "page") + Tall(900));

        (float?, float?, float?, float?) Tops() => (Top("fixed"), Top("header"), Top("menu"), Top("page"));
        float? Top(string id) => container.GetElementRectangle(id)?.Y;

        // The menu has no room below its button, as long as the page is not scrolled.
        Assert.Equal((0f, 60f, 90f, 140f), Tops());
        container.ScrollOffset = new PointF(0, -100);
        Assert.Equal((100f, 120f, 140f, 140f), Tops());
    }

    /// <summary>Text is selected where it shows, in a header as well.</summary>
    [Fact]
    public void Text_In_A_Header_Can_Be_Selected()
    {
        using var container = Lay(
            "<div style=\"font:10px/20px monospace\">" + Sticky("top:0", content: "header") +
            string.Concat(Enumerable.Range(0, 40).Select(static i => $"<div>behind{i}</div>")) + "</div>");
        container.ScrollOffset = new PointF(0, -100);

        Assert.True(container.HasSelectableTextAt(new PointF(5, 10)));
        Assert.False(container.HasSelectableTextAt(new PointF(190, 10)));
        Assert.Equal("header", Select(10));
        Assert.StartsWith("behind", Select(50));

        string? Select(float y)
        {
            container.HandleMouseDown(new PointF(1, y));
            container.HandleMouseMove(new PointF(100, y), leftButton: true);
            container.HandleMouseUp(new PointF(100, y));
            return container.GetSelectedText();
        }
    }
}
