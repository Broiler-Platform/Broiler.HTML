using System;
using Broiler.Graphics.Color;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>The box of a checkbox or a radio button.</summary>
internal sealed class ToggleBox(CssBox parent, HtmlTag tag, Uri baseUrl) : CssBox(parent, tag, baseUrl)
{
    /// <summary>What the browser draws in it, or null if the page does that itself (<c>appearance: none</c>).</summary>
    public Toggle? Toggle { get; set; }
}

/// <summary>A checkbox or a radio button, as the browser draws it.</summary>
/// <param name="Accent">The colour that the page wants it to have while it is checked, if any (<c>accent-color</c>).</param>
internal sealed record Toggle(bool IsRadio, ToggleMark Mark, bool IsDisabled, BColor? Accent);

/// <summary>What is in a checkbox or a radio button.</summary>
internal enum ToggleMark
{
    None,
    Tick,

    /// <summary>What a checkbox has that is neither checked nor unchecked, but <c>indeterminate</c>.</summary>
    Dash,
    Dot,
}
