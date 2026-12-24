using System;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Stands at the end of a box, and lays out again what is positioned in there. Layout comes to it when it is through with the lines and blocks of the
/// box, and in an inline block once more when that is on its line.
/// </summary>
internal sealed class PlacedAgain : CssBox
{
    private readonly List<CssBox> _placed;

    private PlacedAgain(CssBox parent, Uri baseUrl, List<CssBox> placed) : base(parent, null, baseUrl)
    {
        InheritStyle();
        (Display, Position) = (CssConstants.Block, CssConstants.Absolute);
        _placed = placed;
    }

    /// <summary>
    /// Adds one to an inline block with blocks in it. Layout does not know how high that is before all of it is laid out, and moves it to the
    /// baseline of the line then, together with what is placed somewhere else. It only comes back to its children, and not to what is in the blocks.
    /// </summary>
    public static void AddTo(CssBox inlineBlock, Uri baseUrl)
    {
        var placed = new List<CssBox>();
        foreach (var block in inlineBlock.Boxes)
            Find(block, placed);
        if (placed.Count > 0)
            _ = new PlacedAgain(inlineBlock, baseUrl, placed);
    }

    /// <summary>Finds what is in a box, but not placed by that. Another of these is not laid out by one, but once for itself. They may lie in each other.</summary>
    private static void Find(CssBox box, List<CssBox> placed)
    {
        if (LayoutTreeBuilder.IsNeverShown(box) || box.Position is CssConstants.Relative or CssConstants.Absolute or CssConstants.Fixed)
            return;

        foreach (var child in box.Boxes)
        {
            if (child.Position != CssConstants.Absolute)
                Find(child, placed);
            else if (child is not PlacedAgain)
                placed.Add(child);
        }
    }

    protected override void PerformLayoutImp(ILayoutEnvironment g)
    {
        // The first time, an inline block is not on its line yet, and has no height.
        if (ParentBox is { Size.Height: 0 })
            return;

        foreach (var box in _placed)
        {
            // Where the page does not say where a box is, it is in the text, and stays there, as that may have been moved.
            var place = box.Location;
            box.PerformLayout(g);
            if (box is { Left: CssConstants.Auto, Right: CssConstants.Auto })
                box.OffsetLeft(place.X - box.Location.X);
            if (box is { Top: CssConstants.Auto, Bottom: CssConstants.Auto })
                box.OffsetTop(place.Y - box.Location.Y);
            if (PlacedPictures.IsPicture(box))
                PlacedPictures.LayOutAgain(box, g);
        }
    }
}
