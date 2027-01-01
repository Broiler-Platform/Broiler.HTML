using System.Drawing;
using System.Globalization;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Dragging the mouse over text selects what is between two edges of characters: the one closest to where the mouse goes down,
/// and the one closest to where it gets to. That is so in browsers, for each character of a word, whatever follows the word,
/// and however wide the spaces are.
/// </summary>
/// <remarks>
/// The end of a word, as wide as a space, stood for the whole word. And the beginning of a word that follows another one
/// without a space, as after a hyphen, stood for the end of that one. With a wide <c>word-spacing</c>, both were most of the
/// text. A character that the mouse went down on was selected if it moved on to the right, and was not if it moved to the left.
/// </remarks>
public sealed class CharacterSelectionTests
{
    private static readonly string[] Texts =
    [
        "abcd efg hi",
        "ab-cd-ef gh",
        "abc<b>def</b>gh <i>ij</i>",
        "ab<span style=\"display: inline-block\">cd ef</span> gh",
        "<span style=\"word-break: break-all\">abcde fg</span>",
        "<span style=\"white-space: pre\">abc  de f</span>",
        "漢字 仮名",
        "😀😀 😀",
    ];

    public static TheoryData<string> AllTexts => [.. Texts];

    [Theory]
    [MemberData(nameof(AllTexts))]
    public void Every_Character_Can_Be_Selected(string text) => AssertSelectable(text, "normal");

    [Theory]
    [InlineData("10px")]
    [InlineData("100px")]
    [InlineData("-4px")]
    public void Every_Character_Can_Be_Selected_With_Any_Word_Spacing(string wordSpacing)
    {
        foreach (string text in Texts)
            AssertSelectable(text, wordSpacing);
    }

    /// <summary>The space after a letter belongs to it, as in Chrome.</summary>
    [Theory]
    [InlineData(10)]
    [InlineData(-4)]
    public void Every_Character_Can_Be_Selected_With_Any_Letter_Spacing(int letterSpacing)
    {
        foreach (string text in Texts)
            AssertSelectable(text, "normal", letterSpacing);
    }

    /// <summary>A space that is narrower than nothing takes nothing away from the word before it.</summary>
    [Fact]
    public void Every_Character_Can_Be_Selected_Where_Words_Overlap()
    {
        // In a monospace font, the space is as wide as any character.
        float space;
        using (var container = Layout("a", "normal"))
            space = Assert.Single(Characters(container)).Place.Width;

        string wordSpacing = FormattableString.Invariant($"{-space - 4}px");
        AssertSelectable("abc def", wordSpacing);

        // At the very end of the line, there is no space that could hold the mouse.
        using var line = Layout("ab c", wordSpacing);
        var characters = Characters(line);
        Assert.Equal("abc", Drag(line, At(characters[0], .1f), At(characters[2], 1)));
    }

    /// <summary>In a space, the mouse is after the word before it, and not after another one that is less than a space away.</summary>
    [Theory]
    [InlineData("normal")]
    [InlineData("100px")]
    public void A_Space_Belongs_To_The_Word_Before_It(string wordSpacing)
    {
        using var container = Layout("ab-cd<b>ef</b> gh", wordSpacing);
        var characters = Characters(container);

        Assert.Equal("ab-cdef", Drag(container, At(characters[0], .1f), At(characters[6], 1.5f)));
    }

    /// <summary>The highlight shows how many of them are selected.</summary>
    [Theory]
    [InlineData("normal")]
    [InlineData("10px")]
    public void Spaces_That_Are_Kept_Can_Be_Selected_One_By_One(string wordSpacing)
    {
        using var container = Layout("<span style=\"white-space: pre\">ab    cd</span>", wordSpacing);
        var characters = Characters(container);
        var second = characters[3];

        Drag(container, At(characters[0], .1f), At(second, .4f));
        Assert.Equal(second.Place.Left, HighlightEnd(), 0.1f);

        Drag(container, At(characters[0], .1f), At(second, .6f));
        Assert.Equal(second.Place.Right, HighlightEnd(), 0.1f);

        float HighlightEnd() => container.CreateDisplayList().Items.OfType<FillRectItem>()
            .Where(static item => item.Color == BColor.FromArgb(0x69, 0x33, 0x99, 0xFF)).Max(static item => item.Bounds.Right);
    }

