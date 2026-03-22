using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using ti_Lyricstudio.ViewModels;

namespace ti_Lyricstudio.Views.Controls;

public partial class PlayerPanel : UserControl
{
    BindingExpressionBase _subscription;

    public PlayerPanel()
    {
        InitializeComponent();

        // register the tunnel handler for the PlayerSlider
        // some elements eat event by itself, so handler needs to be registered as tunnel routing by code-behind.
        // ref: https://github.com/AvaloniaUI/Avalonia/discussions/10673#discussioncomment-6155908
        PlayerSlider.AddHandler(PointerPressedEvent, Seekbar_Pressed, RoutingStrategies.Tunnel);
        PlayerSlider.AddHandler(PointerReleasedEvent, Seekbar_Released, RoutingStrategies.Tunnel);

        // bind seekbar value to player duration variable
        _subscription = PlayerSlider.Bind(RangeBase.ValueProperty, new Binding("Time"));
    }

    // event when seekbar is pressed
    private void Seekbar_Pressed(object? sender, PointerPressedEventArgs e)
    {
        // bind seekbar value from player duration variable
        _subscription.Dispose();
        PlayerSlider.Value = (double)(DataContext as PlayerPanelViewModel)?.Time;
    }

    // event when seekbar is released
    private void Seekbar_Released(object? sender, PointerReleasedEventArgs e)
    {
        long newTime = (long)(sender as Slider).Value;
        (DataContext as PlayerPanelViewModel)?.Seek(newTime);

        // bind seekbar value to player duration variable
        _subscription = PlayerSlider.Bind(RangeBase.ValueProperty, new Binding("Time"));
    }
}