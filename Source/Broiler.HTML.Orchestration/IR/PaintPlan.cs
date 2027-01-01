using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The boxes of a page that are not painted with their parent but by themselves, in their turn within a stacking
/// context (CSS 2.1 Appendix E): positioned ones, and those that create a stacking context. It says what clips each,
/// and which words are its own.
/// </summary>
/// <remarks>
/// It is drawn up when a page has been laid out, from the boxes and their fragments side by side. The fragments alone do
/// not say whether a <c>z-index</c> is <c>auto</c>, or to which box on a line a word belongs.
/// </remarks>
internal sealed partial class PaintPlan
{
    private readonly HashSet<Fragment> _fragments = [];
    private readonly Dictionary<CssBox, Layer> _layers = [];
    private readonly Dictionary<Fragment, IReadOnlyList<LineFragment>> _lines = [];
    private readonly Dictionary<Fragment, Toggle> _toggles = [];
    private readonly Dictionary<Fragment, Slider> _sliders = [];
    private List<Layer> _topLayer = [];

    private PaintPlan(CssBox box, Fragment root, float? windowEnd)
    {
        Root = new Layer(box, root, level: 0, clip: null, contentClip: null) { IsStackingContext = true };
        _windowEnd = windowEnd;
    }

    /// <summary>The page itself, which is a stacking context.</summary>
    public Layer Root { get; }

    /// <summary>The open dialogs and popovers, which are painted over everything else, from the bottom up.</summary>
    public IReadOnlyList<Layer> TopLayer => _topLayer;

    /// <summary>Whether anything floats on the page.</summary>
    public bool HasFloats { get; private set; }

    /// <summary>Whether <paramref name="fragment"/> is painted by itself, and so not with its parent.</summary>
    public bool IsLayer(Fragment fragment) => _fragments.Contains(fragment);

    /// <summary>
    /// The lines of a box, with the words that it paints. A block paints those of all inline boxes on its lines, but not
    /// of those that are painted by themselves.
    /// </summary>
    public IReadOnlyList<LineFragment> LinesOf(Fragment fragment) =>
        _lines.TryGetValue(fragment, out var lines) ? lines : fragment.Lines ?? [];

    /// <summary>The checkbox or radio button that the browser draws in a box, if any.</summary>
    public Toggle? ToggleIn(Fragment fragment) => _toggles.GetValueOrDefault(fragment);

    /// <summary>The slider that the browser draws in a box, if any.</summary>
    public Slider? SliderIn(Fragment fragment) => _sliders.GetValueOrDefault(fragment);

    /// <summary>
    /// Draws up the plan for <paramref name="tree"/>, which has just been built from <paramref name="root"/>, and finds
    /// out where the rows and columns of its tables lie (<see cref="TableTrack"/>).
    /// </summary>
    /// <param name="windowEnd">Where the window ends when nothing is scrolled, if it has a height.</param>
    /// <param name="hasWidth">Whether the page has a width, or was laid out to find one.</param>
    public static PaintPlan Of(CssBox root, Fragment tree, float? windowEnd = null, bool hasWidth = true)
    {
        var plan = new PaintPlan(root, tree, windowEnd);
        var viewport = Surroundings.Viewport with { HasWidth = hasWidth };
        plan.AddInside(root, tree, plan.Root, viewport);

        // In print, fixed boxes appear on every page. After the fragments of the root's boxes come those for the second
        // and all further pages, first of one such box, then of the next.
        var repeated = tree.Children.Skip(root.Boxes.Count(HasFragment)).ToList();
        if (repeated.Count > 0 && FixedBoxesIn(root).ToList() is { Count: > 0 } boxes)
        {
            for (int i = 0; i < repeated.Count; i++)
                plan.Add(boxes[(int)((long)i * boxes.Count / repeated.Count)], repeated[i], plan.Root, viewport);
        }

        plan.FindAnchors();
        plan.Root.Complete();
        plan._topLayer = [.. plan._topLayer.OrderBy(static layer => layer.Fragment.TopLayerOrder)];
        return plan;

        static IEnumerable<CssBox> FixedBoxesIn(CssBox box) => box.Boxes.SelectMany(static child =>
            child.Position != "fixed" ? FixedBoxesIn(child) : child.Display != "none" && HasFragment(child) ? [child] : []);
    }

    /// <summary>
    /// Lets go of the boxes, once they have been disposed of. The page can still be painted, but it has no links any more.
    /// </summary>
    public void ReleaseBoxes()
    {
        _layers.Clear();
        _clips.Clear();
        foreach (var layer in _topLayer.Prepend(Root))
            layer.ReleaseBoxes();
    }

    /// <summary>The children of a box, each with its fragment.</summary>
    public static IEnumerable<(CssBox Box, Fragment Fragment)> ChildrenOf(CssBox box, Fragment fragment) =>
        box.Boxes.Where(HasFragment).Zip(fragment.Children);

    /// <summary>Whether <see cref="FragmentTreeBuilder"/> takes a box over.</summary>
    private static bool HasFragment(CssBox box) => !box.PositionHidden && !box.ClampedAway;

