using System;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>
/// The box in <paramref name="drawing"/> that copies of parts of other SVGs are in, such as an icon out of a sprite.
/// </summary>
/// <remarks>
/// A drawing is drawn from its own markup, and so it needs them. The page has them where they come from, so that they are not in the HTML
/// that it is written as.
/// </remarks>
internal sealed class SvgCopiesBox(CssBox drawing, HtmlTag tag, Uri baseUrl) : CssBox(drawing, tag, baseUrl);
