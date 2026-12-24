using System.Drawing;
using System.Globalization;
using Broiler.Dom.Html;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using static Broiler.HTML.Tests.PositionedBoxTests;

namespace Broiler.HTML.Tests;

/// <summary>
/// What a page shows that a host scrolls without another layout (<see cref="HtmlContainer.ScrollOffset"/>): headers that
/// stick to the window, and menus that go with their button.
/// </summary>
/// <remarks>
/// All that was fixed in the window stayed there, menus as well, and all else went away with the page. What these pages
/// show is what Chromium shows, in a window of 200×120px.
/// </remarks>
public sealed class ScrolledPageTests
{
    private const int Width = 200, Height = 120;

    private const string Header = "#36c", Button = "#393", Menu = "#c33";

    internal static string Tall(int height) => $"<div style=\"height:{height}px\"></div>";

    internal static string Sticky(string style, string colour = Header, string size = "200x20", string content = "") =>
        Box(size, colour, "position:sticky;" + style, content);

    internal static string Anchor(string style = "", string name = "--a") => Box("40x20", Button, $"margin-left:20px;anchor-name:{name};{style}");

    /// <summary>A menu, as the bridge writes one that shows: in the top layer.</summary>
    internal static string Popover(string style, string colour = Menu, string content = "<div style=\"height:5px\"></div>") =>
        $"<div data-broiler-top-layer=\"1\" style=\"position:fixed;position-anchor:--a;width:60px;height:30px;background:{colour};{style}\">{content}</div>";

