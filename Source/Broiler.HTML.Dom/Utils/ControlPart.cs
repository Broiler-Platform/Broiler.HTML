using System;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>
/// A part that the renderer draws in a form control: the bar of a <c>progress</c> or <c>meter</c>, or a row of a list box.
/// </summary>
/// <remarks>
/// It is placed in the control by <c>position: absolute</c>, and the control is made <c>relative</c> for that. Neither is
/// so for the page: the control and its parts are painted where the control stands, under the text that comes after it.
/// </remarks>
internal sealed class ControlPart : CssBox
{
    private readonly bool _isControlPlaced;

    private ControlPart(CssBox control, Uri baseUrl, bool isControlPlaced) : base(control, null, baseUrl) => _isControlPlaced = isControlPlaced;

    /// <summary>Adds a part to a control, which can then be placed in it.</summary>
    /// <param name="isControlPlaced">Whether the page itself gives the control a <c>position</c>.</param>
    public static ControlPart AddTo(CssBox control, Uri baseUrl, bool isControlPlaced)
    {
        ArgumentNullException.ThrowIfNull(control);

        var part = new ControlPart(control, baseUrl, isControlPlaced);
        part.InheritStyle();
        part.UnicodeBidi = control.UnicodeBidi;
        part.Display = CssConstants.Block;
        part.Position = CssConstants.Absolute;
        return part;
    }

    /// <summary>Whether a box has its <c>position</c> only so that a control can be drawn, and not from the page.</summary>
    public static bool IsPlacedForDrawing(CssBox box) =>
        box is ControlPart || (box.Position == CssConstants.Relative && box.Boxes.Exists(static child => child is ControlPart { _isControlPlaced: false }));
}
