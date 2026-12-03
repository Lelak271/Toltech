using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Toltech.App.FrontEnd.Controls;
using Toltech.App.Models;
using Toltech.App.Properties;
using Toltech.App.Services;
using Toltech.App.Services.Notification;
using Toltech.App.Utilities;
using Toltech.App.Views.Controls.TreeView;
using Toltech.Solver.Contracts;
using Wpf.Ui.Controls;
using static Toltech.App.FrontEnd.Controls.TemplateCreateWindow;
using static Toltech.App.Models.NodesDefinition;
using TtCore = Toltech.App.ViewModels;

namespace Toltech.App.ViewModels
{
    public partial class DatasViewModel : BaseViewModel
    {
        #region Template Isostatic Linkages

        public record TemplateOption(DomainService.LinkagesTemplate Template, SymbolRegular Icon, string Label);

        public IReadOnlyList<TemplateOption> TemplateOptions { get; } =
        [
            new(DomainService.LinkagesTemplate.SixContacts,           SymbolRegular.Cube24,       "6 contacts"),
            new(DomainService.LinkagesTemplate.PlaneLinePoint,        SymbolRegular.Grid24,       "Plan / Ligne / Point"),
            new(DomainService.LinkagesTemplate.PlaneCentringLocating, SymbolRegular.Target24,     "Plan / Centrage / Orientation"),
            new(DomainService.LinkagesTemplate.DoubleLA,              SymbolRegular.Link24,       "Double linéaire annulaire"),
            new(DomainService.LinkagesTemplate.Encastrement,          SymbolRegular.LockClosed24, "Encastrement"),
        ];

        [ObservableProperty]
        private TemplateOption _selectedTemplate = null!;


        [RelayCommand]
        private void SelectTemplate(TemplateOption option)
        {
            if (option is null)
                return;

            SelectedTemplate = option;
            OnPropertyChanged(nameof(SelectedTemplate));
        }

        [RelayCommand]
        private async Task CreatePart()
        {
            var dlg = new TemplateCreateWindow(TemplateCreateWindowType.Part, null);

            if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.EnteredName))
                return;

            var result = await _domainService.CreatePartAndIsoTemplateAsync(dlg.EnteredName, SelectedTemplate.Template);
            if (result.IsFailure)
            {
                HandleError(result);
                return;
            }

