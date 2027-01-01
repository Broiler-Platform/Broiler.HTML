using System;
using Broiler.Dom;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>
/// One of the boxes of an inline element that a block or a <c>&lt;br&gt;</c> has broken. All of them have its tag.
/// </summary>
/// <remarks>
/// None has it as its <see cref="CssBox.SourceElement"/>, which is for the one box of an element.
/// </remarks>
internal sealed class BrokenInlineBox(CssBox parent, HtmlTag tag, Uri baseUrl, DomElement? element) : CssBox(parent, tag, baseUrl)
{
    /// <summary>The element that it is a part of.</summary>
    public DomElement? Element { get; } = element;
}
