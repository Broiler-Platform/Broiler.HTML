using System.Numerics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Imaging;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Resources;

namespace Broiler.HTML.Tests;

/// <summary>
/// Stands in for Direct2D, which only Windows has. Unlike the software renderer it smooths the edges of all that it draws,
/// each command by itself: where two of them meet within a pixel, what is under them shines through. It also smooths images,
/// draws half of a line on either side of its edge, and knows scaled displays.
/// </summary>
internal sealed class SmoothingRenderer : IBroilerRenderer
{
    /// <summary>What lies on an edge is inside.</summary>
    private const double Tolerance = 1e-6;

    private readonly Dictionary<ulong, BPixelBuffer> _images = [];

    public List<BSize> Images { get; } = [];

    public BImageHandle CreateImage(BPixelBuffer pixels)
    {
        var size = new BSize(pixels.Width, pixels.Height);
        Images.Add(size);
        _images.Add((ulong)Images.Count, pixels);
        return BImageHandle.FromId((ulong)Images.Count, size);
    }

    public void ReleaseImage(BImageHandle image) => Assert.True(_images.Remove(image.Handle.Id));

    public BBitmap RenderToImage(BRenderList renderList, BSurfaceDescriptor descriptor, BFrameContext frameContext)
    {
        int width = (int)Math.Ceiling(descriptor.Size.Width * descriptor.DpiScale), height = (int)Math.Ceiling(descriptor.Size.Height * descriptor.DpiScale);
        var pixels = new Vector4[width * height];
        Array.Fill(pixels, Premultiplied(frameContext.ClearColor));

        var transform = BMatrix3x2.Scale(descriptor.DpiScale, descriptor.DpiScale);
        var transforms = new Stack<BMatrix3x2>();
        var clips = new Stack<(Vector4[] Under, float[] Shown)>();
        foreach (var command in renderList.Commands)
        {
            switch (command)
            {
                case BRenderCommand.FillRect(var rect, var color):
                    Draw(CoverageOfBox(rect), _ => Premultiplied(color));
                    break;
                case BRenderCommand.FillRoundedRect(var rect, var color, var radiusX, var radiusY):
                    Draw(CoverageOfBox(rect, radiusX, radiusY), _ => Premultiplied(color));
                    break;
                case BRenderCommand.StrokeRect(var rect, var color, var thickness):
                    DrawLine(rect, color, 0, 0, thickness);
                    break;
                case BRenderCommand.StrokeRoundedRect(var rect, var color, var radiusX, var radiusY, var thickness):
                    DrawLine(rect, color, radiusX, radiusY, thickness);
                    break;
                case BRenderCommand.FillTriangle(var a, var b, var c, var color):
                    Draw(CoverageOf(RectOf(a, b, c), point => IsLeft(a, b, point) == IsLeft(b, c, point) && IsLeft(b, c, point) == IsLeft(c, a, point)), _ => Premultiplied(color));
                    break;
                case BRenderCommand.DrawImage image:
                    var (picture, from, to) = (_images[image.Image.Handle.Id], image.Source, image.Destination);
                    Draw(CoverageOfBox(to), at => (float)image.Opacity * Sample(
                        picture, from, from.X + ((at.X - to.X) / to.Width * from.Width), from.Y + ((at.Y - to.Y) / to.Height * from.Height)));
                    break;
                case BRenderCommand.PushClip(var rect):
                    clips.Push(([.. pixels], CoverageOfBox(rect)));
                    break;
                case BRenderCommand.PopClip:
                    var (under, shown) = clips.Pop();
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = Vector4.Lerp(under[i], pixels[i], shown[i]);
                    break;
                case BRenderCommand.PushTransform(var next):
                    transforms.Push(transform);
                    transform = next * transform;
                    break;
                case BRenderCommand.PopTransform:
                    transform = transforms.Pop();
                    break;
                default:
                    throw new NotSupportedException(command.GetType().Name);
            }
        }

        var bitmap = new BBitmap(width, height);
        for (int i = 0; i < pixels.Length; i++)
            bitmap.SetPixel(i % width, i / width, new BColor(ToByte(pixels[i].X), ToByte(pixels[i].Y), ToByte(pixels[i].Z)));
        return bitmap;

        void Draw(float[] coverage, Func<BPoint, Vector4> colorAt)
        {
            var toPage = Inverse(transform);
            for (int i = 0; i < pixels.Length; i++)
            {
                if (coverage[i] <= 0f)
                    continue;

                var color = coverage[i] * colorAt(toPage.Transform(new BPoint((i % width) + 0.5, (i / width) + 0.5)));
                pixels[i] = color + (pixels[i] * (1f - color.W));
            }
        }

        void DrawLine(BRect rect, BColor color, double radiusX, double radiusY, double thickness)
        {
            double half = thickness / 2;
            var outer = CoverageOfBox(Inflated(rect, half), radiusX > 0 ? radiusX + half : 0, radiusY > 0 ? radiusY + half : 0);
            var inner = CoverageOfBox(Inflated(rect, -half), Math.Max(0, radiusX - half), Math.Max(0, radiusY - half));
            Draw([.. outer.Zip(inner, static (all, hole) => all - hole)], _ => Premultiplied(color));
        }

        float[] CoverageOfBox(BRect rect, double radiusX = 0, double radiusY = 0) => CoverageOf(rect, point =>
        {
            double fromSide = Math.Min(point.X - rect.Left, rect.Right - point.X), fromEnd = Math.Min(point.Y - rect.Top, rect.Bottom - point.Y);
            if (fromSide < -Tolerance || fromEnd < -Tolerance)
                return false;
            if (fromSide >= radiusX || fromEnd >= radiusY)
                return true;

            double across = 1 - (fromSide / radiusX), down = 1 - (fromEnd / radiusY);
            return (across * across) + (down * down) <= 1 + Tolerance;
        });

        // The share of each pixel that a shape without dents covers, which lies in a rectangle.
        float[] CoverageOf(BRect rect, Func<BPoint, bool> hasPoint)
        {
            var toPage = Inverse(transform);
            var covered = new float[pixels.Length];
            for (int i = 0; i < covered.Length; i++)
            {
                var (x, y) = (i % width, i / width);

                // With the four corners of a pixel in it, all of that is.
                if (IsInside(x, y) && IsInside(x + 1, y) && IsInside(x, y + 1) && IsInside(x + 1, y + 1))
                {
                    covered[i] = 1f;
                    continue;
                }

                var center = toPage.Transform(new BPoint(x + 0.5, y + 0.5));
                double reach = Math.Abs(toPage.M11) + Math.Abs(toPage.M12) + Math.Abs(toPage.M21) + Math.Abs(toPage.M22);
                if (!Inflated(rect, reach).Contains(center))
                    continue;

                int count = 0;
                for (int part = 0; part < 256; part++)
                    count += IsInside(x + (((part % 16) + 0.5) / 16), y + (((part / 16) + 0.5) / 16)) ? 1 : 0;
                covered[i] = count / 256f;
            }

            return covered;

            bool IsInside(double x, double y) => hasPoint(toPage.Transform(new BPoint(x, y)));
        }
    }

