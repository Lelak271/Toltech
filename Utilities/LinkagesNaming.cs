using System.Windows.Media;
using Toltech.App.Asset.Icons;
using Toltech.App.Resources.Lang;
using Toltech.Solver.Contracts;

namespace Toltech.App.Utilities
{
    /// <summary>
    /// Représente un type de liaison avec ses informations de présentation.
    /// </summary>
    public class LinkageTypeItem
    {
        public LinkageType Type { get; init; }

        public ImageSource Icon { get; init; }

        public string LocalizationKey => Type.GetLocalizationKey();

        public string Label => LocalizationManager.Instance[LocalizationKey].ToString();
    }

    /// <summary>
    /// Fournit les informations associées aux types de liaison.
    /// </summary>
    public static class LinkageTypeExtensions
    {
        /// <summary>
        /// Retourne la clé de ressource utilisée par le système de localisation.
        /// </summary>
        public static string GetLocalizationKey(this LinkageType type)
        {
            return type switch
            {
                LinkageType.PointContact => "Liaison_PointContact",
                LinkageType.PrismaticContact => "Liaison_PrismaticContact",
                LinkageType.SphericalContact => "Liaison_SphericalContact",
                LinkageType.AnnularContact => "Liaison_AnnularContact",
                LinkageType.PlanarContact => "Liaison_PlanarContact",
                LinkageType.RevoluteContact => "Liaison_RevoluteContact",
                LinkageType.LinearContact => "Liaison_LinearContact",
                LinkageType.CylindricalContact => "Liaison_CylindricalContact",
                LinkageType.FixedContact => "Liaison_FixedContact",
                LinkageType.Requirement => "Liaison_Requirement",

                _ => throw new ArgumentOutOfRangeException(
                    nameof(type), type, "Unknown linkage type.")
            };
        }

        /// <summary>
        /// Retourne l'icône associée à un type de liaison.
        /// </summary>
        public static ImageSource GetIcon(this LinkageType type)
        {
            return type switch
            {
                LinkageType.PointContact => ToltechIcons.Ponctuelle,
                LinkageType.LinearContact => ToltechIcons.LineaireRectiligne,
                LinkageType.AnnularContact => ToltechIcons.LineaireAnnulaire,
                LinkageType.PlanarContact => ToltechIcons.AppuiPlan,
                LinkageType.RevoluteContact => ToltechIcons.Pivot,
                LinkageType.PrismaticContact => ToltechIcons.Glissiere,
                LinkageType.CylindricalContact => ToltechIcons.PivotGlissant,
                LinkageType.SphericalContact => ToltechIcons.Rotule,
                LinkageType.FixedContact => ToltechIcons.Encastrement,

                _ => throw new ArgumentOutOfRangeException(
                    nameof(type), type, "Unknown linkage type.")
            };
        }

        /// <summary>
        /// Retourne la liste des types de liaison disponibles pour l'interface.
        /// </summary>
        public static IReadOnlyList<LinkageTypeItem> GetAvailableItems()
        {
            return Enum.GetValues<LinkageType>()
                .Where(type => type != LinkageType.Requirement)
                .Select(type => new LinkageTypeItem
                {
                    Type = type,
                    Icon = type.GetIcon()
                })
                .ToList();
        }
    }
}