using System;
using System.Buffers;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Image;

internal sealed partial class BCanvas(BBitmap bitmap) : IDisposable
{
    private readonly BBitmap _rootBitmap = bitmap ?? throw new ArgumentNullException(nameof(bitmap));
    private readonly Stack<CanvasState> _stateStack = new();
    private readonly Stack<LayerState> _layerStack = new();

    /// <summary>
    /// Blank buffers of layers that have been composited. A layer's buffer is the size of the surface,
    /// so a page with forty translucent boxes allocated forty surfaces per paint; with the buffers kept,
    /// it needs as many as its layers nest deep.
    /// </summary>
    private readonly Stack<BBitmap> _spareLayerBuffers = new();

    private readonly List<ClipOperation> _clipOperations = [];

    /// <summary>
    /// Running intersection of the <em>including</em> clip operations, one entry per entry of
    /// <see cref="_clipOperations"/>, in device pixels. The last entry is a bounding box of every
    /// pixel the clip stack can admit.
    /// </summary>
    /// <remarks>
    /// <b>It exists to bound loops, not to decide visibility.</b> <see cref="VisibilityOf"/> is still
    /// the authority — it handles exclusions, rounded corners and polygons, none of which a
    /// bounding box can express. What the box buys is that a primitive no longer walks pixels the
    /// clip is certain to reject: the sequential rasterizer stops paying per-pixel for the clipped-
    /// away part of a fill, and a tile view (whose tile is one more including clip) draws only its
    /// own rows instead of iterating the whole surface and rejecting most of it. Kept as a running
    /// intersection rather than recomputed so a push or a pop stays O(1).
    /// </remarks>
    private readonly List<RectangleF> _clipBounds = [];

    /// <summary>
    /// Whether this canvas leaves scanline bands to the caller. Set on a tile view: the tiles
    /// already own the cores, and a band split inside one would ask for tiles × cores threads.
    /// </summary>
    private readonly bool _bandsDisabled;

    private PointF _translation;
    private float _scaleX = 1f;
    private float _scaleY = 1f;

    /// <summary>Whether the current mapping mirrors the X axis (a negative <see cref="_scaleX"/>).</summary>
    /// <remarks>
    /// <see cref="Translate(RectangleF)"/> normalises a mirrored rectangle so it encloses the right
    /// pixels, which is all a solid fill needs. A primitive that samples <em>content</em> across
    /// that rectangle — a bitmap, a tile phase, a gradient ramp — needs the mirror as well, or it
    /// paints the unmirrored picture in the mirrored place. These two say which axes to reverse.
    /// </remarks>
    private bool FlipX => _scaleX < 0f;

    /// <summary>Whether the current mapping mirrors the Y axis (a negative <see cref="_scaleY"/>).</summary>
    private bool FlipY => _scaleY < 0f;

    /// <summary>
    /// A view of <paramref name="source"/>'s surface restricted to <paramref name="deviceTile"/>,
    /// carrying the transform and clip state <paramref name="source"/> has right now. See
    /// <see cref="CreateTileView"/>.
    /// </summary>
    private BCanvas(BCanvas source, RectangleF deviceTile) : this(source._rootBitmap)
    {
        _translation = source._translation;
        _scaleX = source._scaleX;
        _scaleY = source._scaleY;

        // Already in device space — these were translated when they were pushed, so they go
        // across verbatim rather than through PushClip, which would translate them twice.
        for (int i = 0; i < source._clipOperations.Count; i++)
            AddClip(source._clipOperations[i]);

        AddClip(ClipOperation.Include(deviceTile));
        _bandsDisabled = true;
    }

    /// <summary>Device-pixel width of the surface this canvas draws into.</summary>
    public int SurfaceWidth => _rootBitmap.Width;

    /// <summary>Device-pixel height of the surface this canvas draws into.</summary>
    public int SurfaceHeight => _rootBitmap.Height;

    /// <summary>Whether the surface tolerates pixel writes from more than one thread.</summary>
    public bool SupportsConcurrentPixelWrites => _rootBitmap.SupportsConcurrentPixelWrites;

    /// <summary>
    /// Creates an independent canvas over the same surface that may only write inside
    /// <paramref name="deviceTile"/>, starting from this canvas's current transform and clip.
    /// Multithreading roadmap item #5.
    /// </summary>
    /// <remarks>
    /// The view shares the surface and nothing else: its own clip list, state stack and layer stack
    /// mean two views never touch the same field, and the tile clip means they never touch the same
    /// pixel. Because the transform goes across unchanged, a primitive's device coordinates are
    /// computed by the same arithmetic on the same inputs as in the sequential replay — which is
    /// what makes the tiled image identical rather than merely equivalent. Translating geometry into
    /// tile-local space instead would have re-rounded every coordinate.
    /// </remarks>
    public BCanvas CreateTileView(RectangleF deviceTile) => new(this, deviceTile);

    public void Save() => _stateStack.Push(new CanvasState(_translation, _scaleX, _scaleY, _clipOperations.Count));

    public void Restore()
    {
        if (_stateStack.Count == 0)
            return;

        var state = _stateStack.Pop();
        _translation = state.Translation;
        _scaleX = state.ScaleX;
        _scaleY = state.ScaleY;

        while (_clipOperations.Count > state.ClipOperationCount)
            PopClip();
    }

    public void Translate(float dx, float dy) =>
        _translation = new PointF(_translation.X + dx, _translation.Y + dy);

    /// <summary>Composes a uniform scale about the surface origin (document-root viewport zoom):
    /// draws map point -> point*scale + translation. Uniform-only; byte-identical at scale 1.</summary>
    public void Scale(float scale)
    {
        _scaleX *= scale;
        _scaleY *= scale;
    }

    /// <summary>
    /// Applies a CSS 2D transform (matrix <c>[a,b,c,d,e,f]</c> about origin
    /// <paramref name="originX"/>/<paramref name="originY"/>) to the raster state, saving the prior
    /// state so <see cref="Restore"/> reverses it. Returns <c>false</c> — without touching state —
    /// when the matrix is not expressible on this canvas, which maps a point per axis as
    /// <c>p*scale + translation</c>: rotation and skew (the <c>b</c>/<c>c</c> terms) are rejected so
    /// the caller can route those to the fuller compat backend. Translation and axis-aligned scale —
    /// including <em>non-uniform</em> scale (<c>scaleX</c>/<c>scaleY</c>/<c>scale(x, y)</c>) — are
    /// folded into <see cref="_scaleX"/>/<see cref="_scaleY"/>/<see cref="_translation"/> so
    /// transformed content actually rasterises instead of vanishing when the compat backend is a stub.
    /// <para>
    /// A <em>negative</em> factor is one of those: a mirror (<c>scaleX(-1)</c>, <c>scale(-1)</c>)
    /// and the half-turn <c>rotate(180deg)</c> — whose <c>b</c>/<c>c</c> terms are zero — map each
    /// axis onto itself reversed, which this canvas expresses. See <see cref="FlipX"/> for what the
    /// primitives do with it.
    /// </para>
    /// </summary>
    public bool TrySaveTransform(float[] matrix, float originX, float originY)
    {
        if (matrix is null || matrix.Length < 6)
            return false;

        float a = matrix[0], b = matrix[1], c = matrix[2], d = matrix[3], e = matrix[4], f = matrix[5];

        // Only translation + axis-aligned scale survive this canvas's per-axis point mapping. b/c
        // carry rotation/skew, which the raster canvas cannot express; those still fall back.
        const float epsilon = 1e-4f;
        if (MathF.Abs(b) > epsilon || MathF.Abs(c) > epsilon)
            return false;

        float scaleX = a, scaleY = d;

        // Transform-origin applies to the whole transform, per axis:
        // p' = scale*(p - origin) + origin + (e,f).
        float localTranslateX = originX * (1f - scaleX) + e;
        float localTranslateY = originY * (1f - scaleY) + f;

        // Compose ahead of the existing surface mapping (p -> p*_scale + _translation, per axis): a
        // child point p becomes (scale*p + localTranslate) which the surface then maps, giving
        // p*(scale*_scale) + (localTranslate*_scale + _translation).
        Save();
        _translation = new PointF(
            localTranslateX * _scaleX + _translation.X,
            localTranslateY * _scaleY + _translation.Y);
        _scaleX *= scaleX;
        _scaleY *= scaleY;
        return true;
    }

    public void Clear(BColor color)
    {
        CurrentTarget.ErasePixels(color);
        MarkPainted(new Rectangle(0, 0, SurfaceWidth, SurfaceHeight));
    }

    public void PushClip(RectangleF rect) => AddClip(ClipOperation.Include(ToPixels(rect)));

    public void PushClipExclude(RectangleF rect) => AddClip(ClipOperation.Exclude(ToPixels(rect)));

    /// <summary>
    /// Clips subsequent drawing to an arbitrary closed polygon (CSS <c>clip-path: polygon()</c>).
    /// Vertices are in canvas-local coordinates and go through the same surface mapping as every
    /// other geometry. Fewer than three vertices encloses no area, so it clips everything away.
    /// </summary>
    public void PushClipPolygon(IReadOnlyList<PointF> points)
    {
        if (points is null || points.Count < 3)
        {
            AddClip(ClipOperation.Include(RectangleF.Empty));
            return;
        }

        var translated = new PointF[points.Count];
        for (int i = 0; i < points.Count; i++)
            translated[i] = Translate(points[i]);

        AddClip(ClipOperation.IncludePolygon(translated));
    }

    public void PopClip()
    {
        if (_clipOperations.Count == 0)
            return;

        _clipOperations.RemoveAt(_clipOperations.Count - 1);
        _clipBounds.RemoveAt(_clipBounds.Count - 1);
    }

    /// <summary>
    /// Appends a clip operation and the bounding box the stack admits once it is in effect.
    /// </summary>
    /// <remarks>
    /// An <em>excluding</em> operation carries the running box forward unchanged: it removes pixels
    /// from the admitted set and can never add one, so it cannot narrow a bound that has to stay a
    /// superset of what <see cref="VisibilityOf"/> accepts. A rounded or polygon clip narrows to its
    /// bounding box, which is exactly what <see cref="ClipOperation.Rect"/> already holds.
    /// </remarks>
    private void AddClip(ClipOperation operation)
    {
        var previous = _clipBounds.Count > 0 ? _clipBounds[^1] : (RectangleF?)null;
        var bounds = operation.IsExclude
            ? previous ?? TargetBounds
            : previous is { } current ? RectangleF.Intersect(current, operation.Rect) : operation.Rect;

        _clipOperations.Add(operation);
        _clipBounds.Add(bounds);
    }

