using System.Drawing;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>A <c>ruby</c> as browsers show it without a style of the page: small annotations over the text, and no parentheses.</summary>
/// <remarks>Where annotations go in all other cases is in the tests of Broiler.Layout.</remarks>
public sealed class RubyTests
{
    private const string Ruby = "<ruby id=r>base<rp>(</rp><rt id=t>an</rt><rp>)</rp></ruby>";

    /// <summary>It was all on one line and equally large, as "base(an)".</summary>
    [Fact]
    public void An_Annotation_Is_Half_As_Large_And_Over_Its_Text()
    {
        using var page = FieldPage.Of($"<div style=\"font:20px/40px Arial\">x {Ruby} y</div>");

        Assert.Equal(["an", "base", "x", "y"], page.Texts.Select(static text => text.Text).Order());
        DrawTextItem text = Text(page, "base"), annotation = Text(page, "an");
        // Each font size has whole pixels of its own.
        Assert.Equal(text.Bounds.Height / 2, annotation.Bounds.Height, 1.01f);
        Assert.Equal(Middle(text.Bounds).X, Middle(annotation.Bounds).X, 1f);
        Assert.Equal(17, Baseline(text) - Baseline(annotation), 1.01);
        Assert.Equal(Text(page, "x").Bounds.Top, text.Bounds.Top, 0.01f);
    }

    /// <summary>What the paragraph says of its lines is not for the annotation.</summary>
    [Fact]
    public void An_Annotation_Has_No_Indent_And_No_Line_Height_Of_The_Paragraph()
    {
        using var plain = FieldPage.Of($"<div style=\"font:20px Arial\"><span>x </span>{Ruby}</div>");
        using var page = FieldPage.Of($"<div style=\"font:20px/60px Arial;text-indent:50px\"><span>x </span>{Ruby}</div>");

        Assert.Equal(DistanceIn(plain), DistanceIn(page));

        static (double, double) DistanceIn(FieldPage page)
        {
            RectangleF text = Text(page, "base").Bounds, annotation = Text(page, "an").Bounds;
            return (Math.Round(annotation.X - text.X, 1), Math.Round(annotation.Y - text.Y, 1));
        }
    }

    [Fact]
    public void Its_Background_Is_Behind_The_Annotation()
    {
        using var page = FieldPage.Of($"<style>rt{{background:#000;color:#fff}}</style><div style=\"font:20px/40px Arial;margin-top:20px\">{Ruby}</div>");
        RectangleF annotation = Text(page, "an").Bounds;

        // It is as wide as the base.
        RectangleF text = Text(page, "base").Bounds;
        Assert.Contains(page.InkIn(RectangleF.FromLTRB(text.Left, annotation.Top, text.Left + 5, annotation.Bottom)), static _ => true);
    }

    private static double Baseline(DrawTextItem text) =>
        text.Bounds.Top + ((Broiler.Graphics.Adapters.BFont)text.FontHandle!).Ascent;

    /// <summary>Dragging over the text selects the text, and over the annotation, that.</summary>
    [Theory]
    [InlineData("base", "base")]
    [InlineData("an", "an")]
    public void Both_Can_Be_Selected(string over, string expected)
    {
        using var page = FieldPage.Of($"<div style=\"font:40px/80px Arial\">x {Ruby} y</div>");
        RectangleF place = Text(page, over).Bounds;
        PointF from = new(place.Left + 1, Middle(place).Y), to = new(place.Right - 1, Middle(place).Y);
        page.Container.HandleMouseDown(from);
        page.Container.HandleMouseMove(to, leftButton: true);
        page.Container.HandleMouseUp(to);

        Assert.Equal(expected, page.Container.GetSelectedText()?.Trim());
    }

    [Fact]
    public void A_Link_In_An_Annotation_Is_Where_It_Shows()
    {
        using var page = FieldPage.Of("<div style=\"font:40px/80px Arial\"><ruby>base<rt><a href=\"/x\">an</a></rt></ruby></div>");

        Assert.Equal("/x", page.Container.GetLinkAt(Middle(Text(page, "an").Bounds)));
        Assert.Null(page.Container.GetLinkAt(Middle(Text(page, "base").Bounds)));
    }

    private static DrawTextItem Text(FieldPage page, string text) => page.Texts.Single(item => item.Text == text);

    private static PointF Middle(RectangleF place) => new(place.Left + (place.Width / 2), place.Top + (place.Height / 2));
}
