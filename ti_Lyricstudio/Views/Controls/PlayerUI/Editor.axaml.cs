using Avalonia.Controls;
using System;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ti_Lyricstudio.ViewModels;

namespace ti_Lyricstudio.Views.Controls;

public partial class Editor : UserControl
{
    // view model of the editor
    private EditorViewModel? _viewModel;

    // width and height of the current view
    private double _actualViewHeight;
    
    // whether auto-scroll is blocked or not
    private bool _scrollBlocked;

    public Editor()
    {
        InitializeComponent();
        //KeyboardNavigation.SetTabNavigation(EditorView, KeyboardNavigationMode.Continue);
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
        // ignore when viewmodel is not initialized or scroll is blocked
        if (_viewModel == null || _scrollBlocked) return;
        
        int idx = _viewModel.ActiveLineIndex;
        double height = EditorLineViewModel.LineHeight;
        double oldPos = height * idx;

        // check if active line is out of view
        if (oldPos >= EditorScroll.Offset.Y && oldPos + (height * 2) <= EditorScroll.Offset.Y + _actualViewHeight) return;
        
        // move scroll to new position
        double newPos = idx < 0 ? 0 : (idx * height) - (_actualViewHeight / 4);
        EditorScroll.Offset = new Vector(0, newPos);
    }

    private void Editor_PointerEntered(object? sender, PointerEventArgs e)
    {
        _scrollBlocked = true;
    }

    private void Editor_PointerExited(object? sender, PointerEventArgs e)
    {
        _scrollBlocked = false;
    }

    private void Editor_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // ignore if viewModel is not initialized
        if (_viewModel == null) return;

        // save current size to variable
        _actualViewHeight = EditorScroll.Bounds.Height;
    }

    // switch to Select mode when user tapped the line (in View/Play mode)
    private void EditorLine_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // ignore when workspace are not initialized
        if (_viewModel?.Lines == null) return;

        // ignore when event sent from invalid object
        if (sender is not Border control) return;
        
        // find current line and corresponding FlattenedLyricData
        var line = (EditorLineViewModel?)control.DataContext;
        
        // ignore when line is not valid
        if (line == null) return;

        // set selected lines index to current line
        _viewModel.SelectLine(line);
    }

    // switch to Edit mode when user double-tapped the line (in Select mode)
    private void LineText_DoubleTapped(object? sender, TappedEventArgs e)
    {
        // ignore when workspace is not initialized
        if (_viewModel?.Lines == null) return;

        // ignore when event sent from invalid object
        if (sender is not (Panel or AutoScrollTextBlock)) return;

        // find current line and corresponding FlattenedLyricData
        var control = (Control)sender;
        var line = (EditorLineViewModel?)control.DataContext;
        
        // ignore when line is not valid
        if (line == null) return;

        // determine edit target by double-tapped control
        EditorEditTarget target = EditorEditTarget.Text;
        if (control is Panel && control.Name == "TimestampWrapper")
            target = EditorEditTarget.Time;

        // enter edit mode (pauses playback if playing)
        _viewModel.EnterEditMode(line, target);
    }

    // handle Enter/ESC key in edit mode TextBoxes
    private void EditTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel == null || !_viewModel.IsEditing) return;

        if (e.Key == Key.Enter)
        {
            _viewModel.ExitEditMode(true);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _viewModel.ExitEditMode(false);
            e.Handled = true;
        }
    }

    private async void EditorButton_Click(object sender, RoutedEventArgs e)
    {
        // ignore when workspace are not initialized
        if (_viewModel?.Lines == null) return;

        // ignore when event sent from invalid object
        if (sender is not EditorButton control) return;
        
        // find current line from ItemsControl
        var line = (EditorLineViewModel?)control.DataContext;
        
        // ignore when line is not valid
        if (line == null) return;

        switch (control.Name)
        {
            case "SetTimeBtn":
                _viewModel.SetTime(line);
                break;
            case "AddRowBtn":
                _viewModel.AddRow(line);
                break;
            case "AppendClipboardRowBtn":
                var topLevel = TopLevel.GetTopLevel(control);
                var clipboard = topLevel?.Clipboard;
                
                // ignore when toplevel is not available
                if (clipboard == null) return;
                string? rawData = await clipboard.TryGetTextAsync();

                // ignore when clipboard does not have any data
                if (rawData == null || rawData.Trim() == "") return;
                _viewModel.AppendRowFromClipboard(line, rawData);
                break;
            case "DeleteRowBtn":
                _viewModel.DeleteRow(line);
                break;
            case "MoveRowUpBtn":
                _viewModel.MoveRowUp(line);
                break;
            case "MoveRowDownBtn":
                _viewModel.MoveRowDown(line);
                break;
        }
    }
}