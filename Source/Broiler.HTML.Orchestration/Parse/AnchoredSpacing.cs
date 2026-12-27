using System.Collections.Generic;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The margins and paddings in percent of boxes with a <c>position-area</c>. Layout puts pixels in their place when it places these boxes by their
/// anchors, and takes them for what the page says when it does so again.
/// </summary>
internal sealed class AnchoredSpacing
{
    private readonly List<(CssBox Box, string[] Lengths)> _boxes = [];

    /// <summary>Notes what the page says, before it is laid out.</summary>
    public AnchoredSpacing(CssBox root) => Visit(root);

    /// <summary>Gives it back to the boxes.</summary>
    public void Restore()
    {
        foreach (var (box, lengths) in _boxes)
        {
            (box.MarginTop, box.MarginRight, box.MarginBottom, box.MarginLeft) = (lengths[0], lengths[1], lengths[2], lengths[3]);
            (box.PaddingTop, box.PaddingRight, box.PaddingBottom, box.PaddingLeft) = (lengths[4], lengths[5], lengths[6], lengths[7]);
        }
    }

    private void Visit(CssBox box)
    {
        if (box.PositionArea is not (null or "" or CssConstants.None))
        {
            string[] lengths = [box.MarginTop, box.MarginRight, box.MarginBottom, box.MarginLeft, box.PaddingTop, box.PaddingRight, box.PaddingBottom, box.PaddingLeft];
            if (lengths.Any(static length => length?.Contains('%') == true))
                _boxes.Add((box, lengths));
        }

        foreach (var child in box.Boxes)
            Visit(child);
    }
}
