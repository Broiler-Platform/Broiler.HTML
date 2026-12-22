using System.Drawing;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>A surface that can draw the border of a box with round corners.</summary>
internal interface IRoundBorderSurface
{
    /// <summary>Whether it can at the moment.</summary>
    bool CanFillRings { get; }

    /// <summary>
    /// Paints what lies in <paramref name="outer"/> and not in <paramref name="inner"/>, each part of it in the colour of
    /// the side of the border that it belongs to.
    /// </summary>
    /// <param name="dashes">For a line of dashes or dots, what they are like.</param>
    void FillRing(RoundBox outer, RoundBox inner, RoundBorder border, RingDashes? dashes = null);
}

/// <summary>
/// The edges and the colours of a border. Two sides meet in the line from the outer to the inner corner. A line of a double
/// border is only a part of it.
/// </summary>
internal readonly record struct RoundBorder(RectangleF Outer, RectangleF Inner, BColor Top, BColor Right, BColor Bottom, BColor Left);

/// <summary>Dashes or dots for a border of the given width, which their length and the gaps between them depend on.</summary>
internal readonly record struct RingDashes(float Width, bool IsDotted);
