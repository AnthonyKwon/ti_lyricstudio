using Avalonia.Controls;
using System;
using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ti_Lyricstudio.Models;
using ti_Lyricstudio.ViewModels;

namespace ti_Lyricstudio.Views.Controls;

public partial class Editor : UserControl
{
    // view model of the editor
    private EditorViewModel? viewModel;

    // width and height of the current view
    private double _actualViewHeight;
    private double _viewWidth;

    public Editor()
    {
        InitializeComponent();
        //KeyboardNavigation.SetTabNavigation(EditorView, KeyboardNavigationMode.Continue);
    }
    
    private void Editor_AttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        PlayerUIWindow root = e.Root as PlayerUIWindow;
        root.AddHandler(PointerPressedEvent, Editor_BackgroundPressed, RoutingStrategies.Bubble);
    }

    private void Editor_DetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        PlayerUIWindow root = e.Root as PlayerUIWindow;
        root.RemoveHandler(PointerPressedEvent, Editor_BackgroundPressed);
    }

    private void Editor_BackgroundPressed(object? sender, PointerPressedEventArgs e)
    {
        // ignore if viewModel or lyrics are not initialized
        if (viewModel == null || viewModel.FlattenedLyrics == null || viewModel.SelectedLines == null) return;

        //
        if (e.Handled || this.IsVisualAncestorOf(e.Source as Visual)) return;

        // commit any in-progress edit before clearing selection
        if (viewModel.IsEditing)
            viewModel.ExitEditMode(true);

        viewModel.SelectedLines.Clear();
    }

    private void Editor_DataContextChanged(object? sender, EventArgs e)
    {
        // unsubscribe from old view model
        if (viewModel != null)
            viewModel.PropertyChanged -= ViewModel_PropertyChanged;

        // get view model of current editor
        viewModel = DataContext as EditorViewModel ?? throw new MemberAccessException("Failed to load view model.");
        viewModel.PropertyChanged += ViewModel_PropertyChanged;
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
        int idx = viewModel.ActiveLineIndex;
        double height = viewModel.LineHeight;
        double newPos = idx < 0 ? 0 : (idx * height) + (height / 2) - (_actualViewHeight / 2);
        EditorScroll.Offset = new Avalonia.Vector(0, newPos);
    }

    private void Editor_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // ignore if viewModel is not initialized
        if (viewModel == null) return;

        // save current size to variable
        _actualViewHeight = EditorScroll.Bounds.Height;
        _viewWidth = EditorView.Bounds.Width;

        // update line width to scale with view width
        viewModel.MaxLineWidth = _viewWidth - 100;
    }

    // switch to Select mode when user tapped the line (in View/Play mode)
    private void EditorLine_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // ignore when workspace are not initialized
        if (viewModel?.FlattenedLyrics == null || viewModel?.SelectedLines == null) return;

        // ignore when event sent from invalid object
        if (sender is not Border control) return;
        
        // find current line and corresponding FlattenedLyricData
        var controlData = (FlattenedLyricData)control.DataContext;
        
        // ignore when control is not valid
        if (controlData == null) return;

        // get index of current line
        int index = viewModel.FlattenedLyrics.IndexOf(controlData);

        // ignore when index is not valid
        if (index == -1) return;

        // ignore when index is already selected
        if (viewModel.FlattenedLyrics[index].IsSelected) return;

        // set selected lines index to current line
        viewModel.SelectLine(index);
    }

    // switch to Edit mode when user double-tapped the line (in Select mode)
    private void LineText_DoubleTapped(object? sender, TappedEventArgs e)
    {
        // ignore when workspace is not initialized
        if (viewModel?.FlattenedLyrics == null) return;

        // ignore when event sent from invalid object
        if (sender is not (Panel or AutoScrollTextBlock)) return;

        // find current line and corresponding FlattenedLyricData
        var control = (Control)sender;
        var controlData = (FlattenedLyricData)control.DataContext;
        
        // ignore when control is not valid
        if (controlData == null) return;

        // get index of current line
        int index = viewModel.FlattenedLyrics.IndexOf(controlData);

        // ignore when index is not valid
        if (index == -1) return;

        // determine edit target by double-tapped control
        EditorEditTarget target = EditorEditTarget.Text;
        if (control is Panel && control.Name == "TimestampWrapper")
            target = EditorEditTarget.Time;

        // enter edit mode (pauses playback if playing)
        viewModel.EnterEditMode(index, target);
    }

    // handle Enter/ESC key in edit mode TextBoxes
    private void EditTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (viewModel == null || !viewModel.IsEditing) return;

        if (e.Key == Key.Enter)
        {
            viewModel.ExitEditMode(true);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            viewModel.ExitEditMode(false);
            e.Handled = true;
        }
    }
}