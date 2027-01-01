using System;
using System.Collections.Generic;
using System.Globalization;
using Broiler.CSS;
using Broiler.HTML.Core;
using Broiler.HTML.Dom;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// What a page shows in the place of an <c>&lt;img&gt;</c> whose picture could not be loaded (HTML §15.4.2, "Images"): its <c>alt</c> in the
/// style of the image, after an icon, and nothing if the <c>alt</c> says that there is nothing to miss.
/// </summary>
/// <remarks>
/// <para>
/// The text takes part in the page as other text does, and the image has no size of its own then. Only an image that has one from the page
/// keeps it, with a line around it, in a page in quirks mode, or if there is no text to show. All that is as Chromium has it.
/// </para>
/// <para>
/// Nobody knows of a broken picture before the page is laid out, which loads it. So the box of the image is replaced in the tree of boxes when
/// that is so, and the page is laid out once more.
/// </para>
/// </remarks>
internal static class AlternativeText
{
    private const string Icon = "16px";

    /// <summary>An image that is less wide or high than this has no room for the icon with the line around it, and shows neither.</summary>
    private const double LeastSize = 18;

    /// <summary>Puts such a box in the place of each image of a page that has turned out to be broken since the last time.</summary>
    /// <returns>Whether there are any, so that the page has to be laid out again.</returns>
    public static bool ShowIn(CssBox root, HtmlLayoutEnvironment environment, IHtmlContainerInt container)
    {
        var replaced = new Dictionary<CssBox, CssBox>();
        foreach (var picture in environment.BrokenPictures.Take())
        {
            if (picture.ParentBox is not null)
                replaced[picture] = Replace(picture, environment, container);
        }

        if (replaced.Count == 0)
            return false;

        PlacedIn(root);
        foreach (var picture in replaced.Keys)
            picture.Dispose();
        return true;

        // Some boxes keep others that they have to lay out.
        void PlacedIn(CssBox box)
        {
            (box as IPlacesBoxes)?.Replace(replaced);
            foreach (var child in box.Boxes)
                PlacedIn(child);
        }
    }

    private static CssBox Replace(CssBoxImage picture, HtmlLayoutEnvironment environment, IHtmlContainerInt container)
    {
        var parent = picture.ParentBox!;
        var box = CssBoxHelper.CreateBox(parent, picture.BaseUrl, picture.HtmlTag, before: picture);
        CopyStyle(picture, box);
        picture.ParentBox = null;

        // Layout loads some pictures that are hidden. They stay so.
        if (box.Display == CssConstants.None)
            return box;

        string width = picture.DeclaredWidth ?? picture.Width;
        bool hasSize = !IsAuto(width) && !IsAuto(picture.Height);
        string? alt = picture.HtmlTag!.TryGetAttribute("alt");
        string text = alt ?? picture.HtmlTag.TryGetAttribute("title") ?? "";
        bool keepsSize = hasSize && (text.Length == 0 || DocumentModeContext.CurrentQuirksMode);

        // A button is there to be pressed, whatever its picture was (HTML §4.10.5.1.19).
        if (alt is null && text.Length == 0 && picture.SourceElement?.LocalName == "input")
            text = picture.HtmlTag.TryGetAttribute("value") ?? "Submit";

        // An image that is no block stands in the text. A box that is out of the flow is a block, whatever its display was made.
        bool isBlock = picture.IsBlockLevel || picture.Float != CssConstants.None || picture.Position is CssConstants.Absolute or CssConstants.Fixed;
        if (isBlock)
        {
            // In vertical text, layout goes by the display to tell whether the place of a positioned box is in the line or below it.
            bool isPlacedInLine = picture is { Display: CssConstants.Inline, Position: CssConstants.Absolute or CssConstants.Fixed };
            box.Display = isPlacedInLine ? CssConstants.InlineBlock : CssConstants.Block;
        }
        else if (box.Display == CssConstants.Inline)
        {
            box.Display = CssConstants.InlineBlock;
            if (!keepsSize)
                box.Width = box.Height = CssConstants.Auto;
        }

        // As a picture, it stands on its lower edge, and not on the text in it.
        if (keepsSize)
            box.Overflow = CssConstants.Hidden;

        if (keepsSize ? IsTooSmall(width) || IsTooSmall(picture.Height) : alt is { Length: 0 })
            return box;

        // It is no content of the page: nobody can select it, and it is not in the HTML that a page is written as.
        var content = new PlaceholderBox(box, box.BaseUrl);
        content.InheritStyle();
        content.Display = "flow-root";
        if (keepsSize)
        {
            (content.BoxSizing, content.Height, content.Overflow) = ("border-box", "100%", CssConstants.Hidden);
            content.PaddingTop = content.PaddingRight = content.PaddingBottom = content.PaddingLeft = "1px";
            content.BorderTopWidth = content.BorderRightWidth = content.BorderBottomWidth = content.BorderLeftWidth = "1px";
            content.BorderTopStyle = content.BorderRightStyle = content.BorderBottomStyle = content.BorderLeftStyle = "solid";
            content.BorderTopColor = content.BorderRightColor = content.BorderBottomColor = content.BorderLeftColor = "silver";
        }

        else if (text.Length == 0)
        {
            content.Height = Icon;
        }

        // The text goes around the icon.
        var around = CssBoxHelper.CreateBlock(content, box.BaseUrl);
        (around.Float, around.Width, around.Height) = ("left", Icon, Icon);
        var icon = new CssBoxImage(around, new HtmlTag(HtmlConstants.Img, true), box.BaseUrl);
        icon.InheritStyle();
        (icon.Display, icon.Width, icon.Height, icon.IsBlockLevel) = (CssConstants.Inline, Icon, Icon, true);
        icon.LayoutEnvironment = new PictureLayoutEnvironment(container, environment, icon, isBrokenIcon: true);

        if (text.Length > 0)
        {
            var words = CssBoxHelper.CreateBox(content, box.BaseUrl);
            words.Display = CssConstants.Inline;
            words.Text = text.AsMemory();
            words.ParseToWords();
        }

        return box;
    }

