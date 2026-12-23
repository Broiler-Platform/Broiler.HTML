using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Broiler.Media;
using Broiler.Media.Image;
using Broiler.Media.Image.Managed;
using Broiler.HTML.Image.Adapters;
using Broiler.Graphics.Color;
using Broiler.Graphics.Imaging;

namespace Broiler.HTML.Image;

/// <summary>
/// Broiler-owned bitmap abstraction that routes rendering through the
/// currently selected migration backend.
/// </summary>
public sealed class BBitmap : IDisposable
{
    private static readonly MediaCodecCatalog ImageCodecs = new(ManagedImageCodecs.CreateCodecs());

    private readonly byte[] _pixels;
    private readonly IBitmapCompatSurface _compatSurface;
    private Lazy<ImageAdapter>? _half;

    public BBitmap(int width, int height)
    {
        ValidateDimensions(width, height);
        Width = width;
        Height = height;
        _pixels = new byte[checked(width * height * 4)];
        _compatSurface = CreateDefaultCompatSurface();
    }

    internal BBitmap(int width, int height, byte[] pixels, IBitmapCompatSurface? compatSurface = null)
    {
        ValidateDimensions(width, height);

        Width = width;
        Height = height;
        _pixels = pixels ?? throw new ArgumentNullException(nameof(pixels));
        _compatSurface = compatSurface ?? CreateDefaultCompatSurface();
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>
    /// The picture in half its size, for where it is shown much smaller. It is kept, as nobody changes a picture that has been
    /// loaded, and shared by all that show the same one.
    /// </summary>
    internal ImageAdapter Half
    {
        get
        {
            if (_half is null)
                Interlocked.CompareExchange(ref _half, HalfOf(this), null);
            return _half.Value;
        }
    }

    /// <summary>Makes each pixel as opaque as it is light, which is how a mask is read (CSS Masking 1 §7.10).</summary>
    internal void MakeLightOpaque()
    {
        for (int y = 0; y < Height; y++)
        {
            foreach (ref uint pixel in GetRow(y, 0, Width - 1))
            {
                uint light = (((pixel & 0xFF) * 13933) + (((pixel >> 8) & 0xFF) * 46871) + (((pixel >> 16) & 0xFF) * 4732)) >> 16;
                pixel = light * (pixel >> 24) / 255 << 24;
            }
        }
    }

    private static Lazy<ImageAdapter> HalfOf(BBitmap picture) => new(() => new ImageAdapter(HalfSize.Of(picture)));

    public BColor GetPixel(int x, int y)
    {
        return ReadPrimaryPixel(x, y);
    }

    public void SetPixel(int x, int y, BColor color)
    {
        WritePrimaryPixel(x, y, color);
        _compatSurface.SetPixel(x, y, color);
    }

    public void Clear(BColor color) => ErasePixels(color);

    internal void ErasePixels(BColor color)
    {
        Fill(_pixels, color);
        _compatSurface.Clear(color);
    }

    /// <summary>
    /// Writes one colour from column <paramref name="fromX"/> to column <paramref name="toX"/> of a row,
    /// both included. Only while <see cref="SupportsConcurrentPixelWrites"/>: it does not mirror into the
    /// compat surface as <see cref="SetPixel"/> does.
    /// </summary>
    internal void FillRow(int y, int fromX, int toX, BColor color) => Fill(MemoryMarshal.AsBytes(GetRow(y, fromX, toX)), color);

    /// <summary>
    /// The pixels from column <paramref name="fromX"/> to column <paramref name="toX"/> of a row, to be written only while
    /// <see cref="SupportsConcurrentPixelWrites"/>, like <see cref="FillRow"/>.
    /// </summary>
    internal Span<uint> GetRow(int y, int fromX, int toX) =>
        MemoryMarshal.Cast<byte, uint>(_pixels.AsSpan(GetPixelIndex(fromX, y), (toX - fromX + 1) * 4));

    /// <summary>
    /// Makes a box of pixels transparent again, as they are in a new bitmap. Only while
    /// <see cref="SupportsConcurrentPixelWrites"/>, like <see cref="FillRow"/>.
    /// </summary>
    internal void ClearBox(Rectangle box)
    {
        for (int y = box.Top; y < box.Bottom; y++)
            _pixels.AsSpan(GetPixelIndex(box.Left, y), box.Width * 4).Clear();
    }

    private static void Fill(Span<byte> rgba, BColor color)
    {
        ReadOnlySpan<byte> pixel = [color.R, color.G, color.B, color.A];
        MemoryMarshal.Cast<byte, uint>(rgba).Fill(MemoryMarshal.Read<uint>(pixel));
    }

    internal void Erase(BColor color) => Clear(color);

    public byte[] Encode(ImageEncodeFormat format = ImageEncodeFormat.Png, int quality = 100)
    {
        var sequence = ImageSequence.Static(ToImageBuffer());
        return EncodeMedia(sequence, format, quality);
    }

    public void Save(string filePath, ImageEncodeFormat format = ImageEncodeFormat.Png, int quality = 100)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        File.WriteAllBytes(filePath, Encode(format, quality));
    }