    /// <summary>
    /// Pages, and what is to be seen once each is scrolled to one position after the other: down, or across and down. The
    /// boxes are given by left, top, width, height and colour, from the bottom up.
    /// </summary>
    public static TheoryData<string, string> Headers => new()
    {
        // At the top, at the bottom, and between both.
        { Tall(60) + Sticky("top:0") + Tall(900), "0: 0 60 200 20 #36c; 59: 0 1 200 20 #36c; 60: 0 0 200 20 #36c; 300: 0 0 200 20 #36c; 0: 0 60 200 20 #36c" },
        { Tall(60) + Sticky("top:10px") + Tall(900), "49: 0 11 200 20 #36c; 51: 0 10 200 20 #36c; 300: 0 10 200 20 #36c" },
        { Tall(60) + Sticky("top:10%") + Tall(900), "300: 0 12 200 20 #36c" },
        { Tall(60) + Sticky("top:10vh") + Tall(900), "300: 0 12 200 20 #36c" },
        { Tall(300) + Sticky("bottom:0") + Tall(900), "0: 0 100 200 20 #36c; 200: 0 100 200 20 #36c; 201: 0 99 200 20 #36c; 290: 0 10 200 20 #36c; 310: 0 -10 200 20 #36c" },
        { Tall(300) + Sticky("top:0;bottom:0") + Tall(900), "0: 0 100 200 20 #36c; 290: 0 10 200 20 #36c; 310: 0 0 200 20 #36c" },
        { Tall(300) + Sticky("top:10px;bottom:10px", size: "200x150") + Tall(900), "0: 0 10 200 150 #36c; 310: 0 10 200 150 #36c" },

        // The end of the block that it is in.
        { Tall(20) + "<div>" + Sticky("top:0") + Tall(100) + "</div>" + Tall(900), "20: 0 0 200 20 #36c; 120: 0 0 200 20 #36c; 121: 0 -1 200 20 #36c; 135: 0 -15 200 20 #36c" },
        {
            Tall(20) + "<div style=\"padding:5px 0 10px\">" + Sticky("top:0;margin:3px 0 7px") + Tall(100) + "</div>" + Tall(900),
            "0: 0 28 200 20 #36c; 100: 0 0 200 20 #36c; 128: 0 0 200 20 #36c; 133: 0 -5 200 20 #36c"
        },
        { Tall(150) + "<div>" + Sticky("bottom:0") + Tall(300) + "</div>" + Tall(900), "20: 0 130 200 20 #36c; 40: 0 110 200 20 #36c; 50: 0 100 200 20 #36c; 60: 0 90 200 20 #36c" },

        // Two in one block: the second covers the first, or stays below it. One in another: that takes it along.
        {
            Tall(20) + Sticky("top:0") + Tall(60) + Sticky("top:0", "#c33", "120x20") + Tall(900),
            "50: 0 0 200 20 #36c, 0 50 120 20 #c33; 90: 0 0 200 20 #36c, 0 10 120 20 #c33; 200: 0 0 200 20 #36c, 0 0 120 20 #c33"
        },
        {
            Tall(20) + Sticky("top:0") + Tall(60) + Sticky("top:20px", "#c33", "120x20") + Tall(900),
            "50: 0 0 200 20 #36c, 0 50 120 20 #c33; 200: 0 0 200 20 #36c, 0 20 120 20 #c33"
        },
        {
            Tall(20) + Sticky("top:0", "#ddd", "200x60", Tall(30) + Sticky("top:0", size: "120x20")) + Tall(900),
            "10: 0 10 200 60 #ddd, 0 40 120 20 #36c; 60: 0 0 200 60 #ddd, 0 30 120 20 #36c; 300: 0 0 200 60 #ddd, 0 30 120 20 #36c"
        },
        {
            Tall(20) + Sticky("top:-40px", "#ddd", "200x90", Tall(30) + Sticky("top:5px", size: "120x20")) + Tall(900),
            "40: 0 -20 200 90 #ddd, 0 10 120 20 #36c; 55: 0 -35 200 90 #ddd, 0 5 120 20 #36c; 300: 0 -40 200 90 #ddd, 0 5 120 20 #36c"
        },

        // It covers what goes by under it, whatever its z-index, but for what has a higher one.
        { Tall(60) + Sticky("top:0", size: "120x20") + Box("60x40", "#9cf") + Tall(900), "70: 0 10 60 40 #9cf, 0 0 120 20 #36c; 0: 0 60 120 20 #36c, 0 80 60 40 #9cf" },
        { Tall(60) + Sticky("top:0", size: "120x20") + Box("60x40", "#9cf", "position:relative") + Tall(900), "70: 0 0 120 20 #36c, 0 10 60 40 #9cf" },
        { Tall(60) + Sticky("top:0;z-index:2", size: "120x20") + Box("60x40", "#9cf", "position:relative;z-index:1") + Tall(900), "70: 0 10 60 40 #9cf, 0 0 120 20 #36c" },
        { Tall(60) + Sticky("top:0;z-index:2", size: "120x20") + Box("60x40", "#9cf", "position:relative;z-index:3") + Tall(900), "70: 0 0 120 20 #36c, 0 10 60 40 #9cf" },
        { Tall(60) + Sticky("top:0;z-index:-1", size: "120x20") + Box("60x40", "#9cf") + Tall(900), "70: 0 0 120 20 #36c, 0 10 60 40 #9cf" },
        {
            Tall(60) + Sticky("top:0", size: "120x20", content: Box("20x10", "#c33", "position:relative;z-index:5")) + Box("60x40", "#9cf", "position:relative;z-index:1") + Tall(900),
            "70: 0 0 120 20 #36c, 0 0 20 10 #c33, 0 10 60 40 #9cf"
        },

        // A page that is scrolled across.
        {
            "<div style=\"width:900px\">" + Tall(60) + "<div style=\"display:flex\"><div style=\"flex:none;width:80px;height:20px\"></div>" + Sticky("left:0;flex:none", size: "30x20") + "</div>" + Tall(900) + "</div>",
            "0,0: 80 60 30 20 #36c; 70,0: 10 60 30 20 #36c; 90,10: 0 50 30 20 #36c; 500,50: 0 10 30 20 #36c"
        },
        {
            "<div style=\"width:900px\">" + Tall(60) + "<div style=\"display:flex\"><div style=\"flex:none;width:400px;height:20px\"></div>" + Sticky("right:10px;flex:none", size: "30x20") + "</div>" + Tall(900) + "</div>",
            "0,0: 160 60 30 20 #36c; 240,0: 160 60 30 20 #36c; 250,0: 150 60 30 20 #36c"
        },
        { "<div style=\"width:900px\">" + Tall(60) + Sticky("top:0", size: "300x20") + Tall(900) + "</div>", "150,100: 0 0 150 20 #36c" },
        { "<div style=\"width:900px\">" + Tall(60) + Sticky("top:5px;left:10px", size: "30x20") + Tall(900) + "</div>", "0,0: 10 60 30 20 #36c; 40,100: 10 5 30 20 #36c" },

        // What is in it goes along, with its clips and all, and what clips it does not.
        {
            Tall(60) + Sticky("top:0", content: Box("30x10", "#c33", "position:absolute;left:10px;top:100%")) + Box("60x40", "#9cf") + Tall(900),
            "70: 0 10 60 40 #9cf, 0 0 200 20 #36c, 10 20 30 10 #c33"
        },
        { Tall(60) + Sticky("top:0;overflow:hidden", size: "120x20", content: Box("30x90", "#c33", "position:relative")) + Tall(900), "70: 0 0 120 20 #36c, 0 0 30 20 #c33" },
        { Tall(60) + "<div style=\"overflow:clip;width:80px\">" + Sticky("top:0") + Tall(100) + "</div>" + Tall(900), "70: 0 0 80 20 #36c; 170: 0 -10 80 20 #36c" },
        {
            Tall(60) + "<div style=\"overflow:clip;height:50px\"><div>" + Sticky("top:0") + Tall(300) + "</div></div>" + Tall(900),
            "70: 0 0 200 20 #36c; 100: 0 0 200 10 #36c; 105: 0 0 200 5 #36c"
        },
        { Tall(60) + "<div style=\"overflow:clip;height:50px\"><div>" + Sticky("top:0;overflow:hidden", content: Box("30x90", "#c33")) + Tall(300) + "</div></div>" + Tall(900), "100: 0 0 200 10 #36c, 0 0 30 10 #c33" },
        {
            Tall(60) + "<div style=\"overflow:clip;height:50px\"><div>" + Sticky("top:0", content: Box("30x10", "#c33", "position:fixed;left:150px;top:90px")) + Tall(300) + "</div></div>" + Tall(900),
            "70: 0 0 200 20 #36c, 150 90 30 10 #c33; 100: 0 0 200 10 #36c, 150 90 30 10 #c33"
        },
        { Tall(60) + Sticky("top:0;opacity:.99999") + Tall(900), "70: 0 0 200 20 #36c" },

        // A background that is fixed stays in the window, and the header shows another part of it as it goes.
        { Tall(90) + Sticky("top:0;background:linear-gradient(#36c 50%,#c33 50%) fixed") + Tall(900), "0: 0 90 200 20 #c33; 60: 0 30 200 20 #36c; 250: 0 0 200 20 #36c" },

        { Tall(60) + Sticky("top:0;transform:translate(15px,5px)", size: "120x20") + Tall(900), "0: 15 65 120 20 #36c; 70: 15 5 120 20 #36c" },
        { Tall(60) + "<div style=\"transform:translate(15px,5px)\">" + Sticky("top:0", size: "120x20") + Tall(100) + "</div>" + Tall(900), "0: 15 65 120 20 #36c; 70: 15 5 120 20 #36c; 180: 15 -15 120 20 #36c" },

        // What sticks in a box that scrolls does not stick to the window, and what is in one that is fixed is there already.
        { Tall(60) + "<div style=\"overflow:hidden\">" + Sticky("top:0") + Tall(300) + "</div>" + Tall(900), "50: 0 10 200 20 #36c; 70: 0 -10 200 20 #36c" },
        { Tall(60) + "<div style=\"overflow-y:auto\">" + Sticky("top:0") + Tall(300) + "</div>" + Tall(900), "70: 0 -10 200 20 #36c" },
        { "<div style=\"position:fixed;top:30px;left:0\">" + Sticky("top:0") + Tall(50) + "</div>" + Tall(900), "0: 0 30 200 20 #36c; 70: 0 30 200 20 #36c" },
        { "<div style=\"position:absolute;top:30px;left:0\">" + Sticky("top:0") + Tall(100) + "</div>" + Tall(900), "0: 0 30 200 20 #36c; 70: 0 0 200 20 #36c; 140: 0 -10 200 20 #36c" },

        // A header in an element of the page's own, which is inline, or that is one, and holds more than one block.
        { "<app-root>" + Tall(60) + Sticky("top:0") + Tall(900) + "</app-root>", "0: 0 60 200 20 #36c; 300: 0 0 200 20 #36c" },
        {
            Tall(60) + "<app-header style=\"position:sticky;top:0\">" + Box("200x20", "#36c") + Box("120x10", "#c33") + "</app-header>" + Tall(900),
            "0: 0 60 200 20 #36c, 0 80 120 10 #c33; 300: 0 0 200 20 #36c, 0 20 120 10 #c33"
        },
        {
            Tall(20) + "<table style=\"border-spacing:0\"><thead><tr><th style=\"position:sticky;top:0;padding:0;width:80px;height:20px;background:#36c\"></th></tr></thead>" +
            "<tbody><tr><td style=\"padding:0;height:100px\"></td></tr></tbody></table>" + Tall(900),
            "0: 0 20 80 20 #36c; 50: 0 0 80 20 #36c; 130: 0 -10 80 20 #36c"
        },
    };

