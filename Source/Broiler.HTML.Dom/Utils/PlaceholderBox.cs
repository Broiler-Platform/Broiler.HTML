using System;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>
/// A box in <paramref name="field"/> with a text that is no content of the page: the field's placeholder, the label that a
/// <c>select</c> shows, or the line that an empty field has for a text.
/// </summary>
/// <remarks>
/// It is there to be seen. It is not in the HTML that a page is written as, and nobody can select or copy it, as in browsers.
/// </remarks>
internal sealed class PlaceholderBox(CssBox field, Uri baseUrl) : CssBox(field, null, baseUrl);
