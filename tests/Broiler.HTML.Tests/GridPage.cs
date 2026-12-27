using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>Grids of coloured items, for suites that say where each of them is.</summary>
internal static class GridPage
{
    /// <summary>What is below a grid shows how high that is.</summary>
    public const string Below = "<div style=\"height:4px;background:black\"></div>";

    private static readonly string[] Colours = ["red", "lime", "blue", "gold", "aqua"];

    /// <summary>A grid with items that are red, lime, blue, gold and aqua, and a black line below it.</summary>
    /// <param name="items">
    /// Separated by a plus. Each has the sizes of the letters in it, between which a line may break, and its style in braces:
    /// <c>20x10 20x10 {width:50%} + {height:30px}</c>.
    /// </param>
    public static string Of(string grid, string items) => Grid(grid, [.. items.Split(" + ").Select(Item)]) + Below;

    /// <summary>A grid in which nothing takes room but what is seen.</summary>
    public static string Grid(string style, params string[] content) =>
        $"<div style=\"display:grid;font-size:0;line-height:0;{style}\">{string.Concat(content)}</div>";

    private static string Item(string item, int index)
    {
        string[] parts = item.TrimEnd('}').Split('{');
        string letters = string.Join(' ', parts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static size => Letter(size, "transparent")));
        return $"<div style=\"background:{Colours[index]};{parts.ElementAtOrDefault(1)}\">{letters}</div>";
    }
}
