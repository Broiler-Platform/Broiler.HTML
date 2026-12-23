using System;
using System.Drawing;
using System.Globalization;
using Broiler.Graphics;
using Broiler.HTML.Adapters;
using Broiler.HTML.Dom.Utils;
using Broiler.HTML.Orchestration;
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
    private CssRect? _selectionStart;
    private CssRect? _selectionEnd;
    private int _selectionStartIndex = -1;
    private int _selectionEndIndex = -1;
    private double _selectionStartOffset = -1;
    private double _selectionEndOffset = -1;
    private bool _backwardSelection;
    private bool _inSelection;
    private const float ClickDistance = 4f;
    private (CssBox? Within, PointF At, CssRect? Word) _mouseDown;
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

        var (_, at, word) = _htmlContainer.GetTextAt(loc);
        if (word != null)
        {
            word.Selection = this;
            _selectionStartPoint = at;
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
            // It counts by what was there, wherever that is once the page is scrolled further.
            _mouseDownInControl = true;
            _mouseDown = _htmlContainer.GetTextAt(loc);
            _mouseMovedBeyondClick = false;
            var now = DateTime.Now;
            _isDoubleClickSelect = parent.LeftMouseButton && _previousClickPoint is { } previous
                && IsWithinClickDistance(previous, _mouseDown.At) && (now - _lastMouseDown).TotalMilliseconds < 400;
            _previousClickPoint = null;
            _lastMouseDown = now;
            _mouseDownOnSelectedWord = false;

            if (_htmlContainer.IsSelectionEnabled && parent.LeftMouseButton)
            {
                if (parent.SupportsDragDropCopy && _mouseDown.Word is { Selected: true })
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
                var rect = _mouseDown.Word;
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
            ? _mouseDown.At : null;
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
            _mouseMovedBeyondClick |= !IsWithinClickDistance(_mouseDown.At, _htmlContainer.GetTextAt(loc).At);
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
            var link = _htmlContainer.GetLinkBoxAt(loc);
            if (link != null)
            {
                _cursorChanged = true;
                parent.SetCursorHand();
            }
            else if (_htmlContainer.IsSelectionEnabled)
            {
                var (_, at, word) = _htmlContainer.GetTextAt(loc);
                _cursorChanged = word != null && !word.IsImage && !(word.Selected && (word.SelectedStartIndex < 0 || word.SelectedStartOffset <= word.OffsetOf(at)) && (word.SelectedEndOffset < 0 || word.SelectedEndOffset >= word.OffsetOf(at)));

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
    public double GetSelectedStartOffset(CssRect word) => word == (_backwardSelection ? _selectionEnd : _selectionStart) ? (_backwardSelection ? _selectionEndOffset : _selectionStartOffset) : -1;
    public double GetSelectedEndOffset(CssRect word) => word == (_backwardSelection ? _selectionStart : _selectionEnd) ? (_backwardSelection ? _selectionStartOffset : _selectionEndOffset) : -1;

    void Core.ISelectionHandler.ClearSelectionOutside(object parent, PointF location)
    {
        var (_, at, word) = _htmlContainer.GetTextAt(location);
        if (word is { Selected: true }
            && (word.SelectedStartIndex < 0 || word.SelectedStartOffset <= word.OffsetOf(at))
            && (word.SelectedEndOffset < 0 || word.SelectedEndOffset >= word.OffsetOf(at)))
            return;

        ClearSelection();
        ((RControl)parent).Invalidate();
    }

    public void ClearSelection()
    {
        _dragDropData = null;

        ClearSelection(_root);

        _selectionStartOffset = -1;
        _selectionStartIndex = -1;
        _selectionEndOffset = -1;
        _selectionEndIndex = -1;

        _selectionStartPoint = PointF.Empty;
        _selectionStart = null;
        _selectionEnd = null;
        _htmlContainer.InvalidateSelectionPaint();
    }

    public void Dispose() => _contextMenuHandler.Dispose();

    private static bool IsWithinClickDistance(PointF first, PointF second) =>
        Math.Abs(first.X - second.X) <= ClickDistance && Math.Abs(first.Y - second.Y) <= ClickDistance;

    private static CssRect? GetSelectionWord((CssBox? Within, PointF At, CssRect? Word) place)
    {
        // Nested inline blocks can have their own lines at the same height as the outer line.
        // Prefer the word under the pointer before falling back to line-edge selection.
        var (root, loc, hit) = place;
        if (hit is not null || root is null)
            return hit;

        if (DomUtils.GetNearestVerticalWord(root, loc) is { } nearest)
            return nearest;

        var lineBox = DomUtils.GetCssLineBox(root, loc);
        if (lineBox == null)
            return null;

        var word = DomUtils.GetCssBoxWord(lineBox, loc);

        if (word == null && lineBox.Words.Count > 0)
        {
            if (loc.Y > lineBox.LineBottom)
            {
                word = lineBox.Words[lineBox.Words.Count - 1];
            }
            else if (loc.X < lineBox.Words[0].Left)
            {
                word = lineBox.Words[0];
            }
            else if (loc.X >= lineBox.Words[lineBox.Words.Count - 1].Right)
            {
                word = lineBox.Words[lineBox.Words.Count - 1];
            }
        }

        return word;
    }

    private void HandleSelection(RControl control, PointF loc, bool allowPartialSelect)
    {
        var place = _htmlContainer.GetTextAt(loc);
        var word = GetSelectionWord(place);
        if (word == null)
            return;

        if (_selectionStart == null)
        {
            _selectionStartPoint = _mouseDown.At;
            _selectionStart = GetSelectionWord(_mouseDown);
            if (_selectionStart == null)
                return;

            if (allowPartialSelect)
                CalculateWordCharIndexAndOffset(control, _selectionStart, _selectionStartPoint, true);
        }

        _selectionEnd = word;

        if (allowPartialSelect)
            CalculateWordCharIndexAndOffset(control, word, place.At, false);

        ClearSelection(_root);
        
        if (CheckNonEmptySelection(place.At, allowPartialSelect))
        {
            bool inSelection = false;
            SelectWordsInRange(_root, _selectionStart, _selectionEnd, ref inSelection);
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

        foreach (var word in box.Words)
            word.Selection = this;

        foreach (var childBox in box.Boxes)
            SelectAllWords(childBox);
    }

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

    private bool SelectWordsInRange(CssBox box, CssRect selectionStart, CssRect selectionEnd, ref bool inSelection)
    {
        if (box is PlaceholderBox)
            return false;

        foreach (var boxWord in box.Words)
        {
            if (!inSelection)
            {
                if (boxWord != selectionStart && boxWord != selectionEnd)
                    continue;

                // Determine direction in the same order used to mark and copy the words.
                _backwardSelection = selectionStart == selectionEnd
                    ? _selectionStartIndex > _selectionEndIndex
                    : boxWord == selectionEnd;
                inSelection = true;
            }

            boxWord.Selection = this;

            if (boxWord == (_backwardSelection ? selectionStart : selectionEnd))
                return true;
        }

        foreach (var childBox in box.Boxes)
        {
            if (SelectWordsInRange(childBox, selectionStart, selectionEnd, ref inSelection))
                return true;
        }

        return false;
    }

    private void CalculateWordCharIndexAndOffset(RControl control, CssRect word, PointF loc, bool selectionStart)
    {
        CalculateWordCharIndexAndOffset(control, word, loc, out int selectionIndex, out double selectionOffset);

        if (selectionStart)
        {
            _selectionStartIndex = selectionIndex;
            _selectionStartOffset = selectionOffset;
        }
        else
        {
            _selectionEndIndex = selectionIndex;
            _selectionEndOffset = selectionOffset;
        }
    }

    /// <summary>
    /// The edge of a character in <paramref name="word"/> that is closest to <paramref name="loc"/>. Both ends of a selection
    /// are at such an edge, as in browsers.
    /// </summary>
    private static void CalculateWordCharIndexAndOffset(RControl control, CssRect word, PointF loc, out int selectionIndex, out double selectionOffset)
    {
        selectionIndex = 0;
        selectionOffset = 0f;

        var offset = word.OffsetOf(loc);
        if (word.Text == null)
        {
            selectionIndex = -1;
            selectionOffset = -1;
        }
        else if (offset >= word.Extent || (word.Vertical is null && loc.Y >= word.Bottom))
        {
            selectionIndex = word.Text.Length;
            selectionOffset = word.Extent;
        }
        else if (offset > 0)
        {
            var font = (BFont)word.OwnerBox.ActualFont;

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