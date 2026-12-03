using System.Globalization;
using Toltech.App.Converters;

namespace Toltech.App.ToltechCalculation.Resux.Services
{
    public sealed class NameResolver
    {
        private readonly IdToNameConverter _converter = new();

        public string Resolve(int id) =>
            _converter.Convert(id, typeof(string), null, CultureInfo.CurrentCulture) as string
            ?? string.Empty;
    }
}
