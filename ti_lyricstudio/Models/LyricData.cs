using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using ti_lyricstudio.ViewModels;

namespace ti_lyricstudio.Models;

/// <summary>
/// Object for the single line of lyric.
/// </summary>
public class LyricData : ObservableObject
{
    private ObservableCollection<LyricTime>? _time;  // list of the time of current lyric
    private string _text;  // text of the current lyric

    /// <summary>
    /// Unique identifier of the current line.
    /// </summary>
    public Guid Guid { get; init; }

    /// <summary>
    /// Text of the lyric. (as <see cref="string"/>)
    /// </summary>
    public string Text
    {
        get => _text;
        set => SetProperty(ref _text, value);
    }

    /// <summary>
    /// Time of the lyric. (as <see cref="ObservableCollection{T}"/> of <see cref="LyricTime"/>)
    /// </summary>
    public ObservableCollection<LyricTime> Time
    {
        get => _time ??= [];  // null checked but shouldn't be null under normal condition!
        init
        {
            if (value == null)
                throw new ArgumentNullException(nameof(value), "Time object should not be null.");

            SetProperty(ref _time, value);
        }
    }

    public LyricData()
    {
        _text = string.Empty;
        Guid = Guid.NewGuid();
    }

    public LyricData(ObservableCollection<LyricTime> time, string text, Guid guid)
    {
        _time = time;
        _text = text;
        Guid = guid;
    }

    /// <summary>
    /// Get current lyric as LRC-formatted string.
    /// </summary>
    /// <returns>LRC-formatted string of current lyric</returns>
    public override string ToString()
    {
        // string to return
        StringBuilder sb = new();

        // loop over timestamp only when _time is not null
        if (_time != null)
        {
            foreach (LyricTime t in _time)
            {
                // ignore the empty timestamp
                if (t.Empty) continue;

                // append all existing timestamp to string
                sb.Append($"[{t}]");
            }
        }
        // append lyric text to string
        sb.Append(_text);

        // return final string
        return sb.ToString();
    }
    
    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        if (obj is not LyricData other) return false;
        // compare data of two lines
        return Guid == other.Guid;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => Guid.GetHashCode();
    
    /// <summary>
    /// Create new flattened object of <see cref="LyricData"/> collection.
    /// </summary>
    /// <param name="sender"><see cref="EditorViewModel"/> object initiated this creation</param>
    /// <param name="line"><see cref="LyricData"/> collection to flatten</param>
    /// <returns><see cref="FlattenedLyricData"/> collection representation of <see cref="LyricData"/></returns>
    public static ObservableCollection<EditorLineViewModel> Flat(EditorViewModel sender, ObservableCollection<LyricData> line)
    {
        var linq = from l in line
            from t in l.Time.Select((time, idx) => (time, idx))
            select new EditorLineViewModel(sender, t.time, l.Text, l.Guid, l.Time.Count > 1, t.idx);
        return new(linq);
    }
    
    /// <summary>
    /// Create new flattened object of <see cref="LyricData"/> object.
    /// </summary>
    /// <param name="sender"><see cref="EditorViewModel"/> object initiated this creation</param>
    /// <param name="line"><see cref="LyricData"/> object to flatten</param>
    /// <returns><see cref="FlattenedLyricData"/> collection representation of <see cref="LyricData"/></returns>
    public static ObservableCollection<EditorLineViewModel> Flat(EditorViewModel sender, LyricData line)
    {
        var linq = from t in line.Time.Select((time, idx) => (time, idx))
            select new EditorLineViewModel(sender, t.time, line.Text, line.Guid, line.Time.Count > 1, t.idx);
        return new(linq);
    }
}