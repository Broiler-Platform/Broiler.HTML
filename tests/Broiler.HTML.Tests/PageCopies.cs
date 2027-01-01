using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>For suites that copy a page or a part of it, and look at what that is where it is pasted.</summary>
internal static class PageCopies
{
    /// <summary>The HTML of all of the page.</summary>
    public static string CopyAll(HtmlContainer container)
    {
        container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);
        return Assert.IsType<string>(container.HtmlContainerInt.GetSelectedHtml());
    }

    /// <summary>The HTML of what is between two words, and of these.</summary>
    public static string Copy(HtmlContainer container, string from, string to)
    {
        var (first, last) = (PlaceOf(container, from), PlaceOf(container, to));

        container.HandleMouseDown(new PointF(first.Left + 1, first.Top + 5));
        container.HandleMouseMove(new PointF(last.Right - 1, last.Top + 5), leftButton: true);
        container.HandleMouseUp(new PointF(last.Right - 1, last.Top + 5));
        return Assert.IsType<string>(container.HtmlContainerInt.GetSelectedHtml());
    }

    /// <summary>What many programs take of it.</summary>
    public static string FragmentOf(string html)
    {
        const string Start = "<!--StartFragment-->";
        return html[(html.IndexOf(Start, StringComparison.Ordinal) + Start.Length)..html.IndexOf("<!--EndFragment-->", StringComparison.Ordinal)];
    }

    /// <summary>All of a page is copied, and shown again from that. With what is around the fragment, the texts are in the same places as well.</summary>
    public static void AssertLooksTheSame(string page)
    {
        using var container = TiledPaint.Lay(page, 400, 300);
        var (shown, placed) = (Looks(container, withPlaces: false), Looks(container, withPlaces: true));

        string html = CopyAll(container);
        using var fragment = TiledPaint.Lay(FragmentOf(html), 400, 300);
        using var whole = new HtmlContainer { MaxSize = container.MaxSize };
        whole.SetHtmlWithStyleSet($"<!DOCTYPE html>{html}");
        whole.PerformLayout();

        Assert.Equal(shown, Looks(fragment, withPlaces: false));
        Assert.Equal(placed, Looks(whole, withPlaces: true));
    }

    private static RectangleF PlaceOf(HtmlContainer container, string text) =>
        container.CreateDisplayList().Items.OfType<DrawTextItem>().Single(item => item.Text.Trim().Equals(text, StringComparison.OrdinalIgnoreCase)).Bounds;

    /// <summary>The texts with their font, as it is seen in the size of each, and their colour.</summary>
    private static List<string> Looks(HtmlContainer container, bool withPlaces) =>
        [.. container.CreateDisplayList().Items.OfType<DrawTextItem>().Where(static text => text.Text.Trim().Length > 0)
            .Select(text => $"{text.Text.Trim()} {text.FontFamily} {text.Bounds.Width:0.0}x{text.Bounds.Height:0.0} {text.Color}{(withPlaces ? $" at {text.Bounds.X:0.0} {text.Bounds.Y:0.0}" : "")}")];
}
