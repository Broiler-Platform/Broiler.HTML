using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Broiler.Graphics;
using Broiler.HTML.Adapters;
using Broiler.HTML.Dom.Utils;
using Broiler.HTML.Orchestration;
using Broiler.HTML.Orchestration.IR;
using Broiler.HTML.Core.Entities;
using Broiler.Layout.Engine;
using Broiler.Graphics.Adapters;

namespace Broiler.HTML.Core;

internal sealed class SelectionHandler : Core.ISelectionHandler, ISelectionHandler
{
    private readonly CssBox _root;
    private readonly HtmlContainerInt _htmlContainer;
    private readonly RAdapter _adapter;
    private readonly ContextMenuHandler _contextMenuHandler;
    private PointF _selectionStartPoint;
    private SelectionPoint? _dragStart;
    private CssRect? _selectionStart;
    private CssRect? _selectionEnd;
    private int _selectionStartIndex = -1;
    private int _selectionEndIndex = -1;
    private double _selectionStartOffset = -1;
    private double _selectionEndOffset = -1;
    private bool _backwardSelection;
    private bool _inSelection;
    private const float ClickDistance = 4f;
    private PointF _mouseDownPoint;
    private TextPoint? _mouseDownText;
    private PointF? _previousClickPoint;
    private bool _mouseMovedBeyondClick;

    public bool IsSelecting => _inSelection;
    private bool _isDoubleClickSelect;
    private bool _mouseDownInControl;
    private bool _mouseDownOnSelectedWord;
    private bool _cursorChanged;
    private DateTime _lastMouseDown;
    private object? _dragDropData;

    public SelectionHandler(CssBox root)
    {
        ArgumentNullException.ThrowIfNull(root);

        _root = root;
        _htmlContainer = (HtmlContainerInt)root.ContainerInt;
        _adapter = (RAdapter)_htmlContainer.Adapter;
        _contextMenuHandler = new ContextMenuHandler(this, _htmlContainer);
    }

    #region ISelectionHandler explicit implementation

    void Core.ISelectionHandler.HandleMouseDown(object parent, PointF loc, bool isMouseInContainer)
        => HandleMouseDown((RControl)parent, loc, isMouseInContainer);

    bool Core.ISelectionHandler.HandleMouseUp(object parent, bool leftMouseButton)
        => HandleMouseUp((RControl)parent, leftMouseButton);

    void Core.ISelectionHandler.HandleMouseMove(object parent, PointF loc)
        => HandleMouseMove((RControl)parent, loc);

    void Core.ISelectionHandler.HandleMouseLeave(object parent)
        => HandleMouseLeave((RControl)parent);

    void Core.ISelectionHandler.SelectWord(object parent, PointF loc)
        => SelectWord((RControl)parent, loc);

    void Core.ISelectionHandler.SelectAll(object parent)
        => SelectAll((RControl)parent);

    #endregion

    public void SelectAll(RControl control)
    {
        if (!_htmlContainer.IsSelectionEnabled)
            return;

        ClearSelection();
        SelectAllWords(_root);
        control.Invalidate();
    }

    public void SelectWord(RControl control, PointF loc)
    {
        if (!_htmlContainer.IsSelectionEnabled)
            return;

        if (_htmlContainer.GetWordAt(loc) is { Word: var word })
        {
            word.Selection = this;
            _selectionStartPoint = loc;
            _dragStart = new SelectionPoint(SelectionEdge.Of(word));
            _selectionStart = _selectionEnd = word;
            _htmlContainer.InvalidateSelectionPaint();
            control.Invalidate();
        }
    }

    public void HandleMouseDown(RControl parent, PointF loc, bool isMouseInContainer)
    {
        bool clear = !isMouseInContainer;

        if (isMouseInContainer)
        {
            _mouseDownInControl = true;
            _mouseDownPoint = loc;
            _mouseMovedBeyondClick = false;
            var now = DateTime.Now;
            _isDoubleClickSelect = parent.LeftMouseButton && _previousClickPoint is { } previous
                && IsWithinClickDistance(previous, loc) && (now - _lastMouseDown).TotalMilliseconds < 400;
            _previousClickPoint = null;
            _lastMouseDown = now;
            _mouseDownOnSelectedWord = false;
            _mouseDownText = null;

            if (_htmlContainer.IsSelectionEnabled && parent.LeftMouseButton)
            {
                // The page can have been scrolled before the mouse moves, and the header that it is on not.
                _mouseDownText = _htmlContainer.GetTextAt(loc);
                if (parent.SupportsDragDropCopy && _htmlContainer.GetWordAt(loc) is { Word.Selected: true })
                {
                    _mouseDownOnSelectedWord = true;
                }
                else
                {
                    clear = true;
                }
            }
            else if (parent.RightMouseButton)
            {
                var rect = _htmlContainer.GetWordAt(loc)?.Word;
                var link = _htmlContainer.GetLinkBoxAt(loc);

                if (_htmlContainer.IsContextMenuEnabled)
                    _contextMenuHandler.ShowContextMenu(parent, rect, link);

                clear = rect == null || !rect.Selected;
            }
        }

        if (clear)
        {
            ClearSelection();
            parent.Invalidate();
        }
    }

