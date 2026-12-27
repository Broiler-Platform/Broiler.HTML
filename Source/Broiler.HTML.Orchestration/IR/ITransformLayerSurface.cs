using System.Drawing;
using Broiler.Graphics.Adapters;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// A surface that draws what a transform turns into a layer, and then the layer where it belongs. All of it has to fit in
/// there, also what lies outside the surface until it is turned.
/// </summary>
internal interface ITransformLayerSurface
{
    /// <summary>Opens a transform like <see cref="BGraphics.SaveTransformLayer"/>. It is closed in the same way.</summary>
    /// <param name="content">The box around all that is drawn in it, in the coordinates there.</param>
    void SaveTransformLayerFor(RectangleF content, float[] matrix, float originX, float originY);
}
