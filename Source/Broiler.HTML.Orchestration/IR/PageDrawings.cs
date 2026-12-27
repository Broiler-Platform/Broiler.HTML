using System.Collections.Generic;
using System.Drawing;
using Broiler.Graphics.Adapters;
using Broiler.HTML.Core;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The SVGs that stand in a page, as pictures. One that looks as it did when the page was painted before is the same picture, so that it
/// does not have to be drawn again.
/// </summary>
internal sealed class PageDrawings(IAdapter adapter)
{
    private Dictionary<(string Markup, SizeF Size, bool IsCut), (BImage Picture, RectangleF Area)?> _shown = [], _before = [];

    /// <summary>Begins to paint the page. What it does not show this time is forgotten the next time.</summary>
    public void Begin() => (_before, _shown) = (_shown, []);

    /// <summary>The picture of a drawing in a box of a size, and the place that it takes from there, or <see langword="null"/> if there is nothing in it.</summary>
    /// <param name="isCut">Whether it shows only what is in the box.</param>
    public (BImage Picture, RectangleF Area)? Of(string markup, SizeF size, bool isCut)
    {
        var key = (markup, size, isCut);
        if (!_shown.TryGetValue(key, out var drawing))
        {
            if (!_before.TryGetValue(key, out drawing) && adapter.ImageFromMarkup(markup, size, isCut, out var area) is { } picture)
                drawing = (picture, area);
            _shown[key] = drawing;
        }

        return drawing;
    }
}