    public static TheoryData<string, string> Menus => new()
    {
        // Below its button, wherever that is, and on the axis alone that the button gives it a place on.
        {
            Tall(80) + Anchor() + Popover("position-area:bottom span-right") + Tall(900),
            "0: 20 80 40 20 #393, 20 100 60 30 #c33; 50: 20 30 40 20 #393, 20 50 60 30 #c33; 90: 20 -10 40 20 #393, 20 10 60 30 #c33; 110: 20 -10 60 30 #c33"
        },
        { Tall(80) + Anchor() + Popover("top:anchor(bottom);left:anchor(left)") + Tall(900), "50: 20 30 40 20 #393, 20 50 60 30 #c33" },
        { Tall(80) + Anchor() + Popover("top:calc(anchor(bottom) + 5px);left:90px") + Tall(900), "50: 20 30 40 20 #393, 90 55 60 30 #c33" },
        { Tall(80) + Anchor() + Popover("top:15px;left:anchor(right)") + Tall(900), "50: 20 30 40 20 #393, 60 15 60 30 #c33" },
        { Tall(80) + Anchor() + Popover("position-area:bottom span-right;margin-top:4px") + Tall(900), "50: 20 30 40 20 #393, 20 54 60 30 #c33" },
        { Tall(80) + Anchor() + Popover("top:15px;left:90px") + Tall(900), "50: 20 30 40 20 #393, 90 15 60 30 #c33" },
        { Tall(80) + Anchor() + Popover("position-anchor:auto;top:15px;left:90px") + Tall(900), "50: 20 30 40 20 #393, 90 15 60 30 #c33" },

        // Centred on its button, but in the window.
        {
            Tall(80) + Anchor() + Popover("position-area:right") + Tall(900),
            "50: 20 30 40 20 #393, 60 25 60 30 #c33; 78: 20 2 40 20 #393, 60 0 60 30 #c33; 90: 20 -10 40 20 #393, 60 -10 60 30 #c33"
        },
        { Tall(80) + Anchor() + Popover("align-self:anchor-center;left:anchor(right)") + Tall(900), "50: 20 30 40 20 #393, 60 25 60 30 #c33; 90: 20 -10 40 20 #393, 60 0 60 30 #c33" },

        // On a page that is scrolled across, too.
        {
            "<div style=\"width:900px\">" + Tall(80) + Anchor("margin-left:120px") + Popover("position-area:bottom span-right") + Tall(900) + "</div>",
            "0,0: 120 80 40 20 #393, 120 100 60 30 #c33; 70,40: 50 40 40 20 #393, 50 60 60 30 #c33; 140,40: -20 40 40 20 #393, -20 60 60 30 #c33"
        },
        {
            "<div style=\"width:900px\">" + Tall(80) + Anchor("margin-left:120px") + Popover("position-area:bottom") + Tall(900) + "</div>",
            "70,40: 50 40 40 20 #393, 40 60 60 30 #c33; 117,40: 3 40 40 20 #393, 0 60 60 30 #c33"
        },

        // At a button that is fixed in the window, or sticks to it.
        { "<div style=\"position:fixed;top:0;left:0\">" + Anchor() + "</div>" + Popover("position-area:bottom span-right") + Tall(900), "0: 20 0 40 20 #393, 20 20 60 30 #c33; 50: 20 0 40 20 #393, 20 20 60 30 #c33" },
        { Tall(30) + Sticky("top:0", content: Anchor()) + Popover("position-area:bottom span-right") + Tall(900), "0: 0 30 200 20 #36c, 20 30 40 20 #393, 20 50 60 30 #c33; 90: 0 0 200 20 #36c, 20 0 40 20 #393, 20 20 60 30 #c33" },
        {
            Tall(30) + Sticky("top:0", content: Anchor()) + "<div style=\"position:absolute;position-anchor:--a;position-area:bottom span-right;width:60px;height:30px;background:#c33\"><div style=\"height:5px\"></div></div>" + Tall(900),
            "90: 0 0 200 20 #36c, 20 0 40 20 #393, 20 20 60 30 #c33"
        },
        // One that is on the page itself stays on that.
        {
            "<div style=\"position:fixed;top:0;left:0\">" + Anchor() + "</div><div style=\"position:absolute;position-anchor:--a;position-area:bottom span-right;width:60px;height:30px;background:#c33\"><div style=\"height:5px\"></div></div>" + Tall(900),
            "0: 20 0 40 20 #393, 20 20 60 30 #c33; 10: 20 0 40 20 #393, 20 10 60 30 #c33"
        },

        // A menu in a menu.
        {
            Tall(80) + Anchor() + Popover("position-area:bottom span-right", content: Box("60x10", "#fc0", "anchor-name:--b") + Popover("position-anchor:--b;position-area:right span-bottom", "#9cf")) + Tall(900),
            "50: 20 30 40 20 #393, 20 50 60 30 #c33, 20 50 60 10 #fc0, 80 50 60 30 #9cf"
        },
    };