    /// <summary>
    /// Stands in for "nothing has narrowed the clip yet" when an excluding operation arrives first,
    /// so the running list stays dense and every entry is a real rectangle.
    /// </summary>
    /// <remarks>
    /// The surface, not an enormous rectangle: the box only ever has to be a superset of the pixels
    /// that can be written, and no pixel outside the surface can be. A sentinel built from
    /// <c>float.MaxValue</c> would be a superset too, and would then be cast to <c>int</c> by
    /// <see cref="NarrowToClip"/> — a conversion that is undefined once the value leaves
    /// <c>int</c>'s range. A layer that is larger than the surface (<see cref="TrySaveWarpLayer"/>)
    /// counts with its own size while it is open.
    /// </remarks>
    private RectangleF TargetBounds => new(0f, 0f, CurrentTarget.Width, CurrentTarget.Height);

    /// <summary>
    /// Device-space bounding box of everything the clip stack can admit, or <c>null</c> when
    /// nothing has narrowed it.
    /// </summary>
    private RectangleF? CurrentClipBounds => _clipBounds.Count > 0 ? _clipBounds[^1] : null;

    /// <summary>The place of a rectangle on the surface, from one pixel to another.</summary>
    private RectangleF ToPixels(RectangleF rect) => WholePixels.Of(Translate(rect));

    public SizeF PixelsPerUnit => new(MathF.Abs(_scaleX), MathF.Abs(_scaleY));

    /// <summary>The same place in the coordinates of what is drawn.</summary>
    public RectangleF MoveToPixels(RectangleF rect)
    {
        if (_scaleX == 0f || _scaleY == 0f)
            return rect;

        var place = ToPixels(rect);
        float left = (place.Left - _translation.X) / _scaleX, right = (place.Right - _translation.X) / _scaleX;
        float top = (place.Top - _translation.Y) / _scaleY, bottom = (place.Bottom - _translation.Y) / _scaleY;
        return RectangleF.FromLTRB(Math.Min(left, right), Math.Min(top, bottom), Math.Max(left, right), Math.Max(top, bottom));
    }

    /// <summary>The pixels that a rectangle covers, the last ones included. However thin it is, it has one.</summary>
    /// <returns><see langword="false"/> if it has no extent.</returns>
    private bool TryGetPixels(RectangleF rect, out int minX, out int minY, out int maxX, out int maxY)
    {
        var place = ToPixels(rect);
        (minX, minY) = ((int)place.Left, (int)place.Top);
        (maxX, maxY) = (Math.Max(minX, (int)place.Right - 1), Math.Max(minY, (int)place.Bottom - 1));
        return Translate(rect) is { Width: > 0, Height: > 0 };
    }

