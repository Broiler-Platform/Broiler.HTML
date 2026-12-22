using System.Drawing;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// One gradient image serves every box of a replay that has the same gradient at the same size
/// (<see cref="GradientTileCache"/>).
/// </summary>
public sealed class GradientTileCacheTests
{
    [Fact]
    public void Equal_Gradients_Share_One_Image()
    {
        using var cache = new GradientTileCache();
        int made = 0;

        var first = cache.Get(Gradient(radial: true, radii: new SizeF(9, 9)), new SizeF(30, 20), Create, out bool firstIsKept);
        var second = cache.Get(Gradient(radial: true, radii: new SizeF(9, 9)), new SizeF(30, 20), Create, out bool secondIsKept);

        Assert.Same(first, second);
        Assert.True(firstIsKept && secondIsKept);
        Assert.Equal(1, made);

        BImage Create()
        {
            made++;
            return Image();
        }
    }

    /// <summary>Whatever changes a pixel of the image makes it another image.</summary>
    [Fact]
    public void Gradients_That_Differ_In_Anything_Have_Their_Own_Images()
    {
        using var cache = new GradientTileCache();
        DrawTiledGradientItem[] items =
        [
            Gradient(),
            Gradient(angle: 90f),
            Gradient(end: BColor.Black),
            Gradient(position: 0.5f),
            Gradient(space: "oklch"),
            Gradient(radial: true),
            Gradient(conic: true),
            Gradient(conic: true, from: 45f),
            Gradient(radial: true, centre: 0.25f),
            Gradient(radial: true, radii: new SizeF(10, 10)),
            Gradient(radial: true, radii: new SizeF(10, 20)),
        ];

        var images = items.Select(item => cache.Get(item, new SizeF(30, 20), Image, out _)).ToList();
        images.Add(cache.Get(Gradient(), new SizeF(31, 20), Image, out _));
        images.Add(cache.Get(Gradient(), new SizeF(30, 21), Image, out _));
        images.Add(cache.Get(Gradient(), new SizeF(30, 20.5f), Image, out _));

        Assert.Equal(images.Count, images.Distinct(ReferenceEqualityComparer.Instance).Count());
    }

    /// <summary>An image there is no room for is the caller's, and leaves the room to smaller ones.</summary>
    [Fact]
    public void An_Image_Too_Large_To_Keep_Is_Made_For_One_Draw()
    {
        using var cache = new GradientTileCache();
        int height = (int)(GradientTileCache.MaxPixels / 1000) + 1;

        var first = cache.Get(Gradient(), new SizeF(1000, height), Image, out bool firstIsKept);
        var second = cache.Get(Gradient(), new SizeF(1000, height), Image, out bool secondIsKept);
        cache.Get(Gradient(), new SizeF(30, 20), Image, out bool smallIsKept);

        Assert.NotSame(first, second);
        Assert.False(firstIsKept || secondIsKept);
        Assert.True(smallIsKept);
    }

    private static DrawTiledGradientItem Gradient(float angle = 180f, BColor? end = null, float position = 1f, string space = "srgb",
        bool radial = false, bool conic = false, float from = 0f, float centre = 0.5f, SizeF? radii = null)
    {
        GradientStop[] stops =
        [
            new GradientStop { Color = BColor.White, Position = 0f },
            new GradientStop { Color = end ?? BColor.FromArgb(255, 0, 0, 255), Position = position },
        ];

        return new DrawTiledGradientItem
        {
            Stops = radii is { } size ? new RadialGradientStops(stops, size) : stops,
            Angle = angle,
            InterpolationSpace = space,
            IsRadial = radial,
            IsConic = conic,
            FromAngle = from,
            CenterX = centre,
        };
    }

    private static BImage Image() => new ImageAdapter(new BBitmap(1, 1));
}
