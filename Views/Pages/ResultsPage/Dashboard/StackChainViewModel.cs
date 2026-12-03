using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;
using Toltech.App.Resources.Lang;
using Toltech.App.Services;
using Toltech.App.ToltechCalculation.Resux;
using Toltech.App.ToltechCalculation.Resux.Models;
using Toltech.App.ToltechCalculation.Resux.Services;
using Toltech.App.Utilities;
using Toltech.App.ViewModels;
using static Toltech.App.Models.ModelData;

namespace Toltech.App.Views.Pages.ResultsPage.Dashboard
{
    public enum StackChainViewMode
    {
        ByLinkage,
        AllTolerances,
        ByTolerance
    }

    public partial class StackChainViewModel : BaseViewModel
    {
        private ResultsSession? _session;

        /// <summary>Collection source complète : elle n'est jamais filtrée ni supprimée.</summary>
        public ObservableCollection<ToleranceRow> ToleranceRows { get; } = new();

        /// <summary>Collection de présentation consommée par le DataGrid.</summary>
        public ObservableCollection<ToleranceRow> VisibleToleranceRows { get; } = new();

        public event Action<string>? ErrorOccurred;
        public event Action? DisplayViewChanged;

        // ------------------------- Paramètres d'affichage -------------------------

        [ObservableProperty]
        private StackChainViewMode _viewMode = StackChainViewMode.ByLinkage;

        [ObservableProperty]
        private bool _enableFilters;

        [ObservableProperty]
        private double _minContribution;

        [ObservableProperty]
        private double _minInfluence;

        partial void OnViewModeChanged(StackChainViewMode value) => ApplyDisplayModeAndFilters();
        partial void OnEnableFiltersChanged(bool value) => ApplyDisplayModeAndFilters();
        partial void OnMinContributionChanged(double value) => ApplyDisplayModeAndFilters();
        partial void OnMinInfluenceChanged(double value) => ApplyDisplayModeAndFilters();

        // ------------------------------ Session ----------------------------------

        public void SetSession(ResultsSession session)
        {
            _session = session;
            Refresh();
        }

        public void LoadFile(string path)
        {
            if (_session is null)
                return;

            if (!_session.Load(path))
            {
                ErrorOccurred?.Invoke("Fichier de résultats introuvable, vide ou invalide.");
                return;
            }

            Refresh();
        }

        #region Command

        [RelayCommand]
        private void Reload()
        {
            string? path = _session?.CurrentPath ?? ModelManager.FilePathResx;
            if (!string.IsNullOrEmpty(path))
                LoadFile(path);
        }

        [RelayCommand]
        private void ResetRow(ToleranceRow? row)
        {
            if (row is not null)
                row.Value = row.OriginalValue;
        }

        [RelayCommand]
        private void ResetAll()
        {
            // Évite N recalculs : on modifie tout, puis on recalcule une seule fois.
            _suspendValueRefresh = true;
            try
            {
                foreach (ToleranceRow row in ToleranceRows.Where(r => r.IsModified).ToList())
                    row.Value = row.OriginalValue;
            }
            finally
            {
                _suspendValueRefresh = false;
            }

            RefreshAllTotals();
            if (ViewMode == StackChainViewMode.ByTolerance)
                RefreshGroupSummaries(VisibleToleranceRows);
        }

        #endregion

        #region Construction des lignes 
        public void Refresh()
        {
            ToleranceRows.Clear();
            VisibleToleranceRows.Clear();

            if (_session?.Current is null)
            {
                DisplayViewChanged?.Invoke();
                return;
            }

            foreach (var (idReq, _) in _session.GetReqHeaders())
            {
                ResultsForReq? req = _session.GetDetail(idReq);
                if (req is null)
                    continue;

                foreach (ResultLinkage linkage in req.Linkages)
                    AddLinkageRows(req, linkage);
            }

            RefreshAllTotals();
            ApplyDisplayModeAndFilters();
        }

