using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.Graphics.Adapters;
using Broiler.HTML.Core;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom;

/// <summary>
/// The layout environment of a box that is absolutely positioned, or in one that is. It is that of the page, except that the box does
/// not make the page any larger by a place or a size that nobody knows yet.
/// </summary>
/// <remarks>
/// <para>
/// If the width of a page is not known, the page is laid out 99,999 pixels wide first, to see how wide its content is, and then as
/// wide as that. What goes by the width of the page has none in the first layout. A picture that fills such a box, as behind the text
/// of a hero, made an image that follows its content as wide as an image can get, and so did a box at the right.
/// </para>
/// <para>
/// A box that is as tall as its content has no height before that has been laid out. What is placed in it and goes by its height is
/// laid out again when it has one, and what is placed at its bottom is moved there. The page stayed as tall as with the first height of
/// a picture, or the first place of a box, for layout only ever makes a page larger. So the height counts when a placed box is done
/// with all that is in it.
/// </para>
/// <para>
/// The place to settle this is where layout reports how far a box reaches. Only then can it be asked what the percentages are a part
/// of, for a block that wide shrinks to its content as soon as that has been laid out.
/// </para>
/// </remarks>
internal sealed class PlacedLayoutEnvironment(IHtmlContainerInt container, HtmlLayoutEnvironment page, CssBox box, PlacedLayoutEnvironment? around)
    : HtmlLayoutEnvironment(container)
{
    /// <summary>A box at least this wide has no width of its own. Layout draws the line there as well.</summary>
    public const double NoWidth = 90999;

    /// <summary>
    /// An image that follows its content does not get any wider than this. What reaches further in a page of unknown width does so by a
    /// part of that width, such as half of it, or because it is at its right.
    /// </summary>
    public const double Far = 4096;

    /// <summary>The pictures in the flow of the box, or the box itself if it is one.</summary>
    private readonly List<PlacedPicture> _pictures = [];

    /// <summary>Whether the box is placed in one that had no width of its own when this one was laid out for the first time.</summary>
    private bool _wasInUnknownWidth;

    /// <summary>How far the page would reach with all that layout has reported of the box and of what is in it, if it is the outermost.</summary>
    private SizeF _reported;

    /// <summary>Gives each box that is absolutely positioned an environment of its own, and each box in it.</summary>
    /// <param name="root">The root of the tree, which has the environment of the page.</param>
    public static void GiveTo(CssBox root, IHtmlContainerInt container)
    {
        var page = (HtmlLayoutEnvironment)root.LayoutEnvironment;
        Visit(root, null);

        void Visit(CssBox box, PlacedLayoutEnvironment? around)
        {
            if (around is not null || box.Position == CssConstants.Absolute)
            {
                var environment = new PlacedLayoutEnvironment(container, page, box, around);
                box.LayoutEnvironment = environment;
                if (box is CssBoxImage || box.IntrinsicReplacedSize is not null)
                    AddToFlow(new PlacedPicture(box));

                if (environment.IsPlaced)
                    around = environment;
            }

            foreach (var child in box.Boxes)
                Visit(child, around);
        }

        static void AddToFlow(PlacedPicture picture)
        {
            for (var box = picture.Box; box?.LayoutEnvironment is PlacedLayoutEnvironment environment; box = box.ParentBox)
            {
                environment._pictures.Add(picture);
                if (box.Position is CssConstants.Absolute or CssConstants.Fixed)
                    return;
            }
        }
    }

    internal override BGraphics Graphics => page.Graphics;

    /// <summary>
    /// The window. A box is placed in it if no box around it is positioned. If nobody knows how wide the window is, it is as wide as
    /// the page then, or the box would not show.
    /// </summary>
    public override SizeF ViewportSize
    {
        get
        {
            var window = base.ViewportSize;
            return window.Width < NoWidth ? window : window with { Width = Root.Size.Width };
        }
    }

    /// <summary>How far the page reaches so far. Layout sets it when it is through with the box.</summary>
    public override SizeF ActualSize
    {
        // Layout sets the greater of this and of the end of the box. A grid sets just this again, to take back what an item has added while
        // it was measured. No box ends there, so the two can be told apart.
        get => base.ActualSize with { Height = float.NegativeInfinity };
        set
        {
            var before = base.ActualSize;
            if (float.IsNegativeInfinity(value.Height))
            {
                base.ActualSize = before with { Width = value.Width };
                return;
            }

            // One that does not show is where it was in the first layout, or further off.
            if (box.Display == CssConstants.None)
                return;

            var reach = IsFirstLayout ? value with { Width = ReachInUnknownWidth(value.Width) } : ReachInKnownWidth(value);
            base.ActualSize = new SizeF(Math.Max(before.Width, reach.Width), Math.Max(before.Height, reach.Height));
        }
    }

    private bool IsPlaced => box.Position == CssConstants.Absolute;

    /// <summary>The environment of the placed box that this one is, or is in.</summary>
    private PlacedLayoutEnvironment Placed => IsPlaced ? this : around!;

    /// <summary>The environment of the placed box that is in no other, and that this one is or is in.</summary>
    private PlacedLayoutEnvironment Outermost => around is null ? this : around.Outermost;

    /// <summary>Whether the box is placed, and as wide as all of its text on one line if there is room for that.</summary>
    private bool IsAsWideAsContent => IsPlaced && !GoesByUnknownWidth
        && (box.Width is "max-content" or "fit-content"
            || !PlacedPicture.IsSet(box.Width) && !(PlacedPicture.IsSet(box.Left) && PlacedPicture.IsSet(box.Right)));

    /// <summary>Whether the page is laid out to see how wide it is.</summary>
    private bool IsFirstLayout => Root.Size.Width >= NoWidth;

    private CssBox Root
    {
        get
        {
            var root = box;
            while (root.ParentBox is { } parent)
                root = parent;

            return root;
        }
    }

    /// <summary>
    /// How far to the right the box counts in the first layout. What goes by the width of the page comes to nothing, and its place is
    /// at the left then.
    /// </summary>
    private float ReachInUnknownWidth(float reported)
    {
        if (Placed.IsInShrunkBox())
            return 0;

        double astray = Astray();
        var withoutWidth = _pictures.FindAll(static picture => picture.GoesByUnknownWidth || picture.HasWidthByUnknownHeight);
        bool isKnown = astray == 0 && withoutWidth.Count == 0 && !GoesByUnknownWidth && box.ActualRight - RootLocation.X < Far;
        float reach = isKnown ? reported : OwnReach(withoutWidth, astray);

        // The box around takes this over when it shrinks to its content. It does not get any wider by a box that is placed in it.
        if (IsPlaced)
            box.ActualRight = box.ContainingBlock.Location.X - box.ActualMarginRight;
        else if (!isKnown)
            box.ActualRight = RootLocation.X + reach;

        return reach;
    }

    /// <summary>
    /// Whether the box is laid out again in one that has shrunk to its content, for the height of that. What sticks out of it there
    /// would do so again in the second layout, and further.
    /// </summary>
    private bool IsInShrunkBox()
    {
        bool isInUnknownWidth = box.PercentageSizeBasisWidth() >= Far;
        _wasInUnknownWidth |= isInUnknownWidth;
        return _wasInUnknownWidth && !isInUnknownWidth || around is not null && around.IsInShrunkBox();
    }

    /// <summary>Whether its style makes the box as wide as a part of the unknown width.</summary>
    private bool GoesByUnknownWidth => box.PercentageSizeBasisWidth() >= Far && PlacedPicture.GetsWider(box, box.Width);

    /// <summary>How far to the right the box is only by a part of the unknown width.</summary>
    private double Astray()
    {
        double astray = 0;
        var inner = box;
        while (inner.ParentBox is not null)
        {
            var outer = inner.ContainingBlock;
            double offset = inner.Location.X - outer.Location.X;
            bool isInset = inner.Position == CssConstants.Absolute
                ? IsPartOfUnknownWidth(inner, inner.Left)
                : IsPartOfUnknownWidth(outer, outer.PaddingLeft);

            if (offset >= Far || isInset || IsPartOfUnknownWidth(inner, inner.MarginLeft))
                astray += offset;

            inner = outer;
        }

        return astray;
    }

    /// <summary>Whether a length of a box is a percentage of an unknown width.</summary>
    private static bool IsPartOfUnknownWidth(CssBox box, string? length) =>
        length is not null && length.Contains('%') && box.PercentageSizeBasisWidth() >= Far;

    /// <summary>
    /// How far the box counts in a page of known width. What is in the outermost placed box can be laid out again, or moved, after layout
    /// has reported it. Its height counts with that box, when all of it is where it stays.
    /// </summary>
    private SizeF ReachInKnownWidth(SizeF reported)
    {
        var outermost = Outermost;
        outermost._reported = new SizeF(
            Math.Max(outermost._reported.Width, reported.Width), Math.Max(outermost._reported.Height, reported.Height));

        var reach = reported with { Height = 0 };
        if (_pictures.FindAll(static picture => picture.HasWidthByUnknownHeight) is { Count: > 0 } withoutWidth)
            reach.Width = OwnReach(withoutWidth, astray: 0);

        if (outermost == this)
        {
            var end = FindEnd();
            reach.Width = Math.Max(reach.Width, end.X - RootLocation.X);
            reach.Height = end.Y - RootLocation.Y;
            if (!_pictures.Exists(static picture => picture.GoesByUnknownHeight))
                _reported = SizeF.Empty;
        }

        return reach;
    }

    /// <summary>Finds how far down the box shows with what is in it, and how far to the right the pictures do.</summary>
    private PointF FindEnd()
    {
        float right = 0, bottom = 0;
        Visit(box);
        return new PointF(right, bottom);

        void Visit(CssBox inner)
        {
            if (inner.Display == CssConstants.None || inner.Position == CssConstants.Fixed)
                return;

            var end = EndOf(inner);
            if ((end.X > right || end.Y > bottom) && !SticksOutOfHidden(inner))
                (right, bottom) = (Math.Max(right, end.X), Math.Max(bottom, end.Y));

            foreach (var child in inner.Boxes)
                Visit(child);
        }

        // A box that is placed is not hidden by those between it and the one that it is placed in.
        static bool SticksOutOfHidden(CssBox inner)
        {
            bool isPlaced = inner.Position == CssConstants.Absolute;
            for (var outer = inner.ContainingBlock; outer.ParentBox is not null; outer = outer.ContainingBlock)
            {
                if (isPlaced && outer.Position is not (CssConstants.Relative or CssConstants.Absolute or CssConstants.Fixed))
                    continue;

                if (outer.Overflow is not (null or "" or CssConstants.Visible))
                    return true;

                isPlaced = outer.Position == CssConstants.Absolute;
            }

            return false;
        }
    }

    /// <summary>
    /// The lower end of a box in this one, and the right one if it is a picture. Layout leaves out what sticks out of a line, so a part of
    /// the picture would be cut off. What goes by a height that nobody knows does not count yet.
    /// </summary>
    private PointF EndOf(CssBox inner)
    {
        var environment = (PlacedLayoutEnvironment)inner.LayoutEnvironment;
        if (environment._pictures.Exists(static picture => picture.GoesByUnknownHeight))
            return PointF.Empty;

        bool isPlaced = inner.Position == CssConstants.Absolute;
        var picture = isPlaced ? null : environment._pictures.Find(picture => picture.Box == inner);

        // An inline box is where its lines have it.
        if (picture is null && !isPlaced && inner.Display == CssConstants.Inline)
            return PointF.Empty;

        var end = picture?.End ?? new PointF(0, (float)inner.ActualBottom);
        return picture is { MayBeTooTall: false }
            ? end
            : new PointF(Math.Min(end.X, RootLocation.X + _reported.Width), Math.Min(end.Y, RootLocation.Y + _reported.Height));
    }

    /// <summary>
    /// How far the box reaches with what is its own: the width that its style gives it, and the longest word in it, or all of its text
    /// if it is as wide as that. Layout takes both widths from a box that is far to the right.
    /// </summary>
    /// <param name="withoutWidth">The pictures that have no width yet.</param>
    /// <param name="astray">How far to the right the box is, but does not belong.</param>
    private float OwnReach(List<PlacedPicture> withoutWidth, double astray)
    {
        var picturesByBox = withoutWidth.ToDictionary(static picture => picture.Box);
        double own = PlacedPicture.OwnWidthOf(box, _pictures.Find(picture => picture.Box == box)?.StyleWidth ?? box.Width);
        if (withoutWidth.Count == 0 && IsAsWideAsContent)
        {
            box.GetMinMaxWidth(out _, out double text);
            own = PlacedPicture.HoldToLimits(box, text, 0);
        }

        own -= (IsPartOfUnknownWidth(box, box.PaddingLeft) ? box.ActualPaddingLeft : 0)
            + (IsPartOfUnknownWidth(box, box.PaddingRight) ? box.ActualPaddingRight : 0);
        own = Math.Max(own, LongestWord(box));
        return own > 0 ? (float)(box.Location.X - RootLocation.X - astray + own) : 0;

        double LongestWord(CssBox inner)
        {
            if (inner.Display == CssConstants.None)
                return 0;

            if (picturesByBox.TryGetValue(inner, out var picture))
                return PlacedPicture.OwnWidthOf(inner, picture.StyleWidth);

            double longest = 0;
            foreach (var word in inner.Words)
                longest = Math.Max(longest, word.Width);

            foreach (var child in inner.Boxes)
            {
                if (child.Position is not (CssConstants.Absolute or CssConstants.Fixed))
                    longest = Math.Max(longest, LongestWord(child));
            }

            return longest;
        }
    }
}
