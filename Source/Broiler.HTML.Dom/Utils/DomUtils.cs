using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Drawing;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Core;
using Broiler.Layout.Engine;
using System.Net;
using Broiler.CSS;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.HTML.Core.Utils;


namespace Broiler.HTML.Dom.Utils;

internal sealed class DomUtils
{
    public static bool IsInBox(CssBox box, PointF location)
    {
        foreach (var line in box.Rectangles)
        {
            if (line.Value.Contains(location))
                return true;
        }

        foreach (var childBox in box.Boxes)
        {
            if (IsInBox(childBox, location))
                return true;
        }

        return false;
    }

    public static string? GetAttribute(CssBox? box, string attribute)
    {
        string? value = null;

        while (box != null && value == null)
        {
            value = box.HtmlTag?.TryGetAttribute(attribute);
            box = box.ParentBox;
        }

        return value;
    }

    public static CssBox? GetCssBox(CssBox? box, PointF location, bool visible = true)
    {
        if (box == null || visible && box.Visibility != CssConstants.Visible || !box.Bounds.IsEmpty && !box.Bounds.Contains(location))
            return null;

        foreach (var childBox in box.Boxes)
        {
            if (CommonUtils.GetFirstValueOrDefault(box.Rectangles, box.Bounds).Contains(location))
                return GetCssBox(childBox, location) ?? childBox;
        }

        return null;
    }

    public static void GetAllLinkBoxes(CssBox? box, List<CssBox> linkBoxes)
    {
        if (box == null)
            return;

        if (box.IsClickable && box.Visibility == CssConstants.Visible)
            linkBoxes.Add(box);

        foreach (var childBox in box.Boxes)
            GetAllLinkBoxes(childBox, linkBoxes);
    }

    /// <summary>
    /// The first box in tree order whose element's <c>id</c> is exactly <paramref name="id"/>. IDs
    /// match case-sensitively (DOM §4.9, HTML §3.2.6): <c>id="Box"</c> is not <c>id="box"</c>.
    /// </summary>
    public static CssBox? GetBoxById(CssBox? box, string id)
    {
        if (box == null || string.IsNullOrEmpty(id))
            return null;

        if (box.HtmlTag != null && id.Equals(box.HtmlTag.TryGetAttribute("id"), StringComparison.Ordinal))
            return box;

        foreach (var childBox in box.Boxes)
        {
            var foundBox = GetBoxById(childBox, id);
            if (foundBox != null)
                return foundBox;
        }

        return null;
    }

    /// <summary>The first box in tree order projected from <paramref name="element"/>.</summary>
    public static CssBox? GetBoxBySourceElement(CssBox? box, Broiler.Dom.DomElement element)
    {
        if (box == null)
            return null;

        if (ReferenceEquals(box.SourceElement, element))
            return box;

        foreach (var childBox in box.Boxes)
        {
            var foundBox = GetBoxBySourceElement(childBox, element);
            if (foundBox != null)
                return foundBox;
        }

        return null;
    }

    public static CssLineBox? GetCssLineBox(CssBox? box, PointF location)
    {
        CssLineBox? line = null;

        if (box == null)
            return line;

        if (box.LineBoxes.Count > 0)
        {
            if (box.HtmlTag == null || box.HtmlTag.Name != "td" || box.Bounds.Contains(location))
            {
                foreach (var lineBox in box.LineBoxes)
                {
                    foreach (var rect in lineBox.Rectangles)
                    {
                        if (rect.Value.Top <= location.Y)
                            line = lineBox;

                        if (rect.Value.Top > location.Y)
                            return line;
                    }
                }
            }
        }

        foreach (var childBox in box.Boxes)
            line = GetCssLineBox(childBox, location) ?? line;

        return line;
    }

    /// <summary>
    /// The word painted at <paramref name="location"/>, or the one before it where that is in the space between two words.
    /// A hidden box may hold a visible one, and the other way round.
    /// </summary>
    public static CssRect? GetCssBoxWord(CssBox? box, PointF location)
    {
        CssRect? before = null;
        CssRect? word = GetCssBoxWord(box, location, ref before) ?? before;
        return word is null ? null : AnnotationOver(word, location) ?? word;
    }

    /// <summary>
    /// The word at <paramref name="location"/> in an annotation of the ruby that <paramref name="word"/> is in. The areas of the two
    /// texts can overlap, and there the annotation is on top.
    /// </summary>
    private static CssRect? AnnotationOver(CssRect word, PointF location)
    {
        for (CssBox? box = word.OwnerBox; box is not null; box = box.ParentBox)
        {
            if (box.RubyRole != RubyRole.Container)
                continue;

            CssRect? before = null;
            foreach (CssBox annotation in box.Boxes)
            {
                if (annotation.IsRubyAnnotation && GetCssBoxWord(annotation, location, ref before) is { } found)
                    return found;
            }
        }

        return null;
    }

