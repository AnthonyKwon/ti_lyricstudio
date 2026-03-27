using System;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using ti_Lyricstudio.Models;

namespace ti_Lyricstudio.Converters.Editor;

public class LyricTimeConverter: IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not LyricTime time || !targetType.IsAssignableFrom(typeof(string)))
            return new BindingNotification(new InvalidCastException(), BindingErrorType.Error);

        return time.ToString();
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string time || !targetType.IsAssignableFrom(typeof(LyricTime)))
            return new BindingNotification(new InvalidCastException(), BindingErrorType.Error);

        if (!LyricTime.Verify(time))
        {
            Console.WriteLine($"Timestamp \"{time}\" is not valid.");
            return BindingOperations.DoNothing;
        }

        return LyricTime.From(time);
    }
}