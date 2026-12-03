using System.Globalization;
using System.Windows.Data;

namespace Toltech.App.Converters
{
    /// <summary>
    /// Convertit un Id de pièce (part) en son nom (NamePart)
    /// </summary>
    public class IdToNameConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var mainVM = App.MainVM;
            if (mainVM?.Parts == null)
                return string.Empty;

            // Vérifie que value est un int valide
            if (value is not int id || id <= 0)
                return string.Empty;

            // Recherche la pièce correspondant à l'id
            var part = mainVM.Parts.FirstOrDefault(p => p != null && p.Id == id);
            return part?.NamePart ?? string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing; // lecture seule
        }
    }
}
