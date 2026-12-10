using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Toltech.App.Models;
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

        private readonly DomainService _domainService = App.MainVM.DomainService; // TODO à injecter par le constructeur


        private ResultsSession? _session;

        /// <summary>Incrémenté à chaque Refresh : permet d'ignorer un chargement devenu obsolète.</summary>
        private int _refreshVersion;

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

        // Valeurs par défaut des filtres : source unique
        private const double DefaultMinContribution = 0.1;
        private const double DefaultMinInfluence = 0.1;

        [ObservableProperty]
        private double _minContribution = DefaultMinContribution; // TODO Parametre appli

        [ObservableProperty]
        private double _minInfluence = DefaultMinInfluence; // TODO Parametre appli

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

        #region Commandes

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

        [RelayCommand]
        private void ResetFilters()
        {
            MinContribution = DefaultMinContribution;
            MinInfluence = DefaultMinInfluence;
            EnableFilters = false;

            OnPropertyChanged(nameof(EnableFilters));
            OnPropertyChanged(nameof(MinInfluence));
            OnPropertyChanged(nameof(MinContribution));

        }


        #endregion

        #region Construction des lignes

        /// <summary>API inchangée pour les appelants : le chargement DB est asynchrone en interne.</summary>
        public void Refresh() => _ = RefreshAsync();

        private async Task RefreshAsync()
        {
            int version = ++_refreshVersion;

            try
            {
                if (_session?.Current is null)
                {
                    ToleranceRows.Clear();
                    VisibleToleranceRows.Clear();
                    DisplayViewChanged?.Invoke();
                    return;
                }

                // 1. Lecture des exigences du fichier
                var requirements = new List<ResultsForReq>();
                foreach (var (idReq, _) in _session.GetReqHeaders())
                    if (_session.GetDetail(idReq) is { } req)
                        requirements.Add(req);

                // 2. Une seule passe pour collecter les Id DB, puis lecture en base
                var dbIds = CollectDbIds(requirements);
                var dbInfo = await LoadDbInfoAsync(dbIds);

                // Un autre Refresh a démarré pendant l'attente : ce résultat est périmé
                if (version != _refreshVersion)
                    return;

                // 3. Construction hors collection (pas de scintillement pendant le chargement)
                var rows = new List<ToleranceRow>();
                foreach (var req in requirements)
                    foreach (var linkage in req.Linkages)
                        foreach (var t in EnumerateTolerances(linkage))
                            rows.Add(CreateRow(req, linkage, t.Group, t.Triplet, t.Position, t.Part, t.Tolerance, dbInfo));

                ToleranceRows.Clear();
                VisibleToleranceRows.Clear();
                foreach (var row in rows)
                    ToleranceRows.Add(row);

                RefreshAllTotals();
                ApplyDisplayModeAndFilters(forceRebuild: true);
            }
            catch (Exception ex)
            {
                // Appelé en « fire and forget » : sans ce catch, l'exception serait perdue
                Debug.WriteLine($"[StackChainVM] RefreshAsync : {ex}");
                ErrorOccurred?.Invoke($"Erreur lors du chargement des tolérances : {ex.Message}");
            }
        }

        /// <summary>Vrai si la tolérance vient de la base avec un Id valide (non vide, numérique, ≠ 0).</summary>
        private static bool TryGetDbId(ToleranceDefinition t, out int dbId)
        {
            dbId = 0;
            return t.IsDb
                && !string.IsNullOrWhiteSpace(t.Id)
                && int.TryParse(t.Id.Trim(), out dbId)
                && dbId != 0;
        }

        private static List<int> CollectDbIds(IEnumerable<ResultsForReq> requirements)
        {
            var ids = new HashSet<int>();

            foreach (var req in requirements)
                foreach (var linkage in req.Linkages)
                    foreach (var t in EnumerateTolerances(linkage))
                        if (TryGetDbId(t.Tolerance, out int id))
                            ids.Add(id);

            return ids.ToList();
        }

        private static IEnumerable<(string Group, ToleranceTriplet Triplet, string Position, string Part, ToleranceDefinition Tolerance)>
            EnumerateTolerances(ResultLinkage linkage)
        {
            if (!InfluenceCalculator.LinkageIsUsed(linkage))
                yield break;

            var groups = new (int Index, string Name, ToleranceTriplet? T)[]
            {
                (1, "N", linkage.N), (2, "T1", linkage.T1), (3, "T2", linkage.T2),
                (4, "Rn", linkage.Rn), (5, "RT1", linkage.RT1), (6, "RT2", linkage.RT2)
            };

            foreach (var (index, name, triplet) in groups)
            {
                if (triplet is null || !LinkagePanelMap.IsPanelAllowed(linkage.Linkage, index))
                    continue;

                if (triplet.Origin is { } o) yield return (name, triplet, "Origine", linkage.NameOri, o);
                if (triplet.Intermediate is { } i) yield return (name, triplet, "Intermédiaire", "Intermédiaire", i);
                if (triplet.Extremity is { } e) yield return (name, triplet, "Extrémité", linkage.NameExtre, e);
            }
        }

        private async Task<IReadOnlyDictionary<int, ToleranceDbInfo>> LoadDbInfoAsync(IReadOnlyCollection<int> ids)
        {
            var info = new Dictionary<int, ToleranceDbInfo>();
            if (ids.Count == 0)
                return info;

            bool anyError = false;

            // Séquentiel : peu d'Id distincts, et pas d'accès concurrents à la même connexion.
            foreach (int id in ids)
            {
                try
                {
                    Tolerance? tol = await _domainService.GetToleranceByIdAsync(id);
                    if (tol is null)
                        continue;   // Id inconnu en base : on garde les valeurs du fichier

                    info[id] = ToleranceDbInfo.From(tol);
                }
                catch (Exception ex)
                {
                    anyError = true;
                    Debug.WriteLine($"[StackChainVM] Lecture DB tolérance {id} : {ex}");
                }
            }

            if (anyError)
                ErrorOccurred?.Invoke("Certaines tolérances n'ont pas pu être lues en base : les valeurs du fichier sont conservées pour celles-ci.");

            return info;
        }

        private ToleranceRow CreateRow(
            ResultsForReq req,
            ResultLinkage linkage,
            string group,
            ToleranceTriplet triplet,
            string position,
            string part,
            ToleranceDefinition tolerance,
            IReadOnlyDictionary<int, ToleranceDbInfo> dbInfo)
        {
            string name = tolerance.Name ?? "";
            string comment = tolerance.Comment ?? "";
            double toleranceValue = tolerance.Value;

            // IsDb et Id valide (≠ 0) : la base fait foi
            if (TryGetDbId(tolerance, out int dbId) && dbInfo.TryGetValue(dbId, out var dbTol))
            {
                if (!string.IsNullOrWhiteSpace(dbTol.Name))
                    name = dbTol.Name;
                toleranceValue = dbTol.Value;
                comment = dbTol.Comment;

            }

            var row = new ToleranceRow(linkage, req)
            {
                Group = group,
                Position = position,
                Part = part,

                Id = tolerance.Id ?? "",
                IsDb = tolerance.IsDb,
                Name = name,
                Comment = comment,
                Value = toleranceValue,

                InflX = triplet.InflX,
                InflY = triplet.InflY,
                InflZ = triplet.InflZ,
                Infl = triplet.Infl
            };

            row.PropertyChanged += OnRowPropertyChanged;
            row.CaptureOriginal();
            return row;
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
            RefreshRequirementTotals(row.Requirement);   // met aussi à jour ContributionPercent de toute l'exigence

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

            // RequirementTotalContribution notifie ContributionPercent : toutes les barres se redessinent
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

        private StackChainViewMode? _appliedMode;

        private void ApplyDisplayModeAndFilters(bool forceRebuild = false)
        {
            foreach (ToleranceRow row in ToleranceRows)
                row.SetDisplayMode(ViewMode);

            var rows = ToleranceRows.AsEnumerable();

            if (EnableFilters)
            {
                double contributionThreshold = Math.Max(0, MinContribution);
                double influenceThreshold = Math.Max(0, MinInfluence);

                rows = rows.Where(row =>
                    row.Contribution >= contributionThreshold &&
                    Math.Abs(row.Infl) >= influenceThreshold);
            }

            var filteredRows = rows.ToList();

            if (ViewMode == StackChainViewMode.ByTolerance)
                RefreshGroupSummaries(filteredRows);

            // Changement de mode : les clés de groupe changent, il faut reconstruire (les groupes sont différents).
            // Simple changement de filtre : on met à jour la collection sur place, les groupes survivent.
            bool rebuild = forceRebuild || _appliedMode != ViewMode;
            _appliedMode = ViewMode;

            if (rebuild)
            {
                VisibleToleranceRows.Clear();
                foreach (ToleranceRow row in filteredRows)
                    VisibleToleranceRows.Add(row);

                DisplayViewChanged?.Invoke();
            }
            else
            {
                SyncVisibleRows(VisibleToleranceRows, filteredRows);
            }
        }

        /// <summary>Aligne la collection affichée sur la liste voulue sans la vider.</summary>
        private static void SyncVisibleRows(ObservableCollection<ToleranceRow> target, IReadOnlyList<ToleranceRow> desired)
        {
            var desiredSet = new HashSet<ToleranceRow>(desired);

            // 1. Retire ce qui ne passe plus le filtre
            for (int i = target.Count - 1; i >= 0; i--)
                if (!desiredSet.Contains(target[i]))
                    target.RemoveAt(i);

            // 2. Insère ce qui revient, en conservant l'ordre
            for (int i = 0; i < desired.Count; i++)
            {
                if (i < target.Count && ReferenceEquals(target[i], desired[i]))
                    continue;

                int current = target.IndexOf(desired[i]);
                if (current >= 0) target.Move(current, i);
                else target.Insert(i, desired[i]);
            }
        }
        #endregion

        #region Ligne du tableau

        /// <summary>
        /// Ligne de données de tolérance : liaison, exigence, contributions, regroupements d'affichage
        /// et suivi des modifications.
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
            [NotifyPropertyChangedFor(nameof(WcStatus))]
            [NotifyPropertyChangedFor(nameof(StatStatus))]
            [NotifyPropertyChangedFor(nameof(ContributionPercent))]
            private double _requirementTotalContribution;

            /// <summary>Part de cette tolérance dans la somme des contributions de l'exigence (0 à 100).</summary>
            public double ContributionPercent =>
                RequirementTotalContribution > 0
                    ? Contribution / RequirementTotalContribution * 100.0
                    : 0.0;

            public enum TargetStatus { None, Ok, Exceeded }

            /// <summary>Compare la somme des contributions (worst case) à l'objectif.</summary>
            public TargetStatus WcStatus =>
                TargetWC <= 0 ? TargetStatus.None
                : RequirementTotalContribution <= TargetWC ? TargetStatus.Ok
                : TargetStatus.Exceeded;

            public TargetStatus StatStatus =>
                TargetStat <= 0 ? TargetStatus.None
                : RequirementTotalContribution <= TargetStat ? TargetStatus.Ok
                : TargetStatus.Exceeded;

            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(DisplayGroupIsModified))]
            private bool _isTotalModified;

            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(IsModified))]
            [NotifyPropertyChangedFor(nameof(Contribution))]
            [NotifyPropertyChangedFor(nameof(ContributionPercent))]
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
                TargetWC = requirement.TargetWC;
                TargetStat = requirement.TargetStat;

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
            public double TargetWC { get; init; } = 0;
            public double TargetStat { get; init; } = 0;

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

            /// <summary>Définit le mode d'affichage et met à jour les propriétés de regroupement.</summary>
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

            /// <summary>Groupement des tolérances par Id DB valide, sinon par nom.</summary>
            private string GetToleranceIdentityKey()
            {
                // Même règle que la résolution DB : IsDb, Id numérique et ≠ 0.
                // Un Id "0" ne doit pas regrouper toutes les tolérances sous la même clé.
                if (IsDb && int.TryParse(Id?.Trim(), out int dbId) && dbId != 0)
                    return $"ID:{dbId}";

                if (!string.IsNullOrWhiteSpace(Name))
                    return $"NAME:{Name.Trim().ToUpperInvariant()}";

                // Sans Id valide ni nom, chaque occurrence reste dans son propre groupe.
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

    /// <summary>Données d'une tolérance lues en base, utilisées pour surcharger celles du fichier de résultats.</summary>
    public sealed record ToleranceDbInfo(string Name, double Value, string Comment)
    {
        /// <summary>Seul endroit qui connaît le mapping Tolerance (DB) → ToleranceDbInfo.</summary>
        public static ToleranceDbInfo From(Tolerance tol) => new(
            Name: tol.Name ?? "",
            Value: tol.Tol,
            Comment: tol.Description ?? "");
    }

}