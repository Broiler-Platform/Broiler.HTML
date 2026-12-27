using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// In a picture that is drawn in another size, each pixel is a mix of the four that its centre lies between. They are mixed
/// all at once and the place of each column is looked up, which may not show.
/// </summary>
public sealed class ScaledPictureTests
{
    private const int Width = 60, Height = 50;

    /// <summary>A picture of any colours, some of them transparent, and with places of one colour.</summary>
    private static BBitmap Picture(int seed, int width, int height)
    {
        var random = new Random(seed);
        var picture = new BBitmap(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte alpha = random.Next(3) switch { 0 => (byte)random.Next(256), 1 => 0, _ => 255 };
                picture.SetPixel(x, y, x < width / 2 && y < height / 2 ? new BColor(9, 99, 199, 77) : new BColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), alpha));
            }
        }

        return picture;
    }

    [Theory]
    [InlineData(7, 5, 3f, 4f, 40f, 30f)]
    [InlineData(7, 5, 3.3f, 4.7f, 41.4f, 30.2f)]
    [InlineData(40, 33, 3f, 4f, 13f, 9f)]
    [InlineData(40, 33, -20f, -9f, 100f, 90f)]
    [InlineData(1, 1, 3f, 4f, 40f, 30f)]
    [InlineData(2, 40, 0.5f, 0f, 59f, 50f)]
    public void Each_Pixel_Is_A_Mix_Of_Four(int width, int height, float x, float y, float placeWidth, float placeHeight)
    {
        var place = new RectangleF(x, y, placeWidth, placeHeight);
        using var picture = Picture(width * height, width, height);
        foreach (var part in new[] { new RectangleF(0, 0, width, height), new RectangleF(width * 0.25f, height * 0.1f, width * 0.5f, height * 0.7f) })
        {
            foreach (var (across, down) in new[] { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) })
            {
                using var actual = new BBitmap(Width, Height);
                using (var canvas = new BCanvas(actual))
                {
                    // Mirrored in its place.
                    Assert.True(canvas.TrySaveTransform([across, 0, 0, down, 0, 0], x + (placeWidth / 2), y + (placeHeight / 2)));
                    canvas.DrawBitmap(picture, place, part);
                    canvas.Restore();
                }

                for (int row = 0; row < Height; row++)
                {
                    for (int column = 0; column < Width; column++)
                    {
                        float alongX = (column + 0.5f - x) / placeWidth, alongY = (row + 0.5f - y) / placeHeight;
                        var expected = alongX is <= 0f or > 1f || alongY is <= 0f or > 1f
                            ? BColor.Transparent
                            : Mix(picture, part.X + ((across < 0 ? 1f - alongX : alongX) * part.Width), part.Y + ((down < 0 ? 1f - alongY : alongY) * part.Height));
                        AssertClose(expected, actual.GetPixel(column, row));
                    }
                }
            }
        }
    }

    /// <summary>A clip with round corners lets as much of it show as of a colour, and the rest of the picture is as without it.</summary>
    [Fact]
    public void Round_Corners_Cut_It()
    {
        var place = new RectangleF(3, 4, 50, 40);
        var clip = new RoundBox(place, new SizeF(20, 12), new SizeF(5, 5), new SizeF(25, 20), default);
        using var black = new BBitmap(3, 2);
        black.Clear(BColor.Black);
        using var actual = Clipped(canvas => canvas.DrawBitmap(black, place, new RectangleF(0, 0, 3, 2)));
        using var expected = Clipped(canvas => canvas.FillRect(place, BColor.Black));
        TestContent.AssertSame(expected, actual);

        using var picture = Picture(1, 9, 9);
        using var cut = Clipped(canvas => canvas.DrawBitmap(picture, place, new RectangleF(0, 0, 9, 9)));
        using var whole = new BBitmap(Width, Height);
        using (var canvas = new BCanvas(whole))
            canvas.DrawBitmap(picture, place, new RectangleF(0, 0, 9, 9));
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float covered = clip.CoverageAt(x + 0.5f, y + 0.5f);
                if (covered is 0f or 1f)
                    Assert.Equal(covered == 0f ? BColor.Transparent : whole.GetPixel(x, y), cut.GetPixel(x, y));
            }
        }

        BBitmap Clipped(Action<BCanvas> draw)
        {
            var bitmap = new BBitmap(Width, Height);
            using var canvas = new BCanvas(bitmap);
            canvas.PushClip(clip);
            draw(canvas);
            canvas.PopClip();
            return bitmap;
        }
    }

    // Each of the four counts as much as it is opaque. Beyond the edge the picture goes on as it is there.
    private static BColor Mix(BBitmap picture, float x, float y)
    {
        x -= 0.5f;
        y -= 0.5f;
        int left = (int)MathF.Floor(x), top = (int)MathF.Floor(y);
        float right = x - left, lower = y - top;
        Span<double> sum = stackalloc double[4];
        foreach (var (column, row, share) in new[] { (left, top, (1 - right) * (1 - lower)), (left + 1, top, right * (1 - lower)), (left, top + 1, (1 - right) * lower), (left + 1, top + 1, right * lower) })
        {
            var pixel = picture.GetPixel(Math.Clamp(column, 0, picture.Width - 1), Math.Clamp(row, 0, picture.Height - 1));
            sum[0] += pixel.R * pixel.A * share;
            sum[1] += pixel.G * pixel.A * share;
            sum[2] += pixel.B * pixel.A * share;
            sum[3] += pixel.A * share;
        }

        return sum[3] <= 0.5
            ? BColor.Transparent
            : new BColor(ToByte(sum[0] / sum[3]), ToByte(sum[1] / sum[3]), ToByte(sum[2] / sum[3]), ToByte(sum[3]));

        static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);
    }

    // One that lies in the middle between two whole numbers may be rounded either way.
    private static void AssertClose(BColor expected, BColor actual)
    {
        if (Math.Abs(expected.A - actual.A) > 1 || (expected.A > 1 && WindowPaint.Difference(expected, actual) > 1))
            Assert.Fail($"{actual} instead of {expected}");
    }
}
