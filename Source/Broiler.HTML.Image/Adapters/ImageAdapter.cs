using System;
using System.Drawing;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Image.Adapters;

internal class ImageAdapter(BBitmap? bitmap) : BImage, ISizedPicture
{
    /// <summary>The pixels of the picture. One that has none of its own overrides this.</summary>
    public virtual BBitmap Bitmap => bitmap!;

    public override double Width => Bitmap.Width;
    public override double Height => Bitmap.Height;

    /// <summary>The picture, halved as long as it is not smaller than what is shown. That is what browsers do.</summary>
    public virtual BImage ForSize(SizeF shown, float scale)
    {
        int width = Math.Max(1, (int)MathF.Round(shown.Width)), height = Math.Max(1, (int)MathF.Round(shown.Height));
        var picture = this;
        while (picture.Bitmap.Width / 2 >= width && picture.Bitmap.Height / 2 >= height)
            picture = picture.Bitmap.Half;

        return picture;
    }

    public override bool TryGetUniformColor(out BColor color)
    {
        if (Bitmap.Width <= 0 || Bitmap.Height <= 0)
        {
            color = BColor.Empty;
            return false;
        }

        var first = Bitmap.GetPixel(0, 0);
        for (int y = 0; y < Bitmap.Height; y++)
        {
            for (int x = 0; x < Bitmap.Width; x++)
            {
                if (Bitmap.GetPixel(x, y) != first)
                {
                    color = BColor.Empty;
                    return false;
                }
            }
        }

        color = BColor.FromArgb(first.A, first.R, first.G, first.B);
        return true;
    }

    public override bool TryGetSampledColor(RectangleF sourceRect, out BColor color)
    {
        if (Bitmap.Width <= 0 || Bitmap.Height <= 0)
        {
            color = BColor.Empty;
            return false;
        }

        float sampleX = sourceRect.X + (sourceRect.Width / 2f);
        float sampleY = sourceRect.Y + (sourceRect.Height / 2f);
        int x = Math.Clamp((int)Math.Floor(sampleX), 0, Bitmap.Width - 1);
        int y = Math.Clamp((int)Math.Floor(sampleY), 0, Bitmap.Height - 1);
        var pixel = Bitmap.GetPixel(x, y);
        color = BColor.FromArgb(pixel.A, pixel.R, pixel.G, pixel.B);
        return true;
    }

    public override void Dispose() => bitmap?.Dispose();
}
