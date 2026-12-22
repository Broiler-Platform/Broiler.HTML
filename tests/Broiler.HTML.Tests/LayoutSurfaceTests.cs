using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Layout measures text through a surface but draws nothing on it, so a page laid out on a surface of one
/// pixel is the page laid out on one of the viewport's size.
/// </summary>
public sealed class LayoutSurfaceTests
{
    private const string Page = """
        <!DOCTYPE html><html><head><style>
        body { margin: 8px; font: 16px/1.4 sans-serif; }
        .row { display: flex; gap: 6px; } .row div { flex: 1; background: linear-gradient(#fff, #cde); }
        #target { height: 40px; background: #0a7d32; }
        </style></head><body>
        <h1>Heading that wraps over several lines in a narrow page</h1>
        <div class="row"><div>one <b>two</b></div><div>three<br>four</div></div>
        <table border="1"><tr><td>cell</td><td>another cell</td></tr></table>
        <p style="float: right; width: 60px">floated text</p><p>Text beside it, <span>inline</span>.</p>
        <div style="height: 700px"></div><div id="target"></div><div style="height: 700px"></div>
        </body></html>
        """;

    [Fact]
    public void The_Size_Of_The_Surface_Does_Not_Change_The_Layout()
    {
        var viewport = new RectangleF(0, 0, 320, 480);

        using var onViewport = Container();
        using (var surface = new BBitmap(320, 480))
            onViewport.PerformLayout(surface, viewport);

        using var onOnePixel = Container();
        onOnePixel.PerformLayout(viewport);

        Assert.Equal(Tree(onViewport), Tree(onOnePixel));

        static HtmlContainer Container()
        {
            var container = TestContent.Container();
            container.MaxSize = new SizeF(320, 480);
            container.SetHtmlWithStyleSet(Page, null, "https://example.test/");
            return container;
        }

        static string Tree(HtmlContainer container) =>
            FragmentJsonDumper.ToJson(container.LatestFragmentTree ?? throw new InvalidOperationException("No fragment tree."));
    }

    /// <summary>The element asked for is at the top of the image, with what follows it below.</summary>
    [Fact]
    public void An_Anchor_Below_The_Fold_Is_Rendered_At_The_Top()
    {
        using var image = HtmlRender.RenderToImageAtAnchorWithStyleSet(Page, "target", 320, 100);

        Assert.NotNull(image);
        Assert.Equal(BColor.FromArgb(255, 0x0A, 0x7D, 0x32), image.GetPixel(100, 5));
        Assert.Equal(BColor.FromArgb(255, 0x0A, 0x7D, 0x32), image.GetPixel(100, 35));
        Assert.Equal(BColor.White, image.GetPixel(100, 60));
        Assert.Null(HtmlRender.RenderToImageAtAnchorWithStyleSet(Page, "missing", 320, 100));
    }
}
