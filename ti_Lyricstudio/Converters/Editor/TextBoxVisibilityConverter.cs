using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace ti_Lyricstudio.Converters.Editor;

public class TextBoxVisibilityConverter: IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        // Ensure all bindings are provided and attached to correct target type
        if (values?.Count != 2 || !targetType.IsAssignableFrom(typeof(bool)))
            return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);

        // Ensure all bindings are correct type
        if (values[0] is not bool isEditing ||
            values[1] is not EditorEditTarget editTarget ||
            parameter is not string textType)
            return new BindingNotification(new NotSupportedException(), BindingErrorType.Error);

        // return false when not editing
        if (!isEditing) return false;
        
        // check if current textbox match with edit target
        try
        {
            EditorEditTarget current = (EditorEditTarget)Enum.Parse(typeof(EditorEditTarget), textType);
            return current == editTarget;
        }
        catch(Exception ex)
        {
            return new BindingNotification(ex, BindingErrorType.Error);
        }
    }
}