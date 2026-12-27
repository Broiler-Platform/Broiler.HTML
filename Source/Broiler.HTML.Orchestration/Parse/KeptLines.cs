using System;
using Broiler.CSS;
using HtmlConstants = Broiler.HTML.Core.Utils.HtmlConstants;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Makes a <c>&lt;br&gt;</c> of each line break in preformatted text, as they do the same (CSS Text 3 §5.1), where the width of a box depends on
/// the text.
/// </summary>
/// <remarks>
/// Layout breaks such a text itself, but measures it as if it were one line. So a column with the numbers beside some code was as wide as all numbers
/// in a row, and a bubble in a chat as wide as the window. With a line break each line gets a box of its own, which takes time. So a text stays as it
/// is where the width is given, and if it is very long.
/// </remarks>
internal static class KeptLines
{
    /// <summary>The most lines that a text may have. This many take about 0.2 seconds.</summary>
    private const int MostLines = 1000;

    /// <param name="isMeasured">Whether the width of the box depends on what is in it.</param>
    public static void Break(CssBox box, bool isMeasured = false)
    {
        // This differs from "pre-wrap" only at the end of a full line. Layout does not know it, and would keep neither blanks nor lines.
        if (box.WhiteSpace == "break-spaces")
            box.WhiteSpace = CssConstants.PreWrap;

        bool holdsItems = LayoutTreeBuilder.HoldsItems(box);
        foreach (var child in box.Boxes)
        {
            if (!LayoutTreeBuilder.IsNeverShown(child))
                Break(child, IsMeasured(child, isMeasured || holdsItems));
        }

        if (!box.Boxes.Exists(HasLines))
            return;

        var children = box.Boxes.ToArray();
        box.Boxes.Clear();
        for (int i = 0; i < children.Length; i++)
        {
            if (HasLines(children[i]) && (isMeasured || IsAtStart(i) || IsBeforeBreak(i)))
                AddLines(box, children[i]);
            else
                box.Boxes.Add(children[i]);
        }

        // A text of nothing but line breaks may stand between two blocks. Layout makes one line too many of it if nothing is before it.
        bool IsAtStart(int index) => children[index].Text.Span.IsWhiteSpace() && !(index == 0 ? box : children[index - 1]).IsInline;

        // To layout a <br> behind a text ends the last line of that, even if the line has been ended already. It makes an empty one then.
        bool IsBeforeBreak(int index) => EndsLine(children[index]) && index + 1 < children.Length && children[index + 1].IsBrElement;
    }

    /// <summary>Whether a text ends with a line break, so that there is nothing on the line behind it.</summary>
    public static bool EndsLine(CssBox text) => KeepsLines(text) && text.Text.Span is [.., '\n'];

    private static bool HasLines(CssBox text) => KeepsLines(text) && text.Text.Span.Count('\n') is > 0 and <= MostLines;

    private static bool KeepsLines(CssBox text) => text.WhiteSpace is CssConstants.Pre or CssConstants.PreWrap or "pre-line";

    private static bool IsMeasured(CssBox box, bool isInMeasured)
    {
        if (box.Width is not (null or "" or CssConstants.Auto))
            return box.Width.Contains("-content", StringComparison.OrdinalIgnoreCase) || (isInMeasured && box.Width.Contains('%'));

        return isInMeasured || box.Float != CssConstants.None || box.Position is CssConstants.Absolute or CssConstants.Fixed
            || LayoutTreeBuilder.IsAtomicInlineLevel(box) || box.Display == CssConstants.TableCell || box.IsRenderedLegend;
    }

    private static void AddLines(CssBox parent, CssBox text)
    {
        var rest = text.Text;
        for (int end; (end = rest.Span.IndexOf('\n')) >= 0; rest = rest[(end + 1)..])
        {
            CssBoxHelper.CreateBox(parent, text.BaseUrl).Text = rest[..end];
            CssBoxHelper.CreateBox(parent, text.BaseUrl, new HtmlTag(HtmlConstants.Br, isSingle: true));
        }

        CssBoxHelper.CreateBox(parent, text.BaseUrl).Text = rest;
    }
}
