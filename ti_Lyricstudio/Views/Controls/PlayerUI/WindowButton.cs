using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ti_Lyricstudio.Views.Controls
{
    public class WindowButton : Button
    {
        public static readonly StyledProperty<Geometry?> IconProperty =
            AvaloniaProperty.Register<WindowButton, Geometry?>(nameof(Icon));

        public Geometry? Icon
        {
            get => GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }
    }
}