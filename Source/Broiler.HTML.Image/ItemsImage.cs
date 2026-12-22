using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Image;

/// <summary>
/// Paints display items into an image of their own, for a renderer that has no command for what they show: the
/// letters of a text filled with a background, a background whose layers blend, or a box with round corners. The
/// backend that paints pages paints them, so they look the same in both.
/// </summary>
/// <seealso cref="GradientImage"/>
internal static class ItemsImage
{
    /// <summary>
    /// Paints the letters of <paramref name="text"/>, filled with the background that shows through them
    /// (<see cref="TextBackground"/>), without the colour and the shadow that lie on top of it.
    /// </summary>
    /// <inheritdoc cref="Paint(IReadOnlyList{DisplayItem}, RectangleF, int, out RectangleF)"/>
    public static BBitmap Paint(DrawTextItem text, RectangleF shown, int scale, out RectangleF source) => Paint(
        [
            new DrawTextItem
            {
                Bounds = text.Bounds,
                Text = text.Text,
                Origin = text.Origin,
                FontHandle = text.FontHandle,
                IsRtl = text.IsRtl,
                GlyphRotationDeg = text.GlyphRotationDeg,
                GradientStops = text.GradientStops is TextBackground filling
                    ? new TextBackground([.. CutTo(WholePixels(shown), filling.Items)])
                    : text.GradientStops,
                GradientAngle = text.GradientAngle,
                GradientInterpolationSpace = text.GradientInterpolationSpace,
                GradientBounds = text.GradientBounds,
            },
        ],
        shown, scale, out source);

    /// <summary>Paints what <paramref name="items"/> show in <paramref name="shown"/>.</summary>
    /// <param name="shown">The part of the page that is needed, in the coordinates of the items.</param>
    /// <param name="scale">
    /// How many pixels of the image, across and down, make one of the page: more than one keep it sharp on a scaled
    /// display. There are fewer in an image that would become too large (<see cref="GradientImage.MaxSide"/>).
    /// </param>
    /// <param name="source">Where the part lies in the image, which holds whole pixels.</param>
    public static BBitmap Paint(IReadOnlyList<DisplayItem> items, RectangleF shown, int scale, out RectangleF source)
    {
        var area = WholePixels(shown);
        float most = GradientImage.MaxSide / Math.Max(area.Width, area.Height);
        float pixels = most < 1f ? most : Math.Min(scale, MathF.Floor(most));

        source = new RectangleF((shown.X - area.X) * pixels, (shown.Y - area.Y) * pixels, shown.Width * pixels, shown.Height * pixels);
        var bitmap = new BBitmap((int)MathF.Ceiling(area.Width * pixels), (int)MathF.Ceiling(area.Height * pixels));
        using var g = bitmap.OpenGraphics(new RectangleF(0f, 0f, bitmap.Width, bitmap.Height));
        new RGraphicsRasterBackend().Render(new DisplayList
        {
            Items =
            [
                new TransformItem { Matrix = [pixels, 0f, 0f, pixels, -area.X * pixels, -area.Y * pixels] },
                .. CutTo(area, items),
                new RestoreTransformItem(),
            ],
        }, g);
        return bitmap;
    }

    private static RectangleF WholePixels(RectangleF shown) => RectangleF.FromLTRB(
        MathF.Floor(shown.Left), MathF.Floor(shown.Top), MathF.Ceiling(shown.Right), MathF.Ceiling(shown.Bottom));

    /// <summary>
    /// A small part of a long box would otherwise cost what the gradient of the whole box does. In a box with a transform,
    /// the part lies elsewhere.
    /// </summary>
    private static IEnumerable<DisplayItem> CutTo(RectangleF area, IReadOnlyList<DisplayItem> items) => items.Any(static item => item is TransformItem)
        ? items
        : items.SelectMany<DisplayItem, DisplayItem>(item => item is DrawTiledGradientItem gradient ? GradientImage.CutTo(area, gradient) : [item]);
}
