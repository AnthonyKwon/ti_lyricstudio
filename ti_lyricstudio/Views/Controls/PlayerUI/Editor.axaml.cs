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
        if (e.PropertyName == nameof(EditorViewModel.ActiveIndexStart))
        {
            if (Dispatcher.UIThread.CheckAccess())
                UpdateScrollPosition();
            else
                Dispatcher.UIThread.Invoke(UpdateScrollPosition);
        }
        else if (e.PropertyName == nameof(EditorViewModel.Lines))
        {
            // change line subscription to new file
            SubscribeNewLines(_viewModel.Lines);
        
            // scroll viewport to top
            // workaround: re-assign the current value so scrollViewer aware of it
            if (_scrollViewer != null) {
                _scrollViewer.Offset = _scrollViewer.Offset;
                _scrollViewer.Offset = new Vector(0, 0);
            }
        }
    }

    // panel of the EditorView, which knows the exact offset of every line
    private MeasuredVirtualizingPanel? LinePanel => EditorView.ItemsPanelRoot as MeasuredVirtualizingPanel;

    private void UpdateScrollPosition()
    {
        // ignore when viewmodel is not initialized or scroll is blocked
        if (_viewModel?.Lines == null || _viewModel.ScrollBlocked) return;

        // ignore when scrollViewer or panel is not assigned
        if (_scrollViewer == null || LinePanel is not { } panel) return;

        // ignore when no line is active
        if (_viewModel.ActiveIndexStart < 0 || _viewModel.ActiveIndexStart >= _viewModel.Lines.Count) return;

        double viewport = _scrollViewer.Viewport.Height;
        double offset = _scrollViewer.Offset.Y;

        double activeTop = panel.GetItemOffset(_viewModel.ActiveIndexStart);
        double activeBottom = activeTop + panel.GetItemHeight(_viewModel.ActiveIndexEnd);

        // bottom of the 1 lines of headroom kept below the active line
        int headroom = Math.Min(_viewModel.ActiveIndexStart + 1, _viewModel.Lines.Count - 1);
        double headroomBottom = panel.GetItemOffset(headroom) + panel.GetItemHeight(headroom);

        // don't scroll while the active line and its headroom are both inside the viewport
        if (activeTop >= offset && headroomBottom <= offset + viewport) return;

        // pin the line 3 above the active one to the top of the viewport ...
        double newPos = panel.GetItemOffset(Math.Max(0, _viewModel.ActiveIndexStart - 3));

        // ... but never far enough to push the active line out of sight,
        // which 3 tall lines above it would otherwise do
        newPos = Math.Min(Math.Max(newPos, activeBottom - viewport), activeTop);
        newPos = Math.Clamp(newPos, 0, _scrollViewer.ScrollBarMaximum.Y);

        // don't scroll if current position is same as new position
        if (Math.Abs(offset - newPos) < 0.5) return;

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

        // lines that are not realized have no container to report their new height,
        // so tell the panel to rebuild its positions from the values just calculated
        LinePanel?.InvalidateMeasure();
    }

    private void Editor_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // ignore if viewModel is not initialized
        if (_viewModel?.Lines == null) return;

        // update line size
        if (e.WidthChanged) ResizeLine();
    }
}