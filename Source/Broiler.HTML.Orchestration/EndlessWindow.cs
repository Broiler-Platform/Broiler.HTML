using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.HTML.Dom.Utils;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration;

/// <summary>
/// The window of a page that is laid out while nobody can say how high the window is, as for an image that gets as large as
/// its content. No box can be as tall as this window, for the window will be as tall as the page. So a height that goes by it
/// counts as not given: the box is as tall as its content, and all of that shows.
/// </summary>
/// <remarks>
/// <para>
/// Layout knows only windows that have a height. What a box has of the window's is therefore taken from the box itself for as
/// long as the page is laid out this way. <see cref="Close"/> gives it back, as the next layout may be in a window with a
/// height. A minimum comes to nothing and a maximum sets no limit, apart from what else they say: <c>min(90vh, 500px)</c>
/// is 500px.
/// </para>
/// <para>
/// Everything else that goes by the window, such as the size of a text or a margin, has to be something. It is what it would be
/// in a window of the <see cref="UsualHeight"/>. So is the height of pictures, for they have no content to be as tall as.
/// </para>
/// <para>
/// Boxes that are placed in the window, such as a footer at its end, get their place when the page has its height. They are in
/// EndlessWindow.Placed.cs. The rows of grids are in EndlessWindow.Grids.cs.
/// </para>
/// </remarks>
internal sealed partial class EndlessWindow(HtmlContainerInt page, CssBox root, string? writingMode)
{
    /// <summary>The height of the window that headless browsers and test suites open if they are not told otherwise.</summary>
    public const float UsualHeight = 600;

    /// <summary>A maximum that no page reaches.</summary>
    private const string NoLimit = "89999px";

    /// <summary>So far above the page that nothing in a box there is on it.</summary>
    private const string AbovePage = "-89999px";

    private static readonly Property
        Height = new(static box => box.Height, static (box, value) => box.Height = value),
        // Layout turns a box whose lines run down only when it is through with it. Until then, the height of that is a width.
        HeightOfVertical = new(static box => box.Width, static (box, value) => box.Height = value),
        BlockSize = new(static box => box.BlockSize, static (box, value) => box.BlockSize = value),
        InlineSize = new(static box => box.InlineSize, static (box, value) => box.InlineSize = value),
        MinHeight = new(static box => box.MinHeight, static (box, value) => box.MinHeight = value),
        MaxHeight = new(static box => box.MaxHeight, static (box, value) => box.MaxHeight = value),
        Contain = new(static box => box.Contain, static (box, value) => box.Contain = value),
        LineHeight = new(static box => box.LineHeight, static (box, value) => box.LineHeight = value);

    /// <summary>The lengths that go by the height of the window. In vertical text, <c>vi</c> is one of them, and not <c>vb</c>.</summary>
    private readonly Regex _lengths = CssWritingMode.IsVertical(writingMode) ? LengthsInVerticalPage() : LengthsInPage();

    /// <summary>What the boxes had before, in the order in which it was changed.</summary>
    private readonly List<(CssBox Box, Property Property, string Value)> _changes = [];

    /// <summary>Whether something has been changed that shows and goes by the window, and not only by the height of another box.</summary>
    private bool _isWindowNeeded;

    /// <summary>
    /// The boxes that have their height from the window, and how tall their content is in one of the usual height. If a box has it
    /// only since it is a part of the height of a placed box, this is that box.
    /// </summary>
    private readonly Dictionary<CssBox, (double Height, PlacedBox? By)> _tall = [];

    /// <summary>The boxes that are at least as tall as the window, or a part of it. See <see cref="_tall"/>.</summary>
    private readonly Dictionary<CssBox, (double Height, PlacedBox? By)> _atLeastTall = [];

    /// <summary>The boxes that keep their height since it goes with their width, as that of a square does.</summary>
    private readonly HashSet<CssBox> _shapes = [];

    /// <summary>
    /// The boxes in a column that have a height, but get more if some is left, and how tall that makes them in a window of the
    /// usual height.
    /// </summary>
    private readonly Dictionary<CssBox, double> _growing = [];

