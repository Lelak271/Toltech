using System.Globalization;
using System.Windows.Data;
using Toltech.App.Asset.Icons;
using static Toltech.App.Models.NodesDefinition;

namespace Toltech.App.Views.Controls.TreeView.Converters
{
    public class NodeTypeToIconConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not NodeType type)
                return ToltechIcons.Default;

            return type switch
            {
                NodeType.ModelFolder => ToltechIcons.ModelFolder,
                NodeType.PositionnementFolder => ToltechIcons.PositionnementFolder,
                NodeType.ExigencesFolder => ToltechIcons.ExigencesFolder,
                NodeType.PartNode => ToltechIcons.Engrenage,
                NodeType.RequirementNode => ToltechIcons.Exigence,
                NodeType.DataNode => ToltechIcons.Contact,
                NodeType.Folder => ToltechIcons.SimpleFolder,
                _ => ToltechIcons.Default
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }
}
