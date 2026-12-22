using Broiler.Graphics.Adapters;
using System;
using System.Drawing;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>A surface that can fill the letters of a text with more than a colour.</summary>
internal interface ITextFillSurface
{
    /// <summary>Draws a text filled with whatever <paramref name="drawFilling"/> draws onto the surface.</summary>
    void FillString(string text, BFont font, PointF point, SizeF size, bool rtl, Action drawFilling);
}
