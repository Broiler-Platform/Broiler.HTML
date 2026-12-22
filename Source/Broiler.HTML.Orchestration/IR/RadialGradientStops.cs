using Broiler.Layout.IR;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The colour stops of a radial gradient with the radii, in pixels, of the ellipse they are measured on: the
/// stop at 0 lies in its centre, one at 1 on its edge.
/// </summary>
/// <remarks>
/// <see cref="DrawTiledGradientItem"/>, which belongs to Broiler.Layout, says where a radial gradient has its
/// centre but not how large it is. Until it has a member for that, the radii travel with the stops, which it
/// does carry. To whoever does not look for them this is a list of stops like any other.
/// </remarks>
internal sealed class RadialGradientStops(IReadOnlyList<GradientStop> stops, SizeF radii) : IReadOnlyList<GradientStop>
{
    public SizeF Radii { get; } = radii;

    public int Count => stops.Count;

    public GradientStop this[int index] => stops[index];

    public IEnumerator<GradientStop> GetEnumerator() => stops.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