    /// <summary>The boxes in the flow with nothing in them but a picture for their background.</summary>
    private readonly List<CssBox> _backdrops = [];

    /// <summary>Lays the page out in this window.</summary>
    public void LayOut()
    {
        // In quirks mode html and body fill the window. There is nothing to fill before the page has its height.
        float? height = page.IsQuirksMode ? 0 : null;

        Open(usual: null);
        if (!IsNeeded)
        {
            LeaveOthers(static _ => false);
            _sharing.Clear();
            _growing.Clear();
            _backdrops.Clear();
            _hasBoxesAtEnd = false;
        }
        else if (_placed.Count > 0 || _growing.Count > 0)
        {
            // Which boxes show, and which are as tall as they are because of the window, can be seen only in one with a height.
            Close();
            page.LayOutPage(UsualHeight);
            Open(page.LookAtPage());
        }

        page.LayOutPage(height);
        float width = page.ActualSize.Width;
        bool isHeld = LetRowsCount();
        if (isHeld)
            page.LayOutPage(height, isAgain: true);
        if (_placed.Count > 0 || _shapes.Count > 0 || _growing.Count > 0 || _backdrops.Count > 0 || _hasBoxesAtEnd)
            EndWithPage(height);

        // A width that a box has been given would make the page as wide, too.
        if (isHeld)
            page.ActualSize = page.ActualSize with { Width = width };
    }

    /// <summary>Whether there is anything on the page that goes by the height of the window.</summary>
    private bool IsNeeded => _isWindowNeeded || _shapes.Count > 0 || (page.IsQuirksMode && (_placed.Count > 0 || _hasBoxesAtEnd));

    /// <summary>Takes from the boxes of the page what they have of the height of the window.</summary>
    /// <param name="usual">The page in a window of the usual height, if it has just been laid out in one.</param>
    private void Open(PaintPlan? usual)
    {
        Visit(root);

        // Once a box has its place, those in it may have theirs.
        HashSet<CssBox> shrunk;
        do
            shrunk = BoxesThatMayShrink();
        while (LeaveOthers(place => shrunk.Contains(place.Frame!)));
        foreach (var box in _growing.Keys.Where(box => !shrunk.Contains(box.ParentBox!)).ToList())
            _growing.Remove(box);

        if (usual is not null)
            LookAtPlaced(usual);
        foreach (var (box, place) in _placed)
            Lift(box, place);
    }

    /// <summary>Gives the boxes back what they had.</summary>
    public void Close()
    {
        for (int i = _changes.Count - 1; i >= 0; i--)
            _changes[i].Property.Set(_changes[i].Box, _changes[i].Value);

        _changes.Clear();
        _isWindowNeeded = false;
        _tall.Clear();
        _atLeastTall.Clear();
        _shapes.Clear();
        _growing.Clear();
        _backdrops.Clear();
        _sharing.Clear();
        _placed.Clear();
        _filling.Clear();
        _hasBoxesAtEnd = false;
    }

    private void Visit(CssBox box)
    {
        // A field is as tall with a placeholder as without.
        if (box is PlaceholderBox)
            return;

        if (box.Display == CssConstants.None)
        {
            TakeFromHidden(box);
            return;
        }

        var around = _place;
        if (PlaceOf(box) is { } place)
        {
            _place = place;
            TakePlace(box, place);
        }
        else
        {
            TakeHeight(box, box.Position is CssConstants.Absolute or CssConstants.Fixed ? null : WholeOf(box));
        }

        TakeTracks(box);
        LeaveInPlace(box);

        // A line as tall as the window is there to have its text in the middle.
        if (GoesByWindow(box.LineHeight) && LengthOf(box, box.LineHeight) > UsualHeight / 2)
            Change(box, LineHeight, CssConstants.Normal);

        // A line of vertical text in another page may be as long as the window is high. That is nothing in quirks mode so far.
        if (page.IsQuirksMode && box.ParentBox is { } parent && IsVertical(box) && !IsVertical(parent) && Given(box.Width) is null)
            Change(box, InlineSize, "max-content");

        foreach (var child in box.Boxes)
            Visit(child);

        _place = around;
    }

