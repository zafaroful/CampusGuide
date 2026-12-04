using System.Globalization;
using Microsoft.Maui.Controls;

namespace CampusGuide.Converters
{
    public class NegativeConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
                return !boolValue;

            if (value == null)
                return true;

            if (int.TryParse(value.ToString(), out int intValue))
                return intValue == 0;

            return true;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
