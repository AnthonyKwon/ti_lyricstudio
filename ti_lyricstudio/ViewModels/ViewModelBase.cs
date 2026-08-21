using System;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using CommunityToolkit.Mvvm.ComponentModel;
using ti_lyricstudio.Models;

namespace ti_lyricstudio.ViewModels;

public partial class ViewModelBase : ObservableObject
{
    [ObservableProperty]
    private SolidColorBrush _bgBrush = SolidColorBrush.Parse("#1F1F1F");
    [ObservableProperty]
    private SolidColorBrush _fgBrush = SolidColorBrush.Parse("#FFFFFF");
    [ObservableProperty]
    private SolidColorBrush _acBrush = SolidColorBrush.Parse("#566E9A");
    public event EventHandler<ThemeChangedEventArgs>? ThemeChanged;

    protected ViewModelBase()
    {
        // update the application color scheme
        UpdateBaseColor();
        // register the system theme changed event
        Application.Current.ActualThemeVariantChanged += OnThemeChanged;
        // register the player theme changed event
        PlayerTheme.ThemeChanged += OnThemeChanged;
    }

    // update colors on theme change
    private void OnThemeChanged(object? sender, EventArgs e) => UpdateBaseColor();

    // update color brushes with current theme variant
    private void UpdateBaseColor() {
        // get current style to get color scheme
        FluentTheme theme = Application.Current.Styles.OfType<FluentTheme>().FirstOrDefault();
        
        // check if theme variant is explicitly set
        var variant = PlayerTheme.Theme != ThemeVariant.Default ? PlayerTheme.Theme : Application.Current.ActualThemeVariant;

        // get background color from current theme
        if (theme.TryGetResource("SystemRegionColor", variant, out object? background))
            BgBrush = new((Color)background);
        else
            BgBrush = SolidColorBrush.Parse("#1F1F1F");

        // get foreground color from current theme
        if (theme.TryGetResource("SystemBaseHighColor", variant, out object? foreground))
            FgBrush = new((Color)foreground);
        else
            FgBrush = SolidColorBrush.Parse("#FFFFFF");

        // get accent color from current theme
        if (theme.TryGetResource("SystemAccentColor", variant, out object? accent))
            AcBrush = new((Color)accent);
        else
            AcBrush = SolidColorBrush.Parse("#566E9A");
        
        // send theme changed event with current variant
        ThemeChanged?.Invoke(this, new ThemeChangedEventArgs(theme, variant));
    }
}