    public BBitmap Copy() => new(Width, Height, (byte[])_pixels.Clone());

    /// <summary>
    /// The backing RGBA bytes, row-major, four bytes per pixel — the same store
    /// <see cref="GetPixel"/> reads and <see cref="SetPixel"/> writes.
    /// </summary>
    /// <remarks>
    /// For assembly-internal readers that walk every pixel and would otherwise pay a call and a
    /// <see cref="BColor"/> construction each — <see cref="PixelDiffRunner"/> compares 786 432
    /// pixels of two bitmaps per WPT test. Exposed as a span rather than the array so a caller
    /// cannot hand the buffer on or resize it, and deliberately not public: the compat surface a
    /// <see cref="BBitmap"/> may carry is updated by <see cref="SetPixel"/>, so anything that
    /// *writes* has to keep going through that.
    /// </remarks>
    internal ReadOnlySpan<byte> PixelBytes => _pixels;

    /// <summary>
    /// Wraps <paramref name="pixels"/> as a bitmap without copying it. The caller must not retain
    /// the array. Assembly-internal for the same reason <see cref="PixelBytes"/> is.
    /// </summary>
    internal static BBitmap FromPixelsNoCopy(int width, int height, byte[] pixels) =>
        new(width, height, pixels);

    public BPixelBuffer ToPixelBuffer() =>
        new(Width, Height, (byte[])_pixels.Clone());

    internal BBitmap ResizeNearest(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        if (width == Width && height == Height)
            return Copy();

        var resized = new BBitmap(width, height);
        for (int y = 0; y < height; y++)
        {
            int srcY = Math.Min(Height - 1, (int)((long)y * Height / height));
            for (int x = 0; x < width; x++)
            {
                int srcX = Math.Min(Width - 1, (int)((long)x * Width / width));
                resized.SetPixel(x, y, GetPixel(srcX, srcY));
            }
        }

        return resized;
    }

    public static BBitmap Decode(byte[] data) => DecodeFrameAt(data, TimeSpan.Zero);

    /// <summary>
    /// Decodes an image and returns the frame its own animation timeline is showing at
    /// <paramref name="presentationTime"/>. A still image decodes to itself whatever the time;
    /// an animated one advances through its frame delays, so a render taken 300 ms in shows
    /// what a browser would have been showing 300 ms in rather than always frame 0.
    /// </summary>
    /// <remarks>
    /// At <see cref="TimeSpan.Zero"/> — the default for callers with no clock — the later frames
    /// are not decoded at all, so the common still-image path costs exactly what it did before.
    /// </remarks>
    public static BBitmap DecodeFrameAt(byte[] data, TimeSpan presentationTime) =>
        TryDecodeFrameAt(data, presentationTime, out var bitmap)
            ? bitmap
            : throw new NotSupportedException("Unrecognized image data. The media image codec catalog matched no image codec.");

