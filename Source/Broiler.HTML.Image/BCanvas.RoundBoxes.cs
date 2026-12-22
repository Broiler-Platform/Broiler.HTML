using System;
using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Image;

// Boxes with round corners. Split out of BCanvas.cs for size.
internal sealed partial class BCanvas
{
    public void PushClip(RoundBox box) => AddClip(ClipOperation.Include(ToPixels(box)));

    /// <summary>
    /// A box on the surface. Its edges come to lie between two pixels, so that a pixel is in it or not by its centre, as
    /// with any rectangle. Only the corners are smooth. Browsers round a place in the middle of a pixel up.
    /// </summary>
    private RoundBox ToPixels(RoundBox box)
    {
        var rect = Translate(box.Rect);
        float sx = MathF.Abs(_scaleX), sy = MathF.Abs(_scaleY);
        var (topLeft, topRight, bottomRight, bottomLeft) = (Scaled(box.TopLeft), Scaled(box.TopRight), Scaled(box.BottomRight), Scaled(box.BottomLeft));

        // A mirrored axis moves each corner to the opposite side of the (already normalised) rectangle.
        if (FlipX)
            (topLeft, topRight, bottomRight, bottomLeft) = (topRight, topLeft, bottomLeft, bottomRight);
        if (FlipY)
            (topLeft, topRight, bottomRight, bottomLeft) = (bottomLeft, bottomRight, topRight, topLeft);

        return new RoundBox(
            RectangleF.FromLTRB(Edge(rect.Left), Edge(rect.Top), Edge(rect.Right), Edge(rect.Bottom)),
            topLeft, topRight, bottomRight, bottomLeft);

        SizeF Scaled(SizeF radii) => new(radii.Width * sx, radii.Height * sy);

        static float Edge(float position) => MathF.Floor(position + 0.5f);
    }