    /// <inheritdoc cref="GetCssBoxWord(CssBox?, PointF)"/>
    public static CssRect? GetCssBoxWord(CssLineBox lineBox, PointF location)
    {
        CssRect? before = null;
        return GetCssBoxWord(lineBox, location, ref before) ?? before;
    }

    /// <summary>The word painted at <paramref name="location"/>.</summary>
    /// <param name="before">Of the words looked at so far, the closest one that has the location in the space after it.</param>
    private static CssRect? GetCssBoxWord(CssBox? box, PointF location, ref CssRect? before)
    {
        if (box is null or PlaceholderBox)
            return null;

        if (box.LineBoxes.Count > 0)
        {
            foreach (var lineBox in box.LineBoxes)
            {
                var wordBox = GetCssBoxWord(lineBox, location, ref before);
                if (wordBox != null)
                    return wordBox;
            }
        }

        if (box.ClientRectangle.IsEmpty || box.ClientRectangle.Contains(location))
        {
            foreach (var childBox in box.Boxes)
            {
                var foundWord = GetCssBoxWord(childBox, location, ref before);
                if (foundWord != null)
                    return foundWord;
            }
        }

        return null;
    }

    private static CssRect? GetCssBoxWord(CssLineBox lineBox, PointF location, ref CssRect? before)
    {
        foreach (var rects in lineBox.Rectangles)
        {
            foreach (var word in rects.Key.Words)
            {
                if (word.OwnerBox.Visibility != CssConstants.Visible)
                    continue;

                if (word.Rectangle.Contains(location))
                    return word;

                // Add the word spacing to the word, so a sentence has no holes in it when the mouse moves. That is only for
                // where no other word is: there is none between the two words of "well-known", and a wide one reaches over
                // several words.
                if (WithSpace(word, word.Line ?? lineBox).Contains(location) && IsCloser(word, before, location))
                    before = word;
            }
        }

        return null;
    }

    /// <summary>The word of a line that is closest to a point beside all of them, or between two. Null if the point is above or below one.</summary>
    public static CssRect? GetWordBeside(CssLineBox line, PointF location)
    {
        CssRect? closest = null;
        foreach (CssRect word in line.Words)
        {
            if (IsCloser(word, closest, location))
                closest = word;
        }

        return closest is not null && DistanceTo(closest, location) >= 0 ? closest : null;
    }

    /// <summary>Whether a point is closer to a word than to another one, or as close, and the other one is a kept line break that takes no room.</summary>
    private static bool IsCloser(CssRect word, CssRect? other, PointF location)
    {
        if (other is null)
            return true;

        double closer = DistanceTo(other, location) - DistanceTo(word, location);
        return closer > .01 || (closer > -.01 && other.Extent == 0);
    }

    /// <summary>How far a point is from a word, along its line. Less than 0 between the ends of the word.</summary>
    private static double DistanceTo(CssRect word, PointF location)
    {
        double offset = word.OffsetOf(location);
        return Math.Max(-offset, offset - word.Extent);
    }

    /// <summary>
    /// The place of a word and of the space after it. That is at its right, or in a vertical line below it, and above it if the
    /// line goes up. On a line that runs from right to left it is on the other side, and on one with text in both directions it
    /// can be on either side.
    /// </summary>
    private static RectangleF WithSpace(CssRect word, CssLineBox line)
    {
        RectangleF place = word.Rectangle;
        float space = (float)word.OwnerBox.ActualWordSpacing;
        float before = line.IsReordered || line.IsRightToLeft ? space : 0, after = line.IsReordered || !line.IsRightToLeft ? space : 0;
        return word.Vertical switch
        {
            null => place with { X = place.X - before, Width = before + place.Width + after },
            { RotationDeg: < 0 } => place with { Y = place.Y - after, Height = before + place.Height + after },
            _ => place with { Y = place.Y - before, Height = before + place.Height + after },
        };
    }

