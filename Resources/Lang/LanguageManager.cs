using System.Globalization;

namespace Toltech.App.Resources.Lang
{
    public enum SupportedLanguage { fr, gb, it }

    /// <summary>Description complète d'une langue : une seule source de vérité.</summary>
    public sealed record LanguageInfo(SupportedLanguage Language, string CultureName, string LabelKey)
    {
        public CultureInfo Culture { get; } = CultureInfo.GetCultureInfo(CultureName);

        /// <summary>Code pays ISO en minuscules, déduit de la culture (en-US → "us").</summary>
        public string FlagCode { get; } = new RegionInfo(CultureName).TwoLetterISORegionName.ToLowerInvariant();

        public string FlagPath => $"/Asset/Flags/{FlagCode}.png";
    }

    public static class LanguageHelper
    {
        public const SupportedLanguage DefaultLanguage = SupportedLanguage.fr;

        private static readonly IReadOnlyDictionary<SupportedLanguage, LanguageInfo> Infos =
            new Dictionary<SupportedLanguage, LanguageInfo>
            {
                [SupportedLanguage.fr] = new(SupportedLanguage.fr, "fr-FR", "FrenchLabel"),
                [SupportedLanguage.gb] = new(SupportedLanguage.gb, "gb-GB", "EnglishLabel"),
                [SupportedLanguage.it] = new(SupportedLanguage.it, "it-IT", "ItalianLabel"),
            };

        public static IReadOnlyCollection<LanguageInfo> All => Infos.Values.ToList();

        public static LanguageInfo GetInfo(SupportedLanguage lang) =>
            Infos.TryGetValue(lang, out var info) ? info : Infos[DefaultLanguage];

        public static CultureInfo GetCulture(SupportedLanguage lang) => GetInfo(lang).Culture;

        /// <summary>"fr", "fr-FR", "en-GB"… -> SupportedLanguage (fallback si inconnu).</summary>
        public static SupportedLanguage GetSupportedLanguage(string? cultureCode)
        {
            if (string.IsNullOrWhiteSpace(cultureCode))
                return DefaultLanguage;

            try
            {
                string two = CultureInfo.GetCultureInfo(cultureCode.Trim()).TwoLetterISOLanguageName;
                return Infos.Values
                    .FirstOrDefault(i => i.Culture.TwoLetterISOLanguageName == two)?.Language
                    ?? DefaultLanguage;
            }
            catch (CultureNotFoundException)
            {
                return DefaultLanguage;
            }
        }
    }

    public static class LanguageManager
    {
        public static SupportedLanguage CurrentLanguage { get; private set; } = LanguageHelper.DefaultLanguage;
        public static SupportedLanguage LanguageFallBack => LanguageHelper.DefaultLanguage;
        public static CultureInfo CultureFallBackCulture => LanguageHelper.GetCulture(LanguageFallBack);
        public static CultureInfo CurrentCulture => LocalizationManager.Instance.CurrentCulture;

        /// <summary>À appeler au démarrage.</summary>
        public static void ApplyFromSettings() =>
            ApplyLanguage(LanguageHelper.GetSupportedLanguage(Properties.Settings.Default.Language));

        /// <summary>Change la langue à l'exécution et la persiste.</summary>
        public static void SetLanguage(SupportedLanguage language)
        {
            ApplyLanguage(language);
            Properties.Settings.Default.Language = CurrentLanguage.ToString();
            Properties.Settings.Default.Save();
        }

        private static void ApplyLanguage(SupportedLanguage language)
        {
            try
            {
                LocalizationManager.Instance.ChangeCulture(LanguageHelper.GetCulture(language).Name);
                CurrentLanguage = language;
            }
            catch
            {
                LocalizationManager.Instance.ChangeCulture(CultureFallBackCulture.Name);
                CurrentLanguage = LanguageFallBack;
            }
        }
    }

    public static class LanguageExtensions
    {
        public static string FlagCode(this SupportedLanguage l) => LanguageHelper.GetInfo(l).FlagCode;
        public static string FlagPath(this SupportedLanguage l) => LanguageHelper.GetInfo(l).FlagPath;

        public static string DisplayName(this SupportedLanguage l)
        {
            var info = LanguageHelper.GetInfo(l);
            return AppResources.ResourceManager.GetString(info.LabelKey, LocalizationManager.Instance.CurrentCulture)
                   ?? l.ToString();
        }
    }
   
    public sealed record LanguageOption(SupportedLanguage Value, string Name, string FlagPath);

    public static class LanguageOptions
    {
        public static IReadOnlyList<LanguageOption> Build() =>
            LanguageHelper.All
                .Select(i => new LanguageOption(i.Language, i.Language.DisplayName(), i.FlagPath))
                .ToList();
    }

}