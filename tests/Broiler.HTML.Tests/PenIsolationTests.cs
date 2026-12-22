using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A stroke's width and dashes are its own. Every page of a process drew with one pen per colour, so a
/// dashed border on one page dashed an SVG outline of that colour on the next, and two pages painted at
/// once set the pen under each other.
/// </summary>
public sealed class PenIsolationTests
{
    private const int Width = 120, Height = 90;

    private const string Outline = "<svg width=\"100\" height=\"70\"><polygon points=\"5,5 90,10 40,60\" fill=\"none\" stroke=\"COLOUR\" stroke-width=\"3\"/></svg>";

    /// <summary>The adapter hands out a pen per request, as whoever strokes with it changes it.</summary>
    [Fact]
    public void Each_Request_Gets_A_Pen_Of_Its_Own()
    {
        var adapter = CompatProvider.ImageAdapter;

        Assert.NotSame(adapter.GetPen(BColor.Black), adapter.GetPen(BColor.Black));
    }

    [Theory]
    [InlineData("dashed", "#12345a")]
    [InlineData("dotted", "#12345b")]
    public void A_Border_On_One_Page_Does_Not_Dash_An_Outline_On_The_Next(string style, string colour)
    {
        using var outline = Laid(Outline.Replace("COLOUR", colour));
        using var bordered = Laid($"<div style=\"width:60px;height:30px;border:2px {style} {colour}\"></div>");

        var before = Paint(outline);
        Paint(bordered);

        Assert.Equal(before, Paint(outline));
    }

    /// <summary>
    /// A page is painted while another thread paints one with thicker dots in the same colour: every paint
    /// gives the picture the page has on its own.
    /// </summary>
    [Fact]
    public async Task Two_Pages_Painted_At_Once_Do_Not_Change_Each_Other()
    {
        using var dashed = Laid(Boxes("2px dashed #12345c"));
        using var dotted = Laid(Boxes("6px dotted #12345c"));
        var alone = Paint(dashed);

        using var stop = new CancellationTokenSource();
        var other = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
                Paint(dotted);
        }, TestContext.Current.CancellationToken);

        try
        {
            for (int paint = 0; paint < 200; paint++)
                Assert.Equal(alone, Paint(dashed));
        }
        finally
        {
            stop.Cancel();
            await other;
        }

        static string Boxes(string border) => string.Concat(Enumerable.Repeat(
            $"<div style=\"float:left;width:12px;height:6px;margin:1px;border:{border}\"></div>", 20));
    }

    private static HtmlContainer Laid(string body)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html><body style=\"margin:0\">{body}</body>", "https://example.test/"));
        return container;
    }

    private static byte[] Paint(HtmlContainer container)
    {
        using var bitmap = new BBitmap(Width, Height);
        bitmap.Clear(BColor.White);
        container.PerformPaint(bitmap, new RectangleF(0, 0, Width, Height));
        return bitmap.PixelBytes.ToArray();
    }
}
