using System;

namespace Broiler.HTML.Image;

/// <summary>
/// Pictures of half the size. One that is shown much smaller than it is would show only some of its pixels otherwise, so that
/// lines get lost and patterns come up that it does not have.
/// </summary>
internal static class HalfSize
{
    /// <summary>
    /// The mean of each four pixels. Where a side has an odd number of them, it is that of three, of which the one in the middle
    /// counts twice, so that none is left out.
    /// </summary>
    public static BBitmap Of(BBitmap picture)
    {
        int width = picture.Width, height = picture.Height;
        var half = new BBitmap(Math.Max(1, width / 2), Math.Max(1, height / 2));
        int bits = BitsOf(width) + BitsOf(height);
        ulong rounding = bits == 0 ? 0 : 0x0001_0001_0001_0001UL << (bits - 1);

        BRasterParallelism.ForEachBand(0, half.Height - 1, width * 2, true, (from, to) =>
        {
            for (int y = from; y <= to; y++)
            {
                var row = half.GetRow(y, 0, half.Width - 1);
                ReadOnlySpan<uint> first = Line(2 * y), second = Line((2 * y) + 1), third = height % 2 == 0 ? first : Line((2 * y) + 2);
                for (int x = 0; x < row.Length; x++)
                {
                    ulong sum = SumAt(first, x);
                    if (height > 1)
                        sum += SumAt(second, x) * (height % 2 == 0 ? 1u : 2u);
                    if (height > 1 && height % 2 != 0)
                        sum += SumAt(third, x);
                    row[x] = Joined(((sum + rounding) >> bits) & 0x00FF_00FF_00FF_00FF);
                }
            }
        });

        return half;

        ReadOnlySpan<uint> Line(int y) => picture.GetRow(Math.Min(y, height - 1), 0, width - 1);

        ulong SumAt(ReadOnlySpan<uint> line, int x) => width == 1 ? Channels(line[0])
            : width % 2 == 0 ? Channels(line[2 * x]) + Channels(line[(2 * x) + 1])
            : Channels(line[2 * x]) + (Channels(line[(2 * x) + 1]) * 2) + Channels(line[(2 * x) + 2]);

        // By how many bits to shift the sum of the pixels in a direction: there are one, two, or four with the one that counts twice.
        static int BitsOf(int length) => length == 1 ? 0 : length % 2 == 0 ? 1 : 2;
    }

    /// <summary>
    /// The four channels of a pixel with room for a sum of sixteen. Its colour counts as much as it is opaque, or the edge of a
    /// picture would take on that of what is transparent beside it.
    /// </summary>
    private static ulong Channels(uint pixel)
    {
        uint alpha = pixel >> 24;
        ulong channels = (pixel & 0x00FF_00FF) | ((ulong)((pixel >> 8) & 0x00FF_00FF) << 32);
        if (alpha == 255)
            return channels;

        // Times alpha, by 255 and rounded, with alpha itself left as it is.
        channels = (channels & 0x0000_00FF_00FF_00FF) * alpha;
        channels += 0x0000_0080_0080_0080;
        channels = ((channels + ((channels >> 8) & 0x0000_00FF_00FF_00FF)) >> 8) & 0x0000_00FF_00FF_00FF;
        return channels | ((ulong)alpha << 48);
    }

    private static uint Joined(ulong channels)
    {
        uint alpha = (uint)(channels >> 48);
        if (alpha is > 0 and < 255)
        {
            uint red = Whole((uint)channels & 0xFF), blue = Whole((uint)(channels >> 16) & 0xFF), green = Whole((uint)(channels >> 32) & 0xFF);
            return red | (green << 8) | (blue << 16) | (alpha << 24);
        }

        return (uint)(channels & 0x00FF_00FF) | (uint)((channels >> 32) << 8);

        uint Whole(uint channel) => Math.Min(255, ((channel * 255) + (alpha / 2)) / alpha);
    }
}
