using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Messaging;
using Toltech.App.Models;
using Toltech.App.Properties;
using Toltech.App.Services;
using Toltech.App.Services.Logging;
using Toltech.App.Services.Notification;
using Toltech.App.Utilities;
using Toltech.App.Views.Controls.TreeView;
using static Toltech.App.Models.NodesDefinition;

using static Toltech.App.Utilities.TreeNodeService;
using TtCore = Toltech.App.ViewModels;

namespace Toltech.App.ViewModels
{
    /// <summary>
    /// ViewModel dédié à la gestion des exigences ("Requirements").
    /// Encapsule la logique métier et les opérations CRUD associées.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Ce ViewModel est responsable de la création, la suppression, la modification et
    /// le rechargement des exigences stockées en base SQLite via<see cref="DatabaseService"/>.
    /// </para>
    /// <para>
    /// Il est instancié et piloté par le <see cref="MainViewModel"/>,
    /// auquel il délègue l’affichage des notifications UI globales.
    /// </para>
    /// </remarks>
    public class RequirementsViewModel : BaseViewModel
    {
        #region Fields
        private readonly MainViewModel _mainVM;
        public MainViewModel MainVM => _mainVM;
        private readonly DomainService _domainService;
        public ObservableCollection<Part> Parts => MainVM.Parts;
        public TreeViewAreaV3ViewModel TreeVM { get; }
        private readonly INotificationService _notificationService;
        private readonly ILoggerService _logger;
        private readonly UiSettingsService _uiSettings;
        #endregion

        #region Collections
        public ObservableCollection<Requirements> Requirements { get; } = new();
        public ListCollectionView FilteredRequirements { get; }
        public ListCollectionView AllRequirements { get; }
        #endregion

        #region Commands
        public ICommand LoadCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand SaveUniqueCommand { get; }
        public ICommand RemoveUniqueCommand { get; }
        public ICommand ClearPanelCommand { get; }
        public ICommand CreateRequirementCommand { get; }
        public ICommand DeleteRequirementCommand { get; }

        #endregion

        #region Properties

        #region Binding from MainVM
        public int NumberOfParts => MainVM.NumberOfParts;
        public int NumberOfReq => MainVM.NumberOfReq;

