using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace ti_lyricstudio.Converters;

public class MinValueConverter : IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        // throw error when trying to assign into invalid type
        if (!targetType.IsAssignableFrom(typeof(double)))
            return new BindingNotification(new InvalidCastException(), BindingErrorType.Error);
        
        // do nothing when value contains nothing
        if (values.Count == 0) return BindingOperations.DoNothing;
        
        // return as is when only one double value provided
        if (values is [double]) return values[0];
        
        // run simple compare when only two double value provided
        if (values is [double num1, double num2]) return Math.Min(num1, num2);
        
        // iterate by every values
        double min = double.PositiveInfinity;
        foreach (object? value in values)
        {
            // ignore when value is not valid number
            if (value is not double num) continue;
            
            // check if current value is the minimum
            if (min > num) min = num;
        }

        // check if any matched minimum value has found
        if (double.IsPositiveInfinity(min)) return BindingOperations.DoNothing;
        
        // return minimum value
        return min;
    }
}