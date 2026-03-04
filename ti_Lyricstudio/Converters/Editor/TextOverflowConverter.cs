using System;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace ti_Lyricstudio.Converters.Editor;

public class TextOverflowConverter: IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not bool isSelected || !targetType.IsAssignableFrom(typeof(double)))
            return new BindingNotification(new InvalidCastException(), BindingErrorType.Error);

        return isSelected ? 190d : 0d;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}