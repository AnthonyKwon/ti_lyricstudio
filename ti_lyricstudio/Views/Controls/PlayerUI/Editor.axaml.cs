using Avalonia.Controls;
using System;
using System.Linq;
using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ti_lyricstudio.ViewModels;

namespace ti_lyricstudio.Views.Controls;

public partial class Editor : UserControl
{
    // view model of the editor
    private EditorViewModel? _viewModel;

    // inner ScrollViewer from ListBox template
    private ScrollViewer? _scrollViewer;

    public Editor()
    {
        InitializeComponent();
        EditorView.TemplateApplied += (_, e) =>
        {
            _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
            // workaround: move scroll to 1 on startup
            // ScrollViewer does not respond to updates until it scrolls once to valid value
            if (_scrollViewer != null) _scrollViewer.Offset = new Vector(0, 1);
        };
    }

    private void Editor_AttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        PlayerUIWindow? root = e.Root as PlayerUIWindow;
        root?.AddHandler(PointerPressedEvent, Editor_BackgroundPressed, RoutingStrategies.Bubble);
    }

    private void Editor_DetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        PlayerUIWindow? root = e.Root as PlayerUIWindow;
        root?.RemoveHandler(PointerPressedEvent, Editor_BackgroundPressed);
    }

    private void Editor_BackgroundPressed(object? sender, PointerPressedEventArgs e)
    {
        // ignore if viewModel or lyrics are not initialized
        if (_viewModel?.Lines == null) return;

        //
        if (e.Handled || this.IsVisualAncestorOf(e.Source as Visual)) return;

        // commit any in-progress edit before clearing selection
        if (_viewModel.IsEditing)
            _viewModel.ExitEditMode(true);

        _viewModel.SelectedLines.Clear();
        EditorView.UnselectAll();
    }

    private void Editor_DataContextChanged(object? sender, EventArgs e)
    {
        // unsubscribe from old view model
        if (_viewModel != null)
            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;

        // get view model of current editor
        _viewModel = DataContext as EditorViewModel ?? throw new MemberAccessException("Failed to load view model.");
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // changed property is ActiveLineIndex
        if (e.PropertyName == nameof(EditorViewModel.ActiveLineIndex))
        {
            if (Dispatcher.UIThread.CheckAccess())
                UpdateScrollPosition();
            else
                Dispatcher.UIThread.Invoke(UpdateScrollPosition);
        }
    }

    private void UpdateScrollPosition()
    {
        /*
        // ignore when viewmodel is not initialized or scroll is blocked
        if (_viewModel?.Lines == null || _viewModel.ScrollBlocked) return;

        int index = Math.Max(0, _viewModel.ActiveLineIndex);
        if (index <= _viewModel.OldIndex)
        {
            // backward direction
            // check if current line is visible
            var element = EditorView.GetVisualDescendants()
                .OfType<ListBoxItem>()
                .FirstOrDefault(b => b.DataContext == _viewModel.Lines[index > 0 ? index - 1 : 0]);
            if (element != null) return;
            
            // get index from height calculation
            for (double height = 0; index > 0 && height < EditorView.Bounds.Height * 0.25; index--)
                height += _linesHeight[index];
        }
        else
        {
            // forward direction
            // check if current line is visible
            var element = EditorView.GetVisualDescendants()
                .OfType<ListBoxItem>()
                .FirstOrDefault(b => b.DataContext == _viewModel.Lines[index + 1 < _linesHeight.Length ? index + 1 : _linesHeight.Length - 1]);
            if (element != null) return;
            
            // get index from height calculation
            if (index > 0) index -= 1;
            for (double height = 0; index < _linesHeight.Length && height < EditorView.Bounds.Height * 0.75; index++)
                height += _linesHeight[index];
            index--;
        }
        
        // scroll into active line
        // workaround: ScrollIntoView does not support transition, so it needs some workaround. Full flow:
        //   call `ScrollIntoView` first, store offset, disable transition,
        //   restore previous position, re-enable transition, and set offset
        if (_scrollViewer == null) return;
        
        // set scroll position into current index
        Vector oldScrollOffset = _scrollViewer.Offset;
        EditorView.ScrollIntoView(index);
        
        // store new position and current transition
        Vector scrollOffset = _scrollViewer.Offset;
        var transition = _scrollViewer.Transitions;
    
        // disable animation temporarily and reset scroll Offset
        _scrollViewer.Transitions = null;
        _scrollViewer.Offset = oldScrollOffset;
        _scrollViewer.Transitions = transition;
    
        // set new scroll position
        _scrollViewer.Offset = scrollOffset;
        */
    }
}