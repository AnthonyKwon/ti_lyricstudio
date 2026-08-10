using System;
using System.ComponentModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ti_lyricstudio.Models;
using ti_lyricstudio.States;

namespace ti_lyricstudio.ViewModels;

public partial class EditorLineViewModel: ViewModelBase, IDisposable
{
    // parent editor that created this line
    public readonly EditorViewModel Parent;
    
    // flattened lyrics object to be used in UI
    [ObservableProperty]
    private FlattenedLyricData _data;
    
    // width of the action bar
    public bool ActionBarVisible => Parent.PlayerState != PlayerState.Playing && Selected;
    
    // height of each line and text
    public static double LineHeight = AppConfig.Data.Editor.Height;
    public static double InnerLineHeight = Math.Floor(AppConfig.Data.Editor.Height * 2 / 3);
    public static double FontSize = AppConfig.Data.Editor.FontSize;

    [ObservableProperty]
    private double _calculatedHeight = LineHeight;
    
    public static double CalculateLineHeight(double height)
    {
        // return minimum height if line is not correctly measured yet
        if (double.IsNaN(height) || double.IsInfinity(height)) return LineHeight;
        
        // return minimum height if it's one-line
        height -= LineHeight;
        if (height <= 0)
            return LineHeight;
        
        // calculate the line count by division
        // subtract 0.05 to prevent value go over due to render-level issue
        height = Math.Ceiling((height - 0.05d) / InnerLineHeight);

        return LineHeight + (height * InnerLineHeight);
    }

    // minimum width of the timestamp
    public static double TimestampMinWidth
    {
        get => _timestampMinWidth;
        set
        {
            _timestampMinWidth = value;
            TimestampMinWidthChanged?.Invoke(null, EventArgs.Empty);
        }
    }
    private static double _timestampMinWidth = AppConfig.Data.Editor.TimestampMinWidth;
    public static event EventHandler? TimestampMinWidthChanged;

    // state of the current line
    [ObservableProperty]
    private EditorLineState _lineState = EditorLineState.Normal;  // state of the current line
    
    // property to check visibility of link icon
    public bool LinkIconVisible => Data.Linked && ((!IsPlaying && Selected) || IsPlaying);
    
    // edit target of the line
    [ObservableProperty]
    private EditorEditTarget _editTarget = EditorEditTarget.Time;
    
    // Checks if current line is playing line.
    [ObservableProperty]
    private bool _active = true;
    // Checks if current line is selected or editing.
    private bool Busy => LineState is EditorLineState.Selected or EditorLineState.Editing;
    // Checks if current line is selected.
    public bool Selected => LineState == EditorLineState.Selected;
    // Checks if current line is editing.
    private bool Editing => LineState == EditorLineState.Editing;
    
    // check for whether currently editing Timestamp or Text
    public bool EditingTime => Editing && EditTarget == EditorEditTarget.Time;
    public bool EditingText => Editing && EditTarget == EditorEditTarget.Text;
    // brush for background and foreground of line
    public IBrush LineBgBrush => Selected ? FgBrush : Brushes.Transparent;
    public IBrush LineFgBrush => Selected ? BgBrush : FgBrush;
    // gradient color of the line
    public Color GradientStop1 => new(0, FgBrush.Color.R, FgBrush.Color.G, FgBrush.Color.B);
    public Color GradientStop2 => new(210, FgBrush.Color.R, FgBrush.Color.G, FgBrush.Color.B);
    // properties for AutoScrollTextBlock
    public bool ScrollActive => Active && IsPlaying != Busy;
    public double ScrollOverflow => Selected ? 190d : 0d;
    // opacity of the TextBlock of timestamp and text 
    public double TimeOpacity => Active ? (IsPlaying != Busy ? 1d : 0.4d) : 0.4d;
    public double TextOpacity => Active ? 1d : 0.4d;
    
    // property to check if player is playing audio
    public bool IsPlaying => Parent.PlayerState == PlayerState.Playing;

    // property to check if player is not stopped
    public bool IsNotStopped => Parent.PlayerState != PlayerState.Stopped &&
                                Parent.PlayerState != PlayerState.Nothing;
    