        private void OnMainVMPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.NumberOfParts):
                case nameof(MainViewModel.NumberOfReq):
                    OnPropertyChanged(e.PropertyName);
                    break;
            }
        }
        #endregion

        private Requirements _selectedRequirement;
        public Requirements SelectedRequirement
        {
            get => _selectedRequirement;
            set
            {
                if (!Equals(_selectedRequirement, value))
                {
                    _selectedRequirement = value;
                    OnPropertyChanged(nameof(SelectedRequirement));
                    (RemoveUniqueCommand as TtCore.RelayCommand)?.RaiseCanExecuteChanged();
                }
            }
        }

        private NodesDefinition _currentFolderNode;
        public NodesDefinition CurrentFolderNode
        {
            get => _currentFolderNode;
            set
            {
                if (_currentFolderNode != value)
                {
                    _currentFolderNode = value;
                    OnPropertyChanged(nameof(CurrentFolderNode));
                }
            }
        }

        private string _currentFolder;
        public string CurrentFolder
        {
            get => _currentFolder;
            set
            {
                if (_currentFolder != value)
                {
                    _currentFolder = value;
                    OnPropertyChanged(nameof(CurrentFolder));
                }
            }
        }

        private int? _currentFolderId;
        public int? CurrentFolderId
        {
            get => _currentFolderId;
            set
            {
                if (_currentFolderId != value)
                {
                    _currentFolderId = value;
                    OnPropertyChanged(nameof(CurrentFolderId));
                }
            }
        }

        private bool _isCreating;
        public bool IsCreating
        {
            get => _isCreating;
            set
            {
                _isCreating = value;
                OnPropertyChanged();
            }
        }

        #region Eyes 
        private bool GetEye(string key) => _uiSettings.IsPanelExpanded(key);

        private void SetEye(string key, bool value, string rowHeightProperty = null, string eyeProperty = null)
        {
            if (_uiSettings.IsPanelExpanded(key) == value)
                return;

            _uiSettings.SetPanelExpanded(key, value);

            OnPropertyChanged(eyeProperty); // propriété Eye
            OnPropertyChanged(rowHeightProperty); // RowXHeight

            _ = _uiSettings.SaveAsync();
        }

        public bool IsEyeVisible1
        {
            get => GetEye("Req_Eye1");
            set => SetEye("Req_Eye1", value, nameof(Row1Height), nameof(IsEyeVisible1));
        }

        public bool IsEyeVisible2
        {
            get => GetEye("Req_Eye2");
            set => SetEye("Req_Eye2", value, nameof(Row2Height), nameof(IsEyeVisible2));
        }

        public bool IsEyeVisible3
        {
            get => GetEye("Req_Eye3");
            set => SetEye("Req_Eye3", value, nameof(Row3Height), nameof(IsEyeVisible3));
        }

        public bool IsEyeVisible4
        {
            get => GetEye("Req_Eye4");
            set => SetEye("Req_Eye4", value, nameof(Row4Height), nameof(IsEyeVisible4));
        }


        public GridLength Row1Height => IsEyeVisible1 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        public GridLength Row2Height => IsEyeVisible2 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        public GridLength Row3Height => IsEyeVisible3 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        public GridLength Row4Height => IsEyeVisible4 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        #endregion

        #endregion

        #region Constructor

        public RequirementsViewModel(MainViewModel mainVM, DomainService domainService)
        {
            _domainService = domainService;
            _mainVM = mainVM;
            _notificationService = App.NotificationService;
            _uiSettings = App.UiSettings;

            FilteredRequirements = new ListCollectionView(Requirements);
            FilteredRequirements.Filter = FilterRequirement;

            AllRequirements = new ListCollectionView(Requirements);

            #region Commandes
            LoadCommand = new TtCore.AsyncRelayCommand(() => LoadAsync());
            SaveCommand = new TtCore.AsyncRelayCommand(
                SaveAllReqAsync,
                () => Requirements.Any(r => r.IsDirty && !r.IsSaving)
            );

            // Commandes qui agissent sur un objet Requirements
            RemoveUniqueCommand = new TtCore.AsyncRelayCommand<Requirements>(RemoveUniqueAsync);
            SaveUniqueCommand = new TtCore.AsyncRelayCommand<Requirements>(SaveUniqueAsync);
            ClearPanelCommand = new TtCore.RelayCommand<Requirements>(ClearPanel);

            // Commandes sans paramètre
            CreateRequirementCommand = new TtCore.AsyncRelayCommand(CreateRequirementAsync, () => !IsCreating);
            DeleteRequirementCommand = new TtCore.AsyncRelayCommand(DeleteRequirementAsync);
            #endregion

            #region Messaging
            Messenger.Register<RequirementsViewModel, ModelOpenedMessage>(
                this, static (r, m) => r.OnModelOpened(m));

            Messenger.Register<RequirementsViewModel, RequirementChangedMessage>(
                this, static (r, m) => r.OnRequirementChanged(m));

            Messenger.Register<RequirementsViewModel, NodeDoubleClickedMessage>(
                this, static (r, m) => r.OnNodeDoubleClicked(m));

            Messenger.Register<RequirementsViewModel, NodeDragDropMessage>(
                this, static (r, m) => r.OnNodeDragDrop(m));

            Messenger.Register<RequirementsViewModel, NodeChangedMessage>(
                this, static (r, m) => r.OnNodeChanged(m));
            #endregion

            _mainVM.PropertyChanged += OnMainVMPropertyChanged;
        }

        #endregion

        #region Entrées : messages reçus  

        private void OnRequirementChanged(RequirementChangedMessage m)
            => OnUi(() => ApplyRequirementChange(m.Operation, m.ReqIds, m.Entities));

        private void OnModelOpened(ModelOpenedMessage m)
            => RunSafeAsync(ReloadSafe, nameof(OnModelOpened));

        private void OnNodeDoubleClicked(NodeDoubleClickedMessage m)
        {
            if (m.Type != NodeType.RequirementNode)
                return;

            RunSafeAsync(() => RefreshFromNodeReqAsync(m.IdNode), nameof(OnNodeDoubleClicked));
        }

        private void OnNodeDragDrop(NodeDragDropMessage m)
        {
            if (m.RequirementSourceNodes.Count == 0 || _currentFolderNode is null)
                return;

            RunSafeAsync(() => RefreshFromNodeReqAsync(_currentFolderNode.Id), nameof(OnNodeDragDrop));
        }

        private void OnNodeChanged(NodeChangedMessage m)
        {
            if (m.Type != NodeType.RequirementNode)
                return;

            RunSafeAsync(() => SyncRequirementFromNodeAsync(m), nameof(OnNodeChanged));
        }

        private async Task SyncRequirementFromNodeAsync(NodeChangedMessage m)
        {
            if (m.Operation == CrudOperation.Deleted)
            {
                OnUi(() => ApplyRequirementChange(m.Operation, [m.LinkedOriginalId], null));
                return;
            }

            var updated = await _domainService.GetReqByIdAsync(m.LinkedOriginalId);
            if (updated == null)
                return;

            OnUi(() => ApplyRequirementChange(m.Operation, [m.LinkedOriginalId], [updated.Value]));
        }

        #endregion

        #region Dossier courant : filtre et ordre issus de l'arbre

        // null = aucun dossier sélectionné (tout afficher) ; vide = dossier sans exigence (rien afficher)
        private HashSet<int>? _treeFilterIds;
        private RequirementIdOrderComparer? _treeComparer;   // reconstruit seulement quand le dossier change

        private bool HasTreeFilter => _treeFilterIds is not null;
        private bool ContainsReq(int id) => _treeFilterIds?.Contains(id) ?? false;

        private Task RefreshFromNodeReqAsync(int nodeId)
            => RefreshAsync(() => MainVM.TreeNodeService.GetFolderRequirementsAsync(nodeId));

        private async Task RefreshAsync(Func<Task<FolderRequirementsResult?>> query)
        {
            var result = await query();
            if (result is null)
                return;

            ApplyFolderResult(result);
        }

        private void ApplyFolderResult(FolderRequirementsResult result) => OnUi(() =>
        {
            _treeFilterIds = new HashSet<int>(result.RequirementIds);
            _treeComparer = new RequirementIdOrderComparer(result.RequirementIds);   // ordre de l'arbre

            CurrentFolderNode = result.FolderNode;
            CurrentFolder = result.FolderNode.NodeName;
            CurrentFolderId = result.FolderNode.Id;

            ApplyFilterAndSort();
        });

        #endregion

        #region Vue filtrée : modes d'affichage, recherche, tri

        public enum RequirementViewMode { All, TreeOnly, SearchOnly }

        public IReadOnlyList<RequirementViewMode> ViewModes { get; }
            = Enum.GetValues(typeof(RequirementViewMode))
                  .Cast<RequirementViewMode>()
                  .ToList();

        private RequirementViewMode _viewMode = RequirementViewMode.TreeOnly;
        public RequirementViewMode ViewMode
        {
            get => _viewMode;
            set
            {
                if (_viewMode == value) return;

                _viewMode = value;
                OnPropertyChanged();
                ApplyFilterAndSort();
            }
        }

        private string _searchText = string.Empty;
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText == value) return;

                _searchText = value;
                OnPropertyChanged();
                ApplyFilterAndSort();
            }
        }

        private bool FilterRequirement(object obj)
            => obj is Requirements req && ComputeVisibility(req);

        private bool ComputeVisibility(Requirements req) => ViewMode switch
        {
            RequirementViewMode.All => true,

            RequirementViewMode.TreeOnly =>
                !HasTreeFilter || ContainsReq(req.Id_req),

            RequirementViewMode.SearchOnly =>
                string.IsNullOrWhiteSpace(_searchText)
                || (req.NameReq?.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ?? false)
                || (req.Commentaire?.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ?? false),

            _ => true
        };

        private void ApplyFilterAndSort() => OnUi(() =>
        {
            // Le tri de l'arbre n'a de sens que dans la vue « arbre »
            FilteredRequirements.CustomSort =
                ViewMode == RequirementViewMode.TreeOnly && HasTreeFilter
                    ? _treeComparer
                    : null;

            RefreshFilteredView();   // nécessaire : le résultat du prédicat a pu changer
        });

        /// <summary>Unique point de rafraîchissement de la vue filtrée.</summary>
        private void RefreshFilteredView()
        {
            // Refresh() lève une InvalidOperationException si une ligne du DataGrid est en cours d'édition
            if (!FilteredRequirements.IsEditingItem && !FilteredRequirements.IsAddingNew)
                FilteredRequirements.Refresh();
        }

        #endregion

        #region Données : alignement de Requirements et chargement

        private CancellationTokenSource? _reloadCts;

        private async Task ReloadSafe()
        {
            var cts = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref _reloadCts, cts);
            previous?.Cancel();
            previous?.Dispose();

            try
            {
                await Task.Delay(100, cts.Token);
                await LoadAsync(cts.Token);
            }
            catch (OperationCanceledException) { }   // couvre aussi TaskCanceledException
        }

        public async Task LoadAsync(CancellationToken token = default)
        {
            Debug.WriteLine("[RequirementsViewModel] - LoadAsync()");

            token.ThrowIfCancellationRequested();

            var loadResult = await _domainService.LoadAllRequirementsAsync();
            if (loadResult.IsFailure)
            {
                HandleError(loadResult);
                return;
            }
            token.ThrowIfCancellationRequested();

            OnUi(() => SyncCollection(loadResult.Value));

            if (CurrentFolderNode is not null)
                await RefreshFromNodeReqAsync(CurrentFolderNode.Id);   // réapplique le filtre du dossier courant
            else
                ApplyFilterAndSort();
        }

        /// <summary>
        /// Applique un changement reçu (message du service ou nœud de l'arbre) sur Requirements.
        /// À appeler sur le thread UI : la lecture de Requirements et son application se font dans le même tour,
        /// donc aucun autre message ne peut s'intercaler.
        /// </summary>
        private void ApplyRequirementChange(
            CrudOperation operation,
            IReadOnlyList<int> ids,
            IReadOnlyList<Requirements>? entities)
        {
            var source = Requirements.ToList();   // état actuel + changement reçu = nouvelle source

            if (operation == CrudOperation.Deleted)
            {
                source.RemoveAll(r => ids.Contains(r.Id_req));
            }
            else if (entities is not null)
            {
                foreach (var e in entities)
                {
                    var index = source.FindIndex(r => r.Id_req == e.Id_req);
                    if (index >= 0) source[index] = e;   // sera copiée dans l'élément existant
                    else source.Add(e);
                }
            }
            else
            {
                return;   // ids seulement : rien à appliquer
            }

            SyncCollection(source);
            RefreshFilteredView();   // un Updated peut changer ce que filtrent NameReq / Commentaire
        }

        /// <summary>
        /// Aligne Requirements (et la sélection) sur la source : insertion, mise à jour en place, ordre, suppression.
        /// Sert au chargement complet comme aux changements incrémentaux. À appeler sur le thread UI.
        /// </summary>
        private void SyncCollection(List<Requirements> source)
        {
            var dupes = Requirements.GroupBy(r => r.Id_req).Where(g => g.Count() > 1);
            if (dupes.Any()) Debug.WriteLine($"[DUPE] {string.Join(", ", dupes.Select(g => g.Key))}");

            // Mise à jour ou insertion
            for (int i = 0; i < source.Count; i++)
            {
                var incoming = source[i];

                // Chercher par Id, pas par référence
                int current = -1;
                for (int j = 0; j < Requirements.Count; j++)
                {
                    if (Requirements[j].Id_req == incoming.Id_req)
                    {
                        current = j;
                        break;
                    }
                }

                if (current == -1)
                {
                    Requirements.Insert(i, incoming);              // nouvel élément
                    continue;
                }

                var existing = Requirements[current];

                // Même instance : rien à copier (une copie sur soi-même pourrait effacer IsDirty)
                if (!ReferenceEquals(existing, incoming))
                {
                    if (existing.IsDirty && !existing.IsSaving)
                    {
                        existing.MarkOutOfSync();                  // modifications locales : on ne les écrase pas
                    }
                    else
                    {
                        existing.LoadFromDb(incoming);             // garde le même objet (et donc les bindings)
                        existing.ClearDirty();                     // inutile si LoadFromDb le fait déjà
                    }
                }

                if (current != i)
                    Requirements.Move(current, i);
            }

            // Suppression des éléments absents de la source
            var sourceIds = new HashSet<int>(source.Select(r => r.Id_req));
            for (int i = Requirements.Count - 1; i >= 0; i--)
            {
                var item = Requirements[i];
                if (sourceIds.Contains(item.Id_req))
                    continue;

                if (ReferenceEquals(SelectedRequirement, item))
                    SelectedRequirement = null;                    // ne pas garder une sélection sur un élément retiré

                Requirements.RemoveAt(i);
            }
        }

        #endregion

        #region Utilitaires

        // Si BaseViewModel définit déjà OnUi et RunSafeAsync (protected), supprime ces deux méthodes.

        private static void OnUi(Action action)
        {
            var dispatcher = Application.Current.Dispatcher;
            if (dispatcher.CheckAccess()) action();   // synchrone si on est déjà sur le thread UI
            else dispatcher.Invoke(action);
        }

        // Les messages sont synchrones : on lance le travail async ici,
        // et on empêche toute exception de remonter (un async void non géré plante l'application).
        private async void RunSafeAsync(Func<Task> action, string context)
        {
            try { await action(); }
            catch (Exception ex) { Debug.WriteLine($"[ReqVM] {context} : {ex}"); }
        }

        #endregion

        #region CRUD Helpers
        public async Task DeleteRequirementAsync()
        {
            MessageBox.Show("Fonction à créer");
        }


        public Task SaveAllReqAsync()
            => SaveAsync(
                Requirements.Where(r => r.IsDirty).ToList(),
                "Données sauvegardées pour les exigences.");

        private async Task SaveAsync(IReadOnlyList<Requirements> items, string successMessage, bool onlyDirty = true)
        {
            // !IsSaving évite un double envoi (double clic, sauvegarde unique pendant une sauvegarde globale)
            var toSave = items.Where(r => !r.IsSaving && (!onlyDirty || r.IsDirty)).ToList();
            if (toSave.Count == 0)
                return;

            Debug.WriteLine($"[ReqVM] SaveAsync() : {toSave.Count} exigence(s)");

            foreach (var r in toSave)
                r.MarkSaving();
            CommandManager.InvalidateRequerySuggested();

            try
            {
                var result = await _domainService.SaveRequirementsAsync(toSave);
                if (result.IsFailure)
                {
                    HandleError(result);
                    return;
                }

                // Le service a publié RequirementChangedMessage(Updated, ...) : Requirements est déjà à jour.
                foreach (var r in toSave)
                    r.ClearDirty();

                _ = _notificationService.ShowNotifAsync(successMessage);
            }
            finally
            {
                foreach (var r in toSave)
                    r.ClearSaving();
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public async Task DeleteRequirementByIdAsync(int? idReq)
        {

            var reqToDelete = await _domainService.GetReqByIdAsync(idReq);
            if (reqToDelete.IsFailure)
            {
                HandleError(reqToDelete);
                return;
            }

            if (!_dialog.Confirm($"Voulez-vous supprimer l'exigence {reqToDelete.Value.NameReq}"))
                return;

            var deleteResult = await _domainService.DeleteRequirementAsync(reqToDelete.Value);
            if (deleteResult.IsFailure)
            {
                HandleError(deleteResult);
                return;
            }
        }

        // 
        public async Task CreateRequirementAsync()
        {
            Debug.WriteLine("[RequirementsViewModel] - CreateRequirementAsync()");

            if (IsCreating)
                return;

            try
            {
                IsCreating = true;

                var result = await _domainService.CreateRequirementAsync(/* ... */);
                if (result.IsFailure) { HandleError(result); return; }

                // Le service a publié Added : la ligne est déjà dans Requirements.
                var id = result.Value.Id_req;
                _treeFilterIds?.Add(id);                 // visible dans la vue courante
                FilteredRequirements.Refresh();
                SelectedRequirement = Requirements.FirstOrDefault(r => r.Id_req == id);

            }
            finally
            {
                IsCreating = false;
            }
        }

        #region Panel Button Function
        public Task SaveUniqueAsync(Requirements req)
            => req is null
                ? Task.CompletedTask
                : SaveAsync(
                    new[] { req },
                    $"Données sauvegardées pour l'exigence {req.NameReq}.",
                    onlyDirty: false);   // comme avant : sauvegarde même si l'exigence n'est pas marquée modifiée


        private async Task RemoveUniqueAsync(Requirements reqToDelete)
        {
            bool confirm = _dialog.Confirm(
                $"Voulez-vous supprimer l'exigence '{reqToDelete.NameReq}' ?");

            if (!confirm)
                return;

            var removeResult = await _domainService.DeleteRequirementAsync(reqToDelete);
            if (removeResult.IsFailure)
            {
                HandleError(removeResult);
                return;
            }
        }

        private void ClearPanel(Requirements req)
        {
            Debug.WriteLine("RequirementsViewModel - ClearPanel(Requirements req)");

            if (req == null) return;
            req.NameReq = string.Empty;
            req.PartReq1Id = 0;
            req.PartReq2Id = 0;
            req.NameTolOri = string.Empty;
            req.NameTolExtre = string.Empty;
            req.Description1 = string.Empty;
            req.Description2 = string.Empty;
            req.tol2 = 0;
            req.CoordX = 0;
            req.CoordY = 0;
            req.CoordZ = 0;
            req.CoordU = 0;
            req.CoordV = 1;
            req.CoordW = 0;
            req.Commentaire = string.Empty;
        }

        #endregion

        #endregion

        #region CheckBox Handling
        //private void SubscribeToRequirement(Requirements req)
        //{
        //    req.PropertyChanged += (s, e) =>
        //    {
        //        if (e.PropertyName == nameof(req.CheckBox1) || e.PropertyName == nameof(req.CheckBox2))
        //        {
        //            var r = s as Requirements;
        //            if (r == null) return;
        //            _ = HandleCheckBoxChangedAsync(r);
        //        }
        //    };
        //}

        //private async Task HandleCheckBoxChangedAsync(Requirements r)
        //{
        //    if (r.CheckBox1)
        //    {
        //        var tolerance1 = await DatabaseService.ActiveInstance.GetTolerancesByIdAsync(r.Id_tol1);
        //        if (tolerance1 != null)
        //            r.SetCalculatedTol1(tolerance1.tolInt);
        //    }
        //    else
        //    {
        //        r.SetCalculatedTol1(r.tol1);
        //    }

        //    if (r.CheckBox2)
        //    {
        //        var tolerance2 = await DatabaseService.ActiveInstance.GetTolerancesByIdAsync(r.Id_tol2);
        //        if (tolerance2 != null)
        //            r.SetCalculatedTol2(tolerance2.tolInt);
        //    }
        //    else
        //    {
        //        r.SetCalculatedTol2(r.tol2);
        //    }
        //}
        #endregion


    }
}