    /// <param name="outside">What holds for what is in the box, but is not clipped by it. There is nothing if it clips nothing.</param>
    private void AddInside(CssBox box, Fragment fragment, Layer context, in Surroundings around, in Surroundings? outside = null)
    {
        if (fragment.Style.Display is "table" or "inline-table")
        {
            TableTrack.FindIn(box, fragment);
            TableCaptions.FindFrame(box, fragment);
        }

        // As ChildrenOf, but without allocating anything for each box on the page.
        int next = 0;
        foreach (var child in box.Boxes)
        {
            if (!HasFragment(child) || next >= fragment.Children.Count)
                continue;

            // A table does not clip its captions, which are outside of its border.
            if (outside is { } there && child.Display == CssConstants.TableCaption)
                Add(child, fragment.Children[next++], context, there, isPaintedByItself: true);
            else
                Add(child, fragment.Children[next++], context, around);
        }
    }

    /// <summary>Adds a box and what is in it.</summary>
    /// <param name="context">The layer that creates the stacking context around it.</param>
    private void Add(CssBox box, Fragment fragment, Layer context, Surroundings around, bool isPaintedByItself = false)
    {
        // Columns are painted by their table alone.
        if (fragment.Style.Display is "none" or "table-column" or "table-column-group")
            return;

        if (box is ToggleBox { Toggle: { } toggle })
            _toggles[fragment] = toggle;
        else if (box is SliderBox { Slider: { } slider })
            _sliders[fragment] = slider;

        // What is in the top layer belongs to the viewport, wherever it stands.
        bool isInTopLayer = fragment.TopLayerOrder is not null;
        if (isInTopLayer)
            around = Surroundings.Viewport with { HasWidth = around.HasWidth };

        // A box is clipped and moved by those that contain it, and not by one between it and its containing block (CSS 2.1
        // §11.1.1). So one in the top layer goes with the page unless it is fixed in the window.
        var (clip, placedBy) = box.Position switch { "fixed" => around.Fixed, "absolute" => around.Absolute, _ => around.Flow };
        var mover = MoverOf(box, fragment, placedBy);
        _movesBoxes |= mover is not null;
        var contentClip = clip;
        bool hasWidth = around.HasWidth || HasOwnWidth(box);
        if (ClipShapeOf(box, fragment, hasWidth) is { } shape)
        {
            _clipShapes[fragment] = shape;
            contentClip = _clips[box] = new Clip(fragment, shape, clip, mover);
        }

        if (PaintWalker.HasRadius(fragment.Style))
            _roundBoxes[box] = fragment;
        AddOutline(box, fragment);
        HasFloats |= fragment.Style.Float is "left" or "right";

        bool isPositioned = box.Position is "relative" or "absolute" or "fixed" or "sticky";
        bool holdsFixed = HoldsFixedBoxes(box), hasClipPath = IsSet(fragment.Style.ClipPath);
        bool isPlacedByPage = isPositioned && !ControlPart.IsPlacedForDrawing(box);
        bool isInvisible = around.IsInvisible || IsFadedAway(box);
        int? level = LevelOf(box, isPlacedByPage);
        bool stacks = isInTopLayer || level is not null || holdsFixed || hasClipPath || CreatesStackingContext(box);

        Layer? layer = null;
        if (stacks || isPlacedByPage || isPaintedByItself)
        {
            layer = new Layer(box, fragment, level ?? 0, clip, contentClip)
            {
                IsStackingContext = stacks,
                Mover = mover,
                TextFilledBy = around.TextFilledBy,
                IsInvisible = isInvisible,
            };
            _fragments.Add(fragment);
            _layers[box] = layer;
            if (isInTopLayer)
                _topLayer.Add(layer);
            else
                context.Add(layer);
        }

        // Nothing gets out of a clip-path, and so what clips the box itself holds for all that is in it.
        if (hasClipPath)
            around = around with { Absolute = around.Absolute with { Clip = clip }, Fixed = around.Fixed with { Clip = clip } };

        var content = new Holder(contentClip, mover);
        var inside = new Surroundings(
            Flow: content,
            Absolute: isPositioned || holdsFixed || IsPartOfPositionedInline(box) ? content : around.Absolute,
            Fixed: holdsFixed ? content : around.Fixed,
            HasWidth: hasWidth,
            TextFilledBy: PaintWalker.IsClippedToText(fragment) ? [.. around.TextFilledBy, fragment] : around.TextFilledBy,
            IsInvisible: isInvisible);

        int layersBefore = _fragments.Count;
        AddInside(box, fragment, stacks ? layer! : context, inside, contentClip == clip ? null : inside with { Flow = content with { Clip = clip } });
        if (_fragments.Count > layersBefore && box.LineBoxes.Count > 0)
            ShareOutWords(box, fragment);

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

    /// <summary>
    /// Gives the words on a block's lines that stand in an inline box with a layer of its own to that layer. Painted by
    /// the block, they would lie under the background of their own box.
    /// </summary>
    private void ShareOutWords(CssBox block, Fragment fragment)
    {
        if (fragment.Lines is not { } lines || !block.LineBoxes.Exists(line => line.Words.Exists(word => PainterOf(word, block) is not null)))
            return;

        var shares = new Dictionary<Fragment, List<LineFragment>> { [fragment] = [] };
        int next = 0;
        foreach (var line in block.LineBoxes)
        {
            // Lines without anything have no fragment (FragmentTreeBuilder).
            if (next == lines.Count || (line.Rectangles.Count == 0 && line.Words.Count == 0))
                continue;

            // The words of its fragment are in the same order, but for pictures out of the flow, which come last.
            var whole = lines[next++];
            var words = line.Words.OrderBy(word => IsOutOfFlow(word.OwnerBox, block));
            foreach (var share in whole.Inlines.Zip(words).ToLookup(pair => PainterOf(pair.Second, block) ?? fragment, static pair => pair.First))
            {
                if (!shares.TryGetValue(share.Key, out var own))
                    shares.Add(share.Key, own = []);

                own.Add(new LineFragment
                {
                    X = whole.X, Y = whole.Y, Width = whole.Width, Height = whole.Height, Baseline = whole.Baseline, Inlines = [.. share],
                });
            }
        }

        // The marker of a list item comes after its lines.
        shares[fragment].AddRange(lines.Skip(next));
        foreach (var (painter, share) in shares)
            _lines[painter] = share;
    }

    /// <summary>The innermost box around a word that is painted by itself, if there is one in the <paramref name="block"/>.</summary>
    private Fragment? PainterOf(CssRect word, CssBox block)
    {
        for (var box = word.OwnerBox; box is not null && box != block; box = box.ParentBox)
        {
            // Where a word has no colour of its own, all there is to see is the background of a box further out.
            if (_layers.TryGetValue(box, out var layer))
                return layer.TextFilledBy.Length > 0 && word.OwnerBox.ActualColor.A == 0 ? null : layer.Fragment;
        }

        return null;
    }

    private static bool IsOutOfFlow(CssBox? box, CssBox block)
    {
        for (; box is not null && box != block; box = box.ParentBox)
        {
            if (box.Position is "absolute" or "fixed")
                return true;
        }

        return false;
    }

    /// <summary>What holds inside a box.</summary>
    /// <param name="Flow">What holds the boxes in the flow and those moved within it.</param>
    /// <param name="Absolute">What holds <c>position: absolute</c> boxes.</param>
    /// <param name="Fixed">What holds <c>position: fixed</c> boxes.</param>
    /// <param name="HasWidth">Whether there is a width for boxes that have none of their own.</param>
    /// <param name="TextFilledBy">The boxes whose background shows through the text, from the outside in.</param>
    /// <param name="IsInvisible">Whether it is all faded away, by an <c>opacity</c> of 0.</param>
    private readonly record struct Surroundings(Holder Flow, Holder Absolute, Holder Fixed, bool HasWidth, Fragment[] TextFilledBy, bool IsInvisible = false)
    {
        public static readonly Surroundings Viewport = new(default, default, new Holder(null, Mover.Window), HasWidth: true, []);
    }

    /// <summary>What boxes are laid out in.</summary>
    /// <param name="Clip">What clips them.</param>
    /// <param name="Mover">What moves them when the page is scrolled, if they do not go with that.</param>
    private readonly record struct Holder(Clip? Clip, Mover? Mover);

    /// <summary>One of the boxes that are painted by themselves.</summary>
    /// <param name="level">Its <c>z-index</c>, which is 0 for <c>auto</c>.</param>
    /// <param name="clip">What clips the box itself.</param>
    /// <param name="contentClip">What clips the content in its flow: the box as well, if it clips what overflows it.</param>
    internal sealed partial class Layer(CssBox box, Fragment fragment, int level, Clip? clip, Clip? contentClip)
    {
        private List<Layer>? _layers;

        public CssBox? Box { get; private set; } = box;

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

        /// <summary>What moves it when the page is scrolled, or null if it goes with that.</summary>
        public Mover? Mover { get; init; }

        /// <summary>Whether it is fixed in the window, or in a box that is. So it takes no room on the page.</summary>
        public bool IsFixed => Mover?.IsInWindow == true;

        /// <summary>The boxes around it whose background shows through its text, from the outside in.</summary>
        public Fragment[] TextFilledBy { get; init; } = [];

        /// <summary>Whether nobody can see it or anything in it, as it is faded away.</summary>
        public bool IsInvisible { get; init; }

        /// <summary>The layers in the stacking context, from the bottom up. There are none if it does not create one.</summary>
        public IReadOnlyList<Layer> Layers => _layers ?? [];

        /// <summary>Whether some of them lie below what is painted with the box itself.</summary>
        public bool HasLayersBelow => _layers is [{ Level: < 0 }, ..];

        public void Add(Layer layer) => (_layers ??= []).Add(layer);

        public void ReleaseBoxes()
        {
            Box = null;
            foreach (var layer in Layers)
                layer.ReleaseBoxes();
        }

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
