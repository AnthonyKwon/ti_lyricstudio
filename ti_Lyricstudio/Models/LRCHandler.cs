using System;
using System.Text.RegularExpressions;

namespace ti_Lyricstudio.Models;

/// <summary>
/// Handler for the LRC-formatted lyrics.
/// </summary>
public static partial class LRCHandler
{
    // regex to find LRC-formatted header
    [GeneratedRegex(@"^\[(?<type>[a-z#]+):(?<value>.+)\]$", RegexOptions.Compiled)]
    private static partial Regex Header();

    // regex to find LRC-formatted lyric line
    [GeneratedRegex(@"^\s*(?:\[(?<time>(?:\d+:)?\d+(?:\.\d+)?)\])+(?<text>.*)$", RegexOptions.Compiled)]
    private static partial Regex Content();

    /// <summary>
    /// Convert LRC-formatted <see cref="String"/> to <see cref="LyricHeader"/> or <see cref="LyricData"/>.
    /// </summary>
    /// <param name="line">A single line of LRC format string.</param>
    /// <param name="ignoreHeader">Header will be returned as plain <see cref="LyricData"/> when true.</param>
    /// <returns><see cref="LyricHeader"/> when line contained header.
    /// <br/><see cref="LyricData"/> when line contained lyric.<br/>
    /// <see cref="LyricData"/> with empty <see cref="LyricData.Time"/> when conversion failed.</returns>
    public static object From(string line, bool ignoreHeader=false)
    {
        // check if current line is empty line or whitespace-only
        if (!Header().IsMatch(line) && !Content().IsMatch(line)) return new LyricData { Time = [LyricTime.EmptyTime], Text = line };
        
        // check if current line is matched as header
        if (Header().IsMatch(line))
        {
            // handle header as plain-text when user requested
            if (ignoreHeader) return new LyricData { Time = [LyricTime.EmptyTime], Text = line };
            
            // return header data
            var groups = Header().Match(line).Groups;
            return new LyricHeader(groups["type"].Value, groups["value"].Value);
        }

        // return text-only line when it's not valid LRC line
        var matches = Content().Matches(line);
        if (matches.Count == 0) return new LyricData { Time = [LyricTime.EmptyTime], Text = line };
        
        // lyrics data object to return
        LyricData lyric = new();
                
        // iterate over every matches
        foreach (Match match in matches)
        {
            // add timestamp from matches
            foreach (Capture capture in match.Groups["time"].Captures)
                lyric.Time.Add(LyricTime.From(capture.Value));
            
            // set text from matches
            lyric.Text = match.Groups["text"].Value;
        }

        // return lyrics data
        return lyric;
    }
}