    /// <summary>Takes from a box what it has of the height of the window.</summary>
    /// <param name="whole">
    /// What percentages are a part of, in a window of the usual height. It is null if they do not go by the window.
    /// </param>
    private void TakeHeight(CssBox box, double? whole)
    {
        bool isInTallBox = whole is not null, isPlaced = _placed.ContainsKey(box), isInFilling = !isPlaced && _filling.Contains(ContainerOf(box));
        string height = HeightOf(box).Get(box), minHeight = box.MinHeight;
        if (IsPicture(box))
        {
            // In a grid, a percentage is a part of the row, and not of the grid.
            if (ContainerOf(box).Display is "grid" or "inline-grid")
                whole = null;
            Settle(box, Height, whole);
            Settle(box, MinHeight, whole);
            if (IsBackdrop(box))
                _backdrops.Add(box);
        }
        else if (IsShape(box))
        {
            _shapes.Add(box);
        }
        else
        {
            if (GoesByWindow(height, isInTallBox))
            {
                _tall[box] = (ContentHeight(height), GoesByWindow(height) ? null : _place);

                // What a placed box gets in the end is never less than what is in this one.
                if (isInFilling && height.Trim() == "100%")
                    _filling.Add(box);
                else
                    TakeHeightOf(box);
            }

            if (GoesByWindow(minHeight, isInTallBox && !isInFilling))
            {
                _atLeastTall[box] = (ContentHeight(minHeight), GoesByWindow(minHeight) ? null : _place);
                string rest = WithoutWindow(minHeight, isInTallBox, "0px");
                Change(box, MinHeight, LengthOf(box, rest, whole: 100) > 0 ? rest : CssConstants.Auto);
            }

            if (!isPlaced && _place is { Frame: null, IsInFlow: false } && (IsAllOfWindow(box, minHeight) || IsAllOfWindow(box, height)))
                _place.AsTall.Add((box, IsAllOfWindow(box, minHeight) ? minHeight : height, box.MinHeight));
        }

        if (GoesByWindow(box.MaxHeight, isInTallBox))
        {
            string rest = WithoutWindow(box.MaxHeight, isInTallBox, NoLimit);
            Change(box, MaxHeight, LengthOf(box, rest, whole: 100) > 0 ? rest : NoLimit);
        }

        if (IsInColumn(box) && Given(box.Height) is not null && Grows(box))
            _growing[box] = box.Size.Height;

        double ContentHeight(string length) => Math.Max(0, LengthOf(box, length, whole ?? 0) + EdgesNotInHeight(box) - EdgesOf(box));
    }

    /// <summary>
    /// Keeps a box that does not show, such as a dialog that has yet to open, from making the page any longer. Layout lets that go
    /// on as far as the box would reach with all that is in it.
    /// </summary>
    private void TakeFromHidden(CssBox box)
    {
        Change(box, Top, box.Position is CssConstants.Absolute or CssConstants.Fixed ? AbovePage : CssConstants.Auto);
        Change(box, Bottom, CssConstants.Auto);
        if (box.MinHeight != "0")
            Change(box, MinHeight, CssConstants.Auto);
        if (!IsVertical(box))
            Change(box, Height, CssConstants.Auto);
    }

    /// <summary>Lets a box be as tall as its content.</summary>
    private void TakeHeightOf(CssBox box)
    {
        // Where lines run down, the height is the length of a line.
        var logical = IsVertical(box) ? InlineSize : BlockSize;
        if (GoesByWindow(logical.Get(box), isInTallBox: true))
            Change(box, logical, CssConstants.Auto);
        Change(box, HeightOf(box), CssConstants.Auto);

        // Layout takes the width for the length of the lines then.
        if (IsVertical(box) && Given(box.Width) is not null)
            Change(box, InlineSize, "max-content");
        LetContentCount(box);
    }

