using System;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Text;

namespace Broiler.HTML.Image.Adapters;

internal sealed class FontAdapter(string family, double size, FontStyle style, Func<object>? compatTypefaceFactory = null,
    IFontCompatFactory? fontCompatFactory = null, Func<object, BFontFace?>? registeredFaceResolver = null) : BFont
{
    private readonly IFontCompatFactory _fontCompatFactory = fontCompatFactory ?? CompatProvider.FontCompatFactory;
    private double _height = -1;
    private double _ascent;
    private double _lineSpacing;
    private double _underlineOffset = -1;
    private double _whitespaceWidth = -1;
    private object? _typeface;
    private object? _font;
    private BFontFace? _face;
    private bool _faceResolved;

    /// <summary>Layout font (pt-based) – used for metrics and text measurement.</summary>
    public object Font => _font ??= _fontCompatFactory.CreateFont(Typeface, (float)size);

    public object Typeface => _typeface ??= compatTypefaceFactory?.Invoke()
        ?? throw new InvalidOperationException("Font compatibility typeface factory was not configured.");

    public override double Size => size;

    /// <summary>
    /// The family this font resolved to. <c>FontsHandler.GetCachedFont</c> resolves the CSS
    /// <c>font-family</c> list before constructing the adapter, so this is one installed family
    /// name — the face every width on this font was measured with.
    /// </summary>
    public override string Family => family;

    public override FontStyle Style => style;

    /// <summary>
    /// The program of <see cref="Typeface"/> when it is a font registered at runtime (an
    /// <c>@font-face</c> web font), so a render list can carry the face every width on this font was
    /// measured with to a backend that would otherwise look <see cref="Family"/> up among installed
    /// fonts and draw another. Derived from the typeface itself rather than from the family, so the
    /// two cannot disagree if the family is registered again.
    /// </summary>
    public override BFontFace? Face
    {
        get
        {
            if (!_faceResolved)
            {
                _face = registeredFaceResolver?.Invoke(Typeface);
                _faceResolved = true;
            }

            return _face;
        }
    }

    public override double Height
    {
        get
        {
            EnsureMetrics();
            return _height;
        }
    }

    public override double Ascent
    {
        get
        {
            EnsureMetrics();
            return _ascent;
        }
    }

    public override double LineSpacing
    {
        get
        {
            EnsureMetrics();
            return _lineSpacing;
        }
    }

    public override double UnderlineOffset
    {
        get
        {
            EnsureMetrics();
            return _underlineOffset;
        }
    }

    public override double LeftPadding => Height / 6.0;

    public override double GetWhitespaceWidth(BGraphics graphics)
    {
        if (_whitespaceWidth < 0)
            _whitespaceWidth = graphics.MeasureString(" ", this).Width;

        return _whitespaceWidth;
    }

    private void EnsureMetrics()
    {
        if (_height >= 0 && _underlineOffset >= 0)
            return;

        var compatMetrics = _fontCompatFactory.GetMetrics(Font);
        double underline = compatMetrics.UnderlineOffset - compatMetrics.Ascent;
        (_height, _ascent, _lineSpacing) = (compatMetrics.Height, compatMetrics.Ascent, compatMetrics.Height);

        // CSS 2 §10.8.1: the glyph area goes from the font's ascent to its descent. Browsers round both, and the gap
        // between lines, to whole pixels, so that text stands on a whole pixel wherever its line does.
        if (Typeface is TrueTypeFont program)
        {
            BFontLineMetrics lines = program.GetLineMetrics(installedOnWindows: Face is null && OperatingSystem.IsWindows());
            double scale = BFontStyle.PointsToPixels(size) / program.UnitsPerEm;
            if (lines.Height > 0)
            {
                _ascent = Math.Round(lines.Ascent * scale, MidpointRounding.AwayFromZero);
                _height = _ascent + Math.Round(lines.Descent * scale, MidpointRounding.AwayFromZero);
                _lineSpacing = _height + Math.Round(lines.LineGap * scale, MidpointRounding.AwayFromZero);
            }
        }

        // The underline is as far below the baseline in every font.
        _underlineOffset = _ascent + underline;
    }
}
