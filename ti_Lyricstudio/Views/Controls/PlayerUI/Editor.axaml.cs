using Avalonia.Controls;
using System;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ti_Lyricstudio.ViewModels;

namespace ti_Lyricstudio.Views.Controls;

public partial class Editor : UserControl
{
    // view model of the editor
    private EditorViewModel? _viewModel;

    // inner ScrollViewer from ListBox template
    private ScrollViewer? _scrollViewer;

    // whether auto-scroll is blocked or not
    private bool _scrollBlocked;

    // typeface to measure text width
    private Typeface? _typeface;

    //
    private double[] _linePos = [];

    public Editor()
    {
        InitializeComponent();
        EditorView.TemplateApplied += (_, e) =>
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
        // ignore when viewmodel is not initialized or scroll is blocked
        if (_viewModel?.Lines == null || _scrollBlocked) return;

        int idx = Math.Max(0, _viewModel.ActiveLineIndex);
        var activeLine = _viewModel.Lines[idx];

        if (_scrollViewer == null) return;

        // check if active line is already in view
        double top = idx > 0 ? _linePos[idx - 1] : 0;
        double bottom = _linePos[idx];

        Console.Write($"{idx}, Top: {top}, Bottom: {bottom}, EditorTop: {_scrollViewer.Offset.Y}, EditorBottom: {_scrollViewer.Offset.Y + _scrollViewer.Bounds.Height}");
        if (top >= _scrollViewer.Offset.Y && bottom <= _scrollViewer.Offset.Y + _scrollViewer.Bounds.Height)
        {
            Console.WriteLine(string.Empty);
            return;
        }

        // scroll into active line
        EditorView.ScrollIntoView(activeLine);

        // anchor active line to 1/4 from top
            var element = EditorView.GetVisualDescendants()
                .OfType<Border>()
                .FirstOrDefault(b => b.DataContext == activeLine);

            var pos = element?.TransformToVisual(_scrollViewer)?.Transform(new Point(0, 0));
            if (pos.HasValue)
                _scrollViewer.Offset = new Vector(0, Math.Max(0, _scrollViewer.Offset.Y + pos.Value.Y - _scrollViewer.Bounds.Height / 4));
            
            
            Console.WriteLine($", Scrolling: {_scrollViewer.Offset.Y}, pos: {pos.Value.Y}, 1/4: {_scrollViewer.Bounds.Height / 4}");
    }

    private void Editor_PointerEntered(object? sender, PointerEventArgs e)
    {
        _scrollBlocked = true;
    }

    private void Editor_PointerExited(object? sender, PointerEventArgs e)
    {
        _scrollBlocked = false;
    }

    private void InitializeTypeface()
    {
        try
        {
            // get TextBox to get font properties
            TextBlock textBlock = EditorView.GetVisualDescendants()
                .OfType<TextBlock>()
                .First(t => t.Name == "Text");
            
            // create TypeFace object from line font properties
            _typeface = new(textBlock.FontFamily, textBlock.FontStyle, textBlock.FontWeight, textBlock.FontStretch);
        }
        catch (Exception ex) when (ex is ArgumentNullException or InvalidOperationException)
        {
            // failed to find TextBox to get properties
            // retrieve line font properties manually
            _typeface = new(FontFamily.Default, FontStyle.Normal, FontWeight.Medium);
        }
    }

    private void Editor_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // ignore if viewModel is not initialized
        if (_viewModel?.Lines == null) return;

        // update width of every line when width changed
        if (e.WidthChanged)
        {
            // define and initialize variables (calculated text line width, total lines height)
            if (_linePos.Length != _viewModel.Lines.Count) _linePos = new double[_viewModel.Lines.Count];
            double textLineWidth = EditorView.Bounds.Width - 125d;
            double totalHeight = 0d;
            int i = 0;

            foreach (var line in _viewModel.Lines)
            {
                // get text width from current content
                if (_typeface == null) InitializeTypeface();

                // create FormattedText to measure text width
                FormattedText formattedText = new(
                    line.FlattenedLyrics.Text,
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    _typeface ?? new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Medium),
                    EditorLineViewModel.TextHeight,
                    Brushes.Black
                );

                // measure height of current line from text width
                line.CurrentHeight = EditorLineViewModel.LineHeight + EditorLineViewModel.InnerLineHeight * (Math.Ceiling(formattedText.Width / textLineWidth) - 1);
                totalHeight += line.CurrentHeight;
                _linePos[i] = totalHeight;
                i++;
            }
        }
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