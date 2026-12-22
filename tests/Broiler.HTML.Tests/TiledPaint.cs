using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Paints a laid-out page with a given number of tiles, for the suites that compare a tiled paint with a
/// single-threaded one. The tiles are asked for rather than left to the machine, which may have one core.
/// </summary>
internal sealed class TiledPaint : IDisposable
{
    private TiledPaint(BBitmap image, long tiles, long compatFallbacks) =>
        (Image, Tiles, CompatFallbacks) = (image, tiles, compatFallbacks);

    public BBitmap Image { get; }

    /// <summary>How many tiles the page was painted in: 0 when it was painted on one thread.</summary>
    public long Tiles { get; }

    /// <summary>How many tiles drew something through the compat backend, which draws nothing.</summary>
    public long CompatFallbacks { get; }

    public static HtmlContainer Lay(string body, int width, int height)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(width, height);
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html><body style=\"margin:0\">{body}</body>", "https://example.test/"));
        return container;
    }

    public static TiledPaint Of(HtmlContainer container, int width, int height, int tiles)
    {
        int degree = TileParallelReplay.MaxDegreeOfParallelism;
        bool collect = TileParallelReplay.CollectDiagnostics;
        try
        {
            TileParallelReplay.MaxDegreeOfParallelism = tiles;
            TileParallelReplay.CollectDiagnostics = true;
            TileParallelReplay.ResetDiagnostics();
            var bitmap = new BBitmap(width, height);
            bitmap.Clear(BColor.White);
            container.PerformPaint(bitmap, new RectangleF(0, 0, width, height));
            return new TiledPaint(bitmap, TileParallelReplay.Diagnostics.Tiles, TileParallelReplay.CompatFallbacks);
        }
        finally
        {
            TileParallelReplay.MaxDegreeOfParallelism = degree;
            TileParallelReplay.CollectDiagnostics = collect;
            TileParallelReplay.ResetDiagnostics();
        }
    }

    /// <summary>The page is painted in four tiles, all by the raster canvas, and gives the picture one thread paints.</summary>
    public static void AssertSeamless(string body, int width, int height)
    {
        using var container = Lay(body, width, height);
        using var one = Of(container, width, height, tiles: 1);
        using var four = Of(container, width, height, tiles: 4);

        Assert.Equal((0L, 4L, 0L), (one.Tiles, four.Tiles, four.CompatFallbacks));
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (one.Image.GetPixel(x, y) != four.Image.GetPixel(x, y))
                    Assert.Fail($"({x}, {y}) is {four.Image.GetPixel(x, y)} in tiles of {height / 4} rows and {one.Image.GetPixel(x, y)} without: {body}");
            }
        }
    }

    public void Dispose() => Image.Dispose();
}
