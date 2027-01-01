using System.Collections.Generic;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Core;

/// <summary>The edge of a character, where a selection can start or end.</summary>
/// <param name="Word">The word that the character is in.</param>
/// <param name="Index">How many characters of the word are before the edge, or -1 if all of the word is selected.</param>
/// <param name="Offset">How far the edge is from the left of the word, or -1 if all of it is selected.</param>
internal readonly record struct SelectionEdge(CssRect Word, int Index, double Offset)
{
    /// <summary>All of a word.</summary>
    internal static SelectionEdge Of(CssRect word) => new(word, -1, -1);

    /// <summary>The start or the end of the text of a word. A picture is selected as a whole.</summary>
    internal static SelectionEdge At(CssRect word, bool isEnd) => word.Text is { } text
        ? new(word, isEnd ? text.Length : 0, isEnd == TextRun.StartsAtRight(word) ? 0 : word.Extent)
        : Of(word);
}

/// <summary>Where a drag of the mouse starts or ends.</summary>
/// <remarks>
/// An edge can be more than one place in the text. At the left of a Hebrew phrase on an English line, that phrase ends, and the
/// text before it ends there, too. A selection is between two places in the innermost text that both of its ends are in. So a
/// drag over an English line with such a phrase selects all that the mouse goes over, and so does one within the phrase.
/// </remarks>
internal sealed class SelectionPoint
{
    private readonly List<TextRun> _runs;

    // Where it is on its line, and then in each of the runs. Null where it is in the middle of one that is further inside.
    private readonly SelectionEdge?[] _edges;

    /// <summary>A place in the text of a word, wherever that is seen.</summary>
    internal SelectionPoint(SelectionEdge edge)
    {
        _runs = TextRun.Around(edge.Word);
        _edges = new SelectionEdge?[_runs.Count + 1];
        _edges[^1] = edge;
    }

    /// <summary>The edge of a character, where it is seen.</summary>
    internal static SelectionPoint At(SelectionEdge edge)
    {
        var point = new SelectionPoint(edge);
        CssRect word = edge.Word;
        if (edge.Index != 0 && edge.Index != word.Text?.Length)
            return point;

        // Without a space between two words, it is the edge of both. Then the one that is further inside knows both places.
        bool isAtLeft = (edge.Index == 0) != TextRun.StartsAtRight(word);
        if (TextRun.NextTo(word, isAtLeft) is { } next)
        {
            var other = new SelectionPoint(SelectionEdge.At(next, isEnd: isAtLeft != TextRun.StartsAtRight(next)));
            if (other._runs.Count > point._runs.Count)
                (point, word, isAtLeft) = (other, next, !isAtLeft);
        }

        for (int i = point._runs.Count - 1; i >= 0; i--)
        {
            TextRun run = point._runs[i];
            if (word != (isAtLeft ? run.Leftmost : run.Rightmost))
                break;

            point._edges[i] = isAtLeft == run.IsRightToLeft ? SelectionEdge.At(run.First, isEnd: false) : SelectionEdge.At(run.Last, isEnd: true);
        }

        return point;
    }

    /// <summary>The place where a selection starts or ends that has its other end at <paramref name="other"/>.</summary>
    internal SelectionEdge EdgeTowards(SelectionPoint other)
    {
        int common = 0;
        while (common < _runs.Count && common < other._runs.Count && _runs[common] == other._runs[common])
            common++;

        return _edges[common] ?? _edges[^1]!.Value;
    }
}