    /// <summary>
    /// The word closest to a point between or beside vertical lines, on the line closest to it. Null where the text is not
    /// vertical.
    /// </summary>
    public static CssRect? GetNearestVerticalWord(CssBox box, PointF location)
    {
        foreach (CssBox child in box.Boxes)
        {
            if (GetNearestVerticalWord(child, location) is { } inner)
                return inner;
        }

        if (!CssBoxProperties.IsVerticalWritingMode(box.WritingMode) || !box.Bounds.Contains(location))
            return null;

        CssRect? nearest = null;
        (double ToLine, double AlongLine) distance = (double.MaxValue, 0);
        Search(box);
        return nearest;

        void Search(CssBox within)
        {
            foreach (CssLineBox line in within.LineBoxes)
            {
                foreach (CssRect word in line.Words)
                {
                    if (word.Vertical is null)
                        continue;

                    var toWord = (Math.Max(0, Math.Max(word.Left - location.X, location.X - word.Right)), Math.Max(0, DistanceTo(word, location)));
                    if (toWord.CompareTo(distance) < 0)
                        (nearest, distance) = (word, toWord);
                }
            }

            foreach (CssBox child in within.Boxes)
                Search(child);
        }
    }

    public static CssLineBox GetCssLineBoxByWord(CssRect word)
    {
        var box = word.OwnerBox;
        while (box.LineBoxes.Count == 0)
            box = box.ParentBox ?? throw new InvalidOperationException("Word is not inside a box with line boxes.");

        foreach (var lineBox in box.LineBoxes)
        {
            foreach (var lineWord in lineBox.Words)
            {
                if (lineWord == word)
                    return lineBox;
            }
        }

        return box.LineBoxes[0];
    }

    public static string GetSelectedPlainText(CssBox root)
    {
        var sb = new StringBuilder();
        var lastWordIndex = GetSelectedPlainText(sb, root);
        return sb.ToString(0, lastWordIndex).Trim();
    }

    public static string GenerateHtml(CssBox? root, HtmlGenerationStyle styleGen = HtmlGenerationStyle.Inline, bool onlySelected = false)
    {
        var sb = new StringBuilder();

        if (root != null)
        {
            Dictionary<CssBox, bool>? selectedBoxes = null;
            CssBox? selectionRoot = null;

            if (onlySelected)
            {
                selectedBoxes = CollectSelectedBoxes(root);
                selectionRoot = GetSelectionRoot(root, selectedBoxes);
            }

            WriteHtml(sb, root, styleGen, selectedBoxes, selectionRoot);
        }

        return sb.ToString();
    }

    private static int GetSelectedPlainText(StringBuilder sb, CssBox box, bool isInField = false)
    {
        int lastWordIndex = 0;
        bool isField = IsFormField(box);
        foreach (var boxWord in box.Words)
        {
            // append the text of selected word (handle partial selected words), unless it is not painted
            if (boxWord.Selected && box.Visibility == CssConstants.Visible)
            {
                sb.Append(GetSelectedWord(boxWord, true));
                lastWordIndex = sb.Length;
            }
        }

        // the space between two boxes, which has no word, unlike a no-break space or white space that is kept
        if (box.Boxes.Count < 1 && box.Words.Count < 1 && box.Text.Length > 0 && box.Text.Span.IsWhiteSpace())
            sb.Append(' ');

        // deep traversal
        if (box.Display != CssConstants.None)
        {
            foreach (var childBox in box.Boxes)
            {
                var innerLastWordIdx = GetSelectedPlainText(sb, childBox, isInField || isField);
                lastWordIndex = Math.Max(lastWordIndex, innerLastWordIdx);
            }
        }

        if (sb.Length <= 0)
            return lastWordIndex;

        // convert hr to line of dashes
        if (box.HtmlTag != null && box.HtmlTag.Name == "hr")
        {
            if (sb.Length > 1 && sb[^1] != '\n')
                sb.AppendLine();

            sb.AppendLine(new string('-', 80));
        }

        // The blocks in a form field are none of the page. Its text is in the line that the field is in.
        if (isInField)
            return lastWordIndex;

        // new line for css block
        if (box.Display == CssConstants.Block || box.Display == CssConstants.ListItem || box.Display == CssConstants.TableRow
            || (isField && box.Display == "flex"))
        {
            if (!(box.IsBrElement && sb.Length > 1 && sb[^1] == '\n'))
                sb.AppendLine();
        }

        // space between table cells
        if (box.Display == CssConstants.TableCell)
            sb.Append(' ');

        // paragraphs has additional newline for nice formatting
        if (box.HtmlTag != null && box.HtmlTag.Name == "p")
        {
            int newlines = 0;

            for (int i = sb.Length - 1; i >= 0 && char.IsWhiteSpace(sb[i]); i--)
                newlines += sb[i] == '\n' ? 1 : 0;

            if (newlines < 2)
                sb.AppendLine();
        }

        return lastWordIndex;
    }

