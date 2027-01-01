using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>Dragging the mouse over Hebrew or Arabic selects the letters that it goes over, as in any other text.</summary>
/// <remarks>
/// <para>
/// The place in a word was counted from its left, where the text of such a word ends. So the first and the last word of a
/// selection had the letters selected that the mouse was not over, and lost the others. Beside a line, and in the spaces, the
/// wrong word counted.
/// </para>
/// <para>
/// All characters of a line are different here, so that each tells where it is in the text. They are 6 to 12 pixels wide, so
/// that it is not the same from which side they are counted.
/// </para>
/// </remarks>
public sealed partial class RightToLeftSelectionTests : IDisposable
{
    private const string Characters = " ()-0123456789abcdefghijklmnopqrstuvwxyz–אבגדהוזחטיךכלםמןנסעףפץצקרשת";

    private static readonly string Font = "data:font/ttf;base64," + Convert.ToBase64String(RectangleFont.Build(missing: null,
        [.. Characters.Order().Select(static character => new RectangleFont.Glyph(character, (short)(WidthOf(character) * 50), 0, 0, 200, 500))]));

    private readonly HtmlContainer _container = TestContent.Container();

    public void Dispose() => _container.Dispose();

    /// <summary>From any place on the line to any other one, if all that is seen between the two is also together in the text.</summary>
    [Theory]
    [InlineData("rtl", "אבג דהו זחט")]
    [InlineData("rtl", "אבג – דהו")]
    [InlineData("rtl", "אבג abc def דהו")]
    [InlineData("rtl", "abc def אבג")]
    [InlineData("rtl", "אבג 12 דהו 34")]
    [InlineData("rtl", "אב-12 גד")]
    [InlineData("rtl", "אב <b>ab</b> <i>גד</i>הו")]
    [InlineData("rtl", "אב <span style=\"padding:0 20px\">גד</span> הו")]
    [InlineData("rtl", "<bdo dir=rtl>ab 12</bdo> אב")]
    [InlineData("ltr", "abc אבג דהו def")]
    [InlineData("ltr", "אבג דהו abc")]
    [InlineData("ltr", "abc אבג דהו")]
    [InlineData("ltr", "abאבcd")]
    [InlineData("ltr", "ab אב 12 גד cd")]
    [InlineData("ltr", "ab <bdo dir=ltr>אבג</bdo> cd")]
    [InlineData("rtl", "אבג abc דהו", "letter-spacing:5px", 5)]
    [InlineData("rtl", "אבג דהו abc", "word-spacing:30px")]
    [InlineData("rtl", "אבג דהו abc זחט", "text-align:justify;text-align-last:justify")]
    [InlineData("rtl", "אבג abc דהו", "writing-mode:vertical-rl")]
    [InlineData("ltr", "ab אבג דהו cd", "writing-mode:sideways-lr")]
    public void What_The_Mouse_Goes_Over_Is_Selected(string direction, string html, string style = "", int letterSpacing = 0)
    {
        List<Character> line = Open(direction, html, style, letterSpacing);
        string text = Tag().Replace(html, "").Replace(" ", "");

        int checks = 0;
        for (int first = 0; first < line.Count; first++)
        {
            for (int last = first; last < line.Count; last++)
            {
                List<Character> between = line[first..(last + 1)];
                string expected = string.Concat(between.Select(static character => character.Value).OrderBy(text.IndexOf));
                if (!text.Contains(expected))
                    continue;

                foreach (float left in PlacesAt(line, first, right: false))
                {
                    foreach (float right in PlacesAt(line, last, right: true).Where(place => place - left > 4))
                    {
                        checks++;
                        Assert.Equal(expected, Drag(line[0].PointAt(left), line[0].PointAt(right)));
                        AssertHighlighted(between);
                        Assert.Equal(expected, Drag(line[0].PointAt(right), line[0].PointAt(left)));
                        AssertHighlighted(between);
                    }
                }
            }
        }

        Assert.True(checks >= 4 * line.Count, $"Only {checks} drags were checked.");
    }

    /// <summary>Both sides of the edge between two characters are the same place, also where one of them runs the other way.</summary>
    [Theory]
    [InlineData("rtl", "אב-12 גד")]
    [InlineData("ltr", "abאבcd")]
    [InlineData("ltr", "ab אב12גד cd")]
    public void There_Is_Nothing_Between_Two_Characters(string direction, string text)
    {
        List<Character> line = Open(direction, text);
        for (int i = 1; i < line.Count; i++)
        {
            float from = line[i - 1].At(.5f) + 1, to = line[i].At(.5f) - 1;
            if (to - from > 4 && line[i].Start - line[i - 1].End < 1)
                Assert.Equal("", Drag(line[0].PointAt(from), line[0].PointAt(to)));
        }
    }

