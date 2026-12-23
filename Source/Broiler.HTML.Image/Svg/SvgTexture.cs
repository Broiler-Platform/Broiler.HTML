using System;
using System.Numerics;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image.Svg;

/// <summary>A picture that fills a shape, once or over and over.</summary>
/// <param name="toPicture">Leads from the pixels of the image to those of the picture.</param>
internal sealed class SvgTexture(BBitmap picture, Matrix3x2 toPicture, bool repeats)
{
    /// <summary>The colour of a pixel: that of the four closest ones in the picture, by how close they are.</summary>
    public BColor At(int x, int y)
    {
        var place = Vector2.Transform(new Vector2(x + 0.5f, y + 0.5f), toPicture) - new Vector2(0.5f);
        int left = (int)MathF.Floor(place.X), top = (int)MathF.Floor(place.Y);
        float across = place.X - left, down = place.Y - top;
        var sum = Weighted(left, top, (1 - across) * (1 - down)) + Weighted(left + 1, top, across * (1 - down))
            + Weighted(left, top + 1, (1 - across) * down) + Weighted(left + 1, top + 1, across * down);
        return sum.W <= 0 ? default : BColor.FromArgb(Round(sum.W), Round(sum.X / sum.W), Round(sum.Y / sum.W), Round(sum.Z / sum.W));

        static int Round(float value) => Math.Clamp((int)MathF.Round(value), 0, 255);
    }

    private Vector4 Weighted(int x, int y, float weight)
    {
        if (weight == 0)
            return default;

        var color = picture.GetPixel(Inside(x, picture.Width), Inside(y, picture.Height));
        return new Vector4(color.R, color.G, color.B, 1) * (color.A * weight);
    }

    private int Inside(int at, int size) => repeats ? ((at % size) + size) % size : Math.Clamp(at, 0, size - 1);
}
