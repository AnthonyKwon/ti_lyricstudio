using Avalonia;
using Avalonia.Controls;

namespace ti_Lyricstudio.Views.Controls
{
    public class TimeSlider : Slider
    {
        public new static readonly StyledProperty<CornerRadius> CornerRadiusProperty =
            AvaloniaProperty.Register<TimeSlider, CornerRadius>(nameof(CornerRadius), defaultValue: new CornerRadius(4));

        public new CornerRadius CornerRadius
        {
            get => GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }
    }
}