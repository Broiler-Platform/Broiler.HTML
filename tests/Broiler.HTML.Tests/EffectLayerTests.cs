using Broiler.Graphics.Color;

namespace Broiler.HTML.Tests;

/// <summary>
/// An element's opacity, filter and blend mode apply whatever it contains, and content that is rotated,
/// drawn by SVG or bordered in any style does not keep a page from being painted in tiles.
/// </summary>
/// <remarks>
/// The replay kept a list of the items the canvas draws itself, written when it drew few. One <c>hr</c>
/// inside a translucent element was enough for the element to be painted opaque, and one anywhere on a
/// page for the whole page to be painted on one thread.
/// </remarks>
public sealed class EffectLayerTests
{
    private static readonly string[] Contents =
    [
        "",
        "<hr>",
        "<fieldset>f</fieldset>",
        "<iframe srcdoc=\"x\" width=\"40\" height=\"10\"></iframe>",
        "<p style=\"border:2px solid #246\">p</p>",
        "<p style=\"border:2px dashed #246\">p</p>",
        "<p style=\"border:2px dotted #246\">p</p>",
        "<p style=\"border:4px groove #69c\">p</p>",
        "<p style=\"border:4px inset #69c\">p</p>",
        "<div style=\"width:20px;height:20px;background:#246;transform:rotate(30deg)\"></div>",
        "<div style=\"width:20px;height:20px;background:#246;transform:rotate(90deg)\"></div>",
        "<svg width=\"30\" height=\"20\"><polygon points=\"2,2 28,4 14,18\" fill=\"#246\" stroke=\"#000\"/></svg>",
        "<svg width=\"30\" height=\"20\"><polyline points=\"2,2 28,4 14,18\" fill=\"none\" stroke=\"#246\"/></svg>",
    ];

    /// <summary>The element's own background, which its content does not reach at the point looked at.</summary>
    public static TheoryData<string, string, uint> Effects()
    {
        var data = new TheoryData<string, string, uint>();
        foreach (var content in Contents)
        {
            data.Add("opacity:.5;background:#000", content, 0xFF7F7F7F);
            data.Add("filter:invert(1);background:#000", content, 0xFFFFFFFF);
            data.Add("mix-blend-mode:multiply;background:#0ff", content, 0xFF00FF00);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Effects))]
    public void An_Effect_Applies_Whatever_The_Element_Contains(string style, string content, uint expected)
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"background:#ff0;height:100px;{(style.Contains("multiply") ? "" : "background:#fff")}\">" +
            $"<div style=\"{style};width:200px;height:100px\">{content}</div></div>", 240, 140);
        using var paint = TiledPaint.Of(container, 240, 140, tiles: 1);

        Assert.Equal(BColor.FromArgb(255, (byte)(expected >> 16), (byte)(expected >> 8), (byte)expected), paint.Image.GetPixel(180, 95));
    }

    /// <summary>
    /// The page is painted in tiles, without the compat backend, and shows no seam: every pixel is the one
    /// a single thread paints. The quarter-turned borders lie across the tiles' edges.
    /// </summary>
    [Theory]
    [InlineData("rotate(90deg)")]
    [InlineData("rotate(13deg)")]
    [InlineData("skewX(12deg)")]
    [InlineData("scale(1.3,.8)")]
    [InlineData("none")]
    public void A_Page_Painted_In_Tiles_Is_The_Page_Painted_By_One_Thread(string transform)
    {
        foreach (var content in Contents.Skip(1))
        {
            TiledPaint.AssertSeamless(
                $"<div style=\"transform:{transform};margin:9px\"><div style=\"padding:4px\">{content}</div></div>" +
                $"<div style=\"opacity:.7;margin:0 9px\">{content}{content}{content}</div>", 330, 280);
        }
    }

    /// <summary>
    /// Dashes and dots have round ends, which reach out of the border's box by half its width. The tile
    /// below the box draws what reaches into it.
    /// </summary>
    [Theory]
    [InlineData("dotted")]
    [InlineData("dashed")]
    [InlineData("double")]
    [InlineData("ridge")]
    public void A_Thick_Border_Is_Whole_Where_Tiles_Meet(string style)
    {
        // The tiles meet at 70. The heights let a dash or a dot end at the bottom edge.
        foreach (int bottom in new[] { 66, 68, 70 })
        {
            for (int height = 27; height <= 63; height += 3)
            {
                TiledPaint.AssertSeamless(
                    $"<div style=\"position:absolute;left:20px;top:{bottom - height}px;width:80px;height:{height}px;box-sizing:border-box;border:9px {style} #246\"></div>", 200, 280);
            }
        }
    }

    /// <summary>
    /// A transform that flattens its content leaves nothing to see. One the canvas can only refuse keeps the
    /// page on one thread; <c>scale(0)</c>, which it can express, does not.
    /// </summary>
    [Theory]
    [InlineData("matrix(1,2,2,4,0,0)", false)]
    [InlineData("matrix(1,2,2,4.0000000001,0,0)", false)]
    [InlineData("scale(0)", true)]
    public void A_Transform_That_Flattens_Its_Content_Shows_Nothing(string transform, bool inTiles)
    {
        using var container = TiledPaint.Lay($"<div style=\"transform:{transform};width:90px;height:90px;background:#000\"></div>", 300, 280);
        using var paint = TiledPaint.Of(container, 300, 280, tiles: 4);

        Assert.Equal((inTiles ? 4L : 0L, 0L), (paint.Tiles, paint.CompatFallbacks));
        for (int y = 0; y < 280; y++)
        {
            for (int x = 0; x < 300; x++)
                Assert.Equal(BColor.White, paint.Image.GetPixel(x, y));
        }
    }
}
