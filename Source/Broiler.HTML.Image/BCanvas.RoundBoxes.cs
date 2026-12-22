using System;
using System.Drawing;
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
}