        private void AddLinkageRows(ResultsForReq req, ResultLinkage linkage)
        {
            if (!InfluenceCalculator.LinkageIsUsed(linkage))
                return;

            string linkageParts = $"{linkage.NameOri}  →  {linkage.NameExtre}";

            var groups = new (int Index, string Name, ToleranceTriplet? T)[]
            {
                (1, "N", linkage.N), (2, "T1", linkage.T1), (3, "T2", linkage.T2),
                (4, "Rn", linkage.Rn), (5, "RT1", linkage.RT1), (6, "RT2", linkage.RT2)
            };

            foreach (var (index, name, triplet) in groups)
            {
                if (triplet is null || !LinkagePanelMap.IsPanelAllowed(linkage.Linkage, index))
                    continue;


                Add(req, linkage, name, triplet, "Origine", linkage.NameOri, triplet.Origin);
                Add(req, linkage, name, triplet, "Intermédiaire", "Intermédiaire", triplet.Intermediate);
                Add(req, linkage, name, triplet, "Extrémité", linkage.NameExtre, triplet.Extremity);
            }

        }

        private void Add(
            ResultsForReq req,
            ResultLinkage linkage,
            string group,
            ToleranceTriplet triplet,
            string position,
            string part,
            ToleranceDefinition? tolerance)
        {
            if (tolerance is null)
                return;

            var row = new ToleranceRow(linkage, req)
            {

                Group = group,
                Position = position,
                Part = part,

                Id = tolerance.Id ?? "",
                IsDb = tolerance.IsDb,
                Name = tolerance.Name ?? "",
                Comment = tolerance.Comment ?? "",
                Value = tolerance.Value,

                InflX = triplet.InflX,
                InflY = triplet.InflY,
                InflZ = triplet.InflZ,
                Infl = triplet.Infl
            };

            row.PropertyChanged += OnRowPropertyChanged;

            // Résolution DB éventuelle ici (_resolver.Apply(row)) AVANT CaptureOriginal.
            row.CaptureOriginal();
            ToleranceRows.Add(row);
        }

        #endregion

        #region Totaux de liaison / d'exigence

        private bool _suspendValueRefresh;

        /// <summary>
        /// Édition d'une tolérance : mise à jour ciblée par notifications de propriétés.
        /// Ni reconstruction de VisibleToleranceRows, ni View.Refresh() : les groupes
        /// (Expander) conservent leur état ouvert/fermé.
        /// </summary>
        private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_suspendValueRefresh ||
                e.PropertyName != nameof(ToleranceRow.Value) ||
                sender is not ToleranceRow row)
                return;

            RefreshTotals(row.Linkage);
            RefreshRequirementTotals(row.Requirement);

            if (ViewMode == StackChainViewMode.ByTolerance)
                RefreshGroupSummaries(VisibleToleranceRows);