    /// <summary>Gives a box all that the style of an image says, but not what only a picture can have.</summary>
    private static void CopyStyle(CssBoxImage picture, CssBox box)
    {
        box.InheritStyle(picture, everything: true);
        box.SourceElement = picture.SourceElement;
        box.Kind = picture.Kind;

        // The page has been laid out, which turns an automatic margin into a length.
        if (picture.IsSpecifiedMarginLeftAuto)
            box.MarginLeft = CssConstants.Auto;
        if (picture.IsSpecifiedMarginRightAuto)
            box.MarginRight = CssConstants.Auto;
        if (picture.IsSpecifiedMarginTopAuto)
            box.MarginTop = CssConstants.Auto;
        if (picture.IsSpecifiedMarginBottomAuto)
            box.MarginBottom = CssConstants.Auto;

        (box.ZIndex, box.Transform, box.TransformOrigin, box.WillChange) = (picture.ZIndex, picture.Transform, picture.TransformOrigin, picture.WillChange);
        (box.GridRow, box.GridColumn, box.Clear, box.Page) = (picture.GridRow, picture.GridColumn, picture.Clear, picture.Page);
        (box.BreakBefore, box.BreakAfter, box.BreakInside) = (picture.BreakBefore, picture.BreakAfter, picture.BreakInside);
        (box.Contain, box.UnicodeBidi, box.TopLayerOrder) = (picture.Contain, picture.UnicodeBidi, picture.TopLayerOrder);
        (box.AnchorName, box.PositionAnchor, box.PositionArea) = (picture.AnchorName, picture.PositionAnchor, picture.PositionArea);
    }

    private static bool IsAuto(string? size) => string.IsNullOrEmpty(size) || size == CssConstants.Auto;

    private static bool IsTooSmall(string size) =>
        size.EndsWith("px", StringComparison.OrdinalIgnoreCase)
        && double.TryParse(size.AsSpan(0, size.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out double pixels)
        && pixels < LeastSize;
}

/// <summary>A box that lays out others, which are somewhere else in the tree.</summary>
internal interface IPlacesBoxes
{
    /// <summary>Takes the new ones for boxes that are not in the tree any more.</summary>
    void Replace(IReadOnlyDictionary<CssBox, CssBox> replaced);
}
