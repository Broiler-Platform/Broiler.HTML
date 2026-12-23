using System.Drawing;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>A surface that knows where its pixels are, whatever moves and scales what is drawn on it.</summary>
internal interface IPixelSurface
{
    /// <summary>How many pixels across and down make one of what is drawn.</summary>
    SizeF PixelsPerUnit { get; }

    /// <summary>Moves a box to the pixels that it is painted on (<see cref="WholePixels"/>).</summary>
    RectangleF ToPixels(RectangleF box);
}
