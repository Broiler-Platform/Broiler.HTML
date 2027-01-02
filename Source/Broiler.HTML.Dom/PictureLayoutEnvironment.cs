using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Dom;
using Broiler.Graphics.Adapters;
using Broiler.HTML.Core;
using Broiler.HTML.Core.Utils;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom;

/// <summary>
/// The layout environment of a picture. It is that of the page, except that an absolutely positioned picture does not make the page
/// any larger by a percentage of a width or a height that nobody knows yet.
/// </summary>
/// <remarks>
/// <para>
/// If the width of a page is not known, the page is laid out 99,999 pixels wide first, to see how wide its content is, and then as
/// wide as that. <c>width: 100%</c> is no width in the first layout. Layout leaves out other boxes that are as wide as that, but it
/// counts a picture: one behind the text of a page made an image that follows its content as wide as an image can get.
/// </para>
/// <para>
/// A box that is as tall as its content has no height before that has been laid out. A picture in it with <c>height: 100%</c> gets
/// the height that goes with its width at first, and is laid out again when the box has its height. The page stayed as tall as the
/// picture was at first, for layout only ever makes a page larger.
/// </para>
/// <para>
/// The place to settle this is where layout reports how far the picture reaches. Only then can it be asked what the percentages are
/// a part of, for a block that wide shrinks to its content as soon as that has been laid out.
/// </para>
/// </remarks>
/// <param name="isBrokenIcon">Whether the picture is the icon that stands for a broken one.</param>
internal sealed partial class PictureLayoutEnvironment(IHtmlContainerInt container, HtmlLayoutEnvironment page, CssBox picture, bool isBrokenIcon = false)
    : HtmlLayoutEnvironment(container)
{
    /// <summary>A box at least this wide has no width of its own. Layout draws the line there as well.</summary>
    private const double NoWidth = 90999;

    /// <summary>Gives each picture in a tree of boxes an environment of its own, and each canvas, which has a shape as well.</summary>
    /// <param name="root">The root of the tree, which has the environment of the page.</param>
    public static void GiveToPictures(CssBox root, IHtmlContainerInt container)
    {
        var page = (HtmlLayoutEnvironment)root.LayoutEnvironment;
        Visit(root);

        void Visit(CssBox box)
        {
            if (box is CssBoxImage || box.IntrinsicReplacedSize is not null)
                box.LayoutEnvironment = new PictureLayoutEnvironment(container, page, box);

            foreach (var child in box.Boxes)
                Visit(child);
        }
    }

    internal override BGraphics Graphics => page.Graphics;

    public override Dictionary<object, double> RoomFor => page.RoomFor;

    public override BrokenPictures BrokenPictures => page.BrokenPictures;

    public override Dictionary<DomDocument, CounterStyles> CounterStyles => page.CounterStyles;

    public override ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete)
    {
        if (isBrokenIcon)
            return CreateBrokenIconLoader(onComplete);

        return picture is CssBoxImage image ? new Loader(this, image, onComplete) : base.CreateImageLoader(onComplete);
    }

    /// <summary>Layout asks a picture itself where a printed page ends.</summary>
    public override bool IsWithoutPages { get => page.IsWithoutPages; set => page.IsWithoutPages = value; }

    /// <summary>
    /// The window. A picture is placed in it if no box around the picture is positioned. If nobody knows how wide the window is,
    /// it is as wide as the page then, or the picture would not show.
    /// </summary>
    public override SizeF ViewportSize
    {
        get
        {
            var window = base.ViewportSize;
            return window.Width < NoWidth || picture.Position != CssConstants.Absolute ? window : window with { Width = Root.Size.Width };
        }
    }

    /// <summary>
    /// How far the page reaches so far. Layout sets it when it is through with the picture. How far one reaches that is placed is seen when all is in
    /// its place. It counts only while nobody knows how wide the page is.
    /// </summary>
    public override SizeF ActualSize
    {
        get => base.ActualSize;
        set
        {
            if (picture.Position != CssConstants.Absolute)
                base.ActualSize = value;
            else if (Root.Size.Width >= NoWidth)
                base.ActualSize = value with { Width = GoesByUnknownHeight() ? base.ActualSize.Width : GoesByUnknownWidth() ? Math.Max(base.ActualSize.Width, OwnReach()) : value.Width };
        }
    }

    private CssBox Root
    {
        get
        {
            CssBox root = picture;
            while (root.ParentBox is { } parent)
                root = parent;
            return root;
        }
    }

    /// <summary>Whether the picture gets wider with the box that it is placed in, while nobody knows how wide that is.</summary>
    /// <remarks>
    /// The box is as wide as the page then, or it has shrunk to nothing already, as it does around floats alone. Layout gives a
    /// picture that stretches its natural width in such a box.
    /// </remarks>
    private bool GoesByUnknownWidth() =>
        ViewportSize.Width >= NoWidth
        && picture.PercentageSizeBasisWidth() is >= NoWidth or <= 0
        && WidthIn(2 * NoWidth) > WidthIn(NoWidth);

    /// <summary>
    /// Whether the style does not give the picture a width, so that it goes with the height, and that is a part of the box that it is placed
    /// in, or at most so, while that has no height yet.
    /// </summary>
    private bool GoesByUnknownHeight() =>
        LengthOf(picture.Width, NoWidth) <= 0
        && (picture.Height.Contains('%') || picture.MaxHeight.Contains('%'))
        && !picture.TryGetPercentageBlockSizeBasis(out _);

    /// <summary>How wide its style makes the picture in a box of this width. It is 0 if the style leaves that to the picture.</summary>
    private double WidthIn(double around)
    {
        double width = LengthOf(picture.Width, around), most = LengthOf(picture.MaxWidth, around);
        return Math.Max(most > 0 ? Math.Min(width, most) : width, LengthOf(picture.MinWidth, around));
    }

    /// <summary>A length in pixels, in a box of this width. Words such as <c>auto</c> are 0.</summary>
    private double LengthOf(string length, double around) => CssLengthParser.ParseLength(length, around, picture.GetEmHeight());

    /// <summary>
    /// How far the picture reaches with what is left of its width if percentages come to nothing, such as a <c>min-width</c> in
    /// pixels. It counts as if it began where the box around it does, as its place may go by the unknown width, too.
    /// </summary>
    private float OwnReach()
    {
        // The width of a vertical box may stand in its height, and could not be given back.
        if (picture.Words is not [CssRectImage word, ..] || CssWritingMode.IsVertical(picture.WritingMode))
            return 0;

        var (width, minWidth, place) = (picture.SpecifiedWidth, picture.SpecifiedMinWidth, word.Rectangle);
        picture.Width = Percentages().Replace(picture.Width, "0%");
        picture.MinWidth = Percentages().Replace(picture.MinWidth, "0%");
        CssLayoutEngine.MeasureImageSize(this, word);
        double own = picture.GetMinimumWidth();
        (picture.Width, picture.MinWidth, word.Rectangle) = (width, minWidth, place);

        return own > 0 ? (float)(picture.ContainingBlock.Location.X - RootLocation.X + own) : 0;
    }

    /// <summary>Loads the picture or one of its backgrounds, and takes note if there is no picture in the end.</summary>
    private sealed class Loader : ILayoutImageLoader
    {
        private readonly PictureLayoutEnvironment _environment;
        private readonly CssBoxImage _picture;
        private readonly Action<object?, RectangleF, bool> _onComplete;
        private readonly ILayoutImageLoader _loader;
        private bool _isOfPicture;

        public Loader(PictureLayoutEnvironment environment, CssBoxImage picture, Action<object?, RectangleF, bool> onComplete)
        {
            (_environment, _picture, _onComplete) = (environment, picture, onComplete);
            _loader = environment.CreatePageImageLoader(Complete);
        }

        public object? Image => _loader.Image;

        public RectangleF Rectangle => _loader.Rectangle;

        public void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl)
        {
            _isOfPicture = BrokenPictures.IsLoadOf(_picture, src);
            _loader.LoadImage(src, attributes, baseUrl);
        }

        public void LoadSurface(ulong id, SizeF size) => _loader.LoadSurface(id, size);

        public void Dispose() => _loader.Dispose();

        private void Complete(object? image, RectangleF rectangle, bool async)
        {
            bool isBroken = image is null && _isOfPicture;
            if (isBroken)
                _environment.BrokenPictures.Add(_picture);

            _onComplete(image, rectangle, async);

            // Layout only asks for a new one if the picture has no size.
            if (isBroken && async)
                _environment.RequestRefresh(relayout: true);
        }
    }

    private ILayoutImageLoader CreatePageImageLoader(Action<object?, RectangleF, bool> onComplete) => base.CreateImageLoader(onComplete);

    [GeneratedRegex(@"(\d+\.?\d*|\.\d+)(e[+-]?\d+)?%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Percentages();
}