    /// <summary>
    /// <see cref="DecodeFrameAt"/> for data that may not be an image at all: <see langword="false"/>,
    /// without an exception, when no codec in the catalog recognises it.
    /// </summary>
    /// <remarks>
    /// A page's images are decoded through this, because a resource that is not an image is an
    /// ordinary outcome for a page: a broken link, a server's error page, a <c>data:</c> URL whose
    /// bytes are something else. Throwing for it cost a first-chance exception per image, which
    /// stops a debugger set to break on thrown exceptions.
    /// Data a codec recognises but cannot decode still throws, as it does from <see cref="DecodeFrameAt"/>.
    /// </remarks>
    public static bool TryDecodeFrameAt(byte[] data, TimeSpan presentationTime, [NotNullWhen(true)] out BBitmap? bitmap)
    {
        ArgumentNullException.ThrowIfNull(data);

        bool needsTimeline = presentationTime > TimeSpan.Zero;
        if (!TryDecodeMedia(data, needsTimeline, out ImageSequence? sequence))
        {
            bitmap = null;
            return false;
        }

        bitmap = FromImageBuffer(
            needsTimeline ? sequence.FrameAt(presentationTime).Pixels : sequence.FirstFrame);
        return true;
    }

    public static BBitmap Decode(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        byte[] data;
        if (stream is MemoryStream ms)
        {
            data = ms.ToArray();
        }
        else
        {
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            data = copy.ToArray();
        }

        return Decode(data);
    }

    public static BBitmap Decode(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Decode(File.ReadAllBytes(path));
    }

    private ImageBuffer ToImageBuffer() =>
        new(Width, Height, (byte[])_pixels.Clone());

    private static BBitmap FromImageBuffer(ImageBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return new BBitmap(buffer.Width, buffer.Height, (byte[])buffer.Rgba.Clone());
    }

    // The frames decoded from bodies that stay the same array for as long as they are the same resource,
    // each kept for as long as its body is: a container's subresource cache hands every load of a URL the
    // same response, so the boxes of a document showing one image, and its next parse, get the frame back
    // as a copy instead of decoding it again.
    private static readonly ConditionalWeakTable<byte[], RememberedFrame> RememberedFrames = new();

    /// <summary>A frame kept for a body: its pixels, and whether a decode at any time gives it, or only one at time zero.</summary>
    private sealed record RememberedFrame(int Width, int Height, byte[] Rgba, bool AtAnyTime)
    {
        private readonly Lazy<ImageAdapter> _half = HalfOf(FromPixelsNoCopy(Width, Height, Rgba));

        public BBitmap Copy() => new(Width, Height, (byte[])Rgba.Clone()) { _half = _half };
    }

    /// <summary>A larger frame is decoded every time rather than kept.</summary>
    private const long MaxRememberedFrameBytes = 32L * 1024 * 1024;