            SelectedPartId = result.Value.Part.Id;
        }


        public static IReadOnlyList<LinkageTypeItem> LinkageOptions { get; } =
            LinkageTypeExtensions.GetAvailableItems();

        // Génère SelectedLinkage (mémorisé tant que l'application tourne)
        [ObservableProperty]
        private LinkageTypeItem _selectedLinkage = LinkageOptions?.FirstOrDefault(
                               x => x.Type == LinkageType.PointContact);

        [RelayCommand]
        private void SelectLinkage(LinkageTypeItem option)
        {
            if (option is null)
                return;

            SelectedLinkage = option;
            OnPropertyChanged(nameof(SelectedLinkage));
            Debug.WriteLine($"SelectLinkage -> {option.Label} (VM #{GetHashCode()})");
        }
        #endregion

        #region Fields

        private readonly MainViewModel _mainVM;
        public MainViewModel MainVM => _mainVM;
        public ObservableCollection<Part> Parts => MainVM.Parts;
        public Part ActivePart => Parts?.FirstOrDefault(p => p.Id == SelectedPartId);
        public Part FixPart => Parts?.FirstOrDefault(p => p.IsFixed == true);
        public TreeViewAreaV3ViewModel TreeVM { get; }
        private readonly INotificationService _notificationService;
        private readonly DomainService _domainService;
        private readonly UiSettingsService _uiSettings;


        #endregion

        #region Collections
        public ObservableCollection<ModelData> Datas { get; } = new ObservableCollection<ModelData>();

        #endregion

        #region Commands
        public ICommand LoadCommand { get; }
        public ICommand ShowWindowDeletePartCommand { get; }
        public ICommand DeletePartCommand { get; }
        public ICommand CheckIsoPartCommand { get; }
        public ICommand SaveAllCommand { get; }
        public ICommand FocusDataByPartIdCommand { get; }


        // Command Lateral Buttons
        public ICommand DeletePanelCommand { get; }
        public ICommand ClearPanelCommand { get; }
        public ICommand SavePanelCommand { get; }
        #endregion

        #region Properties

        #region Eyes 
        private bool GetEye(string key) => _uiSettings.IsPanelExpanded(key);

        private void SetEye(string key, bool value, string rowHeightProperty = null, string eyeProperty = null)
        {
            if (_uiSettings.IsPanelExpanded(key) == value)
                return;

            _uiSettings.SetPanelExpanded(key, value);

            OnPropertyChanged(eyeProperty);

            if (rowHeightProperty != null)
                OnPropertyChanged(rowHeightProperty);

            _ = _uiSettings.SaveAsync();
        }

        public bool IsEyeVisible1
        {
            get => GetEye("Data_Eye1");
            set => SetEye("Data_Eye1", value, nameof(Row1Height), nameof(IsEyeVisible1));
        }

        public bool IsEyeVisible2
        {
            get => GetEye("Data_Eye2");
            set => SetEye("Data_Eye2", value, nameof(Row2Height), nameof(IsEyeVisible2));
        }

        public bool IsEyeVisible3
        {
            get => GetEye("Data_Eye3");
            set => SetEye("Data_Eye3", value, nameof(Row3Height), nameof(IsEyeVisible3));
        }

        public bool IsEyeVisible4
        {
            get => GetEye("Data_Eye4");
            set => SetEye("Data_Eye4", value, nameof(Row4Height), nameof(IsEyeVisible4));
        }

        public bool IsEyeVisible5
        {
            get => GetEye("Data_Eye5");
            set => SetEye("Data_Eye5", value, nameof(Row5Height));
        }


        public GridLength Row1Height => IsEyeVisible1 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        public GridLength Row2Height => IsEyeVisible2 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        public GridLength Row3Height => IsEyeVisible3 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        public GridLength Row4Height => IsEyeVisible4 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        public GridLength Row5Height => IsEyeVisible5 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        #endregion

        #region Binding from MainVM
        public int NumberOfParts => MainVM.NumberOfParts;
        public int NumberOfReq => MainVM.NumberOfReq;
        public int NbLiaisons => Datas?.Count ?? 0;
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

        private Part? _fixedPart;

        public Part? FixedPart
        {
            get => _fixedPart;
            set
            {
                // null : le ComboBox l'envoie quand ItemsSource change ou que l'élément sélectionné disparaît,
                // ce n'est pas un choix de l'utilisateur
                if (Parts == null || value is null || ReferenceEquals(_fixedPart, value))
                    return;

                var previous = _fixedPart;
                _fixedPart = value;
                OnPropertyChanged();                 // affichage immédiat, sans attendre le message

                _ = ApplyFixedPartAsync(previous, value);
            }
        }

        private async Task ApplyFixedPartAsync(Part? previous, Part value)
        {
            try
            {
                var result = await _domainService.UpdateFixedPartAsync(value);
                if (result.IsFailure)
                {
                    RevertFixedPart(previous);
                    HandleError(result);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[FixedPart] {ex}");
                RevertFixedPart(previous);
            }
        }

        private void RevertFixedPart(Part? previous)
        {
            _fixedPart = previous;
            OnPropertyChanged(nameof(FixedPart));
        }

        /// <summary>Resynchronise _fixedPart avec les IsFixed de Parts (après un message, un chargement, une ouverture de modèle).</summary>
        private void SyncFixedPartFromParts()
        {
            var current = Parts.FirstOrDefault(p => p.IsFixed);
            if (ReferenceEquals(current, _fixedPart))
                return;

            _fixedPart = current;
            OnPropertyChanged(nameof(FixedPart));
        }

        #region Focus Items Data

        public event Action<ModelData>? RequestFocusItem;
        private void OnSelectedDataChanged()
        {
            if (SelectedData != null)
                RequestFocusItem?.Invoke(SelectedData);
        }

        /// <summary>
        /// Fonction publique pour demander le focus depuis un autre VM
        /// </summary>
        public void FocusItem(ModelData? data)
        {
            if (data == null)
                return;

            // Met à jour SelectedData pour propager l'événement
            SelectedData = data;

            // Déclenche l'événement explicitement
            RequestFocusItem?.Invoke(data);
        }
        public void SelectDataByNodeId(int linkedOriginalId)
        {
            var data = Datas.FirstOrDefault(d => d.Id == linkedOriginalId);
            if (data != null)
            {
                SelectedData = data;
                RequestFocusItem?.Invoke(data); // événement pour la vue
            }
        }

        // Stockage de la donnée sélectionnée pour focus
        private ModelData? _selectedData;
        public ModelData? SelectedData
        {
            get => _selectedData;
            set
            {
                if (SetProperty(ref _selectedData, value))
                {
                    OnSelectedDataChanged();
                    OnPropertyChanged(nameof(SelectedData)); // notifier à chaque changement
                }
            }
        }

        #endregion

        #region Select Active Part

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CreateDataCommand))]
        private int? _selectedPartId;

        partial void OnSelectedPartIdChanged(int? value)
        {
            OnSelectedPartChanged();
        }


        // Méthode pour réagir au changement
        private async void OnSelectedPartChanged()
        {
            OnPropertyChanged(nameof(ActivePart));
            await ReloadSafe(SelectedPartId);
        }

        #endregion

        #endregion

        #region Constructor
        public DatasViewModel(MainViewModel mainVM)
        {
            _mainVM = mainVM;
            _domainService = mainVM.DomainService;

            _notificationService = App.NotificationService;

            _uiSettings = App.UiSettings;

            #region Command
            LoadCommand = new TtCore.AsyncRelayCommand(() => ReloadSafe());
            DeletePartCommand = new TtCore.AsyncRelayCommand(DeletePartActive);
            ShowWindowDeletePartCommand = new TtCore.AsyncRelayCommand(ShowWindowDeletePart);
            CheckIsoPartCommand = new TtCore.AsyncRelayCommand(CheckIsoPart);
            SaveAllCommand = new TtCore.AsyncRelayCommand(
                SaveAllActiveModelDataAsync,
                () => Datas.Any(r => r.IsDirty && !r.IsSaving));
            DeletePanelCommand = new TtCore.AsyncRelayCommand<ModelData>(DeletePanelAsync);
            ClearPanelCommand = new TtCore.RelayCommand<ModelData>(ClearPanel);
            SavePanelCommand = new TtCore.AsyncRelayCommand<ModelData>(async (modelData) => await SavePanelAsync(modelData));
            #endregion

            _mainVM.PropertyChanged += OnMainVMPropertyChanged;

            #region Messaging

            Messenger.Register<DatasViewModel, ModelOpenedMessage>(
               this, (r, m) => r.OnOpenModel(m));

            Messenger.Register<DatasViewModel, DataChangedMessage>(
                          this, static (r, m) => r.OnDataChangedAsync(m));

            Messenger.Register<DatasViewModel, PartChangedMessage>(
                          this, static (r, m) => r.OnPartChangedAsync(m));

            Messenger.Register<DatasViewModel, NodeDragDropMessage>(
                          this, static (r, m) => r.OnNodeDragDrop(m));

            Messenger.Register<DatasViewModel, NodeChangedMessage>(
                  this, static (r, m) => r.OnNodeChangedAsync(m));

            Messenger.Register<DatasViewModel, NodeDoubleClickedMessage>(
                   this, static (r, m) => r.OnNodeDoubleClicked(m));
            #endregion

            _selectedTemplate = TemplateOptions[0]; // TODO OPTION


        }


        #endregion

        #region Main Event Function

        #region Event TreeView
        private void OnNodeDoubleClicked(NodeDoubleClickedMessage m)
        {
            switch (m.Type)
            {
                case NodeType.PartNode:
                    SelectedPartId = m.LinkedOriginalId;
                    break;

                case NodeType.DataNode:
                    SelectDataById(m.LinkedOriginalId);
                    break;
            }
        }

        private void SelectDataById(int id)
        {
            var data = Datas.FirstOrDefault(d => d.Id == id);
            if (data is null) return;

            SelectedData = data;
            RequestFocusItem?.Invoke(data); // événement pour la vue
        }

        private async Task OnNodeChangedAsync(NodeChangedMessage e)
        {
            if (e.Type != NodeType.DataNode || SelectedPartId is not int partId)
                return;

            await ReorderFromDb(partId);
        }

        private async void OnNodeDragDrop(NodeDragDropMessage m)
        {
            if (SelectedPartId is null)
                return;
            await ReorderFromDb(SelectedPartId.Value);
        }

        #endregion

        private async Task OnPartChangedAsync(PartChangedMessage m)
        {
            // ComboBox : toute modification de Part peut déplacer IsFixed
            SyncFixedPartFromParts();

            switch (m.Operation)
            {
                case CrudOperation.Deleted:
                    InvalidateCache(m.PartIds);
                    await ReloadSafe();
                    break;

                case CrudOperation.Updated:
                    if (SelectedPartId is int id && m.PartIds.Contains(id))
                        OnSelectedPartChanged();
                    break;
            }
        }

        private async Task OnDataChangedAsync(DataChangedMessage m)
        {
            Debug.WriteLine($"[DataChanged] op={m.Operation} ids={string.Join(',', m.DataIds)} " +
                   $"entities={m.Entities?.Count.ToString() ?? "null"} " +
                   $"partIds={string.Join(',', m.Entities?.Select(d => d.ExtremitePartId) ?? [])} " +
                   $"cacheKeys={string.Join(',', _cache.Keys)} selected={SelectedPartId}");

            var touched = ApplyDataChangeToCache(m);

            foreach (var partId in touched)
            {
                if (m.Operation == CrudOperation.Deleted)
                    await ApplySortAndFilter(partId);   // suppression : pas besoin de retrier
                else
                    await ReorderFromDb(partId);        // retrie, puis applique si la Part est affichée
            }
        }

        ///Summary  
        /// Fonction pour définir la valeur actuelle de la CB après ouverture d'un modéle et changement de la liste des Parts
        ///Peut etre amelioré => pas mieux pour le moment 
        ///Summary  


        private async Task OnOpenModel(ModelOpenedMessage e)
        {
            RestoreCache();
            await ReloadSafe();
            SyncFixedPartFromParts();
        }

        /// <summary>Met à jour uniquement les caches déjà chargés. Retourne les PartId touchés.</summary>
        private HashSet<int> ApplyDataChangeToCache(DataChangedMessage m)
        {
            var touched = new HashSet<int>();

            if (m.Operation == CrudOperation.Deleted)
            {
                // Le message ne porte que des ids : on cherche dans quels caches ils se trouvent
                foreach (var (partId, list) in _cache)
                {
                    if (!list.Any(d => m.DataIds.Contains(d.Id)))
                        continue;

                    list.ApplyChange(m.Operation, m.DataIds, null, d => d.Id);
                    touched.Add(partId);
                }
                return touched;
            }

            if (m.Entities is null)
                return touched; // ids seulement : rien à appliquer

            foreach (var group in m.Entities
                         .Where(d => d.ExtremitePartId.HasValue)
                         .GroupBy(d => d.ExtremitePartId!.Value))
            {
                if (!_cache.TryGetValue(group.Key, out var list))
                    continue; // Part jamais chargée : lue en DB à la première visite

                list.ApplyChange(
                    m.Operation, m.DataIds, group.ToList(), d => d.Id,
                    updateInPlace: (existing, incoming) => existing.LoadFromDb(incoming));

                touched.Add(group.Key);
            }

            return touched;
        }

        #endregion

        #region Load UI

        private CancellationTokenSource _reloadCts;
        private async Task ReloadSafe(int? idPart = 0)
        {
            var newCts = new CancellationTokenSource();
            var previous = Interlocked.Exchange(ref _reloadCts, newCts);
            previous?.Cancel();
            previous?.Dispose();
            var token = newCts.Token;
            try
            {
                await Task.Delay(100, token);
                await LoadAsync(token, idPart);
            }
            catch (OperationCanceledException)
            {
                // Annulation attendue : rien à faire
            }
        }

        // Cache mémoire : PartId → liste des ModelData
        private readonly Dictionary<int, List<ModelData>> _cache = new();
        private readonly LinkedList<int> _lruOrder = new(); // ordre d'accès
        private const int MaxCachedParts = 10; // limite

        // ─── Chargement d'une Part (DB uniquement si pas déjà en cache) ───────
        private async Task LoadAsync(CancellationToken token, int? idPart = 0)
        {
            token.ThrowIfCancellationRequested();

            Debug.WriteLine("[DatasViewModel] - LoadAsync()");

            if (SelectedPartId == null)
            {
                Datas.Clear();
                return;
            }

            if (idPart == 0) idPart = SelectedPartId;

            int partId = idPart.Value;

            // Si déjà en cache → pas de DB, on affiche directement
            if (_cache.ContainsKey(partId))
            {
                TouchLru(partId);
                await ReorderFromDb(partId);
                FocusItem(SelectedData);
                return;
            }
            token.ThrowIfCancellationRequested();

            // Première visite de cette Part → chargement DB
            var dataList = await _domainService.LoadPartDataAsync(partId);
            if (dataList.IsFailure || dataList.Value == null)
            {
                HandleError(dataList);
                return;
            }
            token.ThrowIfCancellationRequested();

            if (!dataList.Value.Any())
            {
                //SelectedPartId = null;
                _cache[partId] = new List<ModelData>(); // cache vide pour éviter re-query
                Datas.Clear();
                return;
            }

            var sortedData = await _domainService.LoadSortedDataAsync(dataList.Value, partId);
            if (sortedData.IsFailure)
            {
                HandleError(sortedData);
                return;
            }
            token.ThrowIfCancellationRequested();

            var items = sortedData.Value
                .Select(data =>
                {
                    var uiData = new ModelData();
                    uiData.LoadFromDb(data);
                    return uiData;
                })
                .ToList();
            token.ThrowIfCancellationRequested();

            _cache[partId] = items;
            TouchLru(partId);

            token.ThrowIfCancellationRequested();

            await ApplySortAndFilter(partId);
            FocusItem(SelectedData);

        }

        // ─── Réordonnancement en mémoire pour une Part ────────────────────────
        private async Task ReorderFromDb(int partId)
        {
            if (!_cache.TryGetValue(partId, out var live))
                return;

            var sortedResult = await _domainService.SortDatasAsync(live.ToList(), partId);
            if (sortedResult.IsFailure)
            {
                HandleError(sortedResult);
                return;
            }

            // Le cache a pu changer (ou être invalidé) pendant l'await
            if (!_cache.TryGetValue(partId, out live))
                return;

            var rank = sortedResult.Value
                .Select((d, i) => (d.Id, i))
                .ToDictionary(x => x.Id, x => x.i);

            _cache[partId] = live
                .OrderBy(d => rank.TryGetValue(d.Id, out var r) ? r : int.MaxValue)
                .ToList();

            if (partId == SelectedPartId)
                await ApplySortAndFilter(partId);
        }

        // ─── Ajout d'un item dans une Part ────────────────────────────────────
        public async Task AddItem(ModelData newItem, int partId)
        {
            if (!_cache.ContainsKey(partId))
                _cache[partId] = new List<ModelData>();

            _cache[partId].Add(newItem);

            if (partId == SelectedPartId)
                await ReorderFromDb(partId);
        }

        // ─── Suppression d'un item ────────────────────────────────────────────
        public async Task RemoveItem(ModelData item, int partId)
        {
            if (!_cache.ContainsKey(partId)) return;

            _cache[partId].Remove(item);

            if (partId == SelectedPartId)
                await ApplySortAndFilter(partId);
        }

        // ─── Invalider le cache d'une Part (force reload DB au prochain Load) ─
        private void InvalidateCache(IEnumerable<int> partIds)
        {
            var idSet = partIds.ToHashSet();

            foreach (var id in idSet)
            {
                _cache.Remove(id);
                _lruOrder.Remove(id);
            }

            if (SelectedPartId is int selected && idSet.Contains(selected))
                SelectedPartId = null;
        }

        public void RestoreCache()
        {
            _cache.Clear();
            _lruOrder.Clear();
        }


        public bool HasUnsavedChanges(int partId)
            => _cache.TryGetValue(partId, out var items) && items.Any(d => d.IsDirty);

        // ─── Vue : synchronise Datas avec le cache de la Part affichée ────────
        private async Task ApplySortAndFilter(int partId)
        {
            var source = _cache.TryGetValue(partId, out var items) ? items : new List<ModelData>();

            if (partId != SelectedPartId)
                return;

            await Application.Current.Dispatcher.InvokeAsync(() => Datas.SyncWith(source));
        }

        /// <summary>
        /// Met à jour l’ordre d’utilisation récent (LRU - Least Recently Used) d’une pièce dans le cache.
        /// 
        /// La pièce accédée est déplacée en tête de liste comme élément le plus récent.
        /// Si la taille maximale du cache est dépassée, les éléments les plus anciens
        /// sont évincés automatiquement, sauf s’ils contiennent des modifications non sauvegardées.
        /// </summary>
        /// <param name="partId">
        /// Identifiant de la pièce à marquer comme récemment utilisée.
        /// </param>
        private void TouchLru(int partId)
        {
            _lruOrder.Remove(partId);
            _lruOrder.AddFirst(partId); // déplace en tête = plus récent

            // Éviction si limite dépassée
            while (_lruOrder.Count > MaxCachedParts)
            {
                var oldest = _lruOrder.Last.Value;

                // Ne pas évacter une Part avec des dirty items
                if (HasUnsavedChanges(oldest))
                {
                    // cherche le plus vieux sans dirty
                    var candidate = _lruOrder
                        .Reverse()
                        .FirstOrDefault(id => !HasUnsavedChanges(id));

                    if (candidate == default) break; // rien à évincer, on accepte le dépassement

                    _cache.Remove(candidate);
                    _lruOrder.Remove(candidate);
                }
                else
                {
                    _cache.Remove(oldest);
                    _lruOrder.RemoveLast();
                }
            }
        }

        #endregion

        #region Fonctions pour les boutons latéraux des PanelsModeler

        private void ClearPanel(ModelData data)
        {
            Debug.WriteLine("[DatasViewModel] - ClearPanel(ModelData data)");

            if (data == null) return;

            data.Model = string.Empty;
            data.OriginePartId = 0;

            data.CoordX = 0;
            data.CoordY = 0;
            data.CoordZ = 0;
            data.CoordU = 0;
            data.CoordV = 1;
            data.CoordW = 0;

            data.CheckBoxExtre = false;
            data.CheckBoxInt = false;
            data.CheckBoxOri = false;

            ClearTolerance(data.N);
            ClearTolerance(data.T1);
            ClearTolerance(data.T2);
            ClearTolerance(data.Rn);
            ClearTolerance(data.RT1);
            ClearTolerance(data.RT2);

        }

        private static void ClearTolerance(ToleranceGroupViewModel group)
        {
            ClearSlot(group.Origin);
            ClearSlot(group.Intermediate);
            ClearSlot(group.Extremity);
        }

        private static void ClearSlot(ToleranceSlotViewModel slot)
        {
            slot.Value = 0;
            slot.Description = string.Empty;
            slot.Name = string.Empty;
            slot.Id = 0;
            slot.UseDatabase = false;
        }

        private async Task DeletePanelAsync(ModelData data)
        {
            int partId = data.ExtremitePartId.Value;

            Debug.WriteLine("[DatasViewModel] - DeletePanelAsync(ModelData data)");

            if (data == null || data.Id <= 0)
                return;

            bool confirm = _dialog.Confirm($"Voulez-vous vraiment supprimer {data.Model} ?");

            if (!confirm)
                return;

            // 1. UI optimistic remove
            await RemoveItem(data, partId);

            // 2. logique métier centralisée
            var deleteResult = await _domainService.DeleteDataAsync(data);
            if (deleteResult.IsFailure)
            {
                // rollback UI
                await AddItem(data, partId);

                _ = _notificationService.ShowNotifAsync(
                    $"Erreur lors de la suppression {data.Model}.",
                    true);
            }
        }

        // Méthode privée commune
        private async Task SaveModelDataInternalAsync(List<ModelData> toSave)
        {
            var saveResult = await _domainService.UpdateModelDataAsync(toSave);
            if (saveResult.IsFailure)
            {
                HandleError(saveResult.Error); return;
            }
        }

        // Save un seul item
        public async Task SavePanelAsync(ModelData data, bool notification = true)
        {
            Debug.WriteLine("[DatasViewModel] - SavePanelAsync(ModelData data)");
            if (data.IsDirty != true)
                return;

            if (data == null || data.Id <= 0)
            {
                _dialog.Warning("L'identifiant est invalide ou vide.");
                return;
            }

            await SaveModelDataInternalAsync(new List<ModelData> { data });

            if (notification)
            {
                _ = _notificationService.ShowNotifAsync($"Données sauvegardées pour la ponctuelle {data.Model}.");
            }


        }

        // Save tous les dirty
        public async Task SaveAllActiveModelDataAsync()
        {
            Debug.WriteLine("[DatasViewModel] - SaveAllActiveModelDataAsync()");
            try
            {
                if (!ModelValidationHelper.CheckModelActif())
                    return;

                var toSave = Datas?.Where(d => d.IsDirty).ToList();
                if (toSave == null || toSave.Count == 0) return;

                await SaveModelDataInternalAsync(toSave);
                _notificationService.ShowNotifAsync("Données sauvegardées pour les ponctuelles.");
            }
            catch (Exception ex)
            {
                await _notificationService.ShowNotifAsync(
                    $"Erreur lors de la sauvegarde : {ex.Message}",
                    isError: true
                );
            }
        }

        #endregion

        #region CRUD Helper
        private bool CanCreateData() => SelectedPartId is not null;

        [RelayCommand(CanExecute = nameof(CanCreateData))]
        private async Task CreateData()
        {
            if (SelectedPartId is null)
                return;
            if (!ModelValidationHelper.CheckModelActif(true))
                return;

            var result = await _domainService.CreateLinkageAsync(SelectedPartId.Value, SelectedLinkage.Type);
            if (result.IsFailure)
                HandleError(result);
        }

        // Supprimer pièce du modèle TODO
        private static async Task ShowWindowDeletePart()
        {
            if (!ModelValidationHelper.CheckModelActif(true))
                return;
            //var deleteWindow = new DeletePieceWindow();
            Debug.WriteLine("[DatasViewModel] - FAKE FUNCTION ShowWindowDeletePart( TODO )");
            //deleteWindow.ShowDialog(); // Fenêtre modale
        }
        private async Task DeletePartActive()
        {
            if (!SelectedPartId.HasValue)
            {
                Debug.WriteLine("Aucune Part sélectionnée pour la suppression.");
                return;
            }

            int partId = SelectedPartId.Value;

            // 1. récupérer le nom via domain (lecture autorisée)
            var partName = await _domainService.GetPartNameByIdAsync(partId);
            if (partName.IsFailure)
            {
                HandleError(partName);
                return;
            }

            // 2. décision utilisateur (UI layer)
            bool confirmed = _dialog.Confirm(
                $"Voulez-vous supprimer la pièce '{partName.Value}'?");

            if (!confirmed)
                return;

            // 3. exécution métier
            var success = await _domainService.DeletePartWithDatasByIdAsync(partId);
            if (success.IsFailure)
            {
                HandleError(success);
                return;
            }

            // 4. update UI state
            if (SelectedPartId == partId)
            {
                SelectedPartId = null;
            }

        }

        public async Task DeletePartById(int idPart)
        {
            var success = await _domainService.DeletePartWithDatasByIdAsync(idPart);
            if (success.IsFailure)
            {
                HandleError(success);
                return;
            }

            if (SelectedPartId == idPart)
            {
                SelectedPartId = null;
            }

        }


        // Appel de la IsoLocal
        private async Task CheckIsoPart()
        {
            if (!SelectedPartId.HasValue)
            {
                _dialog.Error("Pas de pièce sélectionnée");
                return;
            }

            var checkResult = await _domainService.CheckIsoPartAsync(SelectedPartId);
            // 1. Erreur technique — la fonction a échoué
            if (checkResult.IsFailure)
            {
                HandleError(checkResult);
                return;
            }

            // 2. Erreur métier — la fonction a marché mais la pièce est invalide
            if (checkResult.Value.HasErrors)
            {
                var message = string.Join("\n\n", checkResult.Value.Errors);
                _dialog.Warning(message, Loc("Title_ValidationError"));
                return;
            }

            // 3. Succès — pièce valide
            _dialog.Info(checkResult.Value.SuccessMessage, Loc("Title_ValidationSuccess"));
        }


        #endregion



    }
}
