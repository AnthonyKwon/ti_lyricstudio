using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ti_lyricstudio.Models;

public class FlattenedLyricData(LyricTime time, string text, Guid parentGuid, bool linked, int linkIndex, Guid? guid = null) : ObservableObject
{
    private LyricTime _time = time;  // time of the current line
    private string _text = text;  // text of the current line
    
    /// <summary>
    /// Unique identifier of the current line.
    /// </summary>
    public Guid Guid { get; } = guid ?? Guid.NewGuid();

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
    /// Unique identifier of the original line.
    /// </summary>
    public Guid ParentGuid => parentGuid;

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
        return Guid == other.Guid &&
               ParentGuid == other.ParentGuid;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => 
        HashCode.Combine(ParentGuid, Guid);

    /// <summary>
    /// Get current lyric as LRC-formatted string.
    /// </summary>
    /// <returns>LRC-formatted string of current lyric</returns>
    public override string ToString() => $"[{_time}]{_text}";

    /// <summary>
    /// Group <see cref="FlattenedLyricData"/> collection into <see cref="LyricData"/>.
    /// </summary>
    /// <param name="line"><see cref="FlattenedLyricData"/> collection to group</param>
    /// <returns>Grouped collection of <see cref="LyricData"/></returns>
    public static ObservableCollection<LyricData> Group(ObservableCollection<FlattenedLyricData> line)
    {
        var linq = line.GroupBy(l => l.ParentGuid)
            .Select(g => new LyricData
            {
                Guid = g.Key,
                Text = g.First().Text,
                Time = new(g.OrderBy(l => l.LinkIndex).Select(l => l.Time))
            });
        return new(linq);
    }
}