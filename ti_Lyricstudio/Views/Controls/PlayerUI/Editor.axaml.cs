using Avalonia.Controls;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ti_Lyricstudio.ViewModels;

namespace ti_Lyricstudio.Views.Controls;

public partial class Editor : UserControl
{
    private enum TypefaceTarget
    {
        Time,
        Text
    }

    // view model of the editor
    private EditorViewModel? _viewModel;

    // inner ScrollViewer from ListBox template
    private ScrollViewer? _scrollViewer;

    // whether auto-scroll is blocked or not
    private bool _scrollBlocked;

    // typeface to measure text width
    private Typeface? _timeFontDef;
    private Typeface? _textFontDef;

    // cached height of every line
    private double[] _linesHeight = [];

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
        else if (e.PropertyName == nameof(EditorViewModel.Lines))
            GetLineElementWidth();
    }

    private void UpdateScrollPosition()
    {
        // ignore when viewmodel is not initialized or scroll is blocked
        if (_viewModel?.Lines == null || _scrollBlocked) return;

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
    }

    private void Editor_PointerEntered(object? sender, PointerEventArgs e)
    {
        _scrollBlocked = true;
    }

    private void Editor_PointerExited(object? sender, PointerEventArgs e)
    {
        _scrollBlocked = false;
    }
    
    private Typeface GetTypeface(TypefaceTarget target)
    {
        try
        {
            // get TextBox to get font properties
            TextBlock textBlock = EditorView.GetVisualDescendants()
                .OfType<TextBlock>()
                .First(t => t.Name == $"{target.ToString()}Input");
            
            // create TypeFace object from line font properties
            return new(textBlock.FontFamily, textBlock.FontStyle, textBlock.FontWeight, textBlock.FontStretch);
        }
        catch (Exception ex) when (ex is ArgumentNullException or InvalidOperationException)
        {
            // failed to find TextBox to get properties
            // retrieve line font properties manually
            return target switch
            {
                TypefaceTarget.Time => new("Barlow Condensed"),
                TypefaceTarget.Text => new(FontFamily.Default, FontStyle.Normal, FontWeight.Medium),
                _ => new()
            };
        }
    }

    private void GetLineElementWidth()
    {
        // define and initialize variables (calculated text line width, total lines height)
        if (_linesHeight.Length != _viewModel.Lines.Count) _linesHeight = new double[_viewModel.Lines.Count];
            
        Typeface timeFontDef = _timeFontDef ??= GetTypeface(TypefaceTarget.Time);
        Typeface textFontDef = _textFontDef ??= GetTypeface(TypefaceTarget.Text);
        int i = 0;

        foreach (var line in _viewModel.Lines)
        {
            // get text width from current content
            TextLayout timeMeasure = new TextLayout(
                line.FlattenedLyrics.Time.ToString(),
                timeFontDef,
                [ new FontFeature { Tag = "tnum" } ],
                EditorLineViewModel.TextHeight,
                Brushes.Black
            );

            // create TextLayout to measure text width
            TextLayout textMeasure = new(
                line.FlattenedLyrics.Text,
                textFontDef,
                EditorLineViewModel.TextHeight,
                Brushes.Black
            );

            // measure height of current line from text width
            double textLineWidth = EditorView.Bounds.Width
                                   - Math.Max(EditorLineViewModel.TimestampMinWidth, timeMeasure.Width + 20) - 30d;
                
            _linesHeight[i] = line.CurrentHeight = 
                EditorLineViewModel.LineHeight + EditorLineViewModel.InnerLineHeight
                * (Math.Ceiling(textMeasure.Width / textLineWidth) - 1);
            i++;
        }
    }

    private void Editor_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // ignore if viewModel is not initialized
        if (_viewModel?.Lines == null) return;

        // update width of every line when width changed
        if (e.WidthChanged) GetLineElementWidth();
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
        if (sender is not (Panel or TextBlock)) return;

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
            case "AddLinkedLine":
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