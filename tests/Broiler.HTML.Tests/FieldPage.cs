using System.Drawing;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>A page for the tests of form fields, in a window of 800 x 600.</summary>
internal sealed class FieldPage : IDisposable
{
    private const int Width = 800, Height = 600;
    private BBitmap? _picture;

    public required HtmlContainer Container { get; init; }

    public required DomDocument Document { get; init; }

    public static FieldPage Of(string body, int height = Height)
    {
        var document = HtmlDocumentParser.ParseDocument("<!DOCTYPE html><html><head></head><body>" + body + "</body></html>").Document;
        var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(Width, height) };
        TestContent.SetDocument(container, document, null, "about:blank");
        container.PerformLayout();
        return new FieldPage { Container = container, Document = document };
    }

    public List<DrawTextItem> Texts => [.. Container.CreateDisplayList().Items.OfType<DrawTextItem>().Where(static text => text.Text.Trim().Length > 0)];

    /// <summary>Where an element is, to the thousandth of a pixel.</summary>
    public RectangleF Bounds(string id)
    {
        var bounds = Container.GetElementRectangle(id) ?? throw new InvalidOperationException($"No #{id}.");
        return new RectangleF(MathF.Round(bounds.X, 3), MathF.Round(bounds.Y, 3), MathF.Round(bounds.Width, 3), MathF.Round(bounds.Height, 3));
    }

    public PointF Inside(string id) => new(Bounds(id).X + 5, Bounds(id).Y + 5);

    /// <summary>The pixels in <paramref name="area"/> that are not the ground of the page.</summary>
    public List<Point> InkIn(RectangleF area)
    {
        if (_picture is null)
        {
            _picture = new BBitmap(Width, Height);
            var all = new RectangleF(0, 0, Width, Height);
            Container.PerformLayout(_picture, all);
            Container.PerformPaint(_picture, all);
        }

        var ink = new List<Point>();
        for (int y = (int)Math.Ceiling(area.Top); y < area.Bottom - 1; y++)
        {
            for (int x = (int)Math.Ceiling(area.Left); x < area.Right - 1; x++)
            {
                var pixel = _picture.GetPixel(x, y);
                if (pixel.A > 60 && pixel.R < 200)
                    ink.Add(new Point(x, y));
            }
        }

        return ink;
    }

    public void Dispose()
    {
        _picture?.Dispose();
        Container.Dispose();
    }
}