    /// <summary>
    /// Where a text starts that runs the other way, nothing of it is selected at first, and then more and more from its other
    /// end. Where it ends, all of it is, as in Chrome.
    /// </summary>
    [Theory]
    [InlineData("ltr", "abc אבג דהו def", 'a', false, 'ו', false, "abc")]
    [InlineData("ltr", "abc אבג דהו def", 'a', false, 'ו', true, "abcאבגדה")]
    [InlineData("ltr", "abc אבג דהו def", 'a', false, 'ב', false, "abcאב")]
    [InlineData("ltr", "abc אבג דהו def", 'a', false, 'א', false, "abcא")]
    [InlineData("ltr", "abc אבג דהו def", 'a', false, 'א', true, "abcאבגדהו")]
    [InlineData("ltr", "abc אבג דהו def", 'f', true, 'א', true, "def")]
    [InlineData("ltr", "abc אבג דהו def", 'f', true, 'א', false, "בגדהוdef")]
    [InlineData("ltr", "abc אבג דהו def", 'f', true, 'ו', false, "אבגדהוdef")]
    [InlineData("rtl", "אבג abc דהו", 'א', true, 'c', true, "אבג")]
    [InlineData("rtl", "אבג abc דהו", 'א', true, 'c', false, "אבגab")]
    [InlineData("rtl", "אבג abc דהו", 'א', true, 'a', false, "אבגabc")]
    [InlineData("rtl", "אבג 12 דהו", 'ו', false, '1', true, "2דהו")]
    public void Text_That_Runs_Against_Its_Line_Is_Selected_From_Its_Other_End(
        string direction, string text, char from, bool fromRight, char to, bool toRight, string expected)
    {
        List<Character> line = Open(direction, text);
        PointF first = PointBeside(line, from, fromRight), last = PointBeside(line, to, toRight);

        Assert.Equal(expected, Drag(first, last));
        Assert.Equal(expected, Drag(last, first));
    }

    [Theory]
    [InlineData("אבג דהו<br>זחט יכל", 'ב', 'ח', false, "בגדהוזח")]
    [InlineData("אבג דהו<br>abc זחט", 'ו', 'b', true, "וab")]
    [InlineData("אבג abc<br>דהו זחט", 'b', 'ד', false, "cד")]
    [InlineData("אבג abc<br>דהו זחט", 'a', 'ד', false, "ד")]
    public void Several_Lines_Can_Be_Selected(string html, char from, char to, bool toRight, string expected)
    {
        List<Character> characters = Open("rtl", html);

        Assert.Equal(expected, Drag(PointBeside(characters, from, right: from != 'a'), PointBeside(characters, to, toRight)));
    }

    /// <summary>Below its line, a point stands for the end of the text, whatever is seen there.</summary>
    [Theory]
    [InlineData("rtl", "אבג דהו", 'ה', "הו")]
    [InlineData("rtl", "אבג abc", 'ג', "גabc")]
    [InlineData("ltr", "abc אבג", 'b', "bcאבג")]
    public void The_Text_Is_Selected_To_Its_End(string direction, string text, char from, string expected)
    {
        List<Character> line = Open(direction, text);

        Assert.Equal(expected, Drag(PointBeside(line, from, right: direction == "rtl"), line[2].PointAt(line[2].Start) + new Size(0, 60)));
    }

    /// <summary>The line break that <c>white-space: pre</c> keeps is where the first word of its line starts.</summary>
    [Fact]
    public void A_Kept_Line_Break_Does_Not_Stand_For_The_Word_After_It()
    {
        List<Character> characters = Open("rtl", "אבג\nabc דהו", "white-space:pre");

        Assert.Equal("c", Drag(PointBeside(characters, 'c', right: true, by: 15), PointBeside(characters, 'c', right: false)));
    }

    /// <summary>A click into what is selected does not end the selection, and one beside it does.</summary>
    [Theory]
    [InlineData('א', false)]
    [InlineData('ב', true)]
    [InlineData('ג', true)]
    [InlineData('ד', false)]
    public void Only_The_Selected_Letters_Count_As_Selected(char character, bool isSelected)
    {
        List<Character> line = Open("rtl", "אבגד");
        Assert.Equal("בג", Drag(PointBeside(line, 'ב', right: true), PointBeside(line, 'ג', right: false)));

        Character clicked = line.Find(other => other.Value == character)!;
        _container.ClearSelectionOutside(clicked.PointAt(clicked.At(.5f)));

        Assert.Equal(isSelected ? "בג" : "", _container.GetSelectedText() ?? "");
    }

