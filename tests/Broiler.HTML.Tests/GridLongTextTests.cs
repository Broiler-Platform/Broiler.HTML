using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A long text in a grid whose columns are sized by what is in them (<c>auto</c>), as they are in a grid without
/// <c>grid-template-columns</c>, wraps where the window ends, and the image has all of it.
/// </summary>
/// <remarks>
/// The column was as wide as the longest line, so 158 of the 181 words of such a page were beyond the edge of an image
/// 800px wide. Broiler.Layout sizes the columns, and it does so by the room there is since it lays the items of a grid out
/// in their areas. The one in use when this was written, 0.1.0-preview.28, does not, so these tests wait for the next one.
/// </remarks>
public sealed class GridLongTextTests
{
    private const int Width = 800;
    private const int Height = 600;

    private static readonly string[] Long = [.. Enumerable.Range(1, 180).Select(static number => $"word{number}")];

    [Theory]
    [InlineData("gap: 10px")]
    [InlineData("grid-template-rows: auto 1fr auto; height: 600px")]
    [InlineData("grid-template-columns: auto auto")]
    // In a column of 100px, the text is taller than the image. It comes second here, in the other one.
    [InlineData("grid-template-columns: 100px auto", false)]
    [InlineData("grid-template-columns: 1fr")]
    [InlineData("grid-template-columns: minmax(0, 1fr)")]
    public void Every_Word_Is_In_The_Image(string style, bool longFirst = true)
    {
        SkipUnlessItemsAreLaidOutInTheirAreas();

        string[] expected = longFirst ? [.. Long, "Second"] : ["Second", .. Long];
        string text = $"<div>{string.Join(' ', Long)}</div>", second = "<div>Second</div>";
        string page = Page($".list {{ display: grid; {style} }}", $"<div class=\"list\">{(longFirst ? text + second : second + text)}</div>");
        var words = Words(page);

        Assert.Equal(expected, words.Select(static word => word.Text));
        Assert.Distinct(words.Select(static word => word.Bounds.Location));

        using var image = HtmlRender.RenderToImageWithStyleSet(page, Width, Height);
        Assert.All(words, word =>
        {
            Assert.True(new RectangleF(0, 0, Width, Height).Contains(word.Bounds), $"{word.Text} is at {word.Bounds}.");
            Assert.True(HasInk(image, word.Bounds), $"Nothing is drawn at {word.Bounds}, where {word.Text} is.");
        });
    }

    /// <summary>
    /// Skips a test where Broiler.Layout has a grid's items as wide as their content while it lays them out, as
    /// 0.1.0-preview.28 does. What a flex container has at its end is at the start of the grid there.
    /// </summary>
    private static void SkipUnlessItemsAreLaidOutInTheirAreas()
    {
        var word = Assert.Single(Words(Page("", "<div style=\"display: grid\"><div style=\"display: flex; justify-content: flex-end\">aa</div></div>")));

        Assert.SkipUnless(word.Bounds.Right > Width - 5, "This Broiler.Layout does not lay the items of a grid out in their areas.");
    }

    private static string Page(string sheet, string body) =>
        $"<!DOCTYPE html><html><head><style>body {{ margin: 0 }} {sheet}</style></head><body>{body}</body></html>";

    private static List<DrawTextItem> Words(string page)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, page, "https://example.test/"));
        return [.. container.CreateDisplayList().Items.OfType<DrawTextItem>()];
    }

    private static bool HasInk(BBitmap image, RectangleF bounds)
    {
        for (int y = (int)bounds.Top; y < bounds.Bottom; y++)
        {
            for (int x = (int)bounds.Left; x < bounds.Right; x++)
            {
                if (WindowPaint.Difference(image.GetPixel(x, y), BColor.White) > 128)
                    return true;
            }
        }

        return false;
    }
}
