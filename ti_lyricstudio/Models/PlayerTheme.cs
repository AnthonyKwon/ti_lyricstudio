using System;
using Avalonia.Styling;

namespace ti_lyricstudio.Models;

public static class PlayerTheme
{
    public static ThemeVariant Theme = ThemeVariant.Default;
    public static event EventHandler? ThemeChanged;

    public static void Set(ThemeVariant theme)
    {
        Theme = theme;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void Clear()
    {
        Theme = ThemeVariant.Default;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }
}