    /// <summary>Lets the content of a box make it taller if the page says that it must not.</summary>
    private void LetContentCount(CssBox box)
    {
        if (!box.AppliesSizeContainment)
            return;

        string rest = SizeContainment().Replace(box.Contain.Replace("strict", "content", StringComparison.OrdinalIgnoreCase), string.Empty);
        Change(box, Contain, rest.Trim() is { Length: > 0 } others ? others : CssConstants.None);
    }

    /// <summary>Has a picture as tall as in a window of the usual height. A part of a height that is taken would be nothing.</summary>
    private void Settle(CssBox box, Property property, double? whole)
    {
        if (whole is { } height && property.Get(box) is { } length && length.Contains('%'))
            Change(box, property, Pixels(LengthOf(box, length, height)));
    }

    /// <summary>
    /// Leaves a box in its place that goes up by a part of the window, to lie over the end of the box before it. That one is not
    /// so tall any more, and there would be other things under this box, or it would be off the page.
    /// </summary>
    private void LeaveInPlace(CssBox box)
    {
        if (box.Position is CssConstants.Absolute or CssConstants.Fixed)
            return;

        foreach (var margin in (ReadOnlySpan<Property>)[MarginTop, MarginBottom])
        {
            if (GoesByWindow(margin.Get(box)) && LengthOf(box, margin.Get(box)) < 0)
                Change(box, margin, WithoutWindow(margin.Get(box), isInTallBox: false, "0px"));
        }

        if (box.Position != CssConstants.Relative)
            return;

        if (GoesByWindow(box.Top) && LengthOf(box, box.Top) < 0)
            Change(box, Top, WithoutWindow(box.Top, isInTallBox: false, "0px"));
        else if (Given(box.Top) is null && GoesByWindow(box.Bottom) && LengthOf(box, box.Bottom) > 0)
            Change(box, Bottom, WithoutWindow(box.Bottom, isInTallBox: false, "0px"));
    }

    /// <summary>
    /// Whether a box shows something that does not make it any taller: a picture, most form controls, and a box in the flow with
    /// nothing in it but a picture for its background.
    /// </summary>
    private static bool IsPicture(CssBox box) =>
        box.IsReplaced
        || box.HtmlTag?.Name.ToLowerInvariant() is "select" or "progress" or "meter"
        || (box.Position is not (CssConstants.Absolute or CssConstants.Fixed) && IsBackdrop(box));

