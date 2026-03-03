using System;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace ti_Lyricstudio.Converters.Editor;

public class ActionBarWidthConverter: IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not PlayerState state)
            return new BindingNotification(new InvalidCastException(), BindingErrorType.Error);

        switch (state)
        {
            case PlayerState.Playing:
                return 46;
            case PlayerState.Paused:
                return 230;
            default:
                return 200;
        }
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}