    /// <summary>A part of a text is copied as the page has it as well, and not in the letters that are shown.</summary>
    [Theory]
    [InlineData("font-variant: small-caps")]
    [InlineData("text-transform: uppercase")]
    [InlineData("text-transform: uppercase; word-break: break-all")]
    public void Letters_That_Are_Shown_Stand_For_Those_Of_The_Page(string style)
    {
        const string Text = "Abc de Fgh";
        using var container = Layout($"<span style=\"{style}\">{Text}</span>", "normal");
        var characters = Characters(container).Where(static character => !string.IsNullOrWhiteSpace(character.Text)).ToList();
        string letters = Text.Replace(" ", "");

        Assert.Equal(letters.ToUpperInvariant(), string.Concat(characters.Select(static character => character.Text)));
        for (int from = 0; from < letters.Length; from++)
        {
            for (int to = from + 1; to <= letters.Length; to++)
                Assert.Equal(letters[from..to], Drag(container, At(characters[from], .1f), At(characters[to - 1], .9f)));
        }
    }

    /// <summary>They are narrower than each of them by itself.</summary>
    [Fact]
    public void The_Last_Of_Joined_Letters_Can_Be_Selected()
    {
        using var container = Layout("العربية", "normal");
        var word = Assert.Single(container.CreateDisplayList().Items.OfType<DrawTextItem>());
        float middle = word.Bounds.Top + (word.Bounds.Height / 2);

        Assert.Equal(word.Text, Drag(container, new PointF(word.Bounds.Left + 1, middle), new PointF(word.Bounds.Right - 1, middle)));
    }

    /// <summary>Drags from both sides of the middle of each character of <paramref name="text"/> to places all over the text.</summary>
    private static void AssertSelectable(string text, string wordSpacing, int letterSpacing = 0)
    {
        using var container = Layout(text, wordSpacing, letterSpacing);
        var characters = Characters(container).Where(static character => !string.IsNullOrWhiteSpace(character.Text))
            .Select(character => (character.Text, Place: character.Place with { Width = character.Place.Width + letterSpacing })).ToList();

        // With each place goes the number of characters before the edge that is closest to it.
        List<(PointF Point, int Edge)> Places(float left, float right) =>
        [
            .. characters.Select((character, index) => (At(character, left), index)),
            .. characters.Select((character, index) => (At(character, right), index + 1)),
        ];

        foreach (var from in Places(.4f, .6f))
        {
            // If the mouse moves by up to 4 pixels only, it is a click, and the next one there a double click.
            foreach (var to in Places(.1f, .9f).Concat(Places(.4f, .6f)).Where(place => Math.Abs(place.Point.X - from.Point.X) > 4))
            {
                var between = characters[Math.Min(from.Edge, to.Edge)..Math.Max(from.Edge, to.Edge)];
                Assert.Equal(string.Concat(between.Select(static character => character.Text)), Drag(container, from.Point, to.Point));
            }
        }
    }

    private static HtmlContainer Layout(string text, string wordSpacing, int letterSpacing = 0)
    {
        if (wordSpacing != "normal")
            ControlWordSpacingTests.SkipUnlessTextIsSpaced();

        var container = new HtmlContainer { MaxSize = new SizeF(2000, 200) };
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><p style=\"font: 20px monospace; word-spacing: {wordSpacing}; letter-spacing: {letterSpacing}px\">{text}</p>");
        container.PerformLayout();
        return container;
    }

    /// <summary>The painted characters from left to right. Those of a word are equally wide in a monospace font.</summary>
    private static List<(string Text, RectangleF Place)> Characters(HtmlContainer container) =>
    [
        .. container.CreateDisplayList().Items.OfType<DrawTextItem>().OrderBy(static word => word.Bounds.Left).SelectMany(static word =>
        {
            int[] starts = StringInfo.ParseCombiningCharacters(word.Text);
            float width = word.Bounds.Width / starts.Length;
            return starts.Select((start, index) => (StringInfo.GetNextTextElement(word.Text, start),
                new RectangleF(word.Bounds.Left + (index * width), word.Bounds.Top, width, word.Bounds.Height)));
        }),
    ];

    private static PointF At((string Text, RectangleF Place) character, float part) =>
        new(character.Place.Left + (character.Place.Width * part), character.Place.Top + (character.Place.Height / 2));

    /// <summary>The text that is selected, without its white space.</summary>
    private static string Drag(HtmlContainer container, PointF from, PointF to)
    {
        container.HandleMouseDown(from);
        container.HandleMouseMove(to, leftButton: true);
        container.HandleMouseUp(to);
        return string.Concat((container.GetSelectedText() ?? "").Where(static character => !char.IsWhiteSpace(character)));
    }
}
