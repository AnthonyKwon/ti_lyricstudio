using System;
using System.Text.RegularExpressions;

namespace ti_lyricstudio.Models;

/// <summary>
/// Time position object for the lyric.
/// </summary>
/// <param name="Minute">Minutes of the time.</param>
/// <param name="Second">Seconds of the time.</param>
/// <param name="Millisecond">Milliseconds of the time.</param>
public partial record struct LyricTime(int Minute, int Second, int Millisecond)
{
    /// <summary>
    /// Minutes of the time.
    /// </summary>
    public int Minute { get; } = Minute;

    /// <summary>
    /// Seconds of the time.
    /// </summary>
    public int Second { get; } = Second;

    /// <summary>
    /// Milliseconds of the time.
    /// </summary>
    public int Millisecond { get; } = Millisecond;

    /// <summary>
    /// Total milliseconds of the time.
    /// </summary>
    public long TotalMillisecond => (Minute * 60000) + (Second * 1000) + Millisecond;

    /// <summary>
    /// Result for comparing two <see cref="LyricTime"/> object.
    /// </summary>
    public enum Comparator
    {
        /// <summary>
        /// Left side of the object has bigger.
        /// </summary>
        LeftIsBigger,
        /// <summary>
        /// Right side of the object has bigger.
        /// </summary>
        RightIsBigger,
        /// <summary>
        /// Both object have the same time.
        /// </summary>
        BothAreSame
    }

    /// <summary>
    /// Gets empty <see cref="LyricTime"/> object.
    /// </summary>
    public static readonly LyricTime EmptyTime = new(0, 0, 0) { Empty = true };

    /// <summary>
    /// Checks if <see cref="LyricTime"/> object is empty.
    /// </summary>
    public bool Empty { get; private init; }

    // regex to check if LRC-formatted timestamp string format is correct
    [GeneratedRegex(@"^((?<min>\d+):)?(?<sec>\d+)(\.(?<cs>\d+))?$", RegexOptions.Compiled)]
    private static partial Regex TimeRegex();

    /// <summary>
    /// Compare time of the two <see cref="LyricTime"/> object.<br/>
    /// Empty target will always be considered as smaller.
    /// </summary>
    /// <param name="left">LyricTime object to compare</param>
    /// <param name="right">LyricTime object to compare</param>
    /// <returns>Result of which side of <see cref="LyricTime"/> object is bigger.</returns>
    public static Comparator Compare(LyricTime left, LyricTime right)
    {
        // always treat empty LyricTime as smallest
        if ((left.TotalMillisecond > right.TotalMillisecond) || (!left.Empty && right.Empty))
            return Comparator.LeftIsBigger;
        if (left.TotalMillisecond < right.TotalMillisecond || (left.Empty && !right.Empty))
            return Comparator.RightIsBigger;
        return Comparator.BothAreSame;
    }
    
    public bool Equals(LyricTime? other) => TotalMillisecond == other?.TotalMillisecond;

    /// <summary>
    /// Create <see cref="LyricTime"/> object from time
    /// </summary>
    /// <param name="time">Current time position as milliseconds</param>
    /// <returns>Current time position as LyricTime object</returns>
    public static LyricTime From(long time)
    {
        if (time < 0) throw new InvalidCastException("Time value should not be negative.");
            
        int minute = (int)time / 60000;
        int second = (int)(time / 1000 % 60);
        int millisecond = (int)(time % 1000);

        return new LyricTime(minute, second, millisecond);
    }
    /// <summary>
    /// Create <see cref="LyricTime"/> object from LRC-formatted time string
    /// </summary>
    /// <param name="time">Current time position as LRC-formatted time string</param>
    /// <returns>Current time position as <see cref="LyricTime"/> object</returns>
    public static LyricTime From(string time)
    {
        int minute, second, millisecond;
        
        // check if timestamp if matched
        Match match = TimeRegex().Match(time);
        if (match.Success)
        {
            // parse each section of timestamp as string
            string rawMinString = match.Groups["min"].Value;
            string rawSecString = match.Groups["sec"].Value;
            string rawCsString = match.Groups["cs"].Value;
            
            // convert string value as number
            var result = int.TryParse(rawMinString, out var rawMin);
            result &= int.TryParse(rawSecString, out var rawSec);
            result &= int.TryParse(rawCsString, out var rawMs);
            int rawMsDigit = rawCsString.Length < 3 ? rawCsString.Length : 3;
            rawMs *= (int) Math.Pow(10, 3 - rawMsDigit);
            
            // merge every parsed raw number into centisecond-based total timestamp
            // sub-10ms accuracy is purged intentionally in this stage
            long totalTimestamp = (rawMin * 6000) + (rawSec) * 100 + (rawMs / 10);
            
            // calculate corrected timestamp for foolproof
            minute = totalTimestamp / 6000d < Math.Pow(10, 4) ? (int)(totalTimestamp / 6000d % Math.Pow(10, 4)) : 9999;
            second = (int)(totalTimestamp / 100 % 60);
            millisecond = (int)(totalTimestamp % 100 * 10);
        }
        else
        {
            throw new FormatException("Incorrectly formatted time string provided.");
        }

        // return converted LyricTime object
        return new LyricTime(minute, second, millisecond);
    }

    /// <summary>
    /// Verify if <paramref name="time"/> is valid.
    /// </summary>
    /// <param name="time"><see cref="String"/> to verify</param>
    /// <returns>Return true if valid, false if not.</returns>
    public static bool Verify(string time) => TimeRegex().IsMatch(time);

    /// <summary>
    /// Get time position as string.
    /// </summary>
    /// <returns>Current time position as string</returns>
    public override string ToString()
    {
        // return empty string if time has nothing
        if (Empty) return string.Empty;
        // return time position interpreted by LRC-time format
        return $"{Minute:00}:{Second:00}.{Millisecond / 10:00}";
    }
}