    public void Dispose()
    {
    }

    public BImageHandle CreateImage(ReadOnlySpan<byte> encodedImage) => throw new NotSupportedException();

    public IBroilerSurface CreateSurface(BSurfaceDescriptor descriptor) => throw new NotSupportedException();

    public void Render(IBroilerSurface surface, BRenderList renderList, BFrameContext frameContext) => throw new NotSupportedException();

    /// <summary>The colour of an image between the centres of its pixels.</summary>
    private static Vector4 Sample(BPixelBuffer image, BRect source, double x, double y)
    {
        x = Math.Max(0, Math.Min(Math.Max(x, source.Left + 0.5), source.Right - 0.5) - 0.5);
        y = Math.Max(0, Math.Min(Math.Max(y, source.Top + 0.5), source.Bottom - 0.5) - 0.5);
        int column = (int)x, row = (int)y;
        return Vector4.Lerp(
            Vector4.Lerp(At(column, row), At(column + 1, row), (float)(x - column)),
            Vector4.Lerp(At(column, row + 1), At(column + 1, row + 1), (float)(x - column)),
            (float)(y - row));

        Vector4 At(int column, int row)
        {
            var pixel = image.Rgba.AsSpan(((Math.Min(row, image.Height - 1) * image.Width) + Math.Min(column, image.Width - 1)) * 4, 4);
            return Premultiplied(new BColor(pixel[0], pixel[1], pixel[2], pixel[3]));
        }
    }

    private static Vector4 Premultiplied(BColor color) => new Vector4(color.R, color.G, color.B, 255f) * (color.A / 255f / 255f);

    private static byte ToByte(float share) => (byte)Math.Clamp(MathF.Round(share * 255f), 0f, 255f);

    private static bool IsLeft(BPoint from, BPoint to, BPoint point) =>
        ((to.X - from.X) * (point.Y - from.Y)) - ((to.Y - from.Y) * (point.X - from.X)) >= 0;

    private static BRect RectOf(BPoint a, BPoint b, BPoint c) => BRect.FromLTRB(
        Math.Min(a.X, Math.Min(b.X, c.X)), Math.Min(a.Y, Math.Min(b.Y, c.Y)), Math.Max(a.X, Math.Max(b.X, c.X)), Math.Max(a.Y, Math.Max(b.Y, c.Y)));

    private static BRect Inflated(BRect rect, double by) => new(rect.X - by, rect.Y - by, Math.Max(0, rect.Width + (2 * by)), Math.Max(0, rect.Height + (2 * by)));

    private static BMatrix3x2 Inverse(BMatrix3x2 matrix)
    {
        double size = (matrix.M11 * matrix.M22) - (matrix.M12 * matrix.M21);
        return BMatrix3x2.Translation(-matrix.M31, -matrix.M32) * new BMatrix3x2(matrix.M22 / size, -matrix.M12 / size, -matrix.M21 / size, matrix.M11 / size, 0, 0);
    }
}
