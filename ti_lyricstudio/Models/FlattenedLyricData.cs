using CommunityToolkit.Mvvm.ComponentModel;

namespace ti_lyricstudio.Models;

public class FlattenedLyricData(LyricTime time, string text, int origin, bool linked, int linkIndex) : ObservableObject
{
    private LyricTime _time = time;  // time of the current line
    private string _text = text;  // text of the current line
    private int _origin = origin;   // original index of the current line
    private bool _linked = linked;  // check if current line is linked to other line
    private int _linkIndex = linkIndex; // index of the currently linked timestamp

    /// <summary>
    /// Text of the lyric. (as string)
    /// </summary>
    public string Text
    {
        get => _text;
        set => SetProperty(ref _text, value);
    }

    /// <summary>
    /// Time of the lyric.
    /// </summary>
    public LyricTime Time
    {
        get => _time;
        set => SetProperty(ref _time, value);
    }

    /// <summary>
    /// Original line number of the flattened line.
    /// </summary>
    public int Origin
    {
        get => _origin;
        set => SetProperty(ref _origin, value);
    }

    /// <summary>
    /// Checks if current line is linked to other line in original lyrics.
    /// Returns true if current line is linked to others.
    /// </summary>
    public bool Linked
    {
        get => _linked;
        set => SetProperty(ref _linked, value);
    }

    /// <summary>
    /// Index of the currently linked timestamp.
    /// </summary>
    public int LinkIndex
    {
        get => _linkIndex;
        set => SetProperty(ref _linkIndex, value);
    }

    /// <summary>
    /// Get current lyric as LRC-formatted string.
    /// </summary>
    /// <returns>LRC-formatted string of current lyric</returns>
    public override string ToString()
    {
        return $"[{_time}]{_text}";
    }
}