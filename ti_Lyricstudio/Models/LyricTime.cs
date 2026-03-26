using System;
using System.Text.RegularExpressions;

namespace ti_Lyricstudio.Models;

/// <summary>
/// Time position object for the lyric.
/// </summary>
/// <param name="minute">Minutes of the time.</param>
/// <param name="second">Seconds of the time.</param>
/// <param name="millisecond">Milliseconds of the time.</param>
public partial class LyricTime(int minute, int second, int millisecond)
{
    /// <summary>
    /// Minutes of the time.
    /// </summary>
    public int Minute {
        get => _minute;
        set
        {
            _minute = value;
            if (Empty) Empty = false;
        }
    }

    private int _minute = minute;
        
    /// <summary>
    /// Seconds of the time.
    /// </summary>
    public int Second
    {
        get => _second;
        set
        {
            _second = value;
            if (Empty) Empty = false;
        }
    }
    private int _second = second;
        
    /// <summary>
    /// Milliseconds of the time.
    /// </summary>
    public int Millisecond
    {
        get => _millisecond;
        set
        {
            _millisecond = value;
            if (Empty) Empty = false;
        }
    }
    private int _millisecond = millisecond;

    /// <summary>
    /// Total milliseconds of the time.
    /// </summary>
    public long TotalMillisecond => (_minute * 60000) + (_second * 1000) + _millisecond;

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
    public static LyricTime EmptyTime
    {
        get
        {
            LyricTime newTime = new(0, 0, 0) { Empty = true };
            return newTime;
        }
    }

    /// <summary>
    /// Checks if <see cref="LyricTime"/> object is empty.
    /// </summary>
    public bool Empty { get; private set; }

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
        // convert both side as integer
        long lTotal = left.Minute * 60000 + left.Second * 1000 + left.Millisecond;
        long rTotal = right.Minute * 60000 + right.Second * 1000 + right.Millisecond;

        // always treat empty LyricTime as smallest
        if ((lTotal > rTotal) || (!left.Empty && right.Empty))
        {
            return Comparator.LeftIsBigger;
        }
        else if (lTotal < rTotal || (left.Empty && !right.Empty))
        {
            return Comparator.RightIsBigger;
        }
        else
        {
            return Comparator.BothAreSame;
        }
    }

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
        if (TimeRegex().IsMatch(time))
        {
            // parse each section of timestamp as string
            string rawMinString = TimeRegex().Match(time).Groups["min"].Value;
            string rawSecString = TimeRegex().Match(time).Groups["sec"].Value;
            string rawCsString = TimeRegex().Match(time).Groups["cs"].Value;
            
            // convert string value as number
            var rawMin = long.Parse(rawMinString);
            var rawSec = long.Parse(rawSecString);
            int rawMsDigit = rawCsString.Length < 3 ? rawCsString.Length : 3;
            var rawMs = long.Parse(rawCsString) * (long)Math.Pow(10, 3 - rawMsDigit);
            
            // merge every parsed raw number into centisecond-based total timestamp
            // sub-10ms accuracy is purged intentionally in this stage
            long totalTimestamp = (rawMin * 6000) + (rawSec) * 100 + (rawMs / 10);
            
            // calculate corrected timestamp for foolproof
            minute = totalTimestamp / 6000 < Math.Pow(10, 4) ? (int)(totalTimestamp / 6000 % Math.Pow(10, 4)) : 9999;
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
    public static bool Verify(string time)
    {
        if (TimeRegex().IsMatch(time)) return true;
        else return false;
    }

    /// <summary>
    /// Get time position as string.
    /// </summary>
    /// <returns>Current time position as string</returns>
    public override string ToString()
    {
        // return empty string if time has nothing
        if (Empty) return string.Empty;
        // return time position interpreted by LRC-time format
        return $"{_minute:00}:{_second:00}.{_millisecond / 10:00}";
    }
}