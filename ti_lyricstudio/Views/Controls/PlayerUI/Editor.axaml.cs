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
    private Typeface _timeFontDef = new(FindFontFamily("BarlowCondensed"));
    private Typeface _textFontDef = new(FindFontFamily("Pretendard"));

    // resolve a FontFamily from the application resources to measure with the rendered font
    private static FontFamily FindFontFamily(string key) =>
        Application.Current?.TryFindResource(key, out object? font) == true && font is FontFamily family
            ? family
            : FontFamily.Default;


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

    private double GetLineVisualPos(int index)
    {
        // ignore when viewmodel is not initialized
        if (_viewModel?.Lines == null) return 0;
        
        // calculate line position by iterating lines until index
        double pos = 0;
        for (int i = 0; i < index && i < _viewModel.Lines.Count; i++)
            pos += _viewModel.Lines[i].Attached 
                ? _viewModel.Lines[i].CalculatedHeight
                : EditorLineViewModel.LineHeight;
        return pos;
    }

    //TODO: fix misalignment when used with virtualization
    private int GetLineIndexByVisualPos(double pos)
    {
        // ignore when viewmodel is not initialized
        if (_viewModel?.Lines == null) return 0;

        // calculate index back by iterating lines until position
        double a = 0;
        for (int i = 0; i < _viewModel.Lines.Count; i++)
        {
            if (a >= pos) return i;
            a += _viewModel.Lines[i].Attached 
                ? _viewModel.Lines[i].CalculatedHeight
                : EditorLineViewModel.LineHeight;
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
        int firstLine = GetLineIndexByVisualPos(_scrollViewer.Offset.Y);
        int lastLine = GetLineIndexByVisualPos(_scrollViewer.Offset.Y + _scrollViewer.Viewport.Height) - 3;
        Console.WriteLine($"firstLine: {_scrollViewer.Offset.Y}({_viewModel.Lines[firstLine].Attached}, {_viewModel.Lines[firstLine].Data})\n" +
                          $"lastLine: {_scrollViewer.Offset.Y + _scrollViewer.Viewport.Height}({_viewModel.Lines[lastLine].Attached}, {_viewModel.Lines[lastLine].Data})");

        // check if active line is visible
        if (_viewModel.ActiveLineIndex >= firstLine && _viewModel.ActiveLineIndex <= lastLine) return;
        
        // get new position to scroll
        double maxPos = _scrollViewer.ScrollBarMaximum.Y;
        double newPos = Math.Min(GetLineVisualPos(Math.Max(0, _viewModel.ActiveLineIndex - 3)), maxPos);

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

        // ignore when the viewport is not measured yet
        if (_scrollViewer.Viewport.Width <= 0) return;

        // pre-calculate the constants used by height calculation
        var h3 = EditorLineViewModel.LineHeight / 3;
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
            
            // calculate width of the timeBar
            // formula: linkIcon(30) + max(minWidth, \lceil measuredWidth \rceil + margin(14 + 10))
            double timeBarWidth = Math.Max(EditorLineViewModel.TimestampMinWidth, Math.Ceiling(timeMeasure.Width) + 24) + 30;
            
            // calculate maximum width left for the text
            // formula: viewport - timeArea - margin(10) - columnSpacing(10) - textMargin(10)
            double maxWidth = _scrollViewer.Viewport.Width - timeBarWidth - 30;

            // create TextLayout to measure height
            TextLayout textMeasure = new(
                line.Data.Text,
                _textFontDef,
                EditorLineViewModel.FontSize,
                Brushes.Black,
                textWrapping: TextWrapping.Wrap,
                maxWidth: maxWidth,
                lineHeight: EditorLineViewModel.InnerLineHeight
            );
            
            /*
             * calculate the line height from measured text line count
             * formula:
             * f(x) = h + \frac{2h}{3}(x - 1)
             *      = h[1 + \frac{2}{3}(x - 1)]
             *      = h[1 + \frac{2x}{3} - \frac{2}{3}] = h(\frac{2x + 3 - 2}{3})
             *      = h(\frac{2x + 1}{3}) = \frac{h}{3}(2x + 1)
             * \therefore f(x) = \frac{h}{3}(2x + 1)
            **/
            var lineHeight = h3 * (textMeasure.TextLines.Count * 2 + 1);
            line.CalculatedHeight = lineHeight;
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