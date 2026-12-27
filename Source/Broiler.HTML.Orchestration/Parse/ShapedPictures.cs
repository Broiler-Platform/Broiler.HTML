using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Graphics.Adapters;
using Broiler.HTML.Dom;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Pictures that have a shape and no size: SVG files with nothing but a <c>viewBox</c>. Such a picture is as wide as there is room for
/// it (CSS 2.1 §10.3.2). What is around it does not become wider because of it, as in browsers. So the page is laid out without it
/// first.
/// </summary>
internal static class ShapedPictures
{
    /// <summary>
    /// Finds out how much room there is for each of them on a page that has been laid out without them.
    /// </summary>
    /// <returns>Whether there are any, so that the page has to be laid out again.</returns>
    public static bool FindRoom(CssBox root, HtmlLayoutEnvironment environment)
    {
        foreach (var picture in PicturesIn(root))
        {
            if (IsOpen(picture))
                environment.RoomFor[picture.Image!] = RoomFor(picture);
        }

        return environment.RoomFor.Count > 0;
    }

    private static IEnumerable<CssBoxImage> PicturesIn(CssBox box)
    {
        if (box is CssBoxImage { Image: BImage { HasIntrinsicRatio: true, HasIntrinsicWidth: false, HasIntrinsicHeight: false } } picture)
            yield return picture;

        foreach (var child in box.Boxes)
        {
            foreach (var inside in PicturesIn(child))
                yield return inside;
        }
    }

    /// <summary>Whether the page gives a picture no side. A height in percent of one that is open is none either.</summary>
    private static bool IsOpen(CssBoxImage picture) =>
        !CssLengthParser.IsValidLength(picture.Width) && (!CssLengthParser.IsValidLength(picture.Height) || picture.Words[0].Width < 1);

    private static double RoomFor(CssBoxImage picture)
    {
        var around = picture.ContainingBlock;
        double room;
        if (picture.Position is "absolute" or "fixed")
        {
            // It goes by the next box with a position, or by the page.
            while (around.ParentBox is { } next && (around.Position == "static" || picture.Position == "fixed"))
                around = next;

            room = around.AvailableWidth + around.ActualPaddingLeft + around.ActualPaddingRight;
            room -= OffsetOf(picture.Left) + OffsetOf(picture.Right);
        }
        else
        {
            // Layout puts a picture that is an item of a flex box into a box of its own. That is as wide as the picture.
            if (around is { HtmlTag: null, ParentBox: { Display: "flex" or "inline-flex" } container })
                around = container;
            room = around.AvailableWidth;
        }

        room -= picture.ActualMarginLeft + picture.ActualBorderLeftWidth + picture.ActualPaddingLeft
            + picture.ActualPaddingRight + picture.ActualBorderRightWidth + picture.ActualMarginRight;
        return room < 1 ? 0 : room;

        double OffsetOf(string offset) => CssLengthParser.IsValidLength(offset) ? CssLengthParser.ParseLength(offset, room, picture.GetEmHeight(), (string?)null) : 0;
    }
}
