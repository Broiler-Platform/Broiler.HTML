using System;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>
/// The box of the <c>::before</c> or the <c>::after</c> of <paramref name="element"/>, or of the marker of a <c>summary</c>. What is in it comes from
/// a style sheet or from the renderer, and is no content of the page.
/// </summary>
/// <remarks>
/// It is not in the HTML that a page is written as. A page that is made of that HTML gets it again, and would have it twice. What is copied of a page goes
/// without its style sheets, and so only a marker is left out of that.
/// </remarks>
internal sealed class GeneratedBox(CssBox element, Uri baseUrl) : CssBox(element, null, baseUrl)
{
    /// <summary>Whether it is the marker of a <c>summary</c>, or the blank behind that. An element has its marker in any page.</summary>
    public bool IsMarker { get; private init; }

    /// <summary>Creates one that inherits from <paramref name="element"/> as a text in there does.</summary>
    /// <param name="before">The box in the element that it stands before. It is the last one if there is none.</param>
    internal static GeneratedBox Create(CssBox element, Uri baseUrl, CssBox? before = null, bool isMarker = false)
    {
        var box = new GeneratedBox(element, baseUrl) { IsMarker = isMarker };
        box.InheritStyle();
        box.UnicodeBidi = element.UnicodeBidi;
        if (before is not null)
            box.SetBeforeBox(before);
        return box;
    }
}
