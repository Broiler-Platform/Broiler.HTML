using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.CSS;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Takes the blanks out of the text of a page that do not show, and makes words of the rest (CSS Text 3 §4.1). Of several blanks the first one
/// counts, and none does at the beginning or the end of a line.
/// </summary>
/// <remarks>
/// That goes for all the text between two blocks or line breaks, in whichever elements it is, and past what is not on its lines: hidden
/// elements, floats and positioned boxes. Each text was looked at by itself before. So there were two blanks in <c>one &lt;b&gt; two&lt;/b&gt;</c>, and none
/// in <c>&lt;b&gt;one&lt;/b&gt; &lt;script&gt;&lt;/script&gt;&lt;b&gt;two&lt;/b&gt;</c>.
/// </remarks>
internal sealed class Blanks
{
    /// <summary>The texts that have nothing left in them.</summary>
    private readonly HashSet<CssBox> _empty = [];

    /// <summary>The texts that have lost a blank at their end, which gets a box of its own behind them.</summary>
    private readonly HashSet<CssBox> _cut = [];

    /// <summary>The last text, as long as it ends with a blank. That goes if nothing else comes on the line.</summary>
    private CssBox? _open;

    private bool _isBehindBlank = true;

    private Blanks()
    {
    }

    public static void Collapse(CssBox root)
    {
        var blanks = new Blanks();
        blanks.GoInside(root);
        foreach (var parent in blanks._empty.Concat(blanks._cut).Select(static text => text.ParentBox!).ToHashSet())
        {
            var children = parent.Boxes.ToArray();
            parent.Boxes.Clear();
            foreach (var child in children)
            {
                if (blanks._empty.Contains(child))
                    continue;

                parent.Boxes.Add(child);
                if (!blanks._cut.Contains(child))
                    continue;

                // The blank behind the triangle of a summary is as little in the page as the triangle.
                var blank = child is GeneratedBox made ? GeneratedBox.Create(parent, child.BaseUrl, isMarker: made.IsMarker) : CssBoxHelper.CreateBox(parent, child.BaseUrl);
                blank.Text = " ".AsMemory();
            }
        }
    }

    /// <summary>Goes through a box that has lines of its own, and comes back to the line that it is in.</summary>
    private void GoInside(CssBox box)
    {
        var (open, isBehindBlank) = (_open, _isBehindBlank);
        (_open, _isBehindBlank) = (null, true);
        GoThrough(box);
        End();
        (_open, _isBehindBlank) = (open, isBehindBlank);
    }

    private void GoThrough(CssBox box)
    {
        foreach (var child in box.Boxes)
        {
            if (LayoutTreeBuilder.IsNeverShown(child))
                continue;

            if (!child.Text.IsEmpty)
            {
                Add(child);
            }
            else if (child.Float != CssConstants.None || child.Position is CssConstants.Absolute or CssConstants.Fixed)
            {
                // It is not on this line, which goes on around it.
                GoInside(child);
            }
            else if (child.IsBrElement)
            {
                End();
            }
            else if (!child.IsInline)
            {
                End();
                GoInside(child);
            }
            else if (child.Words.Count > 0 || LayoutTreeBuilder.IsAtomicInlineLevel(child))
            {
                GoInside(child);
                if (child.Words.Count == 0)
                    CutBlankOff();
                GoOn();
            }
            else
            {
                GoThrough(child);
            }
        }
    }

    private void Add(CssBox text)
    {
        if (text.WhiteSpace is CssConstants.Pre or CssConstants.PreWrap)
        {
            GoOn();
            text.ParseToWords();
            return;
        }

        if (IsBeforeLegend(text) && text.Text.Span.IsWhiteSpace())
        {
            _empty.Add(text);
            return;
        }

        var content = text.Text;
        bool keepsLines = text.WhiteSpace == "pre-line";
        if (_isBehindBlank)
            content = content[^content.Span.TrimStart(BlanksOf(keepsLines)).Length..];
        if (content.IsEmpty)
        {
            _empty.Add(text);
            return;
        }

        GoOn();
        text.Text = content;
        text.ParseToWords();
        if (BlanksOf(keepsLines).Contains(content.Span[^1]))
            (_open, _isBehindBlank) = (text, true);
    }

    /// <summary>
    /// Whether <paramref name="text"/> stands right in front of the legend of a fieldset. A fieldset has a legend only if that is the first box
    /// in it, so spaces of any kind go there, a no-break space too.
    /// </summary>
    private static bool IsBeforeLegend(CssBox text)
    {
        var parent = text.ParentBox!;
        if (parent.HtmlTag?.Name != "fieldset")
            return false;

        int next = parent.Boxes.IndexOf(text) + 1;
        return next < parent.Boxes.Count && parent.Boxes[next].HtmlTag?.Name == "legend";
    }

    private static ReadOnlySpan<char> BlanksOf(bool keepsLines) => keepsLines ? " \t" : " \t\n\r";

    private static ReadOnlyMemory<char> WithoutLastBlank(CssBox text) =>
        text.Text[..text.Text.Span.TrimEnd(BlanksOf(text.WhiteSpace == "pre-line")).Length];

    /// <summary>Something else is on the line, so that the blank before it shows.</summary>
    private void GoOn() => (_open, _isBehindBlank) = (null, false);

    /// <summary>
    /// Gives the last blank a box of its own. Where a line shall be as wide as what is on it, layout leaves the blank behind the last word out. That
    /// is right at the end of the line, but not in front of an icon, which has no words.
    /// </summary>
    private void CutBlankOff()
    {
        if (_open is not { Words.Count: > 0 } text)
            return;

        text.Text = WithoutLastBlank(text);
        text.ParseToWords();
        _cut.Add(text);
    }

    private void End()
    {
        if (_open is { } text)
        {
            text.Text = WithoutLastBlank(text);
            if (text.Text.IsEmpty)
                _empty.Add(text);
            else
                text.ParseToWords();
        }

        (_open, _isBehindBlank) = (null, true);
    }
}
