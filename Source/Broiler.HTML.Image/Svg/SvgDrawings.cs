using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.HTML.Image.Adapters;

namespace Broiler.HTML.Image.Svg;

/// <summary>The drawings of an SVG in the sizes in which it is shown. The latest ones are kept.</summary>
/// <param name="draw">Makes one: how many pixels it has, and how large that is on the page.</param>
internal sealed class SvgDrawings(Func<Size, SizeF, BBitmap> draw)
{
    /// <summary>As many pixels as a drawing may have, and one side of it. A larger one is drawn smaller, and scaled.</summary>
    private const float MostPixels = 4096 * 4096, Longest = 32_767;

    /// <summary>A page shows an SVG in one size, or in a few. One that grows does so in many.</summary>
    private const int Most = 8;

    private readonly Dictionary<(Size Size, float Scale), ImageAdapter> _drawings = [];

    /// <param name="shown">How large the drawing is shown, in pixels.</param>
    /// <param name="scale">How many of these make one pixel of the page.</param>
    public ImageAdapter Of(SizeF shown, float scale)
    {
        float fits = MathF.Min(1f, MathF.Sqrt(MostPixels / MathF.Max(1f, shown.Width * shown.Height)));
        var size = new Size((int)MathF.Round(Math.Clamp(shown.Width * fits, 1, Longest)), (int)MathF.Round(Math.Clamp(shown.Height * fits, 1, Longest)));
        lock (_drawings)
        {
            if (!_drawings.TryGetValue((size, scale), out var drawing))
            {
                if (_drawings.Count == Most)
                    _drawings.Clear();

                _drawings[(size, scale)] = drawing = new ImageAdapter(draw(size, shown / scale));
            }

            return drawing;
        }
    }
}
