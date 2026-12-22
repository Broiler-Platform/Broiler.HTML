using System;
using System.Drawing;
using System.Linq;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Image;

/// <summary>
/// Paints the letters of a text, filled with the background that shows through them (<see cref="TextBackground"/>),
/// into an image of their own, for a renderer that fills text with one colour only.
/// </summary>
/// <seealso cref="GradientImage"/>
internal static class TextImage
{
    /// <summary>
    /// Paints the part of <paramref name="text"/> in <paramref name="shown"/>, without the colour and the shadow
    /// that lie on top of it.
    /// </summary>
    /// <param name="scale">
    /// How many pixels of the image, across and down, make one of the page: more than one keep the letters sharp
    /// on a scaled display. An image that would become too large has one.
    /// </param>
    /// <param name="source">Where the part lies in the image, which holds whole pixels.</param>
    public static BBitmap Paint(DrawTextItem text, RectangleF shown, int scale, out RectangleF source)
    {
        var area = RectangleF.FromLTRB(
            MathF.Floor(shown.Left), MathF.Floor(shown.Top), MathF.Ceiling(shown.Right), MathF.Ceiling(shown.Bottom));
        if (Math.Max(area.Width, area.Height) * scale > GradientImage.MaxSide)
            scale = 1;

        source = new RectangleF((shown.X - area.X) * scale, (shown.Y - area.Y) * scale, shown.Width * scale, shown.Height * scale);
        var bitmap = new BBitmap((int)area.Width * scale, (int)area.Height * scale);
        using var g = bitmap.OpenGraphics(new RectangleF(0f, 0f, bitmap.Width, bitmap.Height));
        new RGraphicsRasterBackend().Render(new DisplayList
        {
            Items =
            [
                new TransformItem { Matrix = [scale, 0f, 0f, scale, -area.X * scale, -area.Y * scale] },
                new DrawTextItem
                {
                    Bounds = text.Bounds,
                    Text = text.Text,
                    Origin = text.Origin,
                    FontHandle = text.FontHandle,
                    IsRtl = text.IsRtl,
                    GlyphRotationDeg = text.GlyphRotationDeg,
                    GradientStops = text.GradientStops is TextBackground filling ? filling.CutTo(area) : text.GradientStops,
                    GradientAngle = text.GradientAngle,
                    GradientInterpolationSpace = text.GradientInterpolationSpace,
                    GradientBounds = text.GradientBounds,
                },
                new RestoreTransformItem(),
            ],
        }, g);
        return bitmap;
    }

    /// <summary>A word in a long box would otherwise cost what the gradient of the whole box does.</summary>
    private static TextBackground CutTo(this TextBackground filling, RectangleF area) =>
        new([.. filling.Items.Select(item => item is DrawTiledGradientItem gradient ? GradientImage.CutTo(area, gradient) : item)]);
}
