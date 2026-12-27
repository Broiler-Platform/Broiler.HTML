using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// An element with a <c>dir</c>, and any <c>&lt;bdo&gt;</c> or <c>&lt;bdi&gt;</c>, is ordered apart from the text around it
/// (HTML Standard §15.3.5, Bidirectional text).
/// </summary>
/// <remarks>
/// The words are in the order in which they are seen in Chrome, with the letters as they are drawn. Two right-to-left
/// elements beside each other were one stretch of right-to-left text, with the second at the left of the first.
/// </remarks>
public sealed class DirectionAttributeTests
{
    [Theory]
    [InlineData("<div dir=rtl>English line</div>", "English line")]
    [InlineData("<bdo dir=rtl>ABC 123 DEF</bdo>", "FED 321 CBA")]
    [InlineData("<bdo dir=rtl>ABC</bdo> <bdo dir=rtl>ABC 123 DEF</bdo>", "CBA FED 321 CBA")]
    [InlineData("<bdo dir=ltr>אב גד</bdo>", "א ב ג ד")]
    [InlineData("<span dir=rtl>אב 12</span> <span dir=rtl>גד 34</span>", "12 אב 34 גד")]
    [InlineData("<span dir=rtl>אב</span> 34 end", "אב 34 end")]
    [InlineData("<bdi>אב</bdi> 34 end", "אב 34 end")]
    [InlineData("<span>אב</span> 34 end", "34 אב end")]
    [InlineData("<div style='direction:rtl;unicode-bidi:plaintext'>English line</div>", "English line")]
    public void What_Is_In_It_Is_Ordered_By_Itself(string content, string seen)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(400, 200);
        Assert.Empty(TestContent.Render(container, "<!DOCTYPE html><meta charset=utf-8>" + content, "https://example.test/"));

        Assert.Equal(seen, string.Join(' ', container.CreateDisplayList().Items.OfType<DrawTextItem>()
            .Where(static text => text.Text.Trim().Length > 0).OrderBy(static text => text.Origin.X).Select(static text => text.Text.Trim())));
    }
}
