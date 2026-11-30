using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using VoiceAssistant.Board;

namespace VoiceAssistant.App.UI;

/// <summary>
/// Dragging notes: a click without a drag opens a note; a drag reorders it or moves it to another list. A line shows
/// where it will land, the list scrolls near its edges and the board near its sides, and a see-through copy of the note
/// follows the pointer.
/// </summary>
internal sealed partial class IdeasPage
{
    private const string DragFormat = "VoiceAssistant.BoardItem";
    private readonly Border _dropLine = new() { Height = 3, CornerRadius = new CornerRadius(2), Background = Theme.Accent, Margin = new Thickness(2, 0, 2, Ramp.S8), IsHitTestVisible = false };
    private System.Windows.Point? _pressAt;
    private NoteCard? _pressedCard;
    private DragGhost? _ghost;
    private BoardList? _dropList;
    private bool _dragging;
    private bool _refreshPending;

    private void WirePointer(NoteCard card)
    {
        card.PreviewMouseLeftButtonDown += (_, e) =>
        {
            // Not from the tick box or a button on the note: those keep their own clicks.
            if (e.ClickCount == 1 && !IsInside<ButtonBase>(e.OriginalSource))
            {
                _pressAt = e.GetPosition(this);
                _pressedCard = card;
                card.PressLayer!.Visibility = Visibility.Visible;
                card.Focus();
            }
        };
        card.PreviewMouseLeftButtonUp += (_, _) =>
        {
            // A click that didn't become a drag opens the note.
            var click = _pressAt is not null && _pressedCard == card;
            EndPress();
            if (click)
            {
                OpenNote(card.Item.Id, focusEditor: false);
            }
        };
        card.PreviewMouseMove += (_, e) =>
        {
            if (_pressAt is not { } start || _pressedCard != card)
            {
                return;
            }

            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndPress();
                return;
            }

            var moved = e.GetPosition(this) - start;
            if (Math.Abs(moved.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(moved.Y) >= SystemParameters.MinimumVerticalDragDistance)
            {
                StartDrag(card, e.GetPosition(card));
            }
        };
        card.MouseLeave += (_, e) =>
        {
            if (_pressedCard != card)
            {
                return;
            }

            // Pulled off the note with the button down: that's a drag.
            if (e.LeftButton == MouseButtonState.Pressed && _pressAt is not null)
            {
                StartDrag(card, e.GetPosition(card));
            }
            else
            {
                EndPress();
            }
        };
    }

    private void EndPress()
    {
        _pressAt = null;
        if (_pressedCard?.PressLayer is { } layer)
        {
            layer.Visibility = Visibility.Collapsed;
        }

        _pressedCard = null;
        if (_refreshPending && !_dragging)
        {
            _refreshPending = false;
            Dispatcher.BeginInvoke(Refresh);
        }
    }

    private void StartDrag(NoteCard card, System.Windows.Point grab)
    {
        _dragging = true;
        EndPress();
        Hover(card, false);
        var layer = AdornerLayer.GetAdornerLayer(this);
        _ghost = layer is null ? null : new DragGhost(this, card, grab);
        if (_ghost is not null)
        {
            layer!.Add(_ghost);
        }

        card.BeginAnimation(OpacityProperty, null); // a held fade-in would override the dimming
        card.Opacity = 0.35;
        try
        {
            DragDrop.DoDragDrop(card, new System.Windows.DataObject(DragFormat, card.Item.Id), System.Windows.DragDropEffects.Move);
        }
        finally
        {
            card.Opacity = 1;
            if (_ghost is not null)
            {
                layer?.Remove(_ghost);
                _ghost = null;
            }

            HideDropTarget();
            _dragging = false;
            if (_refreshPending)
            {
                _refreshPending = false;
                Refresh();
            }
        }
    }