    /// <summary>
    /// <see cref="TryDecodeFrameAt"/> for a body that stays the same array for as long as it is the same
    /// resource, as a response a container's subresource cache keeps is: a frame decoded from that array
    /// before is copied rather than decoded again.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The window parses a page again whenever its scripts change it, and each parse decoded every image
    /// of the page again, on the window's thread, though the cache had kept their bytes; so did each box
    /// that shows an image another box shows. reCAPTCHA's image challenge shows one picture in each tile,
    /// and a click on a tile spent a quarter to half a second decoding it again.
    /// </para>
    /// <para>
    /// A frame is kept only when every later decode would give it again: the first frame of a decode at
    /// time zero, which answers decodes at time zero, and the only frame of an image that does not
    /// animate, which answers any. The caller gets its own copy, which it owns and disposes as before.
    /// </para>
    /// </remarks>
    internal static bool TryDecodeRememberedFrameAt(byte[] data, TimeSpan presentationTime, [NotNullWhen(true)] out BBitmap? bitmap)
    {
        ArgumentNullException.ThrowIfNull(data);
        bool needsTimeline = presentationTime > TimeSpan.Zero;

        // The boxes of a page load their pictures at the same time. Those that show the same one wait for the first of them.
        lock (data)
        {
            if (RememberedFrames.TryGetValue(data, out var remembered) && (remembered.AtAnyTime || !needsTimeline))
            {
                bitmap = remembered.Copy();
                return true;
            }

            if (!TryDecodeMedia(data, needsTimeline, out ImageSequence? sequence))
            {
                bitmap = null;
                return false;
            }

            ImageBuffer frame = needsTimeline ? sequence.FrameAt(presentationTime).Pixels : sequence.FirstFrame;
            bool stillHereafter = !needsTimeline || !sequence.IsAnimated;
            if (!stillHereafter || (long)frame.Rgba.Length > MaxRememberedFrameBytes)
            {
                bitmap = new BBitmap(frame.Width, frame.Height, (byte[])frame.Rgba.Clone());
                return true;
            }

            remembered = new RememberedFrame(frame.Width, frame.Height, frame.Rgba, AtAnyTime: needsTimeline);
            RememberedFrames.AddOrUpdate(data, remembered);
            bitmap = remembered.Copy();
            return true;
        }
    }

    /// <summary>
    /// The size <paramref name="data"/>'s header gives the image, read without decoding a pixel:
    /// <see langword="false"/> when no codec recognises the data, or its codec cannot read the size
    /// from the header alone.
    /// </summary>
    internal static bool TryReadSize(byte[] data, out int width, out int height)
    {
        ArgumentNullException.ThrowIfNull(data);
        width = height = 0;

        using var probeInput = new MediaInput(new MemoryStream(data), leaveOpen: false);
        MediaCodecMatch? match = ImageCodecs.SelectAsync(MediaKind.Image, probeInput).AsTask().GetAwaiter().GetResult();
        if (match?.Codec is not ImageCodec codec || !codec.TryInspect(data, out ImageInfo? info) || info is null || info.Width <= 0 || info.Height <= 0)
            return false;

        width = (int)info.Width;
        height = (int)info.Height;
        return true;
    }

    private static bool TryDecodeMedia(byte[] data, bool preserveAnimation, [NotNullWhen(true)] out ImageSequence? sequence)
    {
        using var probeInput = new MediaInput(new MemoryStream(data), leaveOpen: false);
        MediaCodecMatch? match = ImageCodecs.SelectAsync(MediaKind.Image, probeInput).AsTask().GetAwaiter().GetResult();
        if (match?.Codec is not ImageCodec codec)
        {
            sequence = null;
            return false;
        }

        using var decodeInput = new MediaInput(new MemoryStream(data), leaveOpen: false);
        sequence = codec.DecodeAsync(decodeInput, new ImageDecodeOptions(preserveAnimation: preserveAnimation))
            .AsTask()
            .GetAwaiter()
            .GetResult();
        return true;
    }

    private static byte[] EncodeMedia(ImageSequence sequence, ImageEncodeFormat format, int quality)
    {
        ImageCodec codec = CodecFor(format);
        using var output = new MemoryStream();
        codec.EncodeAsync(sequence, output, new ImageEncodeOptions(format, quality))
            .AsTask()
            .GetAwaiter()
            .GetResult();
        return output.ToArray();
    }

    private static ImageCodec CodecFor(ImageEncodeFormat format) => format switch
    {
        ImageEncodeFormat.Png => (ImageCodec)ImageCodecs.FindById(PngImageCodec.CodecDescriptor.Id)!,
        ImageEncodeFormat.Jpeg => (ImageCodec)ImageCodecs.FindById(JpegImageCodec.CodecDescriptor.Id)!,
        ImageEncodeFormat.Bmp => (ImageCodec)ImageCodecs.FindById(BmpImageCodec.CodecDescriptor.Id)!,
        ImageEncodeFormat.Gif => (ImageCodec)ImageCodecs.FindById(GifImageCodec.CodecDescriptor.Id)!,
        ImageEncodeFormat.WebP => (ImageCodec)ImageCodecs.FindById(WebpImageCodec.CodecDescriptor.Id)!,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown image encode format."),
    };