    /// <summary>Whether there is nothing in a box but a picture for its background.</summary>
    private static bool IsBackdrop(CssBox box) =>
        box.Boxes.Count == 0 && box.Words.TrueForAll(static word => word.IsSpaces)
        && box.BackgroundImage?.Contains("url(", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// Whether a box is a square, a circle or the like: its width goes by the height or the shorter side of the window, too. Its
    /// content is made for that shape.
    /// </summary>
    private bool IsShape(CssBox box) => !IsVertical(box) && IsMeasured(box.Width) && IsMeasured(box.Height) && !box.Height.Contains('%');

    /// <summary>Whether a length goes by the height of the window, or by the longer side where that can only be the width.</summary>
    private bool IsMeasured(string length) =>
        GoesByWindow(length) && (page.MaxSize.Width > 0 || !length.Contains("vmax", StringComparison.OrdinalIgnoreCase));

    /// <summary>What percentages of a box in the flow are a part of, as <see cref="TakeHeight"/> takes it.</summary>
    private double? WholeOf(CssBox box)
    {
        var around = ContainerOf(box);
        return around.ParentBox is null ? UsualHeight : _tall.TryGetValue(around, out var tall) ? tall.Height : null;
    }

    /// <summary>The box that percentages of a box in the flow go by. It is none of those that only layout knows of.</summary>
    private static CssBox ContainerOf(CssBox box)
    {
        var around = box.ContainingBlock;
        while (around is { HtmlTag: null, ParentBox: not null })
            around = around.ContainingBlock;
        return around;
    }

    /// <summary>What a length says apart from the window.</summary>
    /// <param name="isInTallBox">Whether its percentages go by the window.</param>
    /// <param name="ofWindow">What the window counts for.</param>
    private string WithoutWindow(string length, bool isInTallBox, string ofWindow)
    {
        string rest = _lengths.Replace(length, ofWindow);
        return isInTallBox ? Percentages().Replace(rest, ofWindow) : rest;
    }

    /// <param name="isInTallBox">Whether percentages go by the window.</param>
    private bool GoesByWindow(string? length, bool isInTallBox = false) =>
        !string.IsNullOrEmpty(length)
        && ((isInTallBox && length.Contains('%')) || (length.AsSpan().ContainsAny('v', 'V') && _lengths.IsMatch(length)));

    /// <summary>A length in pixels, in a window of the usual height.</summary>
    /// <param name="whole">What percentages are a part of.</param>
    private static double LengthOf(CssBox box, string length, double whole = 0) =>
        CssLengthParser.ParseLength(length, whole, box.GetEmHeight());

    private static string Pixels(double length) => string.Create(CultureInfo.InvariantCulture, $"{length:0.##}px");

    private static string? Given(string? length) => length is null or "" or CssConstants.Auto ? null : length;

    private static Property HeightOf(CssBox box) => IsVertical(box) ? HeightOfVertical : Height;

    private static bool IsVertical(CssBox box) => CssWritingMode.IsVertical(box.WritingMode);

    private static bool IsInColumn(CssBox box) =>
        box.ParentBox is { Display: "flex" or "inline-flex", FlexDirection: "column" or "column-reverse" };

    /// <summary>Whether a box in a row or a column gets a share of what is left there.</summary>
    private static bool Grows(CssBox box) =>
        double.TryParse(box.FlexGrow, NumberStyles.Float, CultureInfo.InvariantCulture, out double grow) && grow > 0;

    /// <summary>The borders and the padding above and below the content of a box.</summary>
    private static double EdgesOf(CssBox box) =>
        box.ActualBorderTopWidth + box.ActualPaddingTop + box.ActualPaddingBottom + box.ActualBorderBottomWidth;

    /// <summary>The same, unless the <c>height</c> of the box includes them.</summary>
    private static double EdgesNotInHeight(CssBox box) => IsBorderBox(box) ? 0 : EdgesOf(box);

    private static bool IsBorderBox(CssBox box) => string.Equals(box.BoxSizing, "border-box", StringComparison.OrdinalIgnoreCase);

    private void Change(CssBox box, Property property, string value)
    {
        string before = property.Get(box);
        if (before == value)
            return;

        _place?.Changes.Add(_changes.Count);
        _changes.Add((box, property, before));
        _isWindowNeeded |= box.Display != CssConstants.None && (_place is not { Frame: not null } || GoesByWindow(before));
        property.Set(box, value);
    }

    /// <summary>A property of a box that can be changed and given back.</summary>
    private sealed record Property(Func<CssBox, string> Get, Action<CssBox, string> Set);

    [GeneratedRegex(@"(?<![\w.%-])[+-]?(\d+\.?\d*|\.\d+)(e[+-]?\d+)?[sld]?v(h|b|min|max)(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LengthsInPage();

    [GeneratedRegex(@"(?<![\w.%-])[+-]?(\d+\.?\d*|\.\d+)(e[+-]?\d+)?[sld]?v(h|i|min|max)(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LengthsInVerticalPage();

    [GeneratedRegex(@"(?<![\w.%-])[+-]?(\d+\.?\d*|\.\d+)(e[+-]?\d+)?%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Percentages();

    /// <summary>A function that works out a length, with up to two more levels of brackets in it.</summary>
    [GeneratedRegex(@"\b(calc|min|max|clamp)\(([^()]|\(([^()]|\([^()]*\))*\))*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Calculations();

    [GeneratedRegex(@"(?<![\w-])size(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SizeContainment();
}
