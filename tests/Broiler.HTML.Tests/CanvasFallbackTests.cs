using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>What stands in a <c>&lt;canvas&gt;</c> is shown where the host says that no scripts run, and not otherwise (HTML §4.12.5).</summary>
public sealed class CanvasFallbackTests
{
    private const string Canvas = "<canvas id=\"c\" width=\"100\" height=\"50\">Fall<p>back</p></canvas>";

    [Fact]
    public void It_Is_Hidden_When_The_Host_Says_Nothing()
    {
        using var container = Lay(Canvas, shows: null);

        Assert.Empty(TextsOf(container));
        Assert.Equal(new SizeF(100, 50), container.GetElementRectangle("c")!.Value.Size);
    }

    [Fact]
    public void It_Is_Shown_When_The_Host_Says_So()
    {
        using var container = Lay(Canvas, shows: true);

        Assert.Equal(["Fall", "back"], TextsOf(container));
    }

    /// <summary>The canvas is an element like any other then: its attributes give it no size.</summary>
    [Fact]
    public void The_Attributes_Are_No_Size_Then()
    {
        using var canvas = Lay("<canvas id=\"c\" width=\"100\" height=\"50\" style=\"display:block;width:40px\">x</canvas>", shows: true);
        using var block = Lay("<b id=\"c\" style=\"display:block;width:40px;font-weight:normal\">x</b>", shows: true);

        Assert.Equal(block.GetElementRectangle("c"), canvas.GetElementRectangle("c"));
    }

    [Fact]
    public void A_Still_Render_Takes_The_Setting()
    {
        using var hidden = HtmlRender.RenderToImageWithStyleSet(Canvas, 200, 120);
        using var shown = HtmlRender.RenderToImageWithStyleSet(Canvas, 200, 120, showCanvasFallback: true);
        using var text = HtmlRender.RenderToImageWithStyleSet("<span>Fall<p>back</p></span>", 200, 120);

        TestContent.AssertSame(text, shown);
        Assert.Contains(
            Enumerable.Range(0, 200 * 120), pixel => hidden.GetPixel(pixel % 200, pixel / 200) != shown.GetPixel(pixel % 200, pixel / 200));
    }

    private static HtmlContainer Lay(string body, bool? shows)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(800, 600);
        if (shows is { } value)
            container.ShowsCanvasFallback = value;
        Assert.Empty(TestContent.Render(container, body, "about:blank"));
        return container;
    }

    private static IEnumerable<string> TextsOf(HtmlContainer container) =>
        container.CreateDisplayList().Items.OfType<DrawTextItem>().Select(static item => item.Text.Trim()).Where(static text => text.Length > 0);
}
