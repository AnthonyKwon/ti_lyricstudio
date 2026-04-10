using System;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using ti_lyricstudio.ViewModels;

namespace ti_lyricstudio.Views.Controls;

public partial class PlayerPanel : UserControl
{
    BindingExpressionBase _subscription;

    public static readonly RoutedEvent SetTimeClickEvent =
        RoutedEvent.Register<PlayerPanel, RoutedEventArgs>(nameof(SetTimeClick), RoutingStrategies.Direct);

    public event EventHandler<RoutedEventArgs> SetTimeClick
    {
        add => AddHandler(SetTimeClickEvent, value);
        remove => RemoveHandler(SetTimeClickEvent, value);
    }
    
    public PlayerPanel()
    {
        InitializeComponent();

        // register the tunnel handler for the TimeSlider
        // some elements eat event by itself, so handler needs to be registered as tunnel routing by code-behind.
        // ref: https://github.com/AvaloniaUI/Avalonia/discussions/10673#discussioncomment-6155908
        TimeSlider.AddHandler(PointerPressedEvent, Seekbar_Pressed, RoutingStrategies.Tunnel);
        TimeSlider.AddHandler(PointerReleasedEvent, Seekbar_Released, RoutingStrategies.Tunnel);

        // bind seekbar value to player duration variable
        _subscription = TimeSlider.Bind(RangeBase.ValueProperty, new Binding("Time"));
    }
    
    // event when set time button is clicked
    private void SetTimeButton_Click(object? sender, RoutedEventArgs e)
    {
        // pass event to SetTimeClickEvent
        RoutedEventArgs eventArgs = new() { RoutedEvent = SetTimeClickEvent };
        RaiseEvent(eventArgs);
    }

    // event when seekbar is pressed
    private void Seekbar_Pressed(object? sender, PointerPressedEventArgs e)
    {
        // bind seekbar value from player duration variable
        _subscription.Dispose();
        TimeSlider.Value = (double)(DataContext as PlayerPanelViewModel)?.Time;
    }

    // event when seekbar is released
    private void Seekbar_Released(object? sender, PointerReleasedEventArgs e)
    {
        long newTime = (long)(sender as Slider).Value;
        (DataContext as PlayerPanelViewModel)?.Seek(newTime);

        // bind seekbar value to player duration variable
        _subscription = TimeSlider.Bind(RangeBase.ValueProperty, new Binding("Time"));
    }
}