using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SharpVectors.Converters;
using SharpVectors.Renderers.Wpf;
using Wpf.Ui.Controls;

namespace Toltech.App.Asset.Icons
{
    public static class ToltechIcons
    {
        private static readonly WpfDrawingSettings Settings = new()
        {
            IncludeRuntime = false,   // pas de dépendance au runtime SharpVectors
            TextAsGeometry = true     // pas de souci de polices
        };

        private static readonly Dictionary<string, ImageSource> Cache = new();

        // =====================================================
        // LIAISONS CINÉMATIQUES : axe dans le plan
        // =====================================================
        public static ImageSource Ponctuelle => Load("Linkages/ponctuelle_AxeDansLePlan.svg");
        public static ImageSource LineaireRectiligne => Load("Linkages/lineaireRectiligne_AxeDansLePlan.svg");
        public static ImageSource LineaireAnnulaire => Load("Linkages/lineaireAnnulaire_AxeDansLePlan.svg");
        public static ImageSource AppuiPlan => Load("Linkages/appuiPlan_AxeDansLePlan.svg");
        public static ImageSource Pivot => Load("Linkages/pivot_AxeDansLePlan.svg");
        public static ImageSource Glissiere => Load("Linkages/glissiere_AxeDansLePlan.svg");
        public static ImageSource PivotGlissant => Load("Linkages/pivotGlissant_AxeDansLePlan.svg");
        public static ImageSource Helicoidale => Load("Linkages/helicoidale_AxeDansLePlan.svg");
        public static ImageSource Rotule => Load("Linkages/rotule_AxeDansLePlan.svg");
        public static ImageSource RotuleDoigt => Load("Linkages/rotuleDoigt_AxeDansLePlan.svg");
        public static ImageSource Encastrement => Load("Linkages/encastrement_AxeDansLePlan.svg");

        // =====================================================
        // LIAISONS CINÉMATIQUES : axe vers l'observateur
        // =====================================================
        public static ImageSource LineaireRectiligneObs => Load("Linkages/lineaireRectiligne_AxeVersObservateur.svg");
        public static ImageSource LineaireAnnulaireObs => Load("Linkages/lineaireAnnulaire_AxeVersObservateur.svg");
        public static ImageSource PivotObs => Load("Linkages/pivot_AxeVersObservateur.svg");
        public static ImageSource GlissiereObs => Load("Linkages/glissiere_AxeVersObservateur.svg");
        public static ImageSource PivotGlissantObs => Load("Linkages/pivotGlissant_AxeVersObservateur.svg");
        public static ImageSource HelicoidaleObs => Load("Linkages/helicoidale_AxeVersObservateur.svg");

        #region TreeView
        public static ImageSource ModelFolder => FromSymbol(SymbolRegular.FolderOpen24);
        public static ImageSource PositionnementFolder => FromSymbol(SymbolRegular.Cube24);
        public static ImageSource ExigencesFolder => FromSymbol(SymbolRegular.Target24);
        public static ImageSource Engrenage => FromSymbol(SymbolRegular.Settings24);
        public static ImageSource Exigence => FromSymbol(SymbolRegular.Flag24);
        public static ImageSource Contact => FromSymbol(SymbolRegular.Link24);
        public static ImageSource SimpleFolder => FromSymbol(SymbolRegular.Folder24);
        public static ImageSource Default => FromSymbol(SymbolRegular.Document24);

        #endregion
        private static ImageSource Load(string relativePath)
        {
            if (Cache.TryGetValue(relativePath, out var cached))
                return cached;

            ImageSource result;
            try
            {
                var uri = new Uri($"pack://application:,,,/Asset/Icons/{relativePath}", UriKind.Absolute);
                var info = Application.GetResourceStream(uri)
                    ?? throw new FileNotFoundException($"SVG introuvable (Build Action = Resource ?) : {uri}");

                using var stream = info.Stream;
                var drawing = new FileSvgReader(Settings).Read(stream)
                    ?? throw new InvalidOperationException($"SVG illisible : {relativePath}");

                var image = new DrawingImage(drawing);
                image.Freeze();
                result = image;
            }
            catch (Exception ex)
            {
                // L'application démarre quand même, l'erreur est visible dans la fenêtre Sortie
                Debug.WriteLine($"[ToltechIcons] {relativePath} : {ex}");
                result = new DrawingImage();   // image vide
            }

            Cache[relativePath] = result;
            return result;
        }

        #region Helper WPF-UI

        private static Typeface GetFluentTypeface()
        {
            // Récupération de la police Fluent déclarée par WPF-UI.
            if (Application.Current.TryFindResource("FluentSystemIcons")
                is not FontFamily fontFamily)
            {
                throw new InvalidOperationException(
                    "La police FluentSystemIcons est introuvable.");
            }

            return new Typeface(
                fontFamily,
                FontStyles.Normal,
                FontWeights.Normal,
                FontStretches.Normal);
        }

        private static readonly Typeface FluentTypeface = GetFluentTypeface();

        // Convertit un symbole Fluent en ImageSource vectoriel.
        public static ImageSource FromSymbol(SymbolRegular symbol, int fontSize = 48)
        {
            var key = $"sym:{symbol}:{fontSize}";
            if (Cache.TryGetValue(key, out var cached))
                return cached;

            var icon = new SymbolIcon
            {
                Symbol = symbol,
                FontSize = fontSize,
                Foreground = Brushes.Black
            };

            // Laisse le contrôle donner sa taille réelle
            icon.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var desired = icon.DesiredSize;

            // Carré qui contient tout, avec une petite marge, glyphe centré
            int side = (int)Math.Ceiling(Math.Max(desired.Width, desired.Height)) + 0;

            var host = new Grid { Width = side, Height = side };
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            host.Children.Add(icon);

            host.Measure(new Size(side, side));
            host.Arrange(new Rect(0, 0, side, side));
            host.UpdateLayout();

            var bitmap = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(host);
            bitmap.Freeze();

            Cache[key] = bitmap;
            return bitmap;
        }

        #endregion
    }
}