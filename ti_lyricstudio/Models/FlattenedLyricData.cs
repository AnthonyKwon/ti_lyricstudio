using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ti_lyricstudio.Models;

public class FlattenedLyricData(LyricTime time, string text, int origin, bool linked, int linkIndex) : ObservableObject
{
    private LyricTime _time = time;  // time of the current line
    private string _text = text;  // text of the current line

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
    public int Origin => origin;

    /// <summary>
    /// Checks if current line is linked to other line in original lyrics.
    /// Returns true if current line is linked to others.
    /// </summary>
    public bool Linked => linked;

    /// <summary>
    /// Index of the currently linked timestamp.
    /// </summary>
    public int LinkIndex => linkIndex;

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        if (obj is not FlattenedLyricData other) return false;
        
        // compare data of two lines
        return Origin == other.Origin &&
               Linked == other.Linked &&
               LinkIndex == other.LinkIndex;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => 
        HashCode.Combine(origin, linked, linkIndex);

    /// <summary>
    /// Get current lyric as LRC-formatted string.
    /// </summary>
    /// <returns>LRC-formatted string of current lyric</returns>
    public override string ToString() => $"[{_time}]{_text}";
}