    /// <summary>
    /// A menu falls back where it does not fit any more, and keeps the place that it has for as long as it fits there: it is
    /// not on the way back where it was on the way there.
    /// </summary>
    public static TheoryData<string, string> Fallbacks => new()
    {
        {
            Tall(80) + Anchor() + Popover("position-area:bottom span-right;position-try-fallbacks:flip-block") + Tall(900),
            "0: 20 80 40 20 #393, 20 50 60 30 #c33; 40: 20 40 40 20 #393, 20 10 60 30 #c33; 60: 20 20 40 20 #393, 20 40 60 30 #c33; " +
            "40: 20 40 40 20 #393, 20 60 60 30 #c33; 0: 20 80 40 20 #393, 20 50 60 30 #c33"
        },
        {
            Tall(80) + Anchor() + Popover("top:anchor(bottom);left:anchor(left);margin-top:4px;position-try-fallbacks:flip-block") + Tall(900),
            "0: 20 80 40 20 #393, 20 46 60 30 #c33; 40: 20 40 40 20 #393, 20 6 60 30 #c33; 60: 20 20 40 20 #393, 20 44 60 30 #c33"
        },
        {
            Tall(80) + Anchor() + Popover("position-area:bottom span-right;position-try-fallbacks:right, top span-right") + Tall(900),
            "0: 20 80 40 20 #393, 60 75 60 30 #c33; 40: 20 40 40 20 #393, 60 35 60 30 #c33"
        },
        {
            "<style>@position-try --corner { position-area: none; inset: auto 10px 10px auto }</style>" +
            Tall(80) + Anchor() + Popover("position-area:bottom span-right;position-try-fallbacks:--corner") + Tall(900),
            "50: 20 30 40 20 #393, 20 50 60 30 #c33; 0: 20 80 40 20 #393, 130 80 60 30 #c33; 50: 20 30 40 20 #393, 130 80 60 30 #c33"
        },
        {
            "<div style=\"width:900px\">" + Tall(40) + Anchor("margin-left:150px") + Popover("position-area:bottom span-right;position-try-fallbacks:flip-inline") + Tall(900) + "</div>",
            "0,0: 150 40 40 20 #393, 130 60 60 30 #c33; 100,0: 50 40 40 20 #393, 30 60 60 30 #c33; 140,0: 10 40 40 20 #393, 10 60 60 30 #c33; 100,0: 50 40 40 20 #393, 50 60 60 30 #c33"
        },
        { Tall(80) + Anchor() + Popover("position-area:bottom span-right;height:100px;position-try-fallbacks:flip-block") + Tall(900), "0: 20 80 40 20 #393, 20 100 60 100 #c33; 50: 20 30 40 20 #393, 20 50 60 100 #c33" },
    };