    private static Dictionary<CssBox, bool> CollectSelectedBoxes(CssBox root)
    {
        var selectedBoxes = new Dictionary<CssBox, bool>();
        var maybeBoxes = new Dictionary<CssBox, bool>();

        CollectSelectedBoxes(root, selectedBoxes, maybeBoxes);

        return selectedBoxes;
    }

    private static bool CollectSelectedBoxes(CssBox box, Dictionary<CssBox, bool> selectedBoxes, Dictionary<CssBox, bool> maybeBoxes)
    {
        bool isInSelection = false;

        foreach (var word in box.Words)
        {
            if (!word.Selected)
                continue;

            selectedBoxes[box] = true;

            foreach (var maybeTag in maybeBoxes)
                selectedBoxes[maybeTag.Key] = maybeTag.Value;

            maybeBoxes.Clear();
            isInSelection = true;
        }

        foreach (var childBox in box.Boxes)
        {
            var childInSelection = CollectSelectedBoxes(childBox, selectedBoxes, maybeBoxes);
            if (childInSelection)
            {
                selectedBoxes[box] = true;
                isInSelection = true;
            }
        }

        if (box.HtmlTag != null && selectedBoxes.Count > 0)
            maybeBoxes[box] = true;

        return isInSelection;
    }

    private static CssBox GetSelectionRoot(CssBox root, Dictionary<CssBox, bool> selectedBoxes)
    {
        var selectionRoot = root;
        var selectionRootRun = root;

        while (true)
        {
            bool foundRoot = false;
            CssBox? selectedChild = null;

            foreach (var childBox in selectionRootRun.Boxes)
            {
                if (!selectedBoxes.ContainsKey(childBox))
                    continue;

                if (selectedChild != null)
                {
                    foundRoot = true;
                    break;
                }

                selectedChild = childBox;
            }

            if (foundRoot || selectedChild == null)
                break;

            selectionRootRun = selectedChild;

            // the actual selection root must be a box with html tag
            if (selectionRootRun.HtmlTag != null)
                selectionRoot = selectionRootRun;
        }

        // if the selection root doesn't contained any named boxes in it then we must go one level up, otherwise we will miss the selection root box formatting
        if (ContainsNamedBox(selectionRoot))
            return selectionRoot;

        // The tree root has no parent to go up to; it then stays the selection root.
        selectionRootRun = selectionRoot.ParentBox;
        while (selectionRootRun is { ParentBox: not null, HtmlTag: null })
            selectionRootRun = selectionRootRun.ParentBox;

        if (selectionRootRun?.HtmlTag != null)
            selectionRoot = selectionRootRun;

        return selectionRoot;
    }