    /// <summary>The places that are closest to one side of a character: in it, and beside it, where there can be another character, a space or nothing.</summary>
    private static float[] PlacesAt(List<Character> line, int index, bool right)
    {
        Character character = line[index];
        Character? next = line.ElementAtOrDefault(right ? index + 1 : index - 1);
        float side = right ? character.End : character.Start;
        float space = next is null ? 30 : Math.Abs((right ? next.Start : next.End) - side);
        float beside = space > 1 ? side + (right ? space * .3f : space * -.3f) : next!.At(right ? .4f : .6f);
        return [character.At(right ? .6f : .4f), beside];
    }

    private static int WidthOf(char character) => character is '(' or ')' ? 8 : 6 + (2 * (character % 4));

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    /// <summary>A character, and where it is along its line, from left to right.</summary>
    private sealed record Character(char Value, float Start, float End, Func<float, PointF> PointAt)
    {
        public float At(float part) => Start + ((End - Start) * part);
    }

    /// <summary>Lays out some text, and gives its characters in the order in which they are seen.</summary>
    private List<Character> Open(string direction, string html, string style = "", int letterSpacing = 0)
    {
        string family = "Letters" + Guid.NewGuid().ToString("N")[..8];
        _container.MaxSize = new SizeF(300, 300);
        Assert.Empty(TestContent.Render(_container, $$"""
            <!DOCTYPE html><html><head><meta charset="utf-8"><style>
            @font-face { font-family: "{{family}}"; src: url({{Font}}); }
            body { margin: 20px; font: 20px/30px {{family}}; }
            </style></head><body><div dir="{{direction}}" style="height:220px;padding:10px;{{style}}">{{html}}</div></body></html>
            """, "https://example.test/"));

        var characters = new List<Character>();
        foreach (DrawTextItem item in _container.CreateDisplayList().Items.OfType<DrawTextItem>())
        {
            RectangleF box = item.Bounds;
            (float start, Func<float, PointF> pointAt) = item.GlyphRotationDeg switch
            {
                0 => (box.Left, new Func<float, PointF>(place => new PointF(place, box.Top + (box.Height / 2)))),
                > 0 => (box.Top, place => new PointF(box.Left + (box.Width / 2), place)),
                _ => (-box.Bottom, place => new PointF(box.Left + (box.Width / 2), -place)),
            };

            // Hebrew is drawn from the right, and all else as it is given.
            IEnumerable<char> seen = item.Text.Any(static character => character >= 'א' && character <= 'ת') ? item.Text.Reverse() : item.Text;
            foreach (char character in seen)
            {
                float end = start + WidthOf(character) + letterSpacing;
                if (character != ' ')
                    characters.Add(new Character(character, start, end, pointAt));
                start = end;
            }
        }

        return [.. characters.OrderBy(static character => character.Start)];
    }

    private static PointF PointBeside(List<Character> characters, char value, bool right, float by = -1)
    {
        Character character = characters.Find(character => character.Value == value)!;
        return character.PointAt(right ? character.End + by : character.Start - by);
    }

    /// <summary>The text that is selected, without its white space.</summary>
    private string Drag(PointF from, PointF to)
    {
        _container.HandleMouseDown(from);
        _container.HandleMouseMove(to, leftButton: true);
        _container.HandleMouseUp(to);
        return string.Concat((_container.GetSelectedText() ?? "").Where(static character => !char.IsWhiteSpace(character)));
    }

    private void AssertHighlighted(List<Character> characters)
    {
        var highlights = _container.CreateDisplayList().Items.OfType<FillRectItem>()
            .Where(static item => item.Color == BColor.FromArgb(0x69, 0x33, 0x99, 0xFF)).Select(static item => item.Bounds).ToList();
        Assert.All(characters, character => Assert.Contains(highlights, box => box.Contains(character.PointAt(character.At(.5f)))));

        // It is as long as they are, so there is nothing else.
        bool isVertical = characters.Count > 0 && characters[0].PointAt(0).X == characters[0].PointAt(1).X;
        Assert.Equal(characters.Sum(static character => character.End - character.Start), highlights.Sum(box => isVertical ? box.Height : box.Width), .5f);
    }
}