    private const string Part = "#fc0", BothSides = "top:anchor(bottom);left:anchor(left);right:anchor(right);width:auto;height:auto";

    /// <summary>A part of a menu that is half as wide as that.</summary>
    private const string Half = "<div style=\"width:50%;height:10px;background:#fc0\"></div>";

    private static string Pieces(int count) =>
        string.Join("<wbr>", Enumerable.Repeat($"<b style=\"display:inline-block;width:40px;height:10px;background:{Part};vertical-align:top\"></b>", count));

    /// <summary>Menus that are as large as their button, or as the room next to it, and what is in them.</summary>
    public static TheoryData<string, string> Sizes => new()
    {
        {
            Tall(60) + Anchor() + Popover(BothSides, content: Half + Tall(10)) + Tall(900),
            "0: 20 60 40 20 #393, 20 80 40 20 #c33, 20 80 20 10 #fc0; 50: 20 10 40 20 #393, 20 30 40 20 #c33, 20 30 20 10 #fc0"
        },
        {
            Tall(60) + Anchor() + Popover("position-area:bottom span-right;width:anchor-size(width);height:auto", content: Half + Tall(10)) + Tall(900),
            "0: 20 60 40 20 #393, 20 80 40 20 #c33, 20 80 20 10 #fc0; 50: 20 10 40 20 #393, 20 30 40 20 #c33, 20 30 20 10 #fc0"
        },
        {
            Tall(60) + Anchor() + Popover("position-area:right span-bottom;width:auto;height:auto;font-size:0;line-height:0", content: Pieces(5)) + Tall(900),
            "0: 20 60 40 20 #393, 60 60 140 20 #c33, 60 60 120 10 #fc0, 60 70 80 10 #fc0; 50: 20 10 40 20 #393, 60 10 140 20 #c33, 60 10 120 10 #fc0, 60 20 80 10 #fc0"
        },

        // In another place it has the same size, or the one that the rule for that gives it.
        {
            Tall(80) + Anchor() + Popover(BothSides + ";position-try-fallbacks:flip-block", content: Half + Tall(20)) + Tall(900),
            "0: 20 80 40 20 #393, 20 50 40 30 #c33, 20 50 20 10 #fc0; 60: 20 20 40 20 #393, 20 40 40 30 #c33, 20 40 20 10 #fc0"
        },
        {
            "<style>@position-try --wide { position-area: top span-right; width: 80px; height: 20px }</style>" +
            Tall(80) + Anchor() + Popover("position-area:bottom span-right;position-try-fallbacks:--wide", content: Half) + Tall(900),
            "0: 20 80 40 20 #393, 20 60 80 20 #c33, 20 60 40 10 #fc0"
        },
    };