    private static bool ContainsNamedBox(CssBox box)
    {
        foreach (var childBox in box.Boxes)
        {
            if (childBox.HtmlTag != null || ContainsNamedBox(childBox))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="box"/> is an <c>input</c>, a <c>select</c> or a <c>textarea</c>. The renderer arranges what is in them.
    /// </summary>
    private static bool IsFormField(CssBox box) => box.HtmlTag?.Name.ToLowerInvariant() is "input" or "select" or "textarea";

    private static void WriteHtml(StringBuilder sb, CssBox box, HtmlGenerationStyle styleGen, Dictionary<CssBox, bool>? selectedBoxes, CssBox? selectionRoot)
    {
        if (box is PlaceholderBox or SvgCopiesBox || (box.HtmlTag != null && selectedBoxes != null && !selectedBoxes.ContainsKey(box)))
            return;

        bool isPage = selectedBoxes == null;
        if (isPage && box is GeneratedBox)
            return;

        if (box.HtmlTag != null)
        {
            if (box.HtmlTag.Name != "link" || !box.HtmlTag.Attributes.TryGetValue("href", out string? value) ||
                (!value.StartsWith("property", StringComparison.Ordinal) && !value.StartsWith("method", StringComparison.Ordinal)))
            {
                WriteHtmlTag(sb, box, styleGen);
                if (box == selectionRoot)
                    sb.Append("<!--StartFragment-->");
            }

            if (styleGen == HtmlGenerationStyle.InHeader && box.HtmlTag.Name == "html")
            {
                sb.AppendLine("<head>");
                WriteStylesheet(sb, ((IHtmlContainerInt)box.ContainerInt).StyleSet);
                sb.AppendLine("</head>");
            }

            // The text that a field shows is in a box of its own. Its element has no place for one, and has it as the value.
            if (isPage && box.HtmlTag.IsSingle)
                return;
        }

        if (box.Words.Count > 0)
        {
            foreach (var word in box.Words)
            {
                if (selectedBoxes == null || word.Selected)
                {
                    var wordText = GetSelectedWord(word, selectedBoxes != null);
                    sb.Append(EncodeText(box, wordText));
                }
            }
        }
        else if (isPage)
        {
            // Nothing that is hidden is made into words, and neither is the space between two elements.
            sb.Append(EncodeText(box, box.Text.ToString()));
        }

        foreach (var childBox in box.Boxes)
            WriteHtml(sb, childBox, styleGen, selectedBoxes, selectionRoot);

        if (box.HtmlTag != null && !box.HtmlTag.IsSingle)
        {
            if (box == selectionRoot)
                sb.Append("<!--EndFragment-->");
            sb.Append($"</{box.HtmlTag.Name}>");
        }
    }

    /// <summary>
    /// The text of <paramref name="box"/> as it stands in HTML. In a style sheet or a script nothing is escaped, as nothing in there is markup. That is
    /// not so in those of an SVG.
    /// </summary>
    private static string EncodeText(CssBox box, string text) =>
        box.ParentBox?.SourceElement is { } element && HtmlSerializer.IsRawTextElement(element.LocalName, element.NamespaceUri)
            ? text
            : WebUtility.HtmlEncode(text);

    private static void WriteHtmlTag(StringBuilder sb, CssBox box, HtmlGenerationStyle styleGen)
    {
        if (box.HtmlTag == null)
            throw new InvalidOperationException("Only a box with an HTML tag is written as a tag.");

        sb.Append($"<{box.HtmlTag.Name}");

        // Preserve authored inline declarations. Stylesheet rules remain represented by
        // their class/id attributes; the renderer no longer maintains a second selector
        // index solely for HTML serialization.
        var tagStyles = new Dictionary<string, string>();

        // The tags in an SVG have got the colours that they are painted in. The page may say something else.
        var attributes = box.SourceElement is { } element && element.NamespaceUri == DomNamespaces.Svg
            ? element.Attributes.Values.ToDictionary(static attribute => attribute.QualifiedName, static attribute => attribute.Value)
            : box.HtmlTag.Attributes;
        if (attributes.Count > 0)
        {
            sb.Append(' ');
            foreach (var att in attributes)
            {
                // handle image tags by inserting the image using base64 data
                if (styleGen == HtmlGenerationStyle.Inline && att.Key == HtmlConstants.Style)
                {
                    var declarations = new CssParser().ParseDeclarations(att.Value);
                    foreach (var declaration in declarations.Declarations)
                        tagStyles[declaration.Name] = declaration.Value.Text;
                }
                else
                {
                    sb.Append($"{att.Key}=\"{WebUtility.HtmlEncode(att.Value)}\" ");
                }
            }

            sb.Remove(sb.Length - 1, 1);
        }

        // if inline style insert the style tag with all collected style properties
        if (styleGen == HtmlGenerationStyle.Inline && tagStyles.Count > 0)
        {
            sb.Append(" style=\"");
            foreach (var style in tagStyles)
                sb.Append($"{style.Key}: {WebUtility.HtmlEncode(style.Value)}; ");
            sb.Remove(sb.Length - 1, 1);
            sb.Append('"');
        }

        sb.Append(box.HtmlTag.IsSingle ? "/>" : ">");
    }

    private static void WriteStylesheet(StringBuilder sb, HtmlStyleSet styleSet)
    {
        sb.AppendLine("<style type=\"text/css\">");
        sb.AppendLine(CssSerializer.Serialize(styleSet.StyleSheet));
        sb.AppendLine("</style>");
    }

    private static string GetSelectedWord(CssRect rect, bool selectedText)
    {
        if (rect.Text == null)
            return string.Empty;

        if (selectedText && rect.SelectedStartIndex > -1 && rect.SelectedEndIndexOffset > -1)
        {
            return rect.Text[rect.SelectedStartIndex..rect.SelectedEndIndexOffset];
        }
        else if (selectedText && rect.SelectedStartIndex > -1)
        {
            return string.Concat(rect.Text.AsSpan(rect.SelectedStartIndex), rect.HasSpaceAfter ? " " : "");
        }
        else if (selectedText && rect.SelectedEndIndexOffset > -1)
        {
            return rect.Text[..rect.SelectedEndIndexOffset];
        }
        else
        {
            var whitespaceBefore = rect.OwnerBox.Words[0] == rect ? LayoutBoxUtils.IsBoxHasWhitespace(rect.OwnerBox) : rect.HasSpaceBefore;
            return (whitespaceBefore ? " " : "") + rect.Text + (rect.HasSpaceAfter ? " " : "");
        }
    }
}
