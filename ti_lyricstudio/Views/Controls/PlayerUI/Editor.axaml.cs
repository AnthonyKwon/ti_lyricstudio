using Avalonia.Controls;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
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
    
    // typeface to measure text width
    private Typeface _timeFontDef = new("Barlow Condensed");
    private Typeface _textFontDef = new(FontFamily.Default, FontStyle.Normal, FontWeight.Medium);


    public Editor()
    {
        InitializeComponent();
        EditorView.TemplateApplied += EditorView_TemplateApplied;
    }

    private void EditorView_TemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        // find ScrollViewer of EditorView by style
        _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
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
            _viewModel.OnEditDone(true);

        _viewModel.SelectedLines.Clear();
        EditorView.UnselectAll();
    }

    private void Editor_DataContextChanged(object? sender, EventArgs e)
    {
        // unsubscribe from old view model
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        }

        // get view model of current editor
        _viewModel = DataContext as EditorViewModel ?? throw new MemberAccessException("Failed to load view model.");
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private ObservableCollection<EditorLineViewModel>? _subscribedLines;
    private void SubscribeNewLines(ObservableCollection<EditorLineViewModel> newLines)
    {
        // unregister event from previous line
        if (_subscribedLines != null) _subscribedLines.CollectionChanged -= Lines_CollectionChanged;
        
        // subscribe to new line
        _subscribedLines = newLines;
        
        // register event to new line
        _subscribedLines.CollectionChanged += Lines_CollectionChanged;
        
        // fire event once for new line
        ResizeLine();
    }

    private void Lines_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => ResizeLine();
    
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
        else if (e.PropertyName == nameof(EditorViewModel.Lines))
            SubscribeNewLines(_viewModel.Lines);
    }

    private double GetLinePos(int index)
    {
        // ignore when viewmodel is not initialized
        if (_viewModel?.Lines == null) return 0;
        
        // calculate line position by iterating lines until index
        double pos = 0;
        for (int i = 0; i < index && i < _viewModel.Lines.Count; i++)
            pos += _viewModel.Lines[i].CalculatedHeight;
        return pos;
    }

    private int GetLineIndexByPos(double pos)
    {
        // ignore when viewmodel is not initialized
        if (_viewModel?.Lines == null) return 0;

        // calculate index back by iterating lines until position
        double a = 0;
        for (int i = 0; i < _viewModel.Lines.Count; i++)
        {
            if (a >= pos) return i;
            a += _viewModel.Lines[i].CalculatedHeight;
        }
        
        // return maximum index when iteration exited without return
        return _viewModel.Lines.Count - 1;
    }

    private void UpdateScrollPosition()
    {
        // ignore when viewmodel is not initialized or scroll is blocked
        if (_viewModel?.Lines == null || _viewModel.ScrollBlocked) return;
        
        // ignore when scrollViewer is not assigned
        if (_scrollViewer == null) return;

        // define variable for line visibility detection
        int firstLine = GetLineIndexByPos(_scrollViewer.Offset.Y);
        int lastLine = GetLineIndexByPos(_scrollViewer.Offset.Y + _scrollViewer.Viewport.Height) - 3;

        // check if active line is visible
        if (_viewModel.ActiveLineIndex >= firstLine && _viewModel.ActiveLineIndex <= lastLine) return;
        
        // get new position to scroll
        double maxPos = _scrollViewer.ScrollBarMaximum.Y;
        double newPos = Math.Min(GetLinePos(Math.Max(0, _viewModel.ActiveLineIndex - 3)), maxPos);

        // don't scroll if current position is same as new position
        if (_scrollViewer.Offset.Y - newPos == 0) return;
        
        // scroll to new position
        // workaround: re-assign the current value so scrollViewer aware of it
        _scrollViewer.Offset = _scrollViewer.Offset;
        _scrollViewer.Offset = new Vector(0, newPos);
    }
    
    private void ResizeLine()
    {
        // ignore when workspace is not ready
        if (_viewModel?.Lines == null || _scrollViewer == null) return;

        foreach (var line in _viewModel.Lines)
        {
            // get text width from current content
            TextLayout timeMeasure = new(
                line.Data.Time.ToString(),
                _timeFontDef,
                [ new FontFeature { Tag = "tnum" } ],
                EditorLineViewModel.FontSize,
                Brushes.Black
            );
            
            // calculate maximum width
            double maxWidth = _scrollViewer.Viewport.Width
                              - Math.Max(EditorLineViewModel.TimestampMinWidth, timeMeasure.Width + 24)
                              - 60;  // 30 (Button) + 10 (ColumnSpacing) + 10 (ListBoxItem margin) + 10 (Text margin)

            // create TextLayout to measure height
            TextLayout textMeasure = new(
                line.Data.Text,
                _textFontDef,
                EditorLineViewModel.FontSize,
                Brushes.Black,
                textWrapping: TextWrapping.Wrap,
                maxWidth: maxWidth
            );
                
            line.CalculatedHeight = EditorLineViewModel.CalculateLineHeight(textMeasure.Height);
        }
    }

    private void Editor_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // ignore if viewModel is not initialized
        if (_viewModel?.Lines == null) return;

        // update line size
        if (e.WidthChanged) ResizeLine();
    }
}