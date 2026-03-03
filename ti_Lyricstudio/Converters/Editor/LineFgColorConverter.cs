using Avalonia.Data;
using Avalonia.Data.Converters;
using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Media;

namespace ti_Lyricstudio.Converters.Editor
{
    public class LineFgColorConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            // Ensure all bindings are provided and attached to correct target type
            if (values?.Count != 3 || !targetType.IsAssignableFrom(typeof(SolidColorBrush)))
                return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);

            // Ensure all bindings are correct type
            if (values[0] is not bool selected ||
                values[1] is not SolidColorBrush activeBrush ||
                values[2] is not SolidColorBrush inactiveBrush)
                return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);

            // Return brush of corresponding state.
            return selected ? activeBrush : inactiveBrush;
        }
    }
}