            // Les filtres (contribution / influence) ne sont volontairement PAS réappliqués
            // pendant l'édition : une ligne ne disparaît pas sous les doigts de l'utilisateur.
            // Ils sont réappliqués au prochain changement de filtre, de mode ou au rechargement.
        }

        private void RefreshAllTotals()
        {
            foreach (ResultLinkage? linkage in ToleranceRows.Select(r => r.Linkage).Distinct())
                RefreshTotals(linkage);

            foreach (ResultsForReq? req in ToleranceRows.Select(r => r.Requirement).Distinct())
                RefreshRequirementTotals(req);
        }

        public void RefreshTotals(ResultLinkage? linkage)
        {
            if (linkage is null)
                return;

            // Le total est calculé sur toutes les occurrences de la liaison,
            // y compris celles qui sont masquées par les filtres.
            var sameLinkage = ToleranceRows
                .Where(row => ReferenceEquals(row.Linkage, linkage))
                .ToList();

            double total = sameLinkage.Sum(row => row.Contribution);
            bool modified = sameLinkage.Any(row => row.IsModified);

            foreach (ToleranceRow row in sameLinkage)
            {
                row.TotalContribution = total;
                row.IsTotalModified = modified;
            }
        }

        public void RefreshRequirementTotals(ResultsForReq? requirement)
        {
            if (requirement is null)
                return;

            var sameReq = ToleranceRows
                .Where(row => ReferenceEquals(row.Requirement, requirement))
                .ToList();

            double total = sameReq.Sum(row => row.Contribution);

            foreach (ToleranceRow row in sameReq)
                row.RequirementTotalContribution = total;
        }

        private static void RefreshGroupSummaries(IEnumerable<ToleranceRow> rows)
        {
            // La clé ignore la pièce : seule l'identité de la tolérance compte.
            foreach (var g in rows.GroupBy(r => (r.RequirementId, r.DisplayGroupKey)))
            {
                double infl = g.Sum(r => Math.Abs(r.Infl));
                double contribution = g.Sum(r => r.Contribution);
                double value = g.First().Value;

                foreach (ToleranceRow r in g)
                    r.SetGroupSummary(infl, value, contribution);
            }
        }

        #endregion

        #region Modes et filtres d'affichage  

        private void ApplyDisplayModeAndFilters()
        {
            foreach (ToleranceRow row in ToleranceRows)
                row.SetDisplayMode(ViewMode);

            var rows = ToleranceRows.AsEnumerable();

            if (EnableFilters)
            {
                // Les deux seuils sont cumulatifs. L'influence est comparée en valeur absolue.
                double contributionThreshold = Math.Max(0, MinContribution);
                double influenceThreshold = Math.Max(0, MinInfluence);

                rows = rows.Where(row =>
                    row.Contribution >= contributionThreshold &&
                    Math.Abs(row.Infl) >= influenceThreshold);
            }

            // Seule la collection de présentation est reconstruite.
            // La collection source ToleranceRows reste intacte.
            var filteredRows = rows.ToList();

            if (ViewMode == StackChainViewMode.ByTolerance)
                RefreshGroupSummaries(filteredRows);

            VisibleToleranceRows.Clear();
            foreach (ToleranceRow row in filteredRows)
                VisibleToleranceRows.Add(row);

            DisplayViewChanged?.Invoke();
        }

        #endregion


        #region Ligne du tableau 
        /// <summary>
        /// Represents a row of tolerance data in a table, encapsulating properties related to tolerances, linkages,
        /// requirements, and their contributions. Supports grouping, display customization, and change tracking for
        /// tolerance analysis.
        /// </summary>
        public partial class ToleranceRow : ObservableObject
        {
            public bool IsByToleranceMode => _displayMode == StackChainViewMode.ByTolerance;



            public void SetGroupSummary(double infl, double value, double contribution)
            {
                GroupInfl = infl;
                GroupValue = value;
                GroupContribution = contribution;
                OnPropertyChanged(nameof(GroupInfl));
                OnPropertyChanged(nameof(GroupValue));
                OnPropertyChanged(nameof(GroupContribution));
            }

            private StackChainViewMode _displayMode = StackChainViewMode.ByLinkage;

            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(TotalContribution))]
            [NotifyPropertyChangedFor(nameof(IsModified))]
            [NotifyPropertyChangedFor(nameof(Contribution))]
            private ResultLinkage? _linkage;

            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(TotalContribution))]
            [NotifyPropertyChangedFor(nameof(IsModified))]
            [NotifyPropertyChangedFor(nameof(Contribution))]
            private ResultsForReq? _requirement;

            public ToleranceDefinition? Definition { get; init; }

            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(DisplayGroupContributionText))]
            private double _totalContribution;

            /// <summary>Somme des contributions de toutes les tolérances de l'exigence.</summary>
            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(DisplayRequirementTotalContributionText))]
            private double _requirementTotalContribution;

            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(DisplayGroupIsModified))]
            private bool _isTotalModified;

            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(IsModified))]
            [NotifyPropertyChangedFor(nameof(Contribution))]
            private double _value;

            public ToleranceRow(ResultLinkage linkage, ResultsForReq requirement)
            {
                Linkage = linkage;
                Requirement = requirement;

                // Exigence (dérivé de requirement)
                RequirementId = requirement.IdReq;
                RequirementName = requirement.NameReq;
                RequirementParts = $"{requirement.NamePart1}  →  {requirement.NamePart2}";
                RequirementDirection = $"U={requirement.CoordU}  V={requirement.CoordV}  W={requirement.CoordW}";

                // Liaison (dérivé de linkage)
                IdLinkage = linkage.IdData;
                LinkageName = linkage.NameData;
                LinkageType = linkage.Linkage;
                LinkageParts = $"{linkage.NameOri}  →  {linkage.NameExtre}";
            }

            public int RequirementId { get; init; }
            public string RequirementName { get; init; } = "";
            public string RequirementParts { get; init; } = "";
            public string RequirementDirection { get; init; } = "";

            public int IdLinkage { get; init; }
            public string LinkageName { get; init; } = "";
            public string LinkageParts { get; init; } = "";
            public Solver.Contracts.LinkageType LinkageType { get; init; }

            public string LinkageTypeLabel =>
                LocalizationManager.Instance[LinkageType.GetLocalizationKey()].ToString();

            public string Group { get; init; } = "";
            public string Position { get; init; } = "";
            public string Part { get; init; } = "";

            public string Id { get; init; } = "";
            public bool IsDb { get; init; }
            public string Name { get; init; } = "";
            public string Comment { get; init; } = "";

            public double InflX { get; init; }
            public double InflY { get; init; }
            public double InflZ { get; init; }
            public double Infl { get; init; }

            /// <summary>Clé de groupement du deuxième niveau dans le DataGrid.</summary>
            public string DisplayGroupKey { get; private set; } = "";

            public string DisplayGroupName => _displayMode switch
            {
                StackChainViewMode.ByLinkage => LinkageName,
                StackChainViewMode.AllTolerances => "Toutes les tolérances",
                StackChainViewMode.ByTolerance =>
                    string.IsNullOrWhiteSpace(Name) ? "Tolérance sans nom" : Name,
                _ => LinkageName
            };

            public string DisplayGroupTypeLabel => _displayMode switch
            {
                StackChainViewMode.ByLinkage => LinkageTypeLabel,
                StackChainViewMode.AllTolerances => "Vue globale",
                StackChainViewMode.ByTolerance => "Tolérance",
                _ => ""
            };

            public string DisplayGroupDetails => _displayMode switch
            {
                StackChainViewMode.ByLinkage => LinkageParts,
                StackChainViewMode.AllTolerances => "Toutes les liaisons",
                StackChainViewMode.ByTolerance =>
                    string.IsNullOrWhiteSpace(Id) ? "Regroupement par nom" : $"ID : {Id}",
                _ => ""
            };

            public string DisplayGroupContributionText =>
                _displayMode == StackChainViewMode.ByLinkage
                    ? TotalContribution.ToString("N3")
                    : "";

            public string DisplayRequirementTotalContributionText =>
                             RequirementTotalContribution.ToString("N3");

            public bool DisplayGroupIsModified =>
                _displayMode == StackChainViewMode.ByLinkage && IsTotalModified;

            public double OriginalValue { get; private set; }
            public bool IsModified => Math.Abs(Value - OriginalValue) > 1e-12;
            public double Contribution => Math.Abs(Infl * Value);

            public double GroupInfl { get; private set; }
            public double GroupValue { get; private set; }
            public double GroupContribution { get; private set; }

            /// <summary>
            /// Sets the display mode for the stack chain view and updates related display properties.
            /// </summary>
            public void SetDisplayMode(StackChainViewMode mode)
            {
                _displayMode = mode;

                DisplayGroupKey = mode switch
                {
                    StackChainViewMode.ByLinkage => $"LINK:{IdLinkage}",
                    StackChainViewMode.AllTolerances => "ALL_TOLERANCES",
                    StackChainViewMode.ByTolerance => GetToleranceIdentityKey(),
                    _ => $"LINK:{IdLinkage}"
                };

                OnPropertyChanged(nameof(IsByToleranceMode));
                OnPropertyChanged(nameof(DisplayGroupKey));
                OnPropertyChanged(nameof(DisplayGroupName));
                OnPropertyChanged(nameof(DisplayGroupTypeLabel));
                OnPropertyChanged(nameof(DisplayGroupDetails));
                OnPropertyChanged(nameof(DisplayGroupContributionText));
                OnPropertyChanged(nameof(DisplayGroupIsModified));
            }

            /// <summary>
            /// Groupement des tolérances par ID ou Name 
            /// </summary>
            /// <returns></returns>
            private string GetToleranceIdentityKey()
            {
                // L'ID est prioritaire. Le nom n'est utilisé qu'en l'absence d'ID.
                if (!string.IsNullOrWhiteSpace(Id) && IsDb==true)
                    return $"ID:{Id.Trim()}";

                if (!string.IsNullOrWhiteSpace(Name))
                    return $"NAME:{Name.Trim().ToUpperInvariant()}";

                // Sans ID ni nom, chaque occurrence reste dans son propre groupe.
                return $"ROW:{RuntimeHelpers.GetHashCode(this)}";
            }

            partial void OnValueChanged(double value)
            {
                OnPropertyChanged(nameof(TotalContribution));
                OnPropertyChanged(nameof(DisplayGroupContributionText));
            }

            public void CaptureOriginal()
            {
                OriginalValue = Value;
                OnPropertyChanged(nameof(IsModified));
            }
        }

        #endregion

    }
}