    internal bool HasMaterializedCompatBitmap => _compatSurface.IsMaterialized;

    /// <summary>
    /// Whether pixels of this bitmap may be written from several threads at once, given each
    /// thread writes its own pixels. Gates the rasterizer's band parallelism (multithreading
    /// roadmap item #4).
    /// </summary>
    /// <remarks>
    /// A write is two steps: the managed pixel buffer, which is a byte array and so tolerates
    /// disjoint concurrent writes by construction, and a mirror into the compat surface. The
    /// mirror is what decides the answer. A surface that has never materialized a platform bitmap
    /// has nothing to mirror into — the headless raster pipeline installs exactly such a stub —
    /// whereas one backed by a real platform bitmap carries that bitmap's threading rules, which
    /// are not ours to assume. So the parallel path is taken only for the former, and any surface
    /// that reports itself materialized keeps the single-threaded rasterizer it was written
    /// against.
    /// </remarks>
    internal bool SupportsConcurrentPixelWrites => !_compatSurface.IsMaterialized;

    internal object OpenCanvas() => _compatSurface.OpenCanvas();

    internal GraphicsAdapter OpenGraphics(RectangleF clip)
    {
        var rasterCanvas = BGraphicsBackend.UseBroilerRasterPipeline ? OpenRasterCanvas() : null;
        return new GraphicsAdapter(OpenCanvas, clip, rasterCanvas, disposeCanvas: true, onDispose: SyncPixelsFromCompatBitmapIfMaterialized);
    }

    internal BCanvas OpenRasterCanvas() => new(this);

    internal GraphicsAdapter OpenGraphics(RectangleF clip, PointF translation)
    {
        var rasterCanvas = BGraphicsBackend.UseBroilerRasterPipeline ? OpenRasterCanvas() : null;
        if (rasterCanvas is not null)
        {
            rasterCanvas.Save();
            rasterCanvas.Translate(translation.X, translation.Y);
        }

        return new GraphicsAdapter(
            OpenCanvas,
            clip,
            rasterCanvas,
            disposeCanvas: true,
            restoreOnDispose: true,
            onDispose: SyncPixelsFromCompatBitmapIfMaterialized,
            initialCanvasOperation: static (canvas, state) =>
            {
                // The state is always the boxed `translation` passed below, never null.
                var offset = (PointF)state!;
                CompatCanvasOperations.Save(canvas);
                CompatCanvasOperations.Translate(canvas, offset.X, offset.Y);
            },
            initialCanvasOperationState: translation);
    }

    public void Dispose() => _compatSurface.Dispose();

    private int GetPixelIndex(int x, int y) => checked(((y * Width) + x) * 4);

    private void SyncPixelsFromCompatBitmapIfMaterialized()
    {
        if (!HasMaterializedCompatBitmap)
            return;

        SyncPixelsFromCompatBitmap();
    }

    private void SyncPixelsFromCompatBitmap() => _compatSurface.SyncToPrimaryBuffer();

    private static void ValidateDimensions(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    }

    private IBitmapCompatSurface CreateDefaultCompatSurface(object? initialBitmap = null, bool ownsBitmap = true)
        => CompatProvider.CreateBitmapCompatSurface(Width, Height, ReadPrimaryPixel, WritePrimaryPixel, initialBitmap, ownsBitmap);

    private BColor ReadPrimaryPixel(int x, int y)
    {
        int index = GetPixelIndex(x, y);
        return new BColor(_pixels[index], _pixels[index + 1], _pixels[index + 2], _pixels[index + 3]);
    }

    private void WritePrimaryPixel(int x, int y, BColor color)
    {
        int index = GetPixelIndex(x, y);
        _pixels[index] = color.R;
        _pixels[index + 1] = color.G;
        _pixels[index + 2] = color.B;
        _pixels[index + 3] = color.A;
    }
}