    [Theory]
    [MemberData(nameof(Sizes))]
    public void A_Menu_Is_As_Large_As_Its_Button_Has_It(string page, string states) => AssertShows(page, states);

    /// <summary>
    /// One that goes down to an edge of the window is as tall as there is room where the page is scrolled to, which the bridge
    /// says. And the page goes as far as one on it does.
    /// </summary>
    [Fact]
    public void A_Menu_Has_The_Room_Of_The_Window_Or_Makes_The_Page_Longer()
    {
        using var scrolled = Lay(Tall(80) + Anchor() + Popover("top:anchor(bottom);bottom:10px;left:anchor(left);height:auto", content: Half) + Tall(900), "data-broiler-page-scroll=\"0 50\"");
        AssertShows(scrolled, "50: 20 30 40 20 #393, 20 50 60 60 #c33, 20 50 30 10 #fc0");

        using var longer = Lay(Tall(90) + Anchor() + $"<div style=\"position:absolute;position-anchor:--a;{BothSides};background:{Menu}\">{Half}{Tall(20)}</div>");
        Assert.Equal(140, longer.ActualSize.Height);
        AssertShows(longer, "20: 20 70 40 20 #393, 20 90 40 30 #c33, 20 90 20 10 #fc0");
    }

    [Theory]
    [MemberData(nameof(Headers))]
    public void A_Header_Sticks_To_The_Window(string page, string states) => AssertShows(page, states);