    public bool HandleMouseUp(RControl parent, bool leftMouseButton)
    {
        bool ignore = false;

        _previousClickPoint = leftMouseButton && _mouseDownInControl && !_mouseMovedBeyondClick && !_inSelection
            ? _mouseDownPoint : null;
        _mouseDownInControl = false;

        if (_htmlContainer.IsSelectionEnabled)
        {
            ignore = _inSelection;

            if (!_inSelection && leftMouseButton && _mouseDownOnSelectedWord)
            {
                ClearSelection();
                parent.Invalidate();
            }

            _mouseDownOnSelectedWord = false;
            _inSelection = false;
        }

        ignore = ignore || (DateTime.Now - _lastMouseDown > TimeSpan.FromSeconds(1));
        return ignore;
    }

    public void HandleMouseMove(RControl parent, PointF loc)
    {
        if (_htmlContainer.IsSelectionEnabled && _mouseDownInControl && parent.LeftMouseButton)
        {
            _mouseMovedBeyondClick |= !IsWithinClickDistance(_mouseDownPoint, loc);
            if (_mouseDownOnSelectedWord)
            {
                if ((DateTime.Now - _lastMouseDown).TotalMilliseconds > 200)
                    StartDragDrop(parent);
            }
            else
            {
                HandleSelection(parent, loc, !_isDoubleClickSelect);
                _inSelection = _selectionEnd is not null;
            }
        }
        else
        {
            var link = _htmlContainer.GetLinkOrButtonAt(loc);
            if (link != null && !HtmlContainerInt.IsDisabled(link))
            {
                _cursorChanged = true;
                parent.SetCursorHand();
            }
            else if (_htmlContainer.IsSelectionEnabled)
            {
                // What is written on a disabled button is still no text to select.
                _cursorChanged = link is null && _htmlContainer.GetWordAt(loc) is { Word.IsImage: false } text && !IsSelectedAt(text);

                if (_cursorChanged)
                    parent.SetCursorIBeam();
                else
                    parent.SetCursorDefault();
            }
            else if (_cursorChanged)
            {
                parent.SetCursorDefault();
            }
        }
    }

    public void HandleMouseLeave(RControl parent)
    {
        if (!_cursorChanged)
            return;

        _cursorChanged = false;
        parent.SetCursorDefault();
    }

    public void CopySelectedHtml()
    {
        if (!_htmlContainer.IsSelectionEnabled)
            return;

        var html = DomUtils.GenerateHtml(_root, HtmlGenerationStyle.Inline, true);
        var plainText = DomUtils.GetSelectedPlainText(_root);

        if (!string.IsNullOrEmpty(plainText))
            _adapter.SetToClipboard(html, plainText);
    }

    public string? GetSelectedText() => _htmlContainer.IsSelectionEnabled ? DomUtils.GetSelectedPlainText(_root) : null;
    public string? GetSelectedHtml() => _htmlContainer.IsSelectionEnabled ? DomUtils.GenerateHtml(_root, HtmlGenerationStyle.Inline, true) : null;
    public int GetSelectingStartIndex(CssRect word) => word == (_backwardSelection ? _selectionEnd : _selectionStart) ? (_backwardSelection ? _selectionEndIndex : _selectionStartIndex) : -1;
    public int GetSelectedEndIndexOffset(CssRect word) => word == (_backwardSelection ? _selectionStart : _selectionEnd) ? (_backwardSelection ? _selectionStartIndex : _selectionEndIndex) : -1;

    // These two are from the left of the word, where the text of some words ends.
    public double GetSelectedStartOffset(CssRect word) => GetSelectedOffset(word, isStart: true);
    public double GetSelectedEndOffset(CssRect word) => GetSelectedOffset(word, isStart: false);

    private double GetSelectedOffset(CssRect word, bool isStart)
    {
        if (word != _selectionStart && word != _selectionEnd)
            return -1;

        return (isStart != TextRun.StartsAtRight(word)) != _backwardSelection
            ? (word == _selectionStart ? _selectionStartOffset : -1)
            : (word == _selectionEnd ? _selectionEndOffset : -1);
    }

