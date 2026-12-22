using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The boxes of a page that are not painted with their parent but by themselves, in their turn within a stacking
/// context (CSS 2.1 Appendix E): positioned ones, and those that create a stacking context. It says what clips each.
/// </summary>
/// <remarks>
/// It is drawn up when a page has been laid out, from the boxes and their fragments side by side. The fragments alone do
/// not say whether a <c>z-index</c> is <c>auto</c>.
/// </remarks>
internal sealed class PaintPlan
{
    private readonly HashSet<Fragment> _fragments = [];
    private List<Layer> _topLayer = [];

    private PaintPlan(Fragment root) =>
        Root = new Layer(root, level: 0, clip: null, contentClip: null) { IsStackingContext = true };

    /// <summary>The page itself, which is a stacking context.</summary>
    public Layer Root { get; }

    /// <summary>The open dialogs and popovers, which are painted over everything else, from the bottom up.</summary>
    public IReadOnlyList<Layer> TopLayer => _topLayer;

    /// <summary>Whether <paramref name="fragment"/> is painted by itself, and so not with its parent.</summary>
    public bool IsLayer(Fragment fragment) => _fragments.Contains(fragment);

    /// <summary>
    /// Draws up the plan for <paramref name="tree"/>, which has just been built from <paramref name="root"/>, and finds
    /// out where the rows and columns of its tables lie (<see cref="TableTrack"/>).
    /// </summary>
    public static PaintPlan Of(CssBox root, Fragment tree)
    {
        var plan = new PaintPlan(tree);
        plan.AddInside(root, tree, plan.Root, Surroundings.Viewport);

        // In print, fixed boxes appear on every page. After the fragments of the root's boxes come those for the second
        // and all further pages, first of one such box, then of the next.
        var repeated = tree.Children.Skip(root.Boxes.Count(HasFragment)).ToList();
        if (repeated.Count > 0 && FixedBoxesIn(root).ToList() is { Count: > 0 } boxes)
        {
            for (int i = 0; i < repeated.Count; i++)
                plan.Add(boxes[(int)((long)i * boxes.Count / repeated.Count)], repeated[i], plan.Root, Surroundings.Viewport);
        }

        plan.Root.Complete();
        plan._topLayer = [.. plan._topLayer.OrderBy(static layer => layer.Fragment.TopLayerOrder)];
        return plan;

        static IEnumerable<CssBox> FixedBoxesIn(CssBox box) => box.Boxes.SelectMany(static child =>
            child.Position != "fixed" ? FixedBoxesIn(child) : child.Display != "none" && HasFragment(child) ? [child] : []);
    }

    /// <summary>The children of a box, each with its fragment.</summary>
    public static IEnumerable<(CssBox Box, Fragment Fragment)> ChildrenOf(CssBox box, Fragment fragment) =>
        box.Boxes.Where(HasFragment).Zip(fragment.Children);

    /// <summary>Whether <see cref="FragmentTreeBuilder"/> takes a box over.</summary>
    private static bool HasFragment(CssBox box) => !box.PositionHidden && !box.ClampedAway;

    private void AddInside(CssBox box, Fragment fragment, Layer context, in Surroundings around)
    {
        if (fragment.Style.Display is "table" or "inline-table")
            TableTrack.FindIn(box, fragment);

        // As ChildrenOf, but without allocating anything for each box on the page.
        int next = 0;
        foreach (var child in box.Boxes)
        {
            if (HasFragment(child) && next < fragment.Children.Count)
                Add(child, fragment.Children[next++], context, around);
        }
    }

