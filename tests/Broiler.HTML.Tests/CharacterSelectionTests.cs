using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Dragging the mouse over text selects from the character under it, and up to the one it has got to: each of a word, whatever
/// follows the word, and however wide the spaces are.
/// </summary>
/// <remarks>
/// The end of a word, as wide as a space, stood for the whole word. And the beginning of a word that follows another one
/// without a space, as after a hyphen, stood for the end of that one. With a wide <c>word-spacing</c>, both were most of the
/// text.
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

    /// <summary>Where a space is narrower than nothing, the character under the mouse is the one painted last.</summary>
    [Fact]
    public void Every_Character_Can_Be_Selected_Where_Words_Overlap()
    {
        // In a monospace font, the space is as wide as any character.
        float space;
        using (var container = Layout("a", "normal"))
            space = Assert.Single(Characters(container)).Place.Width;

        AssertSelectable("abc def", FormattableString.Invariant($"{-space - 4}px"));
    }

    /// <summary>In a space, the mouse is after the word before it, and not after another one that is less than a space away.</summary>
    [Theory]
    [InlineData("normal")]
    [InlineData("100px")]
    public void A_Space_Belongs_To_The_Word_Before_It(string wordSpacing)
    {
        using var container = Layout("ab-cd<b>ef</b> gh", wordSpacing);
        var characters = Characters(container);

        Assert.Equal("ab-cdef", Drag(container, At(characters[0], .25f), At(characters[6], 1.5f)));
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
        Drag(container, At(characters[0], .25f), At(second, .9f));

        float end = container.CreateDisplayList().Items.OfType<FillRectItem>()
            .Where(static item => item.Color == BColor.FromArgb(0x69, 0x33, 0x99, 0xFF)).Max(static item => item.Bounds.Right);
        Assert.Equal(second.Place.Right, end, 0.1f);
    }

    /// <summary>Selects from each character of <paramref name="text"/> to each other one, forwards and backwards.</summary>
    private static void AssertSelectable(string text, string wordSpacing)
    {
        using var container = Layout(text, wordSpacing);
        var characters = Characters(container).Where(static character => !char.IsWhiteSpace(character.Value)).ToList();
        string all = string.Concat(characters.Select(static character => character.Value));

        for (int first = 0; first < all.Length; first++)
        {
            for (int last = first; last < all.Length; last++)
            {
                // The one under the mouse where it goes down counts, and the last one if the mouse is near its end.
                Assert.Equal(all[first..(last + 1)], Drag(container, At(characters[first], .25f), At(characters[last], .8f)));
                if (first < last)
                    Assert.Equal(all[first..last], Drag(container, At(characters[last], .25f), At(characters[first], .25f)));
            }
        }
    }

    private static HtmlContainer Layout(string text, string wordSpacing)
    {
        if (wordSpacing != "normal")
            ControlWordSpacingTests.SkipUnlessTextIsSpaced();

        var container = new HtmlContainer { MaxSize = new SizeF(2000, 200) };
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><p style=\"font: 20px monospace; word-spacing: {wordSpacing}\">{text}</p>");
        container.PerformLayout();
        return container;
    }

    /// <summary>The painted characters from left to right. Those of a word are equally wide in a monospace font.</summary>
    private static List<(char Value, RectangleF Place)> Characters(HtmlContainer container) =>
    [
        .. container.CreateDisplayList().Items.OfType<DrawTextItem>().OrderBy(static word => word.Bounds.Left).SelectMany(static word =>
        {
            float width = word.Bounds.Width / word.Text.Length;
            return word.Text.Select((character, index) =>
                (character, new RectangleF(word.Bounds.Left + (index * width), word.Bounds.Top, width, word.Bounds.Height)));
        }),
    ];

    private static PointF At((char Value, RectangleF Place) character, float part) =>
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
