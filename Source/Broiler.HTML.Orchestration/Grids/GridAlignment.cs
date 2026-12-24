using System;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>
/// Where something goes in a space that is larger, or smaller, than it is (CSS Box Alignment 3): <c>align-self</c>,
/// <c>justify-content</c> and the like.
/// </summary>
/// <param name="Name">The value without <c>safe</c> and <c>unsafe</c>.</param>
/// <param name="IsSafe">Whether nothing may go beyond the start.</param>
internal readonly record struct GridAlignment(string Name, bool IsSafe)
{
    public bool IsNormal => Name is "" or "normal" or "auto" or "legacy";

    public bool IsStretch => IsNormal || Name == "stretch";

    public bool IsBaseline => Name is "baseline" or "first baseline";

    /// <summary>The alignment of an item, or the one that the grid has for all.</summary>
    /// <remarks>A grid that says nothing has <c>stretch</c>, although that is not quite the same: a box with a shape does not lose it then.</remarks>
    public static GridAlignment Of(string? own, string? ofAll) =>
        Read(own) is { IsNormal: false } alignment ? alignment : Read(ofAll) is { IsStretch: false } common ? common : default(GridAlignment) with { Name = "normal" };

    public static GridAlignment Read(string? text)
    {
        string name = text?.Trim().ToLowerInvariant() ?? "";
        bool isSafe = name.StartsWith("safe ", StringComparison.Ordinal);
        if (isSafe || name.StartsWith("unsafe ", StringComparison.Ordinal))
            name = name[(name.IndexOf(' ') + 1)..].Trim();
        return new(name, isSafe);
    }

    /// <summary>How far something is from the start.</summary>
    /// <param name="free">The space that is left. It is negative if there is not enough.</param>
    /// <param name="isReversed">Whether the start is on the right.</param>
    /// <param name="isSelfReversed">Whether the text in it starts on the right.</param>
    public double OffsetIn(double free, bool isReversed = false, bool isSelfReversed = false)
    {
        double offset = Name switch
        {
            "center" => free / 2,
            "end" or "flex-end" or "last baseline" => free,
            "right" => isReversed ? 0 : free,
            "left" => isReversed ? free : 0,
            "self-end" => isReversed == isSelfReversed ? free : 0,
            "self-start" => isReversed == isSelfReversed ? 0 : free,
            _ => 0,
        };
        return IsSafe ? Math.Max(0, offset) : offset;
    }

    /// <summary>Where the first of several tracks begins, and how much more there is between them.</summary>
    public (double Start, double Between) Spread(double free, int count, bool isReversed = false) => Name switch
    {
        "space-between" when free > 0 && count > 1 => (0, free / (count - 1)),
        "space-around" when free > 0 => (free / count / 2, free / count),
        "space-evenly" when free > 0 => (free / (count + 1), free / (count + 1)),
        _ => (OffsetIn(free, isReversed), 0),
    };
}
