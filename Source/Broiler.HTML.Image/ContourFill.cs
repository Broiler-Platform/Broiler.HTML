using System;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image;

/// <summary>What some outlines are filled with.</summary>
/// <param name="IsEvenOdd">
/// Whether something is inside if an odd number of lines are around it. Otherwise it is wherever more of them go round it one way than
/// the other.
/// </param>
/// <param name="ColorAt">The colour of each pixel, where it is not the same for all of them.</param>
internal readonly record struct ContourFill(BColor Color, bool IsEvenOdd = false, Func<int, int, BColor>? ColorAt = null);
