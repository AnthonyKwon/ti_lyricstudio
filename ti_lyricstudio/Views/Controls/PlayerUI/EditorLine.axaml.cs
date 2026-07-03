using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using ti_lyricstudio.ViewModels;

namespace ti_lyricstudio.Views.Controls;

public partial class EditorLine : UserControl
{
    // view model of the editor
    private EditorLineViewModel? _viewModel;
    
    public EditorLine() => InitializeComponent();
    
    private double GetCalculatedLineHeight(double height)
    {
        // return minimum height if it's one-line
        height -= EditorLineViewModel.LineHeight;
        if (height <= 0)
            return EditorLineViewModel.LineHeight;
        
        // calculate the line count by division
        // subtract 0.05 to prevent value go over due to render-level issue
        height = Math.Ceiling((height - 0.05d) / EditorLineViewModel.InnerLineHeight);

        return EditorLineViewModel.LineHeight + (height * EditorLineViewModel.InnerLineHeight);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // measure width of timestamp and text
        TimeBar.Measure(availableSize);
        Text.Measure(new Size(availableSize.Width - 10 - TimeBar.DesiredSize.Width, double.PositiveInfinity));
        
        // calculate height from initial measurement
        double height = GetCalculatedLineHeight(Text.DesiredSize.Height);
        
        // measure height from calculated result
        Text.Measure(new Size(Text.DesiredSize.Width, height));
        
        // return final size of line
        return new Size(availableSize.Width, height);
    }
    
    private void EditorLine_DataContextChanged(object? sender, EventArgs e)
    {
        // ignore when line is not valid
        if (DataContext == null) return;
        
        // get view model of current editor
        _viewModel = DataContext as EditorLineViewModel ?? throw new MemberAccessException("Failed to load view model.");
    }
    
    private void EditorLine_PointerEntered(object? sender, PointerEventArgs e)
    {
        // ignore when line is not valid
        if (_viewModel?.Parent == null) return;
        
        _viewModel.Parent.ScrollBlocked = true;
    }

    private void EditorLine_PointerExited(object? sender, PointerEventArgs e)
    {
        // ignore when line is not valid
         if (_viewModel?.Parent == null) return;

         _viewModel.Parent.ScrollBlocked = false;
    }

    // switch to Select mode when user tapped the line (in View/Play mode)
    private void EditorLine_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // ignore when line is not valid
        if (_viewModel?.Parent == null) return;

        // set selected lines index to current line
        _viewModel.Parent.SelectLine(_viewModel);
    }

    // switch to Edit mode when user double-tapped the line (in Select mode)
    private void LineText_DoubleTapped(object? sender, TappedEventArgs e)
    {
        // ignore when event sent from invalid object
        if (sender is not (Panel or TextBlock)) return;

        // find current line and corresponding FlattenedLyricData
        var control = (Control)sender;
        
        // ignore when line is not valid
        if (_viewModel == null) return;

        // determine edit target by double-tapped control
        EditorEditTarget target = EditorEditTarget.Text;
        if (control is Panel && control.Name == "TimestampWrapper")
            target = EditorEditTarget.Time;

        // enter edit mode (pauses playback if playing)
        _viewModel.Parent.EnterEditMode(_viewModel, target);
    }

    // handle Enter/ESC key in edit mode TextBoxes
    private void EditTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel?.Parent is not { IsEditing: true }) return;

        switch (e.Key)
        {
            case Key.Enter:
                _viewModel.Parent.ExitEditMode(true);
                e.Handled = true;
                break;
            case Key.Escape:
                _viewModel.Parent.ExitEditMode(false);
                e.Handled = true;
                break;
        }
    }

    private async void LineButton_Click(object sender, RoutedEventArgs e)
    {
        // ignore when line is not valid
        if (_viewModel == null) return;

        // ignore when event sent from invalid object
        if (sender is not EditorButton control) return;

        switch (control.Name)
        {
            case "AddLinkedLine":
                break;
            case "AddRowBtn":
                _viewModel.Parent.AddRow(_viewModel);
                break;
            case "AppendClipboardRowBtn":
                var topLevel = TopLevel.GetTopLevel(control);
                var clipboard = topLevel?.Clipboard;
                
                // ignore when toplevel is not available
                if (clipboard == null) return;
                string? rawData = await clipboard.TryGetTextAsync();

                // ignore when clipboard does not have any data
                if (rawData == null || rawData.Trim() == "") return;
                _viewModel.Parent.AppendRowFromClipboard(_viewModel, rawData);
                break;
            case "DeleteRowBtn":
                _viewModel.Parent.DeleteRow(_viewModel);
                break;
            case "MoveRowUpBtn":
                _viewModel.Parent.MoveRowUp(_viewModel);
                break;
            case "MoveRowDownBtn":
                _viewModel.Parent.MoveRowDown(_viewModel);
                break;
        }
    }
}