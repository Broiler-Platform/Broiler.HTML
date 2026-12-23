using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The text of a field and of a button is black, whatever the colour of the page's text: they have a background of
/// their own, too. Measured in Chromium.
/// </summary>
/// <remarks>
/// They took the page's colour. On a dark page with white text a field was white on white, and nobody could read what
/// they typed into it.
/// </remarks>
public sealed class FormControlColorTests
{
    [Theory]
    [InlineData("<input value=\"marker\">")]
    [InlineData("<input type=\"submit\" value=\"marker\">")]
    [InlineData("<textarea>marker</textarea>")]
    [InlineData("<select><option>marker</option></select>")]
    [InlineData("<button>marker</button>")]
    [InlineData("<button><b>marker</b></button>")]
    public void Their_Text_Is_Black_On_A_Dark_Page(string control) =>
        Assert.Equal(BColor.FromArgb(255, 0, 0, 0), ColorOf("<body style=\"background: black; color: white\">" + control));

    [Theory]
    [InlineData("<label>marker <input></label>")]
    [InlineData("<fieldset><legend>marker</legend></fieldset>")]
    [InlineData("<style>input { color: inherit }</style><input value=\"marker\">")]
    [InlineData("<style>* { color: white }</style><button>marker</button>")]
    public void The_Page_Colours_What_Is_Around_Them_And_Can_Colour_Them(string content) =>
        Assert.Equal(BColor.FromArgb(255, 255, 255, 255), ColorOf("<body style=\"background: black; color: white\">" + content));

    private static BColor ColorOf(string body)
    {
        using var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
        };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><html>" + body, null, "https://example.test/page");
        container.PerformLayout();
        return container.CreateDisplayList().Items.OfType<DrawTextItem>().Single(static item => item.Text == "marker").Color;
    }
}
