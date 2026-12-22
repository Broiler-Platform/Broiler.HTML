using Broiler.Graphics.Adapters;
using Broiler.Layout.IR;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The gradient images of one replay. Boxes with the same gradient at the same size share its image, and so
/// do the tile views of a parallel replay, each of which computed the whole image of every box that reaches
/// into its tile.
/// </summary>
/// <remarks>
/// The images live until the replay ends, since any later item may use them again. So that a page of many
/// large, different gradients does not hold them all, only <see cref="MaxPixels"/> are kept.
/// </remarks>
internal sealed class GradientTileCache : IDisposable
{
    /// <summary>The most pixels kept: 128 MB of them, a page 1280 pixels wide and 26,000 tall.</summary>
    internal const long MaxPixels = 32L * 1024 * 1024;

    private readonly Dictionary<Key, Lazy<BImage?>> _images = [];
    private long _pixels;

    /// <summary>The whole pixels that a tile touches.</summary>
    public static (int Width, int Height) PixelsOf(SizeF tile) => ((int)MathF.Ceiling(tile.Width), (int)MathF.Ceiling(tile.Height));

    /// <summary>
    /// The image of <paramref name="item"/>'s gradient on a tile of this size, made by <paramref name="create"/>
    /// unless an equal one is kept.
    /// </summary>
    /// <param name="isKept">
    /// Whether the cache owns the image. When it does not, there was no room left for it and the caller
    /// disposes it.
    /// </param>
    public BImage? Get(DrawTiledGradientItem item, SizeF tile, Func<BImage?> create, out bool isKept)
    {
        var key = new Key(item, tile);
        var (width, height) = PixelsOf(tile);
        long pixels = (long)width * height;
        Lazy<BImage?>? image;
        lock (_images)
        {
            if (!_images.TryGetValue(key, out image) && _pixels + pixels <= MaxPixels)
            {
                _pixels += pixels;
                _images.Add(key, image = new Lazy<BImage?>(create));
            }
        }

        // Outside the lock: a view that needs this image waits for it, one that needs another does not.
        isKept = image is not null;
        return image is not null ? image.Value : create();
    }

    public void Dispose()
    {
        foreach (var image in _images.Values)
        {
            if (image.IsValueCreated)
                image.Value?.Dispose();
        }
    }

    /// <summary>A gradient and a size, equal to another when they give the same pixels.</summary>
    private readonly struct Key(DrawTiledGradientItem item, SizeF tile) : IEquatable<Key>
    {
        private readonly DrawTiledGradientItem _item = item;
        private readonly SizeF _tile = tile;

        private IReadOnlyList<GradientStop> Stops => _item.Stops ?? [];

        public bool Equals(Key other)
        {
            var (one, two) = (_item, other._item);
            if (_tile != other._tile
                || one.IsConic != two.IsConic || one.IsRadial != two.IsRadial
                || one.Angle != two.Angle || one.FromAngle != two.FromAngle
                || one.CenterX != two.CenterX || one.CenterY != two.CenterY
                || (one.Stops as RadialGradientStops)?.Radii != (two.Stops as RadialGradientStops)?.Radii
                || one.InterpolationSpace != two.InterpolationSpace
                || Stops.Count != other.Stops.Count)
            {
                return false;
            }

            for (int i = 0; i < Stops.Count; i++)
            {
                if (Stops[i].Position != other.Stops[i].Position || Stops[i].Color != other.Stops[i].Color)
                    return false;
            }

            return true;
        }

        public override bool Equals(object? obj) => obj is Key other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(_tile);
            hash.Add(_item.Angle);
            foreach (var stop in Stops)
                hash.Add(stop.Color);
            return hash.ToHashCode();
        }
    }
}