    void Core.ISelectionHandler.ClearSelectionOutside(object parent, PointF location)
    {
        if (_htmlContainer.GetWordAt(location) is { } text && IsSelectedAt(text))
            return;

        ClearSelection();
        ((RControl)parent).Invalidate();
    }

    private static bool IsSelectedAt(TextPoint text) => text.Word.Selected
        && (text.Word.SelectedStartOffset < 0 || text.Word.SelectedStartOffset <= text.Word.OffsetOf(text.Point))
        && (text.Word.SelectedEndOffset < 0 || text.Word.SelectedEndOffset >= text.Word.OffsetOf(text.Point));

    public void ClearSelection()
    {
        _dragDropData = null;

        ClearSelection(_root);

        _selectionStartOffset = -1;
        _selectionStartIndex = -1;
        _selectionEndOffset = -1;
        _selectionEndIndex = -1;

        _selectionStartPoint = PointF.Empty;
        _dragStart = null;
        _selectionStart = null;
        _selectionEnd = null;
        _htmlContainer.InvalidateSelectionPaint();
    }

    public void Dispose() => _contextMenuHandler.Dispose();

    private static bool IsWithinClickDistance(PointF first, PointF second) =>
        Math.Abs(first.X - second.X) <= ClickDistance && Math.Abs(first.Y - second.Y) <= ClickDistance;

    private void HandleSelection(RControl control, PointF loc, bool allowPartialSelect)
    {
        if (_htmlContainer.GetTextAt(loc) is not { } text)
            return;

        if (_dragStart is not { } start)
        {
            _selectionStartPoint = _mouseDownPoint;
            if (_mouseDownText is not { } first)
                return;

            _dragStart = start = GetSelectionPoint(control, first, allowPartialSelect);
        }

        SelectionPoint end = GetSelectionPoint(control, text, allowPartialSelect);

        (_selectionStart, _selectionStartIndex, _selectionStartOffset) = start.EdgeTowards(end);
        (_selectionEnd, _selectionEndIndex, _selectionEndOffset) = end.EdgeTowards(start);

        ClearSelection(_root);
        
        if (CheckNonEmptySelection(loc, allowPartialSelect))
        {
            var words = new List<CssRect>();
            AddWordsInRange(_root, _selectionStart, _selectionEnd, words);

            // A selection can start behind a line, or end before one. Then there is nothing of that line in it, nor of its box.
            bool startsBehindLine = words.Count > 1 && GetSelectingStartIndex(words[0]) == words[0].Text?.Length && !TextRun.AreOnOneLine(words[0], words[1]);
            bool endsBeforeLine = words.Count > 1 && GetSelectedEndIndexOffset(words[^1]) == 0 && !TextRun.AreOnOneLine(words[^2], words[^1]);
            foreach (CssRect word in words[(startsBehindLine ? 1 : 0)..(words.Count - (endsBeforeLine ? 1 : 0))])
                word.Selection = this;
        }
        else
        {
            _selectionEnd = null;
        }

        _htmlContainer.InvalidateSelectionPaint();
        _cursorChanged = true;
        control.SetCursorIBeam();
        control.Invalidate();
    }

    private static void ClearSelection(CssBox box)
    {
        foreach (var word in box.Words)
            word.Selection = null;

        foreach (var childBox in box.Boxes)
            ClearSelection(childBox);
    }

    private void StartDragDrop(RControl control)
    {
        if (_dragDropData == null)
        {
            var html = DomUtils.GenerateHtml(_root, HtmlGenerationStyle.Inline, true);
            var plainText = DomUtils.GetSelectedPlainText(_root);

            _dragDropData = control.Adapter.GetClipboardDataObject(html, plainText);
        }

        control.DoDragDropCopy(_dragDropData);
    }

    public void SelectAllWords(CssBox box)
    {
        if (box is PlaceholderBox)
            return;

        foreach (var word in WordsToSelect(box))
            word.Selection = this;

        foreach (var childBox in box.Boxes)
            SelectAllWords(childBox);
    }

    /// <summary>The words of a box that can be in a selection. Those that a closed box holds are not, as in browsers.</summary>
    private List<CssRect> WordsToSelect(CssBox box) => box.Words.Count > 0 && _htmlContainer.IsClosedAway(box) ? [] : box.Words;

