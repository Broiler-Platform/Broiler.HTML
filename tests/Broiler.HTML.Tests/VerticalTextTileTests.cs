namespace Broiler.HTML.Tests;

/// <summary>
/// Text in a vertical writing mode runs down the page across the tiles it is painted in, and no part of a
/// letter is missing where two of them meet.
/// </summary>
/// <remarks>
/// A tile skips a run of text that lies wholly above or below it, and took every run to be about a line
/// tall. A turned run is as tall as it is long, so a tile further down skipped the end of a word.
/// </remarks>
public sealed class VerticalTextTileTests
{
    /// <summary>
    /// A right-to-left word in a vertical span is drawn as one turned run, unlike Latin text, whose letters
    /// are placed one by one.
    /// </summary>
    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public void A_Vertical_Word_Is_Whole_Where_Tiles_Meet(string mode)
    {
        const string word = "\u05E2\u05D1\u05E8\u05D9\u05EA";
        for (int top = 0; top < 60; top += 4)
        {
            TiledPaint.AssertSeamless(
                $"<div style=\"margin-top:{top}px;font:22px sans-serif\"><span style=\"writing-mode:{mode}\">{word}{word} {word}</span></div>", 200, 280);
        }
    }
}
