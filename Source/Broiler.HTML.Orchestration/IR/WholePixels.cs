using System;
using System.Drawing;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The whole pixels that a box is painted on. Its edges move to the nearest ones, so that all that is painted of it ends at the
/// same place, and boxes that touch still do. Browsers round a place in the middle of a pixel up.
/// </summary>
internal static class WholePixels
{
    /// <summary>
    /// What a place in the middle of a pixel is moved by where something goes by the centres of pixels, so that it is rounded up
    /// there as well.
    /// </summary>
    public const float Up = 1 / 256f;

    public static float Nearest(float edge) => MathF.Floor(edge + 0.5f);

    public static RectangleF Of(RectangleF box) =>
        RectangleF.FromLTRB(Nearest(box.Left), Nearest(box.Top), Nearest(box.Right), Nearest(box.Bottom));
}
