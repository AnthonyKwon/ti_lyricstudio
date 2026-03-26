using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ti_Lyricstudio.Models;

/// <summary>
/// Object for header data of lyric.
/// </summary>
public class LyricHeader : ObservableObject
{
    public enum HeaderType
    {
        Title,
        Album,
        Artist,
        Author,
        Comment,
        Length,
        LRCAuthor,
        Lyricist,
        Offset,
        Tool,
        ToolVersion
    }
    
    /// <summary>
    /// Type (or identification) of the current header.
    /// </summary>
    public HeaderType Type {
        get => _type;
        set => SetProperty(ref _type, value);
    }
    private HeaderType _type;

    /// <summary>
    /// Value of the current header.
    /// </summary>
    public string Value
    {
        get => _value;
        set => SetProperty(ref _value, value);
    }
    private string _value;

    /// <summary>
    /// Create a new <see cref="LyricHeader"/> instance.
    /// </summary>
    /// <param name="type">Identification (or type) of the <see cref="LyricHeader"/>.</param>
    /// <param name="value">Value of the <see cref="LyricHeader"/>.</param>
    public LyricHeader(HeaderType type, string value)
    {
        _type = type;
        _value = value;
    }
    
    /// <summary>
    /// Create a new <see cref="LyricHeader"/> instance.
    /// </summary>
    /// <param name="type">Type of the <see cref="LyricHeader"/>.</param>
    /// <param name="value">Value of the <see cref="LyricHeader"/>.</param>
    public LyricHeader(string type, string value)
    {
        _type = type switch
        {
            "ti" => HeaderType.Title,
            "al" => HeaderType.Album,
            "ar" => HeaderType.Artist,
            "au" => HeaderType.Author,
            "by" => HeaderType.LRCAuthor,
            "length" => HeaderType.Length,
            "lr" => HeaderType.Lyricist,
            "offset" => HeaderType.Offset,
            "re" or "tool" => HeaderType.Tool,
            "ve" => HeaderType.ToolVersion,
            "#" => HeaderType.Comment,
            _ => throw new InvalidCastException($"Header \"{type}\" is not supported or valid.")
        };

        _value = value.TrimStart();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        // get string header id from name
        var type = _type switch
        {
            HeaderType.Title => "ti",
            HeaderType.Album => "al",
            HeaderType.Artist => "ar",
            HeaderType.Author => "au",
            HeaderType.Comment => "#",
            HeaderType.Length => "length",
            HeaderType.LRCAuthor => "by",
            HeaderType.Lyricist => "lr",
            HeaderType.Offset => "offset",
            HeaderType.Tool => "re",
            HeaderType.ToolVersion => "ve"
        };
        
        // return converted string
        return $"[{type}:{_value}]";
    }
}