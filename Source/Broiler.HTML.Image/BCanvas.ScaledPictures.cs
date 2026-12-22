using System;
using System.Drawing;
using System.Runtime.Intrinsics;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image;

// Pictures in another size than their own. Split out of BCanvas.cs for size.
internal sealed partial class BCanvas
{
    /// <summary>
    /// Draws a picture in another size. Each pixel is a mix of the four that its centre lies between in the picture. Those at
    /// its edge go on beyond it.
    /// </summary>
    /// <param name="drawn">The pixels to draw, the last ones included.</param>
    private void DrawScaled(BBitmap source, RectangleF place, RectangleF part, Rectangle drawn, BBitmap target, bool allVisible)
    {
        // Where a column lies in the picture is the same in every row.
        var columns = new SamplePlace[drawn.Width + 1];
        for (int x = drawn.Left; x <= drawn.Right; x++)
            columns[x - drawn.Left] = SamplePlace.Of(x, place.Left, place.Width, FlipX, part.Left, part.Width, source.Width);

        bool flipY = FlipY;
        ForEachBand(drawn.Top, drawn.Bottom, drawn.Left, drawn.Right, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                var line = SamplePlace.Of(y, place.Top, place.Height, flipY, part.Top, part.Height, source.Height);
                if (line.IsOutside)
                    continue;

                ReadOnlySpan<uint> upper = source.GetRow(line.First, 0, source.Width - 1), lower = source.GetRow(line.Second, 0, source.Width - 1);
                var row = RowAt(y, drawn.Left, drawn.Right, allVisible);
                for (int x = drawn.Left; x <= drawn.Right; x++)
                {
                    float shown = row[x];
                    var column = columns[x - drawn.Left];
                    if (shown > 0f && !column.IsOutside)
                        BlendPixel(target, x, y, Shown(Mix(upper[column.First], upper[column.Second], lower[column.First], lower[column.Second], column.Share, line.Share), shown));
                }
            }
        });
    }

    /// <summary>
    /// The two pixels of a picture that a pixel lies between, across or down, and how much of the second it has. A pixel
    /// outside the place of the picture has none.
    /// </summary>
    private readonly record struct SamplePlace(int First, int Second, float Share)
    {
        public bool IsOutside => First < 0;

        /// <param name="isMirrored">Whether the picture runs the other way, from the end of its place.</param>
        public static SamplePlace Of(int pixel, float start, float length, bool isMirrored, float partStart, float partLength, int size)
        {
            float along = ((pixel + 0.5f) - start) / length;
            if (along < 0f || along >= 1f)
                return new SamplePlace(-1, -1, 0f);
            if (isMirrored)
                along = 1f - along;

            float position = partStart + (along * partLength);
            position -= 0.5f;
            int first = (int)MathF.Floor(position);
            return new SamplePlace(Math.Clamp(first, 0, size - 1), Math.Clamp(first + 1, 0, size - 1), position - first);
        }
    }

    /// <summary>
    /// Mixes four pixels, by how much of the right and of the lower ones there is. Each counts as much as it is opaque, so
    /// that the edge of a picture does not take on the colour of what is transparent beside it.
    /// </summary>
    private static BColor Mix(uint upperLeft, uint upperRight, uint lowerLeft, uint lowerRight, float right, float lower)
    {
        // Much of a drawing has one colour.
        if (upperLeft == upperRight && upperLeft == lowerLeft && upperLeft == lowerRight)
            return new BColor((byte)upperLeft, (byte)(upperLeft >> 8), (byte)(upperLeft >> 16), (byte)(upperLeft >> 24));

        var sum = (Premultiplied(upperLeft) * ((1f - right) * (1f - lower)))
            + (Premultiplied(upperRight) * (right * (1f - lower)))
            + (Premultiplied(lowerLeft) * ((1f - right) * lower))
            + (Premultiplied(lowerRight) * (right * lower));
        float alpha = sum.GetElement(3);
        if (alpha <= 0.5f)
            return BColor.Transparent;

        var mixed = Vector128.ConvertToInt32(Vector128.Round((sum / alpha).WithElement(3, alpha)));
        return new BColor(ToByte(mixed.GetElement(0)), ToByte(mixed.GetElement(1)), ToByte(mixed.GetElement(2)), ToByte(mixed.GetElement(3)));

        static byte ToByte(int value) => (byte)Math.Clamp(value, 0, 255);

        // Red, green and blue times alpha, and alpha itself.
        static Vector128<float> Premultiplied(uint pixel)
        {
            var channels = Vector128.ConvertToSingle(Vector128.WidenLower(Vector128.WidenLower(Vector128.CreateScalar(pixel).AsByte())).AsInt32());
            return channels * Vector128.Create(channels.GetElement(3)).WithElement(3, 1f);
        }
    }
}
