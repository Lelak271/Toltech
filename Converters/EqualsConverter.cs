using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Toltech.App.Converters
{
    public class EqualsConverter : IMultiValueConverter
    {
        public object Convert(
            object[] values,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            return values.Length == 2 &&
                   values[0] != DependencyProperty.UnsetValue &&
                   Equals(values[0], values[1]);
        }

        public object[] ConvertBack(
            object value,
            Type[] targetTypes,
            object parameter,
            CultureInfo culture)
            => throw new NotSupportedException();
    }
}