using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Aplicacion_WPF.Core
{
    /// <summary>
    /// true -> Visible, false -> Collapsed. Con ConverterParameter=Invertir, al revés.
    /// (El BooleanToVisibilityConverter de WPF no permite invertir.)
    /// </summary>
    public class BoolAVisibilidadConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool visible = value is true;
            if (parameter is string p && p == "Invertir")
                visible = !visible;
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
