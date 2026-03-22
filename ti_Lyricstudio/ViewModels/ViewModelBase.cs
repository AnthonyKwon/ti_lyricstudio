using System;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ti_Lyricstudio.ViewModels;

public partial class ViewModelBase : ObservableObject
{
    [ObservableProperty]
    private SolidColorBrush _bgBrush = SolidColorBrush.Parse("#1F1F1F");
    [ObservableProperty]
    private SolidColorBrush _fgBrush = SolidColorBrush.Parse("#FFFFFF");
    [ObservableProperty]
    private SolidColorBrush _acBrush = SolidColorBrush.Parse("#566E9A");

    protected ViewModelBase()
    {
        // update the application color scheme
        UpdateBaseColor();
        // register the system theme changed event
        Application.Current.ActualThemeVariantChanged += ThemeChanged;
    }

    // register the system theme changed event
    private void ThemeChanged(object? sender, EventArgs e) => UpdateBaseColor();

    // event when system theme scheme changed
    private void UpdateBaseColor() {
        // get current style to get color scheme
        FluentTheme theme = Application.Current.Styles.OfType<FluentTheme>().FirstOrDefault();

        // get background color from current theme
        if (theme.TryGetResource("SystemRegionColor", Application.Current.ActualThemeVariant, out object? background) == true)
            BgBrush = new((Color)background);
        else
            BgBrush = SolidColorBrush.Parse("#1F1F1F");

        // get foreground color from current theme
        if (theme.TryGetResource("SystemBaseHighColor", Application.Current.ActualThemeVariant, out object? foreground) == true)
            FgBrush = new((Color)foreground);
        else
            FgBrush = SolidColorBrush.Parse("#FFFFFF");

        // get accent color from current theme
        if (theme.TryGetResource("SystemAccentColor", Application.Current.ActualThemeVariant, out object? accent) == true)
            AcBrush = new((Color)accent);
        else
            AcBrush = SolidColorBrush.Parse("#566E9A");
    }
}