    private void OnDragOver(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DragFormat))
        {
            // Text from another app can still be dropped into a text box; anywhere else it can't land.
            if (!IsInside<System.Windows.Controls.TextBox>(e.OriginalSource))
            {
                e.Effects = System.Windows.DragDropEffects.None;
                e.Handled = true;
            }

            return;
        }

        e.Handled = true;
        _ghost?.MoveTo(e.GetPosition(this));

        // Near the board's sides, scroll it sideways (when the lists don't all fit).
        var x = e.GetPosition(_boardScroll).X;
        if (x >= 0 && x < 40 && _boardScroll.HorizontalOffset > 0)
        {
            _boardScroll.ScrollToHorizontalOffset(_boardScroll.HorizontalOffset - 16);
        }
        else if (x > _boardScroll.ViewportWidth - 40 && x <= _boardScroll.ViewportWidth)
        {
            _boardScroll.ScrollToHorizontalOffset(_boardScroll.HorizontalOffset + 16);
        }

        if (DropTarget(e) is not { } target)
        {
            e.Effects = System.Windows.DragDropEffects.None;
            HideDropTarget();
            return;
        }

        e.Effects = System.Windows.DragDropEffects.Move;
        ShowDropTarget(target.List, target.Child);
    }

    private void OnDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DragFormat))
        {
            return;
        }

        e.Handled = true;
        var target = DropTarget(e);
        HideDropTarget();
        if (target is { } t && e.Data.GetData(DragFormat) is string id)
        {
            _board.Place(id, t.List, t.Index);
        }
    }

    /// <summary>
    /// Which list the pointer is over, the position among all its open notes (0 = top), and where the drop line goes
    /// among the column's children. Reminders are kept in time order, so only the list matters there.
    /// </summary>
    private (BoardList List, int Index, int Child)? DropTarget(System.Windows.DragEventArgs e)
    {
        // Only where the board shows: columns scrolled out of its view (under the note panel) can't take a drop.
        var inBoard = e.GetPosition(_boardScroll);
        if (!_boardScroll.IsVisible || inBoard.X < 0 || inBoard.Y < 0 || inBoard.X > _boardScroll.ViewportWidth || inBoard.Y > _boardScroll.ViewportHeight)
        {
            return null;
        }

        var dragged = e.Data.GetData(DragFormat) as string;
        foreach (var (list, column) in _columns)
        {
            var root = column.Root;
            var p = e.GetPosition(root);
            if (!root.IsVisible || p.X < 0 || p.Y < 0 || p.X > root.ActualWidth || p.Y > root.ActualHeight)
            {
                continue;
            }

            var notes = column.Notes;
            var scroll = column.Scroll;
            var y = e.GetPosition(notes).Y;

            // Measured against what's visible: over the title or the add box means the top of the list (scrolled to),
            // below the visible notes means after the last one you can see.
            var inView = e.GetPosition(scroll).Y;
            if (inView < 24 && scroll.VerticalOffset > 0)
            {
                scroll.ScrollToVerticalOffset(Math.Max(0, scroll.VerticalOffset - 16));
            }
            else if (inView > scroll.ViewportHeight - 24 && inView <= scroll.ViewportHeight)
            {
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset + 16);
            }

            if (inView < 0)
            {
                y = double.NegativeInfinity;
            }
            else if (inView > scroll.ViewportHeight)
            {
                y = Math.Min(y, scroll.VerticalOffset + scroll.ViewportHeight);
            }

            // The note it lands before (or after), so the position is right even while a search hides some notes.
            string? before = null;
            string? after = null;
            var child = 0;
            // The drop line pushes the notes below it down. Measure against where they'd be without it, or the target
            // would move as soon as the line is drawn (a note dragged below the last one landed one place too high).
            var shift = 0.0;
            for (var c = 0; c < notes.Children.Count; c++)
            {
                if (notes.Children[c] == _dropLine)
                {
                    shift = _dropLine.ActualHeight + _dropLine.Margin.Top + _dropLine.Margin.Bottom;
                    continue;
                }

                if (notes.Children[c] is not NoteCard card || card.Visibility != Visibility.Visible)
                {
                    continue; // a heading, or a note the search hides
                }

                if (card.Item.Done)
                {
                    break; // done notes sit below the open ones
                }

                if (card.Item.Id == dragged)
                {
                    child = c + 1;
                    continue;
                }

                var mid = card.TranslatePoint(new System.Windows.Point(0, card.ActualHeight / 2), notes).Y - shift;
                if (y < mid)
                {
                    before = card.Item.Id;
                    child = c;
                    break;
                }

                after = card.Item.Id;
                child = c + 1;
            }

            if (list == BoardList.Reminders)
            {
                return (list, 0, child);
            }

            var order = BoardStore.Arrange(_board.Items.Where(i => i.List == list && !i.Done && i.Id != dragged), list).Select(i => i.Id).ToList();
            var index = before is not null ? order.IndexOf(before) : after is not null ? order.IndexOf(after) + 1 : 0;
            return (list, Math.Max(0, index), child);
        }

        return null;
    }

    /// <summary>Outlines the list a note will land in and, except in Reminders (kept in time order), draws the line.</summary>
    internal void ShowDropTarget(BoardList list, int child)
    {
        if (_dropList != list)
        {
            HideDropTarget();
            _dropList = list;
            _columns[list].Root.BorderBrush = Theme.Accent;
        }

        if (list == BoardList.Reminders)
        {
            return;
        }

        var notes = _columns[list].Notes;
        var current = notes.Children.IndexOf(_dropLine);
        if (current >= 0 && current < child)
        {
            child--; // the line itself is above the target
        }

        if (current != child)
        {
            if (current >= 0)
            {
                notes.Children.RemoveAt(current);
            }

            notes.Children.Insert(Math.Min(child, notes.Children.Count), _dropLine);
        }
    }

    private void HideDropTarget()
    {
        if (_dropList is { } list)
        {
            _columns[list].Root.BorderBrush = System.Windows.Media.Brushes.Transparent;
        }

        _dropList = null;
        (_dropLine.Parent as System.Windows.Controls.Panel)?.Children.Remove(_dropLine);
    }

    /// <summary>A see-through copy of the note that follows the pointer while it is dragged.</summary>
    private sealed class DragGhost : Adorner
    {
        private readonly VisualBrush _look;
        private readonly System.Windows.Size _size;
        private readonly System.Windows.Point _grab;
        private System.Windows.Point _at;

        public DragGhost(UIElement page, Border card, System.Windows.Point grab)
            : base(page)
        {
            _look = new VisualBrush(card) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
            _size = new System.Windows.Size(card.ActualWidth, card.ActualHeight);
            _grab = grab;
            _at = card.TranslatePoint(grab, page);
            IsHitTestVisible = false;
            Opacity = 0.9;
        }

        public void MoveTo(System.Windows.Point at)
        {
            _at = at;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            var box = new Rect(new System.Windows.Point(_at.X - _grab.X, _at.Y - _grab.Y), _size);
            dc.PushTransform(new RotateTransform(-1.5, box.X + _grab.X, box.Y + _grab.Y));
            dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 0, 0, 0)), null, new Rect(box.X + 2, box.Y + 4, box.Width, box.Height), 8, 8);
            dc.DrawRectangle(_look, null, box);
            dc.Pop();
        }
    }
}
