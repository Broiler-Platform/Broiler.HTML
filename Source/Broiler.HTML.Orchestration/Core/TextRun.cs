using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using Broiler.CSS;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Core;

/// <summary>Text that runs against the text around it, as a phrase in Hebrew on an English line, or a number in that phrase.</summary>
/// <param name="First">The word that the text starts with.</param>
/// <param name="Last">The word that it ends with.</param>
/// <param name="Leftmost">The word that is seen at its left.</param>
/// <param name="Rightmost">The word that is seen at its right.</param>
/// <param name="IsRightToLeft">Whether it runs from right to left, and the text around it from left to right.</param>
internal readonly record struct TextRun(CssRect First, CssRect Last, CssRect Leftmost, CssRect Rightmost, bool IsRightToLeft)
{
    /// <summary>The texts that run against what is around them and that <paramref name="word"/> is in, from the outside in.</summary>
    internal static List<TextRun> Around(CssRect word)
    {
        var runs = new List<TextRun>();
        if (LineOf(word) is not { IsReordered: true } line)
            return runs;

        List<CssRect> words = line.Words;
        int at = words.IndexOf(word);
        bool isRightToLeft = line.IsRightToLeft;
        while (true)
        {
            (int first, int count) = PartAround(words, at, isRightToLeft);

            // The word runs as the text around it. Or that text is in neither order: something has moved a word of it.
            if (count == 1 ? StartsAtRight(word) == isRightToLeft : runs.Count > 0 && count == words.Count)
                return runs;

            words = words.GetRange(first, count);
            at -= first;
            isRightToLeft = !isRightToLeft;

            List<CssRect> seen = [.. words];
            seen.Sort(static (one, other) => MiddleOf(one).CompareTo(MiddleOf(other)));
            runs.Add(new TextRun(words[0], words[^1], seen[0], seen[^1], isRightToLeft));
            if (count == 1)
                return runs;
        }
    }

    /// <summary>
    /// The smallest part of some text that the word <paramref name="at"/> is in and that is between two places where all that
    /// comes before in the text is seen before the rest of it, too.
    /// </summary>
    private static (int First, int Count) PartAround(List<CssRect> words, int at, bool isRightToLeft)
    {
        // How close to the start of the text the words from here on are seen.
        var closest = new double[words.Count + 1];
        closest[^1] = double.MaxValue;
        for (int i = words.Count - 1; i >= 0; i--)
            closest[i] = Math.Min(closest[i + 1], FromStart(words[i]));

        int first = 0;
        double farthest = double.MinValue;
        for (int i = 0; ; i++)
        {
            if (farthest <= closest[i])
            {
                if (i > at)
                    return (first, i - first);

                first = i;
            }

            farthest = Math.Max(farthest, FromStart(words[i]));
        }

        double FromStart(CssRect word) => isRightToLeft ? -MiddleOf(word) : MiddleOf(word);
    }

    /// <summary>The word at the left or the right of <paramref name="word"/>, if there is no space between them.</summary>
    internal static CssRect? NextTo(CssRect word, bool left)
    {
        double side = SideOf(word, left);
        return LineOf(word)?.Words.Find(other => other != word && other.Extent > 0 && Math.Abs(SideOf(other, !left) - side) < .1);

        static double SideOf(CssRect word, bool left) => MiddleOf(word) + (left ? -word.Extent / 2 : word.Extent / 2);
    }

    /// <summary>Whether the text of a word starts at its right, as in Hebrew and Arabic.</summary>
    /// <remarks>Layout cuts words so that each runs one way, but does not keep which one.</remarks>
    internal static bool StartsAtRight(CssRect word)
    {
        if (LineOf(word) is not { } line)
            return false;

        // Such a word is drawn from its last character to its first one. Only letters are not: a font has them in that order.
        if (word.DrawnText != word.Text)
            return true;

        // All characters in a <bdo> run one way.
        for (CssBox? box = word.OwnerBox; box is not null; box = box.ParentBox)
        {
            if (box.UnicodeBidi?.EndsWith("override", StringComparison.OrdinalIgnoreCase) == true)
                return box.Direction == CssConstants.Rtl;
            if (box == line.OwnerBox || box.UnicodeBidi is not (null or "normal"))
                break;
        }

        foreach (Rune character in (word.Text ?? "").EnumerateRunes())
        {
            switch (BidiCharacters.ClassOf(character.Value))
            {
                case BidiClass.R or BidiClass.AL:
                    return true;
                case BidiClass.L or BidiClass.EN or BidiClass.AN:
                    return false;
            }
        }

        // A dash or a picture runs as the text around it does.
        int at = line.Words.IndexOf(word);
        return at > 0 ? MiddleOf(line.Words[at - 1]) > MiddleOf(word)
            : line.Words.Count > 1 ? MiddleOf(word) > MiddleOf(line.Words[1])
            : line.IsRightToLeft;
    }

    internal static bool AreOnOneLine(CssRect word, CssRect other) => LineOf(word) == LineOf(other);

    // The pieces that layout cuts the words of a vertical line into do not know their line.
    private static CssLineBox? LineOf(CssRect word) => word.Line ?? (word.Vertical is null ? null : DomUtils.GetCssLineBoxByWord(word));

    /// <summary>Where the middle of a word is along its line, from left to right.</summary>
    private static double MiddleOf(CssRect word) => (word.Extent / 2) - word.OffsetOf(PointF.Empty);
}