    [Theory]
    [MemberData(nameof(Menus))]
    public void A_Menu_Goes_With_Its_Button(string page, string states) => AssertShows(page, states);

    [Theory]
    [MemberData(nameof(Fallbacks))]
    public void A_Menu_Falls_Back_Where_It_Does_Not_Fit(string page, string states) => AssertShows(page, states);

    /// <summary>
    /// The place that a menu has fallen back to holds beyond another layout, and beyond another page of the same markup, if
    /// that says so: a host has one made for each change of the page.
    /// </summary>
    [Fact]
    public void The_Place_Of_A_Menu_Holds()
    {
        string page = Tall(80) + Anchor() + Popover("position-area:bottom span-right;position-try-fallbacks:flip-block") + Tall(900);
        const string above = "0: 20 80 40 20 #393, 20 50 60 30 #c33; 40: 20 40 40 20 #393, 20 10 60 30 #c33";
        const string stillAbove = "40: 20 40 40 20 #393, 20 10 60 30 #c33", below = "40: 20 40 40 20 #393, 20 60 60 30 #c33";

        using (var container = Lay(page))
        {
            AssertShows(container, above);
            container.PerformLayout();
            AssertShows(container, stillAbove);
        }

        AssertShows(page, below);
        AssertShows(page.Replace("data-broiler-top-layer", "data-broiler-position-try=\"1\" data-broiler-top-layer"), stillAbove);
    }

    /// <summary>A header sticks for any host. Only one that has the renderer place boxes at their anchors has a menu go with its button.</summary>
    [Fact]
    public void A_Host_That_Places_Menus_Itself_Has_Them_Stay()
    {
        using var container = TiledPaint.Lay(Tall(60) + Sticky("top:0") + Tall(20) + Anchor() + Popover("top:130px;left:20px;position-area:bottom span-right") + Tall(900), Width, Height);

        AssertShows(container, "0: 0 60 200 20 #36c, 20 100 40 20 #393; 80: 0 0 200 20 #36c, 20 20 40 20 #393");
    }

    /// <summary>What a script is told of the boxes says how they go, for a host that has them pressed where they show.</summary>
    [Fact]
    public void The_Geometry_Says_How_They_Go()
    {
        using var container = new HtmlContainer { PlacesAnchoredBoxes = true };
        container.SetDocumentWithStyleSet(HtmlDocumentParser.ParseDocument(
            "<!DOCTYPE html><body style=\"margin:0\">" + Tall(60) + Sticky("top:0;bottom:0").Replace("<div", "<div id=\"header\"") + Tall(300) +
            "<app-footer id=\"footer\" style=\"position:sticky;bottom:0\">" + Box("200x20", Header) + Box("120x10", Menu) + "</app-footer>" +
            Anchor() + Popover("position-area:bottom span-right").Replace("<div data", "<div id=\"menu\" data") + Tall(900)).Document);
        var boxes = container.GetLayoutGeometry(new SizeF(Width, Height)).Where(static box => box.Key.Id is { Length: > 0 }).ToDictionary(static box => box.Key.Id!, static box => box.Value);

        Assert.Equal(new SizeF(0, 40), boxes["header"].Sticky!.ShiftIn(new RectangleF(0, 100, Width, Height)));
        Assert.Null(boxes["header"].Anchored);

        // An element that its blocks have broken has the rectangle around all of it.
        Assert.Equal(new RectangleF(0, 90, 200, 30), boxes["footer"].BorderBox);
        Assert.Equal(new RectangleF(0, 380, 200, 30), boxes["footer"].Sticky!.InFlow);

        int? place = null;
        Assert.Equal(new SizeF(0, -100), boxes["menu"].Anchored!.ShiftWith(new SizeF(0, -100), ref place));
        Assert.Null(boxes["menu"].Sticky);
    }

