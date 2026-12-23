using System.Drawing;
using Broiler.Graphics.Adapters;

namespace Broiler.HTML.Core;

/// <summary>A graphics surface that can tell where the characters of a text are drawn, not only how wide it is.</summary>
internal interface ITextInkMeasurer
{
    /// <summary>
    /// The box around what is drawn of <paramref name="text"/>, from the start of its baseline, with y growing downwards;
    /// empty if nothing is.
    /// </summary>
    RectangleF MeasureInk(string text, BFont font);
}
