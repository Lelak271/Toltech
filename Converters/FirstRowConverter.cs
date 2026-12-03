using System.Globalization;
using System.Windows.Data;

namespace Toltech.App.Converters
{
    /// <summary>Descend dans les groupes jusqu'à la première ligne (quel que soit le nombre de niveaux).</summary>
    public class FirstRowConverter : IValueConverter
    {
        public object? Convert(object value, Type t, object p, CultureInfo c)
        {
            object? o = value;
            while (o is CollectionViewGroup g && g.Items.Count > 0)
                o = g.Items[0];
            return o;
        }

        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => throw new NotSupportedException();
    }
}