    // events to subscribe state changes
    partial void OnActiveChanged(bool value)
    {
        OnPropertyChanged(nameof(ScrollActive));
        OnPropertyChanged(nameof(TimeOpacity));
        OnPropertyChanged(nameof(TextOpacity));
    }

    private void OnColorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(FgBrush) or nameof(BgBrush))) return;
        OnPropertyChanged(nameof(LineBgBrush));
        OnPropertyChanged(nameof(LineFgBrush));
        OnPropertyChanged(nameof(GradientStop1));
        OnPropertyChanged(nameof(GradientStop2));
    }
    
    partial void OnEditTargetChanged(EditorEditTarget value)
    {
        OnPropertyChanged(nameof(EditingTime));
        OnPropertyChanged(nameof(EditingText));
    }
    
    partial void OnLineStateChanged(EditorLineState value)
    {
        OnPropertyChanged(nameof(ActionBarVisible));
        OnPropertyChanged(nameof(EditingTime));
        OnPropertyChanged(nameof(EditingText));
        OnPropertyChanged(nameof(IsNotStopped));
        OnPropertyChanged(nameof(LineBgBrush));
        OnPropertyChanged(nameof(LineFgBrush));
        OnPropertyChanged(nameof(ScrollOverflow));
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(TimeOpacity));
    }
    
    private void OnPlayerStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Parent.PlayerState)) return;
        OnPropertyChanged(nameof(ActionBarVisible));
        OnPropertyChanged(nameof(IsPlaying));
        OnPropertyChanged(nameof(IsNotStopped));
        OnPropertyChanged(nameof(ScrollActive));
        OnPropertyChanged(nameof(TimeOpacity));
    }

    public EditorLineViewModel(EditorViewModel sender, FlattenedLyricData line)
    {
        // set parent editor to provided one
        Parent = sender;
        
        // subscribe property change event
        PropertyChanged += OnColorChanged;
        Parent.PropertyChanged += OnPlayerStateChanged;
        
        // set lyric data from parameter
        Data = line;
    }

    /// <summary>
    /// Create new EditorLineViewModel object with <see cref="FlattenedLyricData"/>.
    /// </summary>
    /// <param name="sender"><see cref="EditorViewModel"/> object initiated this creation</param>
    /// <param name="time"><see cref="LyricTime"/> object of the current line</param>
    /// <param name="text">Text of the current line</param>
    /// <param name="parentGuid">Unique identifier of the original line</param>
    /// <param name="linked">Current line is linked to another line</param>
    /// <param name="linkIndex">Index of the currently linked timestamp</param>
    /// <param name="guid">Unique identifier of the current line</param>
    public EditorLineViewModel(EditorViewModel sender, LyricTime time, string text, Guid parentGuid, bool linked,
        int linkIndex, Guid guid) : this(sender, new FlattenedLyricData(time, text, parentGuid, linked, linkIndex, guid))
    {
    }
    
    /// <summary>
    /// Create new EditorLineViewModel object with <see cref="FlattenedLyricData"/>.
    /// </summary>
    /// <param name="sender"><see cref="EditorViewModel"/> object initiated this creation</param>
    /// <param name="time"><see cref="LyricTime"/> object of the current line</param>
    /// <param name="text">Text of the current line</param>
    /// <param name="parentGuid">Unique identifier of the original line</param>
    /// <param name="linked">Current line is linked to another line</param>
    /// <param name="linkIndex">Index of the currently linked timestamp</param>
    public EditorLineViewModel(EditorViewModel sender, LyricTime time, string text, Guid parentGuid, bool linked,
        int linkIndex) : this(sender, new FlattenedLyricData(time, text, parentGuid, linked, linkIndex))
    {
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is EditorLineViewModel other && Data.Equals(other.Data);

    /// <inheritdoc/>
    public override int GetHashCode() => Data.GetHashCode();

    public void Dispose()
    {
        Parent.PropertyChanged -= OnPlayerStateChanged;
        GC.SuppressFinalize(this);
    }
}