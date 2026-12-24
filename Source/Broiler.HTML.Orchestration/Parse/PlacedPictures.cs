using System;
using System.Globalization;
using Broiler.CSS;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>Pictures that are placed in a box by <c>position: absolute</c> or <c>fixed</c>.</summary>
/// <remarks>
/// Layout comes to them with the text that they stand in. It takes the height that goes with a width in percent from what is around them
/// there, which is not what they are placed in, and it does not always know how tall that is going to be. So those that go by it are laid out
/// once more when all else has its size. This changes nothing for the others, as nothing goes by a box out of the flow.
/// </remarks>
internal static class PlacedPictures
{
    /// <summary>Whether a box shows something that has a shape of its own.</summary>
    public static bool IsPicture(CssBox box) => box is CssBoxImage || box.IntrinsicReplacedSize is not null;

    /// <summary>Gives them the size and the place that they have on a page that has been laid out.</summary>
    /// <param name="moves">Whether layout has scrolled boxes, and moved those that go by an anchor.</param>
    public static void LayOut(CssBox root, ILayoutEnvironment environment, bool moves)
    {
        Visit(root, isScrolled: false);

        void Visit(CssBox box, bool isScrolled)
        {
            isScrolled |= moves && (box.GetAttribute("data-broiler-scroll-top") ?? box.GetAttribute("data-broiler-scroll-left")) is { Length: > 0 };

            foreach (var child in box.Boxes)
            {
                if (child.Display == CssConstants.None)
                    continue;

                if (child.Position is not (CssConstants.Absolute or CssConstants.Fixed) || !IsPicture(child))
                    Visit(child, isScrolled);
                else if (!(moves && EndlessWindow.IsAnchored(child)))
                    LayOutAgain(child, environment, isScrolled || child.GridAreaContainingBlock is not null);
            }
        }
    }

    /// <summary>Whether a side of a picture is a part of what it is placed in, or its margins are what is left of that.</summary>
    private static bool GoesByFrame(CssBox picture) =>
        IsPart(picture.Width) || IsPart(picture.Height) || IsPart(picture.MinWidth) || IsPart(picture.MinHeight) || IsPart(picture.MaxWidth) || IsPart(picture.MaxHeight)
        || HasMarginsAcross(picture) || HasMarginsDown(picture);

    private static bool IsPart(string? length) => length?.Contains('%') == true;

    private static bool IsGiven(string? offset) => !string.IsNullOrEmpty(offset) && offset != CssConstants.Auto;

    private static bool HasMarginsAcross(CssBox picture) => picture.IsSpecifiedMarginLeftAuto && IsGiven(picture.Left) && IsGiven(picture.Right);

    private static bool HasMarginsDown(CssBox picture) => picture.IsSpecifiedMarginTopAuto && IsGiven(picture.Top) && IsGiven(picture.Bottom);

    /// <summary>Lays a picture out again if it goes by what it is placed in, now that this has its size.</summary>
    /// <param name="isMoved">Whether the picture may have been moved since the last time without what it is placed in, as in a box that is scrolled.</param>
    public static void LayOutAgain(CssBox picture, ILayoutEnvironment environment, bool isMoved = false)
    {
        if (!GoesByFrame(picture))
            return;

        // How large the page is, is found out when all is in its place. To layout, something is as tall as it is by itself if it is a part of no height.
        var (width, height, most, before, page) = (picture.SpecifiedWidth, picture.SpecifiedHeight, picture.SpecifiedMaxHeight, picture.Bounds, environment.ActualSize);
        picture.TryGetPercentageBlockSizeBasis(out double down);
        picture.Width = Settled(picture.Width, picture.PercentageSizeBasisWidth());
        picture.Height = Settled(picture.Height, down);
        picture.MaxHeight = Settled(picture.MaxHeight, down);

        // Such margins take all the room, and leave none to be aligned in (CSS Box Alignment 3 §4.2).
        if (HasMarginsAcross(picture))
            picture.JustifySelf = CssConstants.Normal;
        if (HasMarginsDown(picture))
            picture.AlignSelf = CssConstants.Normal;
        picture.PerformLayout(environment);
        (picture.Width, picture.Height, picture.MaxHeight, environment.ActualSize) = (width, height, most, page);

        // Where the page does not say where it is, it is in the text, and that may have been moved since.
        bool isAcross = IsGiven(picture.Left) || IsGiven(picture.Right), isDown = IsGiven(picture.Top) || IsGiven(picture.Bottom);
        if (isMoved || !isAcross)
            picture.OffsetLeft(isAcross && !IsGiven(picture.Left) ? before.Right - picture.Bounds.Right : before.X - picture.Bounds.X);
        if (isMoved || !isDown)
            picture.OffsetTop(isDown && !IsGiven(picture.Top) ? before.Bottom - picture.Bounds.Bottom : before.Y - picture.Bounds.Y);
        if (!isMoved)
            GiveMargins(picture);

        string Settled(string length, double whole) =>
            IsPart(length) ? string.Create(CultureInfo.InvariantCulture, $"{Math.Max(0, LengthOf(picture, length, whole)):0.####}px") : length;
    }

    /// <summary>
    /// Puts a picture in the middle of what it is placed in, or at the end, if its margins are <c>auto</c> (CSS 2.1 §10.3.8 and §10.6.5). Layout has only
    /// done so if the page gives the picture its size, and there is room for it.
    /// </summary>
    private static void GiveMargins(CssBox picture)
    {
        if (HasMarginsAcross(picture))
        {
            double frame = picture.PercentageSizeBasisWidth(), between = Math.Max(0, frame - LengthOf(picture, picture.Left, frame) - LengthOf(picture, picture.Right, frame));
            double rest = between - picture.ActualMarginLeft - picture.Size.Width - picture.ActualMarginRight;
            picture.OffsetLeft(picture.IsSpecifiedMarginRightAuto ? Math.Max(0, rest) / 2 : rest);
        }

        if (HasMarginsDown(picture))
        {
            picture.TryGetPercentageBlockSizeBasis(out double frame);
            double between = Math.Max(0, frame - LengthOf(picture, picture.Top, frame) - LengthOf(picture, picture.Bottom, frame));
            double rest = between - picture.ActualMarginTop - picture.Size.Height - picture.ActualMarginBottom;
            picture.OffsetTop(picture.IsSpecifiedMarginBottomAuto ? rest / 2 : rest);
        }
    }

    private static double LengthOf(CssBox picture, string length, double whole) => CssLengthParser.ParseLength(length, whole, picture.GetEmHeight());
}
