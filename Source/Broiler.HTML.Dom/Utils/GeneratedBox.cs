using System;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>
/// The box of the <c>::before</c> or the <c>::after</c> of <paramref name="element"/>. What is in it comes from a style sheet, and is no content of
/// the page.
/// </summary>
/// <remarks>
/// It is not in the HTML that a page is written as. The style sheet is, so a page that is made of that HTML would have it twice.
/// </remarks>
internal sealed class GeneratedBox(CssBox element, Uri baseUrl) : CssBox(element, null, baseUrl);
