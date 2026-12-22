using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;
using System.Drawing;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// A surface that draws a radial gradient of any size. <see cref="BGraphics.CreateRadialGradientTile"/>, which
/// belongs to Broiler.Graphics, is given none and draws CSS's default, the ellipse through the farthest corner.
/// </summary>
internal interface IRadialGradientSurface
{
    /// <param name="radii">The radii, in pixels, of the ellipse on which a stop at 1 lies.</param>
    BImage? CreateRadialGradientTile(int width, int height, BColor[] colors, float[] positions, float centerX, float centerY, SizeF radii);
}
