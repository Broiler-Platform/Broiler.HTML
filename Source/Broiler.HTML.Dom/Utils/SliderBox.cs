using System;
using Broiler.Graphics.Color;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>The box of an <c>input type=range</c>.</summary>
internal sealed class SliderBox(CssBox parent, HtmlTag tag, Uri baseUrl) : CssBox(parent, tag, baseUrl)
{
    /// <summary>What the browser draws in it, once its style is settled.</summary>
    public Slider? Slider { get; set; }
}

/// <summary>A slider, as the browser draws it.</summary>
/// <param name="Part">Where the thumb is between the two ends, from 0 to 1.</param>
/// <param name="IsVertical">Whether it goes from the top to the bottom, and not from the left to the right.</param>
/// <param name="IsReversed">Whether it starts at the right or at the bottom.</param>
/// <param name="HasTrack">Whether it has more than the thumb. The page draws the rest itself with <c>appearance: none</c>.</param>
/// <param name="Accent">The colour that the page wants it to have, if any (<c>accent-color</c>).</param>
internal sealed record Slider(double Part, bool IsVertical, bool IsReversed, bool HasTrack, bool IsDisabled, BColor? Accent);
