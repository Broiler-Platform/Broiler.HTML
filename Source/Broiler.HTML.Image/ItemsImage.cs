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
        var bitmap = Paint(items, [shown], room: 0, scale, out var sources);
        source = sources[0];
        return bitmap;
    }

    /// <summary>
    /// Paints several parts of what <paramref name="items"/> show, side by side and in lines. The outer pixels of each go on
    /// around it: a renderer that magnifies the image mixes in what is beside a part.
    /// </summary>
    /// <param name="parts">The parts of the page that are needed, in the coordinates of the items.</param>
    /// <param name="room">For how many pixels of the page they go on.</param>
    /// <param name="sources">Where each part lies in the image.</param>
    /// <inheritdoc cref="Paint(IReadOnlyList{DisplayItem}, RectangleF, int, out RectangleF)"/>
    public static BBitmap Paint(IReadOnlyList<DisplayItem> items, IReadOnlyList<RectangleF> parts, int room, int scale, out RectangleF[] sources)
    {
        const int LongestLine = 1024;
        float most = GradientImage.MaxSide / parts.Max(static part => Math.Max(part.Width, part.Height));
        float pixels = most < 1f ? most : Math.Min(scale, MathF.Floor(most));

        int around = (int)MathF.Ceiling(room * pixels), x = 0, y = 0, width = 0, height = 0;
        var places = new List<Rectangle>();
        var painted = new List<DisplayItem>();
        sources = new RectangleF[parts.Count];
        foreach (var part in parts)
        {
            // The pixels that it would have in an image of the whole page.
            var onPage = WholePixels(new RectangleF(part.X * pixels, part.Y * pixels, part.Width * pixels, part.Height * pixels));
            if (x > 0 && x + onPage.Width + (2 * around) > LongestLine)
                (x, y) = (0, height);

            var place = new Rectangle(x + around, y + around, (int)onPage.Width, (int)onPage.Height);
            var (across, down) = (place.X - onPage.X, place.Y - onPage.Y);
            sources[places.Count] = new RectangleF((part.X * pixels) + across, (part.Y * pixels) + down, part.Width * pixels, part.Height * pixels);
            places.Add(place);
            painted.AddRange(
            [
                new ClipItem { Bounds = place, ClipRect = place },
                new TransformItem { Matrix = [pixels, 0f, 0f, pixels, across, down] },
                .. CutTo(WholePixels(part), items),
                new RestoreTransformItem(),
                new RestoreItem(),
            ]);
            x = place.Right + around;
            (width, height) = (Math.Max(width, x), Math.Max(height, place.Bottom + around));
        }

        var bitmap = new BBitmap(width, height);
        using (var g = bitmap.OpenGraphics(new RectangleF(0f, 0f, width, height)))
            new RGraphicsRasterBackend().Render(new DisplayList { Items = painted }, g);

        if (around > 0)
            places.ForEach(place => GoOnAround(bitmap, place, around));
        return bitmap;
    }

    /// <summary>Repeats the outer pixels of a part of an image beside it, on all sides.</summary>
    /// <param name="around">How many times.</param>
    private static void GoOnAround(BBitmap bitmap, Rectangle part, int around)
    {
        for (int y = part.Top; y < part.Bottom; y++)
        {
            var row = RowAt(y);
            row[..around].Fill(row[around]);
            row[^around..].Fill(row[^(around + 1)]);
        }

        for (int line = 1; line <= around; line++)
        {
            RowAt(part.Top).CopyTo(RowAt(part.Top - line));
            RowAt(part.Bottom - 1).CopyTo(RowAt(part.Bottom - 1 + line));
        }

        Span<uint> RowAt(int y) => bitmap.GetRow(y, part.Left - around, part.Right - 1 + around);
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
