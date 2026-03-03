using Avalonia.Data;
using Avalonia.Data.Converters;
using System;
using System.Collections.Generic;
using System.Globalization;
using ti_Lyricstudio.Models;

namespace ti_Lyricstudio.Converters.Editor
{
    public class TextOpacityConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            // Ensure all bindings are provided and attached to correct target type
            if (values?.Count != 3 || !targetType.IsAssignableFrom(typeof(double)))
                return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);

            // Ensure all bindings are correct type
            if (values[0] is not bool active ||
                values[1] is not bool isBusy ||
                values[2] is not bool isPlaying ||
                parameter is not string textType)
                return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);

            switch (textType)
            {
                case "Time":
                    // return translucent when line is inactive
                    if (!active) return 0.4d;

                    // return opaque when isPlaying != isBusy
                    // this matches all normal lines and active playing line
                    return isPlaying != isBusy ? 1d : 0.4d;
                case "Text":
                    // return transparency based on the active state
                    return active ? 1d : 0.4d;
                default:
                    return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);
            }
        }
    }
}