    /// <summary>Adds a box and what is in it.</summary>
    /// <param name="context">The layer that creates the stacking context around it.</param>
    private void Add(CssBox box, Fragment fragment, Layer context, Surroundings around)
    {
        // Columns are painted by their table alone.
        if (fragment.Style.Display is "none" or "table-column" or "table-column-group")
            return;

        // What is in the top layer belongs to the viewport, wherever it stands.
        bool isInTopLayer = fragment.TopLayerOrder is not null;
        if (isInTopLayer)
            around = Surroundings.Viewport;

        // A box is clipped by those that contain it, and not by one between it and its containing block (CSS 2.1 §11.1.1).
        var clip = box.Position switch { "fixed" => around.Fixed, "absolute" => around.Absolute, _ => around.Flow };
        var contentClip = PaintWalker.ClipsOverflow(fragment) ? new Clip(fragment, clip) : clip;
        bool isPositioned = box.Position is "relative" or "absolute" or "fixed" or "sticky";
        bool holdsFixed = HoldsFixedBoxes(box), hasClipPath = IsSet(fragment.Style.ClipPath);
        int? level = LevelOf(box, isPositioned);
        bool stacks = isInTopLayer || level is not null || holdsFixed || hasClipPath || CreatesStackingContext(box);

        Layer? layer = null;
        if (stacks || isPositioned)
        {
            layer = new Layer(fragment, level ?? 0, clip, contentClip)
            {
                IsStackingContext = stacks,
                IsFixed = isInTopLayer || (box.Position == "fixed" && around.ScrollsWithPage),
                TextFilledBy = around.TextFilledBy,
            };
            _fragments.Add(fragment);
            if (isInTopLayer)
                _topLayer.Add(layer);
            else
                context.Add(layer);
        }

        // Nothing gets out of a clip-path, and so what clips the box itself holds for all that is in it.
        if (hasClipPath)
            around = around with { Absolute = clip, Fixed = clip };

        var inside = new Surroundings(
            Flow: contentClip,
            Absolute: isPositioned || holdsFixed || IsPartOfPositionedInline(box) ? contentClip : around.Absolute,
            Fixed: holdsFixed ? contentClip : around.Fixed,
            ScrollsWithPage: around.ScrollsWithPage && !holdsFixed && layer?.IsFixed != true,
            TextFilledBy: PaintWalker.IsClippedToText(fragment) ? [.. around.TextFilledBy, fragment] : around.TextFilledBy);

        AddInside(box, fragment, stacks ? layer! : context, inside);
        if (stacks)
            layer!.Complete();
    }

    /// <summary>The <c>z-index</c> of a box, if it has one and it applies: to positioned boxes and to flex and grid items.</summary>
    private static int? LevelOf(CssBox box, bool isPositioned)
    {
        if (!IsSet(box.ZIndex, initial: "auto")
            || (!isPositioned && box.ParentBox?.Display is not ("flex" or "inline-flex" or "grid" or "inline-grid")))
        {
            return null;
        }

        // Beyond the range of an integer lies its end, not nothing: 99999999999 is a popular z-index.
        return double.TryParse(box.ZIndex, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out double level)
            ? (int)Math.Clamp(level, int.MinValue, int.MaxValue)
            : null;
    }

    /// <summary>Whether a box creates a stacking context, apart from what its <c>z-index</c> does.</summary>
    private static bool CreatesStackingContext(CssBox box) =>
        box.Position is "fixed" or "sticky"
        || (IsSet(box.Opacity, initial: "1") && double.TryParse(box.Opacity, NumberStyles.Float, CultureInfo.InvariantCulture, out double opacity) && opacity < 1)
        || IsSet(box.Transform) || IsSet(box.Filter)
        || IsSet(box.MixBlendMode, initial: "normal") || IsSet(box.Isolation, initial: "auto")
        || (IsSet(box.WillChange, initial: "auto") && WillCreateStackingContext(box.WillChange));

    /// <summary>
    /// Whether <c>will-change</c> names a property that can create a stacking context, for then the name alone does so
    /// (CSS Will Change 1 §2).
    /// </summary>
    private static bool WillCreateStackingContext(string willChange) => willChange.Split(',').Any(static name =>
        name.Trim().ToLowerInvariant() is "opacity" or "transform" or "translate" or "rotate" or "scale" or "perspective"
            or "filter" or "backdrop-filter" or "clip-path" or "mask" or "mix-blend-mode" or "isolation" or "position"
            or "z-index" or "contain");

    /// <summary>Whether even <c>position: fixed</c> boxes inside a box are placed by it, and not by the viewport.</summary>
    private static bool HoldsFixedBoxes(CssBox box) => box.Display != "inline"
        && (((IsSet(box.Transform) || IsSet(box.Contain) || IsSet(box.WillChange, initial: "auto"))
                && CssContainingBlock.CreatedByTransformContainOrWillChange(box.Transform, box.Contain, box.WillChange))
            || IsSet(box.Filter)
            || box.IsNestedViewportRoot);

