using System.Drawing;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image.Adapters;

internal interface ITextShaper
{
    SizeF MeasureString(FontAdapter font, string text);
    void MeasureString(FontAdapter font, string text, double maxWidth, out int charFit, out double charFitWidth);
    RectangleF MeasureInk(FontAdapter font, string text);
    bool TryDrawString(BCanvas canvas, FontAdapter font, string text, BColor color, PointF point, float glyphRotationDeg = 0f);
    void DrawString(object canvas, FontAdapter font, string text, BColor color, PointF point);
}