    /// <inheritdoc cref="IRoundBorderSurface.FillRing"/>
    public void FillRing(RoundBox outer, RoundBox inner, RoundBorder border, RingDashes? dashes = null)
    {
        var (outside, inside) = (ToPixels(outer), ToPixels(inner));
        var (box, hole) = (outside.Rect, inside.Rect);

        // A side has at least one pixel, however thin it is.
        var (exactBox, exactHole) = (Translate(outer.Rect), Translate(inner.Rect));
        hole = RectangleF.FromLTRB(
            hole.Left + (IsLost(hole.Left - box.Left, exactHole.Left - exactBox.Left) ? 1f : 0f),
            hole.Top + (IsLost(hole.Top - box.Top, exactHole.Top - exactBox.Top) ? 1f : 0f),
            hole.Right - (IsLost(box.Right - hole.Right, exactBox.Right - exactHole.Right) ? 1f : 0f),
            hole.Bottom - (IsLost(box.Bottom - hole.Bottom, exactBox.Bottom - exactHole.Bottom) ? 1f : 0f));
        inside = inside with { Rect = hole };
        int minX = (int)box.Left, minY = (int)box.Top, maxX = (int)box.Right - 1, maxY = (int)box.Bottom - 1;
        if (!BeginPrimitive(ref minX, ref minY, ref maxX, ref maxY, out var target, out bool allVisible))
            return;

        var colors = new RingColors(ToPixels(new RoundBox(border.Outer)).Rect, ToPixels(new RoundBox(border.Inner)).Rect, border, FlipX, FlipY);
        var middle = outside.Inset((hole.Left - box.Left) / 2, (hole.Top - box.Top) / 2, (box.Right - hole.Right) / 2, (box.Bottom - hole.Bottom) / 2);
        var pattern = dashes is { } style ? new DashedOutline(middle, style.Width, style.IsDotted, MathF.Sqrt(MathF.Abs(_scaleX * _scaleY))) : null;

        // Most borders lie in a clip of their own shape. What it takes from a pixel at the edge is not to be taken twice.
        bool isEdgeClipped = _clipOperations.Contains(ClipOperation.Include(outside));

        ForEachBand(minY, maxY, minX, maxX, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                var row = RowAt(y, minX, maxX, allVisible);
                var (_, firstInside, lastInside, _) = inside.RowAt(y, minX, maxX);
                for (int x = minX; x <= maxX; x++)
                {
                    if (x >= firstInside && x <= lastInside)
                    {
                        x = lastInside;
                        continue;
                    }

                    float sampleX = x + 0.5f, sampleY = y + 0.5f;
                    float upToEdge = outside.CoverageAt(sampleX, sampleY);
                    float covered = (upToEdge - inside.CoverageAt(sampleX, sampleY)) * row[x];
                    if (covered > 0f && pattern is not null)
                        covered *= pattern.CoverageAt(sampleX, sampleY);
                    if (covered > 0f)
                        BlendPixel(target, x, y, Shown(colors.At(sampleX, sampleY), isEdgeClipped ? covered / upToEdge : covered));
                }
            }
        });

        static bool IsLost(float width, float exactWidth) => width <= 0f && exactWidth > 0.01f;
    }

    /// <summary>The colours of a border, and which of them a point in it has: that of the side that it is in the least deep.</summary>
    private readonly struct RingColors(RectangleF outer, RectangleF inner, RoundBorder border, bool flipX, bool flipY)
    {
        private readonly (BColor Color, float Width) _top = (flipY ? border.Bottom : border.Top, inner.Top - outer.Top);
        private readonly (BColor Color, float Width) _right = (flipX ? border.Left : border.Right, outer.Right - inner.Right);
        private readonly (BColor Color, float Width) _bottom = (flipY ? border.Top : border.Bottom, outer.Bottom - inner.Bottom);
        private readonly (BColor Color, float Width) _left = (flipX ? border.Right : border.Left, inner.Left - outer.Left);

        public BColor At(float x, float y)
        {
            var (color, depth, width) = (BColor.Empty, float.PositiveInfinity, 0f);
            var (nextColor, nextDepth, nextWidth) = (color, depth, width);
            Compare(_top, y - outer.Top);
            Compare(_right, outer.Right - x);
            Compare(_bottom, outer.Bottom - y);
            Compare(_left, x - outer.Left);
            if (color == nextColor || nextWidth <= 0f)
                return color;

            // Close to the line between two sides a pixel has something of both.
            float fromLine = (nextDepth - depth) / MathF.Sqrt((1f / (width * width)) + (1f / (nextWidth * nextWidth)));
            return fromLine >= 0.5f ? color : Mix(color, nextColor, 0.5f + fromLine);

            void Compare((BColor Color, float Width) side, float inside)
            {
                // A side that is lost on a small scale is a pixel wide.
                float sideWidth = Math.Max(side.Width, side.Color.A > 0 ? 1f : 0f);
                if (sideWidth <= 0f)
                    return;

                float sideDepth = inside / sideWidth;
                if (sideDepth < depth)
                {
                    (nextColor, nextDepth, nextWidth) = (color, depth, width);
                    (color, depth, width) = (side.Color, sideDepth, sideWidth);
                }
                else if (sideDepth < nextDepth)
                {
                    (nextColor, nextDepth, nextWidth) = (side.Color, sideDepth, sideWidth);
                }
            }
        }

        private static BColor Mix(BColor first, BColor second, float share)
        {
            float one = first.A * share, other = second.A * (1f - share), both = one + other;
            return both <= 0f ? BColor.Empty : new BColor(Channel(first.R, second.R), Channel(first.G, second.G), Channel(first.B, second.B), Rounded(both));

            byte Channel(byte a, byte b) => Rounded(((a * one) + (b * other)) / both);

            static byte Rounded(float value) => (byte)Math.Clamp((int)MathF.Round(value), 0, 255);
        }
    }
}
