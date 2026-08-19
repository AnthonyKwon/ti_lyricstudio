namespace ti_lyricstudio.Models;

/// <summary>
/// Item that knows its own height before it is realized by a panel.
/// </summary>
public interface IMeasuredItem
{
    /// <summary>Height the item occupies in a list.</summary>
    double CalculatedHeight { get; }
}