    /// <summary>
    /// A picture as tall as the page shows all of it, so there is nothing to stick to: a bar at the end of the window is where
    /// the page has it, however tall that is.
    /// </summary>
    [Theory]
    [InlineData("top:0", 100, 100)]
    [InlineData("bottom:0", 100, 100)]
    [InlineData("top:0;bottom:0", 100, 100)]
    [InlineData("bottom:0", 100, 2000)]
    [InlineData("bottom:0", 1500, 500)]
    [InlineData("bottom:0", 1500, 0)]
    public void Nothing_Sticks_In_A_Picture_Of_The_Whole_Page(string insets, int before, int after)
    {
        using var picture = HtmlRender.RenderToImageAutoSizedWithStyleSet(
            "<!DOCTYPE html><style>body{margin:0}</style>" + Tall(before) + Sticky(insets) + Tall(after), maxWidth: Width);

        Assert.Equal(before + 20 + after, picture.Height);
        Assert.Equal("#ffffff #3366cc", $"{At(before - 1)} {At(before)}");
        if (after > 0)
            Assert.Equal("#3366cc #ffffff", $"{At(before + 19)} {At(before + 20)}");

        string At(int y) => picture.GetPixel(100, y) is var pixel ? $"#{pixel.R:x2}{pixel.G:x2}{pixel.B:x2}" : "";
    }

    /// <summary>A scrolled page is painted the same in tiles as at once.</summary>
    [Fact]
    public void Tiles_Show_The_Same()
    {
        using var container = Lay(Tall(60) + Sticky("top:0") + Tall(20) + Anchor() + Popover("position-area:bottom span-right") + Box("200x400", "#9cf"));
        container.ScrollOffset = new PointF(0, -70);
        using var one = TiledPaint.Of(container, Width, Height, tiles: 1);
        using var four = TiledPaint.Of(container, Width, Height, tiles: 4);

        TestContent.AssertSame(one.Image, four.Image);
    }

    /// <param name="root">What the page's root element says.</param>
    internal static HtmlContainer Lay(string page, string root = "")
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        container.PlacesAnchoredBoxes = true;
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html><html {root}><body style=\"margin:0\">{page}</body></html>", "https://example.test/"));
        return container;
    }

    private static void AssertShows(string page, string states)
    {
        using var container = Lay(page);
        AssertShows(container, states);
    }

    private static void AssertShows(HtmlContainer container, string states)
    {
        foreach (string state in states.Split("; "))
        {
            var (at, boxes) = (state[..state.IndexOf(':')], state[(state.IndexOf(':') + 2)..]);
            float[] scroll = [.. at.Split(',').Select(static part => float.Parse(part, CultureInfo.InvariantCulture))];
            container.ScrollOffset = new PointF(scroll.Length > 1 ? -scroll[0] : 0, -scroll[^1]);
            using var expected = TestContent.Paint(Boxes(boxes), Width, Height);
            using var actual = new BBitmap(Width, Height);
            actual.Clear(BColor.White);
            container.PerformPaint(actual, new RectangleF(0, 0, Width, Height));

            var difference = Record.Exception(() => TestContent.AssertSame(expected, actual));
            Assert.True(difference is null, $"Scrolled to {at}: {difference?.Message}");
        }
    }
}
