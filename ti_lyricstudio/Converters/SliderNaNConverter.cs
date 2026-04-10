using System;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace ti_lyricstudio.Converters;

public class SliderNaNConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double v && parameter is string)
        {
            // return current value if not NaN or null
            if (!double.IsNaN(v)) return value;
            
            // set corresponding default value
            double defaultValue = double.NaN;
            switch (parameter)
            {
                case "Height":
                    defaultValue = 10d;
                    break;
                case "Opacity":
                    defaultValue = 0.8d;
                    break;
            }
            
            // return default value
            return defaultValue;
        }

        return new BindingNotification(new InvalidCastException(), BindingErrorType.Error);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}