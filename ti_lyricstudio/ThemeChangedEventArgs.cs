using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace ti_lyricstudio;

public class ThemeChangedEventArgs(FluentTheme theme, ThemeVariant variant)
{
    public FluentTheme Theme { get; init; } = theme;
    public ThemeVariant Variant { get; init; } = variant;
}