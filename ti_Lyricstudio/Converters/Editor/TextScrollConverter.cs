using Avalonia.Data;
using Avalonia.Data.Converters;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ti_Lyricstudio.Converters.Editor
{
    public class TextScrollConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            // Ensure all bindings are provided and attached to correct target type
            if (values?.Count != 3 || !targetType.IsAssignableFrom(typeof(bool)))
                return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);

            // Ensure all bindings are correct type
            if (values[0] is not bool active ||
                values[1] is not bool isBusy ||
                values[2] is not bool isPlaying)
                return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);

            // return state of the current line
            return active && isPlaying != isBusy;
        }
    }
}
