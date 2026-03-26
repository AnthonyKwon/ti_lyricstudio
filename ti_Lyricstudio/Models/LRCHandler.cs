using System;
using System.Text.RegularExpressions;

namespace ti_Lyricstudio.Models;

/// <summary>
/// Handler for the LRC-formatted lyrics.
/// </summary>
public static partial class LRCHandler
{
    // regex to find LRC-formatted header
    [GeneratedRegex(@"^\[(?<id>[a-z#]+):(?<value>.+)\]$", RegexOptions.Compiled)]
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
        if (!Header().IsMatch(line) && !Content().IsMatch(line)) return new LyricData { Text = line };
        
        // ignore header when requested
        if (ignoreHeader && Header().IsMatch(line)) return new LyricData { Text = line };

        // return text-only line when it's not valid LRC line
        MatchCollection matches = Content().Matches(line);
        if (matches.Count == 0) return new LyricData { Text = line };

        // TODO: implement proper LRC header handler
        
        // lyrics data object to return
        LyricData lyric = new();
                
        // iterate over every matches
        foreach (Match match in matches)
        {
            // skip if current line is not matched
            if (!match.Success) continue;

            // add timestamp from matches
            foreach (Capture capture in match.Groups["time"].Captures)
                lyric.Time.Add(LyricTime.From(capture.Value));
            
            // set text from matches
            lyric.Text = match.Groups["text"].Value;
        }

        // return lyrics data
        return lyric;
    }

    /// <summary>
    /// Convert <see cref="LyricData"/> to LRC-formatted <see cref="String"/>.
    /// </summary>
    /// <param name="lyric"></param>
    /// <returns>LRC formatted <see cref="String"/> of <see cref="LyricData"/></returns>
    public static string To(LyricData lyric)
    {
        // this does everything ;)
        return lyric.ToString();
    }
}