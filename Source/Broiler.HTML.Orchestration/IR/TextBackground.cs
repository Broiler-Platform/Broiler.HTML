using Broiler.Graphics.Color;
using Broiler.Layout.IR;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// What fills the letters of a text in place of a colour: the backgrounds of the boxes around it that show only
/// through their text (<c>background-clip: text</c>, CSS Backgrounds 4 §3.7), the outermost first.
/// </summary>
/// <remarks>
/// <see cref="DrawTextItem"/>, which belongs to Broiler.Layout, has room for the stops of one linear gradient.
/// The items that paint the backgrounds travel in the place of these. To whoever does not look for them this is
/// a list of stops like any other: those of the topmost gradient, or none.
/// </remarks>
internal sealed class TextBackground(IReadOnlyList<DisplayItem> items) : IReadOnlyList<GradientStop>
{
    public IReadOnlyList<DisplayItem> Items { get; } = items;

    /// <summary>The topmost gradient, if there is one.</summary>
    public DrawTiledGradientItem? Gradient { get; } = items.OfType<DrawTiledGradientItem>().LastOrDefault();

    /// <summary>The colours of the boxes from the outermost in, if they have nothing but colours.</summary>
    public IEnumerable<BColor>? Colors => Items.All(static item => item is FillRectItem)
        ? Items.Cast<FillRectItem>().Select(static fill => fill.Color)
        : null;

    public TextBackground Offset(float dx, float dy) => new([.. Items.Select(item => PaintWalker.OffsetItem(item, dx, dy))]);

    private IReadOnlyList<GradientStop> Stops => Gradient?.Stops ?? [];

    public int Count => Stops.Count;

    public GradientStop this[int index] => Stops[index];

    public IEnumerator<GradientStop> GetEnumerator() => Stops.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
