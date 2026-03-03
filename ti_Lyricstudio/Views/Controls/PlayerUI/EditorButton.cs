using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ti_Lyricstudio.Views.Controls
{
    public class EditorButton : Button
    {
        public static readonly StyledProperty<Geometry?> IconProperty =
            AvaloniaProperty.Register<EditorButton, Geometry?>(nameof(Icon));

        public Geometry? Icon
        {
            get => GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }
    }
}