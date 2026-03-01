using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ti_Lyricstudio.Views.Controls
{
    public class PlayerButton : Button
    {
        public static readonly StyledProperty<Geometry?> IconProperty =
            AvaloniaProperty.Register<PlayerButton, Geometry?>(nameof(Icon));

        public Geometry? Icon
        {
            get => GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }
    }
}