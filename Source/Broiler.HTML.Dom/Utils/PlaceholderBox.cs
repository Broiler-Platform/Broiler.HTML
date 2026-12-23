using System;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>
/// The box in <paramref name="field"/> that the field's placeholder is in.
/// </summary>
/// <remarks>
/// A placeholder is there to be seen. It is no content of the page, so it is not in the HTML that a page is written as, and
/// nobody can select or copy it, as in browsers.
/// </remarks>
internal sealed class PlaceholderBox(CssBox field, Uri baseUrl) : CssBox(field, null, baseUrl);
