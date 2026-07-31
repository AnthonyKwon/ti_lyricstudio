using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using ti_lyricstudio.ViewModels;

namespace ti_lyricstudio.Models;

public class FlattenedLyricData(LyricTime time, string text, Guid parentGuid, bool linked, int linkIndex, Guid guid) : ObservableObject
{
    private LyricTime _time = time;  // time of the current line
    private string _text = text;  // text of the current line
    
    /// <summary>
    /// Unique identifier of the current line.
    /// </summary>
    public Guid Guid { get; } = guid;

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
    public Guid ParentGuid { get; } = parentGuid;

    /// <summary>
    /// Checks if current line is linked to other line in original lyrics.
    /// Returns true if current line is linked to others.
    /// </summary>
    public bool Linked { get; } = linked;

    /// <summary>
    /// Index of the currently linked timestamp.
    /// </summary>
    public int LinkIndex { get; private set; } = linkIndex;

    public FlattenedLyricData(LyricTime time, string text, Guid parentGuid, bool linked, int linkIndex)
        : this(time, text, parentGuid, linked, linkIndex, Guid.NewGuid()) {}
    
    public FlattenedLyricData()
        : this(LyricTime.EmptyTime, string.Empty, Guid.NewGuid(), false, 0, Guid.NewGuid()) {}

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        if (obj is not FlattenedLyricData other) return false;
        // compare guid of two lines
        return Guid == other.Guid;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => 
        Guid.GetHashCode();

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
    public static ObservableCollection<LyricData> Group(ObservableCollection<EditorLineViewModel> line)
    {
        var linq = line.GroupBy(l => l.Data.ParentGuid)
            .Select(g => new LyricData
            {
                Guid = g.Key,
                Text = g.First().Data.Text,
                Time = new(g.OrderBy(l => l.Data.LinkIndex).Select(l => l.Data.Time))
            });
        return new(linq);
    }

    /// <summary>
    /// Change link index of current line to another position.
    /// </summary>
    /// <param name="newIndex">New position of the link index</param>
    /// <exception cref="InvalidOperationException">Current Line is not Linked</exception>
    public bool SetLinkIndex(int newIndex)
    {
        // throw exception when called from unlinked line
        if (!Linked) throw new InvalidOperationException("LinkIndex can't changed for unlinked line.");
        
        // change index to new one
        LinkIndex = newIndex;

        return true;
    }
}