    private bool CheckNonEmptySelection(PointF loc, bool allowPartialSelect)
    {
        if (!allowPartialSelect)
            return true;

        float along = Math.Abs(_selectionStartPoint.X - loc.X);
        float across = Math.Abs(_selectionStartPoint.Y - loc.Y);
        if (_selectionStart?.Vertical is not null)
            (along, across) = (across, along);

        if (along <= 1 && across < 5)
            return false;

        return _selectionStart != _selectionEnd || _selectionStartIndex != _selectionEndIndex;
    }

    private bool AddWordsInRange(CssBox box, CssRect selectionStart, CssRect selectionEnd, List<CssRect> words)
    {
        if (box is PlaceholderBox)
            return false;

        foreach (var boxWord in WordsToSelect(box))
        {
            if (words.Count == 0)
            {
                if (boxWord != selectionStart && boxWord != selectionEnd)
                    continue;

                // Determine direction in the same order used to mark and copy the words.
                _backwardSelection = selectionStart == selectionEnd
                    ? _selectionStartIndex > _selectionEndIndex
                    : boxWord == selectionEnd;
            }

            words.Add(boxWord);

            if (boxWord == (_backwardSelection ? selectionStart : selectionEnd))
                return true;
        }

        foreach (var childBox in box.Boxes)
        {
            if (AddWordsInRange(childBox, selectionStart, selectionEnd, words))
                return true;
        }

        return false;
    }

    /// <summary>Where a selection starts or ends that has the mouse at <paramref name="text"/>.</summary>
    private static SelectionPoint GetSelectionPoint(RControl control, TextPoint text, bool allowPartialSelect)
    {
        var (word, point, isAtEnd) = text;
        if (!allowPartialSelect)
            return new SelectionPoint(SelectionEdge.Of(word));
        if (isAtEnd is { } isEnd)
            return new SelectionPoint(SelectionEdge.At(word, isEnd));

        bool startsAtRight = TextRun.StartsAtRight(word);
        double offset = startsAtRight ? word.Extent - word.OffsetOf(point) : word.OffsetOf(point);
        CalculateWordCharIndexAndOffset(control, word, offset, out int index, out double edge);
        return SelectionPoint.At(new SelectionEdge(word, index, startsAtRight && index >= 0 ? word.Extent - edge : edge));
    }

    /// <summary>
    /// The edge of a character in <paramref name="word"/> that is closest to <paramref name="offset"/>. Both ends of a
    /// selection are at such an edge, as in browsers. Both distances are from the side where the text starts.
    /// </summary>
    private static void CalculateWordCharIndexAndOffset(RControl control, CssRect word, double offset, out int selectionIndex, out double selectionOffset)
    {
        selectionIndex = 0;
        selectionOffset = 0f;

        if (word.Text == null)
        {
            selectionIndex = -1;
            selectionOffset = -1;
        }
        else if (offset >= word.Extent)
        {
            selectionIndex = word.Text.Length;
            selectionOffset = word.Extent;
        }
        else if (offset > 0)
        {
            var font = (BFont)word.OwnerBox.ActualFont;
            double spread = (word as CssRectWord)?.Spread ?? 0;
            if (word.Vertical is null && (word.OwnerBox.ActualLetterSpacing != 0 || spread != 0))
            {
                // Letters that stand apart are as wide as they are by themselves, with the space after them.
                double edge = 0;
                foreach (var letter in SpacedLetters.LettersOf(word.OwnerBox.LayoutEnvironment, word.OwnerBox, word.Text, spread))
                {
                    if (offset < edge + (letter.Advance / 2))
                        break;

                    edge += letter.Advance;
                    (selectionIndex, selectionOffset) = (letter.Start + letter.Length, edge);
                }

                return;
            }

            // A word can have another width than its characters by themselves: the letters of Arabic are narrower when they
            // are joined, the spaces that `pre` keeps are a word that has the word spacing in its width, and a character
            // that stands upright takes one em of a vertical line.
            double fontWidth = WidthOf(word.Text);
            double stretch = fontWidth > 0 ? word.Extent / fontWidth : 1;

            // The character at the point, which can be several in the text, as an emoji or a letter with an accent.
            double point = offset / stretch;
            control.MeasureString(word.Text, font, point, out int start, out double left);
            int end = start + StringInfo.GetNextTextElementLength(word.Text, start);
            double right = WidthOf(word.Text[..end]);

            bool isCloserToEnd = right - point < point - left;
            selectionIndex = isCloserToEnd ? end : start;
            selectionOffset = (isCloserToEnd ? right : left) * stretch;

            double WidthOf(string text)
            {
                control.MeasureString(text, font, int.MaxValue, out _, out double width);
                return width;
            }
        }
    }

}