    public void FillRect(RectangleF rect, BColor color)
    {
        if (!TryGetPixels(rect, out int minX, out int minY, out int maxX, out int maxY)
            || !BeginPrimitive(ref minX, ref minY, ref maxX, ref maxY, out var target, out bool allVisible))
        {
            return;
        }

        bool fillsRows = target.SupportsConcurrentPixelWrites;
        ForEachBand(minY, maxY, minX, maxX, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                var row = RowAt(y, minX, maxX, allVisible);
                bool fillsMiddle = fillsRows && row.WholeFrom <= row.WholeTo;
                if (fillsMiddle)
                    BlendRow(target, y, row.WholeFrom, row.WholeTo, color);

                for (int x = minX; x <= maxX; x++)
                {
                    if (fillsMiddle && x == row.WholeFrom)
                        x = row.WholeTo + 1;
                    if (x <= maxX && row[x] is > 0f and var shown)
                        BlendPixel(target, x, y, Shown(color, shown));
                }
            }
        });
    }

    /// <summary>
    /// Splits a fill's scanlines into bands across threads, or runs them inline when the fill is
    /// too small to be worth it. Multithreading roadmap item #4; the reasoning is on
    /// <see cref="BRasterParallelism"/>.
    /// </summary>
    /// <remarks>
    /// Takes the clipped pixel bounds rather than a row count because the decision is about area:
    /// a hundred-row fill one pixel wide is not worth a thread and a two-row fill across a 4K
    /// surface may be. <see cref="CurrentTarget"/> is read here — once, before any band starts —
    /// so the layer a fill draws into is fixed for the whole fill, exactly as it is in the
    /// sequential path.
    /// </remarks>
    private void ForEachBand(int minY, int maxY, int minX, int maxX, Action<int, int> band) =>
        BRasterParallelism.ForEachBand(minY, maxY, maxX - minX + 1,
            !_bandsDisabled && CurrentTarget.SupportsConcurrentPixelWrites,
            band);

    public void DrawLine(PointF start, PointF end, BColor color, float strokeWidth = 1f)
    {
        var p1 = Translate(start);
        var p2 = Translate(end);
        // Stroke width has no single value under non-uniform scale; use the geometric mean of the
        // axis scales (equal to the uniform scale when scaleX == scaleY, so byte-identical there).
        // Absolute values: a mirrored axis is still the same magnification, and a single negative
        // factor would make the product negative and the square root NaN.
        float radius = Math.Max(0.5f, strokeWidth * MathF.Sqrt(MathF.Abs(_scaleX * _scaleY)) / 2f);

        int minX = (int)Math.Floor(Math.Min(p1.X, p2.X) - radius);
        int minY = (int)Math.Floor(Math.Min(p1.Y, p2.Y) - radius);
        int maxX = (int)Math.Ceiling(Math.Max(p1.X, p2.X) + radius);
        int maxY = (int)Math.Ceiling(Math.Max(p1.Y, p2.Y) + radius);
        if (!BeginPrimitive(ref minX, ref minY, ref maxX, ref maxY, out var target, out bool allVisible))
            return;

        ForEachBand(minY, maxY, minX, maxX, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                var row = RowAt(y, minX, maxX, allVisible);
                for (int x = minX; x <= maxX; x++)
                {
                    float shown = row[x];
                    if (shown <= 0f)
                        continue;

                    float distance = DistanceToSegment(x + 0.5f, y + 0.5f, p1, p2);
                    if (distance <= radius)
                        BlendPixel(target, x, y, Shown(color, shown));
                }
            }
        });
    }

    public void DrawRectangleStroke(RectangleF rect, BColor color, float strokeWidth = 1f)
    {
        strokeWidth = Math.Max(1f, strokeWidth);
        FillRect(new RectangleF(rect.X, rect.Y, rect.Width, strokeWidth), color);
        FillRect(new RectangleF(rect.X, rect.Bottom - strokeWidth, rect.Width, strokeWidth), color);

        // The corners are in these already.
        float top = rect.Y + strokeWidth, height = rect.Height - (2f * strokeWidth);
        FillRect(new RectangleF(rect.X, top, strokeWidth, height), color);
        FillRect(new RectangleF(rect.Right - strokeWidth, top, strokeWidth, height), color);
    }

    public void FillPolygon(PointF[] points, BColor color)
    {
        if (points == null || points.Length < 3)
            return;

        var translated = new PointF[points.Length];
        float minX = float.PositiveInfinity;
        float minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxY = float.NegativeInfinity;

        for (int i = 0; i < points.Length; i++)
        {
            var point = Translate(points[i]);
            translated[i] = point;
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
        }

        int startX = (int)Math.Floor(minX);
        int startY = (int)Math.Floor(minY);
        int endX = (int)Math.Ceiling(maxX);
        int endY = (int)Math.Ceiling(maxY);
        if (!BeginPrimitive(ref startX, ref startY, ref endX, ref endY, out var target, out bool allVisible))
            return;

        // A border side's mitres are anti-aliased; its own axis-aligned edges, and every other
        // polygon, are filled by testing the pixel centre as they always have been. See
        // Broiler.Layout.Engine.BorderAntialiasing for why this is a lever the border path pins
        // rather than the rasteriser's default: two shapes sharing an edge, each blended
        // independently, leave the background showing through the seam.
        bool antialias = Broiler.Layout.Engine.BorderAntialiasing.Active;

        if (!antialias)
        {
            ForEachBand(startY, endY, startX, endX, (fromY, toY) => FillPolygonRows(target, translated, color, (startX, endX), (fromY, toY), allVisible));
            return;
        }

        ForEachBand(startY, endY, startX, endX, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                var row = RowAt(y, startX, endX, allVisible);
                for (int x = startX; x <= endX; x++)
                {
                    float shown = row[x];
                    if (shown <= 0f)
                        continue;

                    float coverage = BorderAntialiasing.Coverage(translated, x, y);
                    if (coverage <= 0f)
                        continue;

                    var covered = coverage >= 1f
                        ? color
                        : BColor.FromArgb((byte)Math.Clamp((int)Math.Round(color.A * coverage), 0, 255),
                            color.R, color.G, color.B);
                    if (covered.A > 0)
                        BlendPixel(target, x, y, Shown(covered, shown));
                }
            }
        });
    }

    /// <summary>
    /// Fills the pixels with their centre in a polygon, that is with an odd number of its edges to their right. Where those cross
    /// a row is worked out once for all of its pixels, as an icon can have thousands.
    /// </summary>
    private void FillPolygonRows(BBitmap target, PointF[] polygon, BColor color, (int From, int To) columns, (int From, int To) rows, bool allVisible)
    {
        const int stackLimit = 256;
        Span<float> crossings = polygon.Length <= stackLimit ? stackalloc float[polygon.Length] : new float[polygon.Length];
        for (int y = rows.From; y <= rows.To; y++)
        {
            int count = 0;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                if (CrossingAt(polygon[i], polygon[j], y + 0.5f) is { } crossing)
                    crossings[count++] = crossing;
            }

            if (count == 0)
                continue;

            crossings[..count].Sort();
            var row = RowAt(y, columns.From, columns.To, allVisible);
            int passed = 0, last = Math.Min(columns.To, (int)Math.Ceiling(crossings[count - 1]));
            for (int x = Math.Max(columns.From, (int)Math.Floor(crossings[0]) - 1); x <= last; x++)
            {
                while (passed < count && crossings[passed] <= x + 0.5f)
                    passed++;
                if ((count - passed) % 2 != 0 && row[x] is > 0f and var shown)
                    BlendPixel(target, x, y, Shown(color, shown));
            }
        }
    }

    /// <summary>One edge of an outline in device space, and the rows it spans: from <c>Top</c> up to, not including, <c>Bottom</c>.</summary>
    private readonly record struct GlyphEdge(float Top, float Bottom, PointF From, float DeltaX, float DeltaY)
    {
        public int Direction => DeltaY > 0f ? 1 : -1;
    }

    /// <summary>
    /// Fills glyph contours (closed polygons) using the non-zero winding rule with anti-aliasing
    /// (vertical supersampling plus horizontal fractional coverage).  Used by the text backend to
    /// rasterise glyph outlines.  The <paramref name="color"/>'s alpha is modulated by per-pixel
    /// coverage.
    /// </summary>
    /// <param name="contours">
    /// The polygons: in user-space pixels, or in the font's units when <paramref name="placement"/> says
    /// where they go.
    /// </param>
    /// <remarks>
    /// Text is the one primitive a page issues thousands of times, so a glyph allocates nothing here: its
    /// edges go from the font's own outline straight into a pooled list. Sorted by where they start, the
    /// edges let a scanline look only at those that reach it instead of at the whole outline.
    /// </remarks>
    public void FillGlyphContours(IReadOnlyList<PointF[]> contours, BColor color, GlyphPlacement? placement = null) =>
        FillContours(contours, new ContourFill(color), placement);

    /// <summary>Fills any outlines in the same way.</summary>
    public void FillContours(IReadOnlyList<PointF[]> contours, ContourFill fill, GlyphPlacement? placement = null)
    {
        if (contours == null || contours.Count == 0 || fill.Color.A == 0)
            return;

        int pointCount = 0;
        for (int ci = 0; ci < contours.Count; ci++)
            pointCount += contours[ci].Length;
        if (pointCount == 0)
            return;

        var edges = ArrayPool<GlyphEdge>.Shared.Rent(pointCount);
        try
        {
            int edgeCount = CollectGlyphEdges(contours, placement, edges, out var bounds);
            int minX = (int)Math.Floor(bounds.Left);
            int minY = (int)Math.Floor(bounds.Top);
            int maxX = (int)Math.Ceiling(bounds.Right);
            int maxY = (int)Math.Ceiling(bounds.Bottom);
            if (edgeCount == 0 || !BeginPrimitive(ref minX, ref minY, ref maxX, ref maxY, out var target, out bool allVisible))
                return;

            var sorted = edges.AsSpan(0, edgeCount);
            sorted.Sort(static (left, right) => left.Top.CompareTo(right.Top));

            if (BRasterParallelism.StaysInline(minY, maxY, maxX - minX + 1, !_bandsDisabled && target.SupportsConcurrentPixelWrites))
                FillGlyphRows(sorted, target, fill, minX, maxX, minY, maxY, allVisible);
            else
                FillGlyphBands(edges, edgeCount, target, fill, minX, maxX, minY, maxY, allVisible);
        }
        finally
        {
            ArrayPool<GlyphEdge>.Shared.Return(edges);
        }
    }

    /// <summary>
    /// Writes the edges of <paramref name="contours"/> that cross a scanline into <paramref name="edges"/>
    /// and returns how many there are.
    /// </summary>
    private int CollectGlyphEdges(IReadOnlyList<PointF[]> contours, GlyphPlacement? placement, GlyphEdge[] edges, out RectangleF bounds)
    {
        bool isPlaced = placement.HasValue;
        var place = placement.GetValueOrDefault();
        int count = 0;
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;

        for (int ci = 0; ci < contours.Count; ci++)
        {
            var contour = contours[ci];
            if (contour.Length == 0)
                continue;

            var first = Translate(isPlaced ? place.Map(contour[0]) : contour[0]);
            var from = first;
            for (int i = 1; i <= contour.Length; i++)
            {
                if (from.X < minX) minX = from.X;
                if (from.Y < minY) minY = from.Y;
                if (from.X > maxX) maxX = from.X;
                if (from.Y > maxY) maxY = from.Y;

                // The last point closes the contour back to the first.
                var to = first;
                if (i < contour.Length)
                    to = Translate(isPlaced ? place.Map(contour[i]) : contour[i]);

                if (from.Y != to.Y)
                    edges[count++] = new GlyphEdge(Math.Min(from.Y, to.Y), Math.Max(from.Y, to.Y), from, to.X - from.X, to.Y - from.Y);

                from = to;
            }
        }

        bounds = RectangleF.FromLTRB(minX, minY, maxX, maxY);
        return count;
    }

    /// <summary>
    /// Fills a glyph large enough to be split: a drop cap, headline text. On its own so that only such a
    /// glyph pays for the delegate.
    /// </summary>
    private void FillGlyphBands(GlyphEdge[] edges, int edgeCount, BBitmap target, ContourFill fill, int minX, int maxX, int minY, int maxY, bool allVisible) =>
        ForEachBand(minY, maxY, minX, maxX, (fromY, toY) =>
            FillGlyphRows(edges.AsSpan(0, edgeCount), target, fill, minX, maxX, fromY, toY, allVisible));

    /// <summary>
    /// Fills the rows from <paramref name="fromY"/> to <paramref name="toY"/> of a glyph whose
    /// <paramref name="edges"/> are sorted by <see cref="GlyphEdge.Top"/>.
    /// </summary>
    private void FillGlyphRows(ReadOnlySpan<GlyphEdge> edges, BBitmap target, ContourFill fill, int minX, int maxX, int fromY, int toY, bool allVisible)
    {
        const int subSamples = 4;
        const int stackLimit = 256;

        // Up to so many, putting each in its place takes no longer than sorting them.
        const int fewCrossings = 64;
        int width = maxX - minX + 1;
        Span<float> coverage = width <= stackLimit ? stackalloc float[width] : new float[width];

        // The edges that reach the current scanline, by index, and where they cross it, left to right.
        Span<int> active = edges.Length <= stackLimit ? stackalloc int[edges.Length] : new int[edges.Length];
        Span<float> crossings = edges.Length <= stackLimit ? stackalloc float[edges.Length] : new float[edges.Length];
        Span<int> directions = edges.Length <= stackLimit ? stackalloc int[edges.Length] : new int[edges.Length];
        int activeCount = 0;
        int next = 0;

        for (int y = fromY; y <= toY; y++)
        {
            coverage.Clear();

            for (int s = 0; s < subSamples; s++)
            {
                float sampleY = y + (s + 0.5f) / subSamples;
                while (next < edges.Length && edges[next].Top <= sampleY)
                    active[activeCount++] = next++;

                int crossingCount = 0;
                bool areMany = activeCount > fewCrossings;
                for (int i = 0; i < activeCount;)
                {
                    ref readonly var edge = ref edges[active[i]];
                    if (sampleY >= edge.Bottom)
                    {
                        // Passed for good: the last active edge takes its place and is looked at next.
                        active[i] = active[--activeCount];
                        continue;
                    }

                    float t = (sampleY - edge.From.Y) / edge.DeltaY;
                    float x = edge.From.X + t * edge.DeltaX;
                    int slot = crossingCount++;
                    for (; !areMany && slot > 0 && crossings[slot - 1] > x; slot--)
                    {
                        crossings[slot] = crossings[slot - 1];
                        directions[slot] = directions[slot - 1];
                    }

                    crossings[slot] = x;
                    directions[slot] = edge.Direction;
                    i++;
                }

                if (areMany)
                    crossings[..crossingCount].Sort(directions[..crossingCount]);

                int winding = 0;
                for (int i = 0; i < crossingCount - 1; i++)
                {
                    winding += directions[i];
                    if (fill.IsEvenOdd ? winding % 2 != 0 : winding != 0)
                        AccumulateGlyphSpan(coverage, minX, crossings[i], crossings[i + 1], 1f / subSamples);
                }
            }

            var row = RowAt(y, minX, maxX, allVisible);
            for (int i = 0; i < width; i++)
            {
                float cov = coverage[i];
                if (cov <= 0f)
                    continue;
                if (cov > 1f)
                    cov = 1f;

                int x = minX + i;
                cov *= row[x];
                if (cov <= 0f)
                    continue;

                var color = fill.ColorAt is { } colorAt ? colorAt(x, y) : fill.Color;
                byte a = (byte)Math.Clamp((int)Math.Round(color.A * cov), 0, 255);
                BlendPixel(target, x, y, new BColor(color.R, color.G, color.B, a));
            }
        }
    }

    private static void AccumulateGlyphSpan(Span<float> coverage, int minX, float spanStart, float spanEnd, float weight)
    {
        if (spanEnd <= spanStart)
            return;

        int width = coverage.Length;
        int ixStart = Math.Max(0, (int)Math.Floor(spanStart) - minX);
        int ixEnd = Math.Min(width, (int)Math.Ceiling(spanEnd) - minX);

        for (int ix = ixStart; ix < ixEnd; ix++)
        {
            float pixelLeft = minX + ix;
            float pixelRight = pixelLeft + 1f;
            float covLeft = Math.Max(spanStart, pixelLeft);
            float covRight = Math.Min(spanEnd, pixelRight);
            float frac = covRight - covLeft;
            if (frac > 0f)
                coverage[ix] += frac * weight;
        }
    }

    public void DrawBitmap(BBitmap source, RectangleF destRect, RectangleF srcRect)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (destRect.Width <= 0 || destRect.Height <= 0 || srcRect.Width <= 0 || srcRect.Height <= 0)
            return;

        var translatedDest = Translate(destRect);
        if (!TryGetPixels(destRect, out int startX, out int startY, out int endX, out int endY)
            || !BeginPrimitive(ref startX, ref startY, ref endX, ref endY, out var target, out bool allVisible))
        {
            return;
        }

        bool flipX = FlipX;
        bool flipY = FlipY;

        // A scaled draw needs a filter. Point sampling is exact when the destination is the
        // source's own size, but at any other size it quantises every sample to one source
        // pixel: at a 330->320 downscale it drops ten columns outright, and a photo comes out
        // visibly different from what a browser draws even though the layout is right.
        // Bilinear is what the reference engine's default scaling quality matches.
        if (Math.Abs(translatedDest.Width - srcRect.Width) > 0.01f || Math.Abs(translatedDest.Height - srcRect.Height) > 0.01f)
        {
            DrawScaled(source, translatedDest, srcRect, Rectangle.FromLTRB(startX, startY, endX, endY), target, allVisible);
            return;
        }

        ForEachBand(startY, endY, startX, endX, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                var row = RowAt(y, startX, endX, allVisible);
                for (int x = startX; x <= endX; x++)
                {
                    float shown = row[x];
                    if (shown <= 0f)
                        continue;

                    float normalizedX = ((x + 0.5f) - translatedDest.Left) / translatedDest.Width;
                    float normalizedY = ((y + 0.5f) - translatedDest.Top) / translatedDest.Height;

                    // Under a mirrored axis the destination rectangle was normalised, so walking it
                    // left-to-right walks the source right-to-left: read the source from the far end.
                    if (flipX)
                        normalizedX = 1f - normalizedX;
                    if (flipY)
                        normalizedY = 1f - normalizedY;

                    int srcX = Math.Clamp((int)Math.Floor(srcRect.Left + (normalizedX * srcRect.Width)), 0, source.Width - 1);
                    int srcY = Math.Clamp((int)Math.Floor(srcRect.Top + (normalizedY * srcRect.Height)), 0, source.Height - 1);
                    BlendPixel(target, x, y, Shown(source.GetPixel(srcX, srcY), shown));
                }
            }
        });
    }

    public void DrawPathStroke(IReadOnlyList<PointF> points, BColor color, float strokeWidth = 1f)
    {
        if (points == null || points.Count < 2)
            return;

        for (int i = 1; i < points.Count; i++)
            DrawLine(points[i - 1], points[i], color, strokeWidth);
    }

    public void FillRectTiled(BBitmap source, RectangleF destRect, RectangleF srcRect, PointF tileOrigin)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (destRect.Width <= 0 || destRect.Height <= 0 || srcRect.Width <= 0 || srcRect.Height <= 0)
            return;

        var translatedDest = Translate(destRect);
        var translatedOrigin = Translate(tileOrigin) + new SizeF(WholePixels.Up, WholePixels.Up);
        int minX = (int)Math.Floor(translatedDest.Left);
        int minY = (int)Math.Floor(translatedDest.Top);
        int maxX = (int)Math.Ceiling(translatedDest.Right) - 1;
        int maxY = (int)Math.Ceiling(translatedDest.Bottom) - 1;
        if (!BeginPrimitive(ref minX, ref minY, ref maxX, ref maxY, out var target, out bool allVisible))
            return;

        // The tile phase runs along the element's own axes and in its own pixels. A mirrored axis
        // reverses the offset from the tile origin, which mirrors both the tiling order and the tile's
        // own content — reading the source at the local coordinate does both. The source column depends
        // on x alone, so it is worked out once for all rows.
        var srcColumns = new int[maxX - minX + 1];
        for (int x = minX; x <= maxX; x++)
        {
            float phaseX = (x + 0.5f - translatedOrigin.X) / _scaleX;
            srcColumns[x - minX] = Math.Clamp(
                (int)Math.Floor(srcRect.Left + PositiveModulo(phaseX, srcRect.Width)),
                0,
                source.Width - 1);
        }

        ForEachBand(minY, maxY, minX, maxX, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                float phaseY = (y + 0.5f - translatedOrigin.Y) / _scaleY;
                int srcY = Math.Clamp(
                    (int)Math.Floor(srcRect.Top + PositiveModulo(phaseY, srcRect.Height)),
                    0,
                    source.Height - 1);

                var row = RowAt(y, minX, maxX, allVisible);
                for (int x = minX; x <= maxX; x++)
                {
                    float shown = row[x];
                    if (shown <= 0f)
                        continue;

                    BlendPixel(target, x, y, Shown(source.GetPixel(srcColumns[x - minX], srcY), shown));
                }
            }
        });
    }

    public void FillLinearGradientRect(RectangleF rect, IReadOnlyList<BColor> colors, IReadOnlyList<float>? positions, float angle)
    {
        if (colors == null || colors.Count == 0 || rect.Width <= 0 || rect.Height <= 0)
            return;

        if (colors.Count == 1)
        {
            FillRect(rect, colors[0]);
            return;
        }

        var translatedRect = Translate(rect);
        int minX = (int)Math.Floor(translatedRect.Left);
        int minY = (int)Math.Floor(translatedRect.Top);
        int maxX = (int)Math.Ceiling(translatedRect.Right) - 1;
        int maxY = (int)Math.Ceiling(translatedRect.Bottom) - 1;
        if (!BeginPrimitive(ref minX, ref minY, ref maxX, ref maxY, out var target, out bool allVisible))
            return;
        var normalizedPositions = NormalizeGradientPositions(colors.Count, positions);
        var (startPoint, endPoint) = GetGradientEndpoints(translatedRect, angle);

        // The gradient line is stated in the element's own space. A mirrored axis reflects it
        // inside the (already normalised) rectangle — reflecting the two endpoints is that same
        // reflection, and it keeps the ramp attached to the edges the author aimed it at.
        startPoint = MirrorInto(startPoint, translatedRect);
        endPoint = MirrorInto(endPoint, translatedRect);

        float gradientX = endPoint.X - startPoint.X;
        float gradientY = endPoint.Y - startPoint.Y;
        float gradientLengthSquared = (gradientX * gradientX) + (gradientY * gradientY);

        if (gradientLengthSquared <= 0f)
        {
            FillRect(rect, colors[^1]);
            return;
        }

        var ramp = AsArray(colors);

        ForEachBand(minY, maxY, minX, maxX, (fromY, toY) =>
        {
            // Every pixel of a row of a vertical gradient is at the same point of the ramp.
            float sampledT = float.NaN;
            BColor color = default;

            for (int y = fromY; y <= toY; y++)
            {
                var row = RowAt(y, minX, maxX, allVisible);
                for (int x = minX; x <= maxX; x++)
                {
                    float shown = row[x];
                    if (shown <= 0f)
                        continue;

                    float sampleX = x + 0.5f;
                    float sampleY = y + 0.5f;
                    float t = Math.Clamp((((sampleX - startPoint.X) * gradientX) + ((sampleY - startPoint.Y) * gradientY)) / gradientLengthSquared, 0f, 1f);
                    if (t != sampledT)
                    {
                        sampledT = t;
                        color = SampleGradientColor(ramp, normalizedPositions, t);
                    }

                    BlendPixel(target, x, y, Shown(color, shown));
                }
            }
        });
    }

    /// <summary>
    /// Fills a rectangle with a radial gradient.  The gradient centre is given as
    /// normalised fractions of the rectangle dimensions (<paramref name="centerX"/>
    /// and <paramref name="centerY"/>); one outside 0.0–1.0 lies outside the rectangle.
    /// </summary>
    /// <param name="radii">
    /// The radii of the ellipse on which the last position, 1.0, lies. Without them it runs through the
    /// corner farthest from the centre, as CSS's default, <c>farthest-corner</c>, has it.
    /// </param>
    public void FillRadialGradientRect(RectangleF rect, IReadOnlyList<BColor> colors, IReadOnlyList<float>? positions, float centerX, float centerY, SizeF? radii = null)
    {
        if (colors == null || colors.Count == 0 || rect.Width <= 0 || rect.Height <= 0)
            return;

        if (colors.Count == 1)
        {
            FillRect(rect, colors[0]);
            return;
        }

        var translatedRect = Translate(rect);
        int minX = (int)Math.Floor(translatedRect.Left);
        int minY = (int)Math.Floor(translatedRect.Top);
        int maxX = (int)Math.Ceiling(translatedRect.Right) - 1;
        int maxY = (int)Math.Ceiling(translatedRect.Bottom) - 1;
        if (!BeginPrimitive(ref minX, ref minY, ref maxX, ref maxY, out var target, out bool allVisible))
            return;

        var normalizedPositions = NormalizeGradientPositions(colors.Count, positions);

        // The centre is a fraction of the element's own box, so a mirrored axis measures it from
        // the opposite edge of the (already normalised) rectangle.
        float cx = translatedRect.Left + ((FlipX ? 1f - centerX : centerX) * translatedRect.Width);
        float cy = translatedRect.Top + ((FlipY ? 1f - centerY : centerY) * translatedRect.Height);

        // The ellipse through the farthest corner has the proportions of the one that reaches the
        // farthest sides, and is √2 times as large (CSS Images 3 §3.2).
        float rx = radii is { } given
            ? given.Width * MathF.Abs(_scaleX)
            : MathF.Sqrt(2f) * Math.Max(Math.Abs(cx - translatedRect.Left), Math.Abs(cx - translatedRect.Right));
        float ry = radii is { } alsoGiven
            ? alsoGiven.Height * MathF.Abs(_scaleY)
            : MathF.Sqrt(2f) * Math.Max(Math.Abs(cy - translatedRect.Top), Math.Abs(cy - translatedRect.Bottom));

        if (rx <= 0 || ry <= 0)
        {
            FillRect(rect, colors[^1]);
            return;
        }

        var ramp = AsArray(colors);

        ForEachBand(minY, maxY, minX, maxX, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                var row = RowAt(y, minX, maxX, allVisible);
                for (int x = minX; x <= maxX; x++)
                {
                    float shown = row[x];
                    if (shown <= 0f)
                        continue;

                    float dx = (x + 0.5f - cx) / rx;
                    float dy = (y + 0.5f - cy) / ry;
                    float t = (float)Math.Sqrt((dx * dx) + (dy * dy));

                    // Past the end is the last colour, whatever other stops lie on the end itself.
                    var color = t > 1f ? ramp[^1] : SampleGradientColor(ramp, normalizedPositions, t);
                    BlendPixel(target, x, y, Shown(color, shown));
                }
            }
        });
    }

    /// <summary>
    /// Fills a rectangle with a conic (angular) gradient.  The gradient sweeps
    /// colours around the centre (given as normalised fractions of the
    /// rectangle).  <paramref name="fromAngleDeg"/> is the starting angle in
    /// degrees, measured clockwise from 12 o'clock per the CSS
    /// <c>conic-gradient()</c> convention.  Stop <paramref name="positions"/>
    /// are fractions of a full turn (0.0 = 0deg, 1.0 = 360deg).
    /// </summary>
    public void FillConicGradientRect(RectangleF rect, IReadOnlyList<BColor> colors, IReadOnlyList<float>? positions, float centerX, float centerY, float fromAngleDeg)
    {
        if (colors == null || colors.Count == 0 || rect.Width <= 0 || rect.Height <= 0)
            return;

        if (colors.Count == 1)
        {
            FillRect(rect, colors[0]);
            return;
        }

        var translatedRect = Translate(rect);
        int minX = (int)Math.Floor(translatedRect.Left);
        int minY = (int)Math.Floor(translatedRect.Top);
        int maxX = (int)Math.Ceiling(translatedRect.Right) - 1;
        int maxY = (int)Math.Ceiling(translatedRect.Bottom) - 1;
        if (!BeginPrimitive(ref minX, ref minY, ref maxX, ref maxY, out var target, out bool allVisible))
            return;

        var normalizedPositions = NormalizeGradientPositions(colors.Count, positions);

        // The centre is a fraction of the element's own box, so a mirrored axis measures it from
        // the opposite edge of the (already normalised) rectangle.
        float cx = translatedRect.Left + ((FlipX ? 1f - centerX : centerX) * translatedRect.Width);
        float cy = translatedRect.Top + ((FlipY ? 1f - centerY : centerY) * translatedRect.Height);

        bool flipX = FlipX;
        bool flipY = FlipY;
        var ramp = AsArray(colors);

        ForEachBand(minY, maxY, minX, maxX, (fromY, toY) =>
        {
            for (int y = fromY; y <= toY; y++)
            {
                var row = RowAt(y, minX, maxX, allVisible);
                for (int x = minX; x <= maxX; x++)
                {
                    float shown = row[x];
                    if (shown <= 0f)
                        continue;

                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;

                    // The sweep is measured in the element's own space. Reversing the offset on a
                    // mirrored axis reflects the sweep with the element, so a single mirrored axis
                    // reverses the colour order and mirroring both is the 180deg rotation it is.
                    if (flipX)
                        dx = -dx;
                    if (flipY)
                        dy = -dy;

                    // atan2(dx, -dy) yields 0 at 12 o'clock and increases clockwise.
                    float angleDeg = (float)(Math.Atan2(dx, -dy) * 180.0 / Math.PI);
                    float t = PositiveModulo(angleDeg - fromAngleDeg, 360f) / 360f;

                    var color = SampleGradientColor(ramp, normalizedPositions, t);
                    BlendPixel(target, x, y, Shown(color, shown));
                }
            }
        });
    }

    public void SaveOpacityLayer(float opacity) => OpenLayer(opacity, PixelBlend.Normal);

    public void RestoreOpacityLayer() => CloseLayer();

    public void SaveFilterLayer(string filter) => OpenLayer(1f, PixelBlend.Normal, ColorFilter.Parse(filter));

    public void RestoreFilterLayer() => CloseLayer();

    public void SaveBlendLayer(string blendMode) => OpenLayer(1f, PixelBlending.Parse(blendMode));

    public void RestoreBlendLayer() => CloseLayer();

    /// <summary>Opens a layer that shows only as far as a picture is opaque.</summary>
    /// <param name="place">Where the picture lies. Nothing shows beyond it.</param>
    public void SaveMaskedLayer(BBitmap mask, Point place)
    {
        PushClip(new RectangleF(place, new SizeF(mask.Width, mask.Height)));
        _layerStack.Push(new LayerState(RentLayerBuffer(), 1f, PixelBlend.Normal, CurrentClipBounds) { Mask = mask, Place = place });
    }

    public void RestoreMaskedLayer()
    {
        CloseLayer();
        PopClip();
    }

    /// <summary>
    /// Opens a layer that fills what has been drawn into the layer below it: its content shows there and
    /// nowhere else, as opaque as that was. Opens none if there is nothing to fill.
    /// </summary>
    public bool TrySaveLayerInside()
    {
        if (!_layerStack.TryPeek(out var shape) || shape.Painted.IsEmpty)
            return false;

        Save();
        AddClip(ClipOperation.Include(shape.Painted));
        _layerStack.Push(new LayerState(RentLayerBuffer(), 1f, PixelBlend.Normal, CurrentClipBounds) { FillsLayerBelow = true });
        return true;
    }

    public void RestoreLayerInside()
    {
        CloseLayer();
        Restore();
    }

    private void OpenLayer(float opacity, PixelBlend blendMode, ColorFilter? filter = null) =>
        _layerStack.Push(new LayerState(RentLayerBuffer(), opacity, blendMode, CurrentClipBounds, filter));

    private void CloseLayer()
    {
        if (_layerStack.Count > 0)
            CompositeLayer(_layerStack.Pop());
    }

    /// <summary>A blank buffer of the size of what is drawn into at the moment.</summary>
    private BBitmap RentLayerBuffer()
    {
        var below = CurrentTarget;
        return HasSizeOfSurface(below) && _spareLayerBuffers.TryPop(out var spare) ? spare : new BBitmap(below.Width, below.Height);
    }

    /// <summary>Makes a composited layer's buffer blank again and keeps it for the next layer.</summary>
    private void ReturnLayerBuffer(LayerState layer)
    {
        if (!HasSizeOfSurface(layer.Bitmap))
        {
            layer.Bitmap.Dispose();
            return;
        }

        layer.Bitmap.ClearBox(layer.Painted);
        _spareLayerBuffers.Push(layer.Bitmap);
    }

    private bool HasSizeOfSurface(BBitmap bitmap) => bitmap.Width == _rootBitmap.Width && bitmap.Height == _rootBitmap.Height;

    /// <summary>
    /// Opens a layer for a CSS <c>transform</c> this canvas's per-axis mapping cannot express — a
    /// rotation or a skew. The contents are drawn into it with the mapping unchanged, so every
    /// primitive keeps the arithmetic it already has, and <see cref="RestoreWarpLayer"/> resamples
    /// the finished layer through the matrix. Returns <see langword="false"/> — having pushed
    /// nothing — for a matrix <see cref="TrySaveTransform"/> should have taken, and for a singular
    /// one, which has no source point to fetch back for a destination pixel.
    /// </summary>
    /// <param name="content">
    /// The box around all that will be drawn into the layer, if that is known. Where some of it lies outside the
    /// surface and the transform brings it in, the layer gets a place and size of its own. Without it, that is lost.
    /// </param>
    public bool TrySaveWarpLayer(float[] matrix, float originX, float originY, RectangleF? content = null)
    {
        if (!AffineLayerMap.TryCreate(matrix, originX, originY, _scaleX, _scaleY, _translation.X, _translation.Y, out var warp))
            return false;

        // The clips in force belong to the *transformed* result, not to the content on its way
        // into the layer: an ancestor's overflow or clip-path bounds where the element ends up
        // (CSS Transforms 1 §3), and the tile clip of a parallel replay bounds which slice of the
        // surface this canvas may write. Leaving either in force while the layer fills would clip
        // in pre-transform space — wrong for the first, and for the second a seam: content just
        // outside a tile that rotates into it would be clipped away before it could. So they are
        // set aside, and applied at the composite instead, where the content is where CSS puts it.
        //
        // What replaces them is the *pre-image* of what is still visible: the part of the layer
        // that can land inside the suspended clip, and a pixel around it. Content outside it cannot reach
        // the surface however it is transformed, so clipping it away changes no pixel — and
        // leaving the stack empty instead is what a first cut did, which cost a factor of ten on
        // the whole suite: `_clipBounds` is what bounds a rasterizer's loops, and with nothing in
        // it every fill inside a warp layer walks the entire surface.
        //
        // The pixel around it is for the composite, which reads the layer pixel that a destination
        // pixel's centre falls into. That pixel may straddle the edge, its own centre outside, and it
        // is by its centre that the clip would drop it: a seam along the edge of every tile that a
        // border turned by 90° crosses.
        var visible = CurrentClipBounds ?? TargetBounds;
        var reachable = RectangleF.Inflate(warp.InverseMapBounds(visible), 1f, 1f);
        var place = Point.Empty;
        BBitmap? ownBuffer = null;
        if (content is { } box
            && RectangleF.Intersect(reachable, RectangleF.Inflate(Translate(box), 1f, 1f)) is { Width: > 0f, Height: > 0f } needed
            && !TargetBounds.Contains(needed) && TryMakeBuffer(needed, out place) is { } made)
        {
            ownBuffer = made;
            reachable = needed with { X = needed.X - place.X, Y = needed.Y - place.Y };
        }

        reachable = RectangleF.Intersect(reachable, ownBuffer is null ? TargetBounds : new RectangleF(0f, 0f, ownBuffer.Width, ownBuffer.Height));

        var suspendedClips = new List<ClipOperation>(_clipOperations);
        var suspendedBounds = new List<RectangleF>(_clipBounds);
        _clipOperations.Clear();
        _clipBounds.Clear();
        AddClip(ClipOperation.Include(reachable));

        _layerStack.Push(new LayerState(
            ownBuffer ?? RentLayerBuffer(), 1f, PixelBlend.Normal, reachable, null, warp, suspendedClips, suspendedBounds) { Place = place });
        Translate(-place.X, -place.Y);
        return true;
    }

    /// <summary>
    /// A blank buffer for a layer that does not lie on the surface, and the pixel of that where it begins. Returns
    /// <see langword="null"/> if it would take more memory than the surface and than 64 MB.
    /// </summary>
    private BBitmap? TryMakeBuffer(RectangleF area, out Point place)
    {
        double left = Math.Floor((double)area.Left), top = Math.Floor((double)area.Top);
        double width = Math.Ceiling((double)area.Right) - left, height = Math.Ceiling((double)area.Bottom) - top;
        place = Point.Empty;
        if (width * height > Math.Max(1 << 24, (double)_rootBitmap.Width * _rootBitmap.Height))
            return null;

        place = new Point((int)left, (int)top);
        return new BBitmap((int)width, (int)height);
    }

    /// <summary>Closes the layer <see cref="TrySaveWarpLayer"/> opened, resampling it onto the
    /// surface through the transform.</summary>
    public void RestoreWarpLayer()
    {
        if (_layerStack.Count == 0)
            return;

        var layer = _layerStack.Pop();
        Translate(layer.Place.X, layer.Place.Y);

        // Back in force before the composite, which is the point: VisibilityOf there is the one
        // place the suspended clips apply, and it applies them to the transformed result.
        if (layer.SuspendedClipOperations is { } clips && layer.SuspendedClipBounds is { } bounds)
        {
            _clipOperations.Clear();
            _clipOperations.AddRange(clips);
            _clipBounds.Clear();
            _clipBounds.AddRange(bounds);
        }

        CompositeLayer(layer);
    }

    public void Dispose()
    {
        while (_layerStack.Count > 0)
            _layerStack.Pop().Bitmap.Dispose();
        while (_spareLayerBuffers.Count > 0)
            _spareLayerBuffers.Pop().Dispose();
    }

    private BBitmap CurrentTarget => _layerStack.Count > 0 ? _layerStack.Peek().Bitmap : _rootBitmap;

    /// <summary>
    /// Maps a canvas-local rectangle to device space, normalised so the extents are non-negative.
    /// </summary>
    /// <remarks>
    /// A negative axis scale — <c>scaleX(-1)</c>, <c>scale(-1)</c>, <c>rotate(180deg)</c> — mirrors
    /// the rectangle about that axis, which leaves the mapped X/Y on what is now the far edge and
    /// the extent negative. Every primitive here reads <c>Left</c>/<c>Top</c>/<c>Right</c>/
    /// <c>Bottom</c> and walks the rows and columns between them, so an un-normalised rectangle
    /// spans nothing and the mirrored element vanishes outright. Non-negative scale takes neither
    /// branch, so its arithmetic is untouched.
    /// </remarks>
    private RectangleF Translate(RectangleF rect)
    {
        float x = rect.X * _scaleX + _translation.X;
        float y = rect.Y * _scaleY + _translation.Y;
        float width = rect.Width * _scaleX;
        float height = rect.Height * _scaleY;

        if (width < 0f)
        {
            x += width;
            width = -width;
        }

        if (height < 0f)
        {
            y += height;
            height = -height;
        }

        return new RectangleF(x, y, width, height);
    }

    /// <summary>
    /// Reflects a device-space point inside <paramref name="bounds"/> across whichever axes the
    /// current mapping mirrors. A point already in the rectangle stays in it.
    /// </summary>
    private PointF MirrorInto(PointF point, RectangleF bounds) =>
        new(
            FlipX ? bounds.Left + bounds.Right - point.X : point.X,
            FlipY ? bounds.Top + bounds.Bottom - point.Y : point.Y);

    private PointF Translate(PointF point) =>
        new(point.X * _scaleX + _translation.X, point.Y * _scaleY + _translation.Y);

    /// <summary>
    /// Clamps a primitive's device-pixel bounds to the surface and to the rows and columns the
    /// current clip can admit, and reports whether anything is left to draw.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>It never drops a pixel <see cref="VisibilityOf"/> would have kept.</b> A pixel is visible
    /// only if every including clip rectangle contains its centre <c>(x + 0.5, y + 0.5)</c>, so the
    /// leftmost visible column is at least <c>Left - 0.5</c> and <c>floor(Left)</c> is at or below
    /// it; the same argument, mirrored, gives the right edge. The clamp is therefore a conservative
    /// superset of the visible box, and every pixel it removes is one the per-pixel test rejects.
    /// Output is unchanged; the work of walking those pixels is not.
    /// </para>
    /// <para>
    /// Callers pass the geometry's own bounds and read back the narrowed ones. Every primitive
    /// computes each pixel's value from the geometry rather than from the loop bounds, so narrowing
    /// the loop leaves the surviving pixels bit-identical — including <see cref="FillGlyphContours"/>,
    /// whose coverage accumulator is indexed from <c>minX</c> and whose spans are clipped into it.
    /// </para>
    /// </remarks>
    private bool NarrowToClip(ref int minX, ref int minY, ref int maxX, ref int maxY)
    {
        var target = CurrentTarget;
        minX = Math.Max(0, minX);
        minY = Math.Max(0, minY);
        maxX = Math.Min(target.Width - 1, maxX);
        maxY = Math.Min(target.Height - 1, maxY);

        if (_clipBounds.Count > 0)
        {
            var bounds = _clipBounds[^1];
            if (bounds.Width <= 0f || bounds.Height <= 0f)
                return false;

            minX = Math.Max(minX, (int)Math.Floor(bounds.Left));
            minY = Math.Max(minY, (int)Math.Floor(bounds.Top));
            maxX = Math.Min(maxX, (int)Math.Ceiling(bounds.Right) - 1);
            maxY = Math.Min(maxY, (int)Math.Ceiling(bounds.Bottom) - 1);
        }

        return minX <= maxX && minY <= maxY;
    }

    /// <summary>
    /// Narrows a primitive's box to the pixels it may write, settles, once for all of them, what they
    /// are drawn into, and notes them on the open layer. Returns <see langword="false"/> when nothing is
    /// left to draw.
    /// </summary>
    /// <param name="allVisible">
    /// Whether every pixel left in the box is visible, so the primitive need not ask
    /// <see cref="VisibilityOf"/> about each. True under a clip of nothing but plain rectangles.
    /// </param>
    private bool BeginPrimitive(ref int minX, ref int minY, ref int maxX, ref int maxY, out BBitmap target, out bool allVisible)
    {
        target = CurrentTarget;
        allVisible = false;
        if (!NarrowToClip(ref minX, ref minY, ref maxX, ref maxY))
            return false;

        if (ClipIsRectangular())
        {
            // The visible pixels of a rectangular clip are themselves a box: a column is visible or
            // not whatever the row, and the visible columns are adjacent. Trimming the columns and
            // rows that fail at the edges therefore leaves exactly the pixels VisibilityOf accepts.
            while (minX <= maxX && !IsColumnVisible(minX)) minX++;
            while (minX <= maxX && !IsColumnVisible(maxX)) maxX--;
            while (minY <= maxY && !IsRowVisible(minY)) minY++;
            while (minY <= maxY && !IsRowVisible(maxY)) maxY--;
            if (minX > maxX || minY > maxY)
                return false;

            allVisible = true;
        }

        MarkPainted(Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1));
        return true;
    }

    /// <summary>
    /// Records that pixels of <paramref name="box"/> may have been written. Everything that draws into a
    /// layer has to say so: the composite reads the noted box and no more, and only that box is blanked
    /// before the buffer serves another layer.
    /// </summary>
    private void MarkPainted(Rectangle box)
    {
        if (box is { Width: > 0, Height: > 0 } && _layerStack.TryPeek(out var layer))
            layer.MarkPainted(box);
    }

    private bool ClipIsRectangular()
    {
        foreach (var operation in _clipOperations)
        {
            if (!operation.IsRectangle)
                return false;
        }

        return true;
    }

    /// <summary>The horizontal half of <see cref="RectangleF.Contains(float, float)"/>, for every clip rectangle.</summary>
    private bool IsColumnVisible(int x)
    {
        float sampleX = x + 0.5f;
        foreach (var operation in _clipOperations)
        {
            var rect = operation.Rect;
            if (!(rect.X <= sampleX && sampleX < rect.X + rect.Width))
                return false;
        }

        return true;
    }

    /// <summary>The vertical half of <see cref="RectangleF.Contains(float, float)"/>, for every clip rectangle.</summary>
    private bool IsRowVisible(int y)
    {
        float sampleY = y + 0.5f;
        foreach (var operation in _clipOperations)
        {
            var rect = operation.Rect;
            if (!(rect.Y <= sampleY && sampleY < rect.Y + rect.Height))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a primitive confined to <paramref name="bounds"/> — in canvas-local coordinates, the
    /// space every drawing call takes — cannot reach a pixel this canvas may write.
    /// </summary>
    /// <remarks>
    /// The caller's rectangle goes through the same surface mapping as its geometry would, so this
    /// answers about the pixels the primitive would actually have touched rather than about where
    /// its untransformed coordinates happen to sit.
    /// </remarks>
    public bool IsCulled(RectangleF bounds) => !IntersectsClip(Translate(bounds));

    /// <summary>
    /// Whether nothing drawn between the canvas-local rows <paramref name="top"/> and
    /// <paramref name="bottom"/> can reach a pixel this canvas may write.
    /// </summary>
    /// <remarks>
    /// <b>Rows only, because rows are what the caller knows exactly.</b> The text backend can name a
    /// run's vertical extent from the font's own ascent and descent before it has looked at a single
    /// glyph, while its horizontal extent costs a pass over the run to sum the advances — the very
    /// pass this test exists to skip. Ignoring the horizontal axis makes the answer conservative in
    /// the only direction it may be wrong: a run beside the clip is drawn and rejected per glyph, as
    /// it was before, and a run above or below it is skipped whole.
    /// </remarks>
    public bool IsRowBandCulled(float top, float bottom)
    {
        if (_clipBounds.Count == 0)
            return false;

        var bounds = _clipBounds[^1];
        if (bounds.Width <= 0f || bounds.Height <= 0f)
            return true;

        float first = top * _scaleY + _translation.Y;
        float last = bottom * _scaleY + _translation.Y;
        if (last < first)
            (first, last) = (last, first);

        return last < bounds.Top || first > bounds.Bottom || last < 0f || first > CurrentTarget.Height;
    }

    /// <summary>
    /// Whether a primitive whose device-space bounds are <paramref name="bounds"/> can put a pixel
    /// anywhere the clip admits. Lets a primitive reject itself before transforming its geometry.
    /// </summary>
    private bool IntersectsClip(RectangleF bounds)
    {
        int minX = (int)Math.Floor(bounds.Left);
        int minY = (int)Math.Floor(bounds.Top);
        int maxX = (int)Math.Ceiling(bounds.Right);
        int maxY = (int)Math.Ceiling(bounds.Bottom);
        return NarrowToClip(ref minX, ref minY, ref maxX, ref maxY);
    }

    /// <summary>
    /// How much of a pixel the clips let show. A rectangle or polygon has it or not, by its centre; only the edge of a
    /// round corner leaves a part of it.
    /// </summary>
    private float VisibilityOf(int x, int y)
    {
        float sampleX = x + 0.5f;
        float sampleY = y + 0.5f;
        float visibility = 1f;

        foreach (var operation in _clipOperations)
        {
            visibility *= operation.VisibilityAt(sampleX, sampleY);
            if (visibility <= 0f)
                return 0f;
        }

        return visibility;
    }

    /// <summary>The colour as far as a pixel of it shows.</summary>
    private static BColor Shown(BColor color, float visibility) => visibility >= 1f ? color : ApplyOpacity(color, visibility);

    /// <summary>A row of pixels, and how much of each the clips let show.</summary>
    /// <param name="known">
    /// The pixels outside of which it is known that none show, and those next to each other of which it is known that they
    /// show whole. Only the edges of round corners lie between these.
    /// </param>
    private readonly ref struct ClippedRow(BCanvas canvas, int y, RoundBox.Row known)
    {
        public int WholeFrom => known.FirstWhole;

        public int WholeTo => known.LastWhole;

        public float this[int x] => x >= known.FirstWhole && x <= known.LastWhole ? 1f
            : x < known.First || x > known.Last ? 0f
            : canvas.VisibilityOf(x, y);
    }

    /// <summary>The pixels from <paramref name="minX"/> to <paramref name="maxX"/> in a row.</summary>
    private ClippedRow RowAt(int y, int minX, int maxX, bool allVisible)
    {
        var known = new RoundBox.Row(minX, minX, maxX, maxX);
        if (allVisible)
            return new ClippedRow(this, y, known);

        foreach (var operation in _clipOperations)
        {
            if (operation.IsExclude || operation.Polygon is not null)
            {
                known = known with { LastWhole = minX - 1 };
                continue;
            }

            var row = operation.Box.RowAt(y, minX, maxX);
            known = new RoundBox.Row(
                Math.Max(known.First, row.First), Math.Max(known.FirstWhole, row.FirstWhole), Math.Min(known.LastWhole, row.LastWhole), Math.Min(known.Last, row.Last));
        }

        return new ClippedRow(this, y, known);
    }

    /// <summary>
    /// Blends a finished layer back into what is now the current target, over the box that was drawn
    /// into, and gives its buffer back.
    /// </summary>
    /// <remarks>
    /// <b>The bound is what makes a layer affordable under tiling.</b> A layer buffer is the size of
    /// the surface, so an unbounded composite is a full-surface scan per layer — and under a tile
    /// view, per layer <em>per tile</em>, which would have made a page with layers slower with more
    /// threads than with one. Outside <see cref="LayerState.Painted"/> every source pixel is
    /// transparent, so walking that box composites exactly the same pixels.
    /// </remarks>
    private void CompositeLayer(LayerState layer)
    {
        if (layer.Warp is { } warp)
        {
            CompositeWarpedLayer(layer, warp);
            return;
        }

        if (layer.FillsLayerBelow)
        {
            FillShape(_layerStack.Peek(), layer);
            return;
        }

        var destination = CurrentTarget;
        var box = layer.Painted;
        if (layer.ContentBounds is { } bounds)
            box.Intersect(TargetPixels(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));

        MarkPainted(box);
        for (int y = box.Top; y < box.Bottom; y++)
        {
            for (int x = box.Left; x < box.Right; x++)
                CompositeLayerPixel(layer, destination, x, y, layer.Bitmap.GetPixel(x, y));
        }

        ReturnLayerBuffer(layer);
    }

    /// <summary>
    /// Gives every pixel of <paramref name="shape"/> the colour that <paramref name="filling"/> has there, and
    /// takes away those where it has none.
    /// </summary>
    private void FillShape(LayerState shape, LayerState filling)
    {
        var box = shape.Painted;
        for (int y = box.Top; y < box.Bottom; y++)
        {
            for (int x = box.Left; x < box.Right; x++)
            {
                byte coverage = shape.Bitmap.GetPixel(x, y).A;
                if (coverage == 0)
                    continue;

                var color = filling.Bitmap.GetPixel(x, y);
                shape.Bitmap.SetPixel(x, y, new BColor(color.R, color.G, color.B, (byte)(((color.A * coverage) + 127) / 255)));
            }
        }

        ReturnLayerBuffer(filling);
    }

    private static void CompositeLayerPixel(LayerState layer, BBitmap destination, int x, int y, BColor source)
    {
        if (source.A == 0)
            return;

        if (layer.Filter is { } filter)
            source = filter.Apply(source);

        if (layer.Mask is { } mask)
            source = ApplyOpacity(source, mask.GetPixel(x - layer.Place.X, y - layer.Place.Y).A / 255f);

        if (layer.Opacity < 1f)
            source = ApplyOpacity(source, layer.Opacity);

        BlendPixel(destination, x, y, source, layer.BlendMode);
    }

    /// <summary>The pixels that a box in device space touches, of what is drawn into at the moment.</summary>
    private Rectangle TargetPixels(float left, float top, float right, float bottom)
    {
        // Clamped before they are subtracted: a clip may reach far beyond what an int can hold.
        int fromX = Math.Max(0, (int)Math.Floor(left));
        int fromY = Math.Max(0, (int)Math.Floor(top));
        int toX = Math.Min(CurrentTarget.Width, (int)Math.Ceiling(right));
        int toY = Math.Min(CurrentTarget.Height, (int)Math.Ceiling(bottom));
        return toX > fromX && toY > fromY ? Rectangle.FromLTRB(fromX, fromY, toX, toY) : Rectangle.Empty;
    }

    /// <summary>
    /// Composites a warp layer: for every destination pixel the transform can reach, fetch the
    /// layer pixel that lands there and blend it. Inverse mapping is what makes it hole-free —
    /// scattering the source forward leaves gaps wherever the transform magnifies.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Nearest sample, not bilinear.</b> A quarter turn maps pixel centres onto pixel centres,
    /// so nearest is exact for the axis-swapping rotations that most of the corpus uses, and it
    /// cannot fringe a hard edge the way interpolating against transparent black does. A diagonal
    /// rotation gets hard edges instead of antialiased ones; both sides of a reftest are rendered
    /// here, so they get the same ones.
    /// </para>
    /// <para>
    /// <b>The clip is applied twice, and the second time is the one CSS asks for.</b> Content was
    /// already clipped on its way into the layer, in pre-transform space, which is not where an
    /// ancestor's <c>overflow</c> clip belongs; <see cref="VisibilityOf"/> here applies it in
    /// post-transform space, which is. The intersection of the two is conservative: content
    /// rotated <em>into</em> an ancestor's clip from outside it is not recovered. With no ancestor
    /// clip — the ordinary case — both are the whole surface and neither costs anything.
    /// </para>
    /// </remarks>
    private void CompositeWarpedLayer(LayerState layer, AffineLayerMap warp)
    {
        var destination = CurrentTarget;
        var source = layer.Bitmap;
        var sourceBounds = layer.ContentBounds ?? new RectangleF(0f, 0f, source.Width, source.Height);
        sourceBounds = RectangleF.Intersect(sourceBounds, new RectangleF(0f, 0f, source.Width, source.Height));

        if (sourceBounds.Width <= 0f || sourceBounds.Height <= 0f || layer.Painted.IsEmpty)
        {
            ReturnLayerBuffer(layer);
            return;
        }

        var place = layer.Place;
        sourceBounds.Offset(place);
        var painted = layer.Painted;
        painted.Offset(place);
        var box = Reached(warp.MapBounds(sourceBounds));
        box.Intersect(Reached(warp.MapBounds(painted)));

        MarkPainted(box);
        for (int y = box.Top; y < box.Bottom; y++)
        {
            for (int x = box.Left; x < box.Right; x++)
            {
                warp.InverseMap(x + 0.5f, y + 0.5f, out float sx, out float sy);
                int ix = (int)Math.Floor(sx) - place.X;
                int iy = (int)Math.Floor(sy) - place.Y;
                if (ix < 0 || iy < 0 || ix >= source.Width || iy >= source.Height)
                    continue;

                var sample = source.GetPixel(ix, iy);
                if (sample.A != 0 && VisibilityOf(x, y) is > 0f and var shown)
                    CompositeLayerPixel(layer, destination, x, y, Shown(sample, shown));
            }
        }

        ReturnLayerBuffer(layer);

        // One pixel wider to the right and below than the mapped box: the mapping rounds, and a pixel
        // too many is only looked at.
        Rectangle Reached(RectangleF mapped) => TargetPixels(mapped.Left, mapped.Top, mapped.Right + 1f, mapped.Bottom + 1f);
    }

    private static BColor ApplyOpacity(BColor color, float opacity)
    {
        opacity = Math.Clamp(opacity, 0f, 1f);
        byte alpha = (byte)Math.Clamp((int)Math.Round(color.A * opacity), 0, 255);
        return new BColor(color.R, color.G, color.B, alpha);
    }

    /// <summary>Composites a pixel in the <c>normal</c> mode, whose blend result is the source itself.</summary>
    private static void BlendPixel(BBitmap bitmap, int x, int y, BColor source)
    {
        if (source.A == 0)
            return;

        // An opaque source hides whatever is under it.
        bitmap.SetPixel(x, y, source.A == 255 ? source : CompositeSourceOver(source, bitmap.GetPixel(x, y)));
    }

    /// <summary>
    /// Composites a colour over a row, from column <paramref name="fromX"/> to column <paramref name="toX"/>, both included.
    /// Pixels next to each other that are the same come out the same, and most of a page has one colour. Only while
    /// <see cref="BBitmap.SupportsConcurrentPixelWrites"/>.
    /// </summary>
    private static void BlendRow(BBitmap bitmap, int y, int fromX, int toX, BColor source)
    {
        if (source.A == 255)
            bitmap.FillRow(y, fromX, toX, source);
        if (source.A is 0 or 255)
            return;

        var rest = bitmap.GetRow(y, fromX, toX);
        while (!rest.IsEmpty)
        {
            uint below = rest[0];
            int same = 1;
            if (rest.Length > 1 && rest[1] == below)
                same = rest.IndexOfAnyExcept(below) is >= 0 and var end ? end : rest.Length;

            BlendPixel(bitmap, toX + 1 - rest.Length, y, source);
            if (same > 1)
                rest[1..same].Fill(rest[0]);
            rest = rest[same..];
        }
    }

    private static void BlendPixel(BBitmap bitmap, int x, int y, BColor source, PixelBlend blendMode)
    {
        if (blendMode == PixelBlend.Normal)
        {
            BlendPixel(bitmap, x, y, source);
            return;
        }

        if (source.A == 0)
            return;

        var destination = bitmap.GetPixel(x, y);
        var blendedSource = MixWithBackdropAlpha(source, PixelBlending.Blend(source, destination, blendMode), destination.A);
        BlendPixel(bitmap, x, y, blendedSource);
    }

    // Compositing and Blending 1 §5: a blend result only counts as far as there is a backdrop,
    // Cs' = (1 - αb)·Cs + αb·B(Cb, Cs). PixelBlending computes B from the backdrop's colour
    // whatever its alpha, so over a transparent layer `multiply` blended with black. An opaque
    // backdrop keeps the result unchanged.
    private static BColor MixWithBackdropAlpha(BColor source, BColor blended, byte backdropAlpha)
    {
        if (backdropAlpha == 255)
            return blended;

        if (backdropAlpha == 0)
            return source;

        int inverse = 255 - backdropAlpha;
        return new BColor(
            // +127 is the integer equivalent of adding 0.5 before dividing by 255.
            (byte)((inverse * source.R + backdropAlpha * blended.R + 127) / 255),
            (byte)((inverse * source.G + backdropAlpha * blended.G + 127) / 255),
            (byte)((inverse * source.B + backdropAlpha * blended.B + 127) / 255),
            source.A);
    }

    private static float[] NormalizeGradientPositions(int colorCount, IReadOnlyList<float>? positions)
    {
        var normalized = new float[colorCount];
        if (positions == null || positions.Count != colorCount)
        {
            if (colorCount == 1)
            {
                normalized[0] = 0f;
                return normalized;
            }

            for (int i = 0; i < colorCount; i++)
                normalized[i] = (float)i / (colorCount - 1);

            return normalized;
        }

        normalized[0] = Math.Clamp(positions[0], 0f, 1f);
        for (int i = 1; i < colorCount; i++)
            normalized[i] = Math.Max(normalized[i - 1], Math.Clamp(positions[i], 0f, 1f));

        return normalized;
    }

    private static (PointF StartPoint, PointF EndPoint) GetGradientEndpoints(RectangleF rect, float angle)
    {
        var radians = angle * Math.PI / 180.0;
        float cx = rect.X + (rect.Width / 2f);
        float cy = rect.Y + (rect.Height / 2f);
        float sin = (float)Math.Sin(radians);
        float cos = (float)Math.Cos(radians);
        // CSS Images 3 §3.4.2: the gradient line runs through the box centre and
        // its length is abs(W·sin A) + abs(H·cos A) — the projection of the box
        // onto the gradient direction, so the start/end sit on the perpendiculars
        // through the two nearest corners. Using max(W, H) instead over-extends
        // the line on non-square boxes (e.g. a wide, short tile), compressing the
        // visible colour run to the middle of the gradient.
        float halfLen = (Math.Abs(rect.Width * sin) + Math.Abs(rect.Height * cos)) / 2f;
        return (
            new PointF(cx - (sin * halfLen), cy + (cos * halfLen)),
            new PointF(cx + (sin * halfLen), cy - (cos * halfLen)));
    }

    private static BColor[] AsArray(IReadOnlyList<BColor> colors) => colors as BColor[] ?? [.. colors];

    private static BColor SampleGradientColor(BColor[] colors, float[] positions, float t)
    {
        if (t <= positions[0])
            return colors[0];

        // The first stop that is not before it. They are in order, and a gradient that repeats can have thousands.
        int i = 1, last = colors.Length;
        while (i < last)
        {
            int middle = (i + last) / 2;
            if (t > positions[middle])
                i = middle + 1;
            else
                last = middle;
        }

        if (i == colors.Length)
            return colors[^1];

        float start = positions[i - 1];
        float end = positions[i];
        if (end <= start)
            return colors[i];

        float localT = (t - start) / (end - start);
        return Lerp(colors[i - 1], colors[i], localT);
    }

    /// <summary>
    /// The colour between two stops of a gradient. Each counts as much as it is opaque (CSS Images 3
    /// §3.4.2): otherwise a fade to <c>transparent</c>, which is transparent black, turns grey on its way.
    /// </summary>
    private static BColor Lerp(BColor start, BColor end, float t)
    {
        float alpha = start.A + ((end.A - start.A) * t);
        float share = start.A == end.A || alpha <= 0f ? t : end.A * t / alpha;
        return new BColor(
            LerpChannel(start.R, end.R, share),
            LerpChannel(start.G, end.G, share),
            LerpChannel(start.B, end.B, share),
            LerpChannel(start.A, end.A, t));
    }

    private static byte LerpChannel(byte start, byte end, float t) =>
        (byte)Math.Clamp((int)Math.Round(start + ((end - start) * t)), 0, 255);

    private static float PositiveModulo(float value, float modulus)
    {
        float result = value % modulus;
        if (result < 0)
            result += modulus;
        return result;
    }

    private static BColor CompositeSourceOver(BColor source, BColor destination)
    {
        float srcA = source.A / 255f;
        float dstA = destination.A / 255f;
        float outA = srcA + dstA * (1f - srcA);

        if (outA <= 0f)
            return BColor.Transparent;

        byte r = CompositeChannel(source.R, destination.R, srcA, dstA, outA);
        byte g = CompositeChannel(source.G, destination.G, srcA, dstA, outA);
        byte b = CompositeChannel(source.B, destination.B, srcA, dstA, outA);
        byte a = (byte)Math.Clamp((int)Math.Round(outA * 255f), 0, 255);

        return new BColor(r, g, b, a);
    }

    private static byte CompositeChannel(byte source, byte destination, float srcA, float dstA, float outA)
    {
        float value = (source * srcA + destination * dstA * (1f - srcA)) / outA;
        return (byte)Math.Clamp((int)Math.Round(value), 0, 255);
    }

    private static float DistanceToSegment(float px, float py, PointF start, PointF end)
    {
        float dx = end.X - start.X;
        float dy = end.Y - start.Y;

        if (Math.Abs(dx) < float.Epsilon && Math.Abs(dy) < float.Epsilon)
            return Distance(px, py, start.X, start.Y);

        float t = ((px - start.X) * dx + (py - start.Y) * dy) / (dx * dx + dy * dy);
        t = Math.Clamp(t, 0f, 1f);

        float nearestX = start.X + t * dx;
        float nearestY = start.Y + t * dy;
        return Distance(px, py, nearestX, nearestY);
    }

    private static float Distance(float x1, float y1, float x2, float y2)
    {
        float dx = x2 - x1;
        float dy = y2 - y1;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    private static bool ContainsPolygonPoint(PointF[] polygon, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            if (x < CrossingAt(polygon[i], polygon[j], y))
                inside = !inside;
        }

        return inside;
    }

    /// <summary>Where an edge of a polygon crosses a horizontal line, if it does.</summary>
    private static float? CrossingAt(PointF from, PointF to, float y) => (from.Y > y) != (to.Y > y)
        ? ((to.X - from.X) * (y - from.Y) / ((to.Y - from.Y) + float.Epsilon)) + from.X
        : null;

    private readonly record struct CanvasState(PointF Translation, float ScaleX, float ScaleY, int ClipOperationCount);

    /// <summary>
    /// An open compositing layer: the buffer its content is drawn into, how it is composited back,
    /// and the boxes outside which it is known to hold nothing.
    /// </summary>
    /// <param name="ContentBounds">
    /// The clip bounding box in force when the layer was pushed, or <c>null</c> when nothing bounded
    /// it. Content inside a layer is drawn through <see cref="VisibilityOf"/> against a clip stack that
    /// starts with this one, so no pixel outside it can be set — which is what lets the composite
    /// walk that box instead of the whole surface. Captured at push rather than read at composite so
    /// the bound holds even if the display list left the clip stack unbalanced.
    /// </param>
    private sealed record LayerState(BBitmap Bitmap, float Opacity, PixelBlend BlendMode, RectangleF? ContentBounds,
        ColorFilter? Filter = null, AffineLayerMap? Warp = null, List<ClipOperation>? SuspendedClipOperations = null,
        List<RectangleF>? SuspendedClipBounds = null)
    {
        /// <summary>Whether the layer fills what the one below it holds, instead of being drawn over it.</summary>
        public bool FillsLayerBelow { get; init; }

        /// <summary>A picture that the layer shows through, as far as that is opaque.</summary>
        public BBitmap? Mask { get; init; }

        /// <summary>The pixel that its buffer begins with, for one that does not lie on the surface, or its mask.</summary>
        public Point Place { get; init; }

        /// <summary>The box drawn into so far (<see cref="BCanvas.MarkPainted"/>): often a small part of the clip.</summary>
        public Rectangle Painted { get; private set; }

        public void MarkPainted(Rectangle box) => Painted = Painted.IsEmpty ? box : Rectangle.Union(Painted, box);
    }

    private readonly record struct ClipOperation(RoundBox Box, bool IsExclude = false, PointF[]? Polygon = null)
    {
        public RectangleF Rect => Box.Rect;

        public bool IsRectangle => !IsExclude && Polygon is null && !Box.IsRound;

        public static ClipOperation Include(RectangleF rect) => new(new RoundBox(rect));

        public static ClipOperation Exclude(RectangleF rect) => new(new RoundBox(rect), IsExclude: true);

        public static ClipOperation Include(RoundBox box) => new(box);

        /// <summary>
        /// A polygon clip. <see cref="Rect"/> carries the polygon's bounding box so
        /// <see cref="VisibilityAt"/> can reject the common case before running the crossing test.
        /// </summary>
        public static ClipOperation IncludePolygon(PointF[] polygon)
        {
            float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
            foreach (var point in polygon)
            {
                minX = Math.Min(minX, point.X);
                minY = Math.Min(minY, point.Y);
                maxX = Math.Max(maxX, point.X);
                maxY = Math.Max(maxY, point.Y);
            }

            return new(new RoundBox(new RectangleF(minX, minY, maxX - minX, maxY - minY)), Polygon: polygon);
        }

        /// <summary>How much of the pixel around a point it lets show.</summary>
        public float VisibilityAt(float x, float y)
        {
            float inside = Box.CoverageAt(x, y);
            if (inside > 0f && Polygon is not null && !ContainsPolygonPoint(Polygon, x, y))
                inside = 0f;
            return IsExclude ? 1f - inside : inside;
        }
    }
}