    /// <summary>
    /// Whether a box was taken out of a positioned inline box, because a block inside splits that in two. It still
    /// contains what is positioned in it.
    /// </summary>
    private static bool IsPartOfPositionedInline(CssBox box) =>
        box.SplitPositionedAncestor?.Position is "relative" or "absolute" or "fixed" or "sticky";

    private static bool IsSet(string? value, string initial = "none") =>
        !string.IsNullOrEmpty(value) && !value.Equals(initial, StringComparison.OrdinalIgnoreCase);

    /// <summary>What holds inside a box.</summary>
    /// <param name="Flow">What clips the boxes in the flow and those moved within it.</param>
    /// <param name="Absolute">What clips <c>position: absolute</c> boxes.</param>
    /// <param name="Fixed">What clips <c>position: fixed</c> boxes.</param>
    /// <param name="ScrollsWithPage">Whether a fixed box in it has to be kept in its place when the page is scrolled.</param>
    /// <param name="TextFilledBy">The boxes whose background shows through the text, from the outside in.</param>
    private readonly record struct Surroundings(Clip? Flow, Clip? Absolute, Clip? Fixed, bool ScrollsWithPage, Fragment[] TextFilledBy)
    {
        public static readonly Surroundings Viewport = new(null, null, null, ScrollsWithPage: true, []);
    }

    /// <summary>A box that clips what overflows it, and the next one around that clips the same content.</summary>
    internal sealed class Clip(Fragment box, Clip? outer)
    {
        private readonly int _depth = (outer?._depth ?? 0) + 1;

        public Fragment Box { get; } = box;

        public Clip? Outer { get; } = outer;

        /// <summary>The innermost clip that two contents share.</summary>
        public static Clip? Common(Clip? one, Clip? other)
        {
            while (one != other)
            {
                if ((one?._depth ?? 0) >= (other?._depth ?? 0))
                    one = one!.Outer;
                else
                    other = other!.Outer;
            }

            return one;
        }
    }

    /// <summary>One of the boxes that are painted by themselves.</summary>
    /// <param name="level">Its <c>z-index</c>, which is 0 for <c>auto</c>.</param>
    /// <param name="clip">What clips the box itself.</param>
    /// <param name="contentClip">What clips the content in its flow: the box as well, if it clips what overflows it.</param>
    internal sealed class Layer(Fragment fragment, int level, Clip? clip, Clip? contentClip)
    {
        private List<Layer>? _layers;

        public Fragment Fragment { get; } = fragment;

        public int Level { get; } = level;

        public Clip? Clip { get; } = clip;

        public Clip? ContentClip { get; } = contentClip;

        /// <summary>
        /// What clips everything in it. That is less than <see cref="Clip"/> where a box in it is contained by one further
        /// out than what clips it.
        /// </summary>
        public Clip? CommonClip { get; private set; } = clip;

        /// <summary>Whether the positioned boxes in it are painted with it, and not in the stacking context around it.</summary>
        public bool IsStackingContext { get; init; }

        /// <summary>Whether it stays where it is in the viewport while the page is scrolled, by itself and not with a box around it.</summary>
        public bool IsFixed { get; init; }

        /// <summary>The boxes around it whose background shows through its text, from the outside in.</summary>
        public Fragment[] TextFilledBy { get; init; } = [];

        /// <summary>The layers in the stacking context, from the bottom up. There are none if it does not create one.</summary>
        public IReadOnlyList<Layer> Layers => _layers ?? [];

        public void Add(Layer layer) => (_layers ??= []).Add(layer);

        /// <summary>To be called when all layers have been added.</summary>
        public void Complete()
        {
            if (_layers is null)
                return;

            // Among those on the same level, the order in the document counts, which this keeps.
            _layers = [.. _layers.OrderBy(static layer => layer.Level)];
            foreach (var layer in _layers)
                CommonClip = Clip.Common(CommonClip, layer.CommonClip);
        }
    }
}
