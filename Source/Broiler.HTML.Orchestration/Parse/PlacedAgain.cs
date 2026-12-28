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
internal sealed class PlacedAgain : CssBox, IPlacesBoxes
{
    private readonly List<CssBox> _placed;
    private readonly InlineFrame? _frame;

    /// <param name="frame">The inline element that the boxes are placed in, if it is one.</param>
    public PlacedAgain(CssBox parent, Uri baseUrl, List<CssBox> placed, InlineFrame? frame = null) : base(parent, null, baseUrl)
    {
        InheritStyle();
        (Display, Position) = (CssConstants.Block, CssConstants.Absolute);
        (_placed, _frame) = (placed, frame);
    }

    public void Replace(IReadOnlyDictionary<CssBox, CssBox> replaced)
    {
        for (int i = 0; i < _placed.Count; i++)
            _placed[i] = replaced.GetValueOrDefault(_placed[i], _placed[i]);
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
        if (_frame is null)
            LayOutPlaced(g);
    }

    /// <summary>Lays out again what is placed in inline elements, now that all of these are where they stay.</summary>
    /// <returns>Whether there is anything of the kind. If so, boxes with an anchor have to be placed again.</returns>
    internal static bool LayOutInlineFrames(CssBox root, ILayoutEnvironment g)
    {
        bool hasAny = false;
        if (root is PlacedAgain { _frame: not null } marker)
        {
            marker.LayOutPlaced(g);
            hasAny = true;
        }

        for (int i = 0; i < root.Boxes.Count; i++)
            hasAny |= LayOutInlineFrames(root.Boxes[i], g);
        return hasAny;
    }

    private void LayOutPlaced(ILayoutEnvironment g)
    {
        // The first time, an inline block is not on its line yet, and has no height.
        if (_frame is null && ParentBox is { Size.Height: 0 })
            return;

        var frame = _frame?.Place();
        foreach (var box in _placed)
        {
            // Where the page does not say where a box is, it is in the text, and stays there, as that may have been moved.
            var place = box.Location;
            if (frame is { } area && box.ParentBox is { } parent && parent.Boxes.IndexOf(box) is >= 0 and var index)
            {
                var containingBox = new CssBox(parent, null, BaseUrl)
                {
                    Display = CssConstants.Block,
                    Position = CssConstants.Relative,
                    Location = area.Location,
                    Size = area.Size,
                };
                parent.Boxes.Remove(containingBox);
                var previousLines = box.AbsposGridLines;
                box.ParentBox = containingBox;
                box.AbsposGridLines = new GridAreaLines(0, 0, area.Width, area.Height);
                try
                {
                    LayOut(box);
                }
                finally
                {
                    box.AbsposGridLines = previousLines;
                    box.ParentBox = parent;
                    parent.Boxes.Remove(box);
                    parent.Boxes.Insert(index, box);
                }
            }
            else
            {
                LayOut(box);
            }

            if (box is { Left: CssConstants.Auto, Right: CssConstants.Auto })
                box.OffsetLeft(place.X - box.Location.X);
            if (box is { Top: CssConstants.Auto, Bottom: CssConstants.Auto })
                box.OffsetTop(place.Y - box.Location.Y);
        }

        void LayOut(CssBox box)
        {
            box.PerformLayout(g);
            if (PlacedPictures.IsPicture(box))
                PlacedPictures.LayOutAgain(box, g);
        }
    }
}
