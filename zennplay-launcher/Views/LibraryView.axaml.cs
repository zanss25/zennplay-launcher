using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using System;
using zennplay_launcher.ViewModels;

namespace zennplay_launcher.Views
{
    public partial class LibraryView : UserControl
    {
        private LibraryAppRow? _draggingRow;
        private Point? _dragStartPoint;
        private PointerPressedEventArgs? _dragStartEvent;
        private bool _isDragging;

        public LibraryView()
        {
            InitializeComponent();
        }

        private void TableView_DoubleTapped(object? sender, TappedEventArgs e)
        {
            if (e.Source is Visual visual)
            {
                var tvRow = visual as TableViewRow ?? visual.FindAncestorOfType<TableViewRow>();
                if (tvRow?.DataContext is LibraryAppRow row && DataContext is LibraryViewModel vm)
                {
                    vm.LaunchRowCommand.Execute(row);
                }
            }
        }

        private void TableView_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (e.Source is not Visual visual)
                return;

            var tvRow = visual as TableViewRow ?? visual.FindAncestorOfType<TableViewRow>();
            if (tvRow?.DataContext is not LibraryAppRow row)
                return;

            if (DataContext is LibraryViewModel vm)
            {
                vm.SelectedRow = row;
            }

            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;

            _draggingRow = row;
            _dragStartPoint = e.GetPosition(this);
            _dragStartEvent = e;
            _isDragging = false;
        }

        private async void TableView_PointerMoved(object? sender, PointerEventArgs e)
        {
            if (_draggingRow == null || _dragStartPoint == null || _dragStartEvent == null || _isDragging)
                return;

            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                ResetDragState();
                return;
            }

            Point current = e.GetPosition(this);
            double deltaX = Math.Abs(current.X - _dragStartPoint.Value.X);
            double deltaY = Math.Abs(current.Y - _dragStartPoint.Value.Y);

            if (deltaX < 6 && deltaY < 6)
                return;

            _isDragging = true;

            try
            {
                var data = new DataTransfer();
                data.Add(DataTransferItem.CreateText(_draggingRow.Title));
                await DragDrop.DoDragDropAsync(_dragStartEvent, data, DragDropEffects.Move);
            }
            catch
            {
                // Ignore cancelled drag
            }
            finally
            {
                ResetDragState();
            }
        }

        private void TableView_PointerReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (!_isDragging)
            {
                ResetDragState();
            }
        }

        private void ResetDragState()
        {
            _draggingRow = null;
            _dragStartPoint = null;
            _dragStartEvent = null;
            _isDragging = false;
        }

        private void SectionGroup_DragOver(object? sender, DragEventArgs e)
        {
            if (_draggingRow == null)
            {
                e.DragEffects = DragDropEffects.None;
                return;
            }

            if (sender is Border border && border.DataContext is LibrarySectionGroup targetGroup)
            {
                if (_draggingRow.SectionId == targetGroup.SectionId)
                {
                    e.DragEffects = DragDropEffects.None;
                    return;
                }

                e.DragEffects = DragDropEffects.Move;
                if (!border.Classes.Contains("LibrarySectionDropActive"))
                {
                    border.Classes.Add("LibrarySectionDropActive");
                }
            }
        }

        private void SectionGroup_DragLeave(object? sender, DragEventArgs e)
        {
            if (sender is Border border)
            {
                border.Classes.Remove("LibrarySectionDropActive");
            }
        }

        private async void SectionGroup_Drop(object? sender, DragEventArgs e)
        {
            if (sender is Border border)
            {
                border.Classes.Remove("LibrarySectionDropActive");

                if (_draggingRow != null &&
                    border.DataContext is LibrarySectionGroup targetGroup &&
                    DataContext is LibraryViewModel vm)
                {
                    var rowToMove = _draggingRow;
                    ResetDragState();
                    await vm.MoveRowToSectionAsync(rowToMove, targetGroup.SectionId);
                }
            }
        }
    }
}
