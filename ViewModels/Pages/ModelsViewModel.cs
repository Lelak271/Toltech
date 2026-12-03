using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Data;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Win32;
using Toltech.App.FrontEnd.Controls;
using Toltech.App.Models;
using Toltech.App.Services;      
using Toltech.App.Services.Notification;
using Toltech.App.Utilities;
using static Toltech.App.FrontEnd.Controls.TemplateCreateWindow;
using TtCore = Toltech.App.ViewModels;

namespace Toltech.App.ViewModels
{
    public class ModelsViewModel : BaseViewModel
    {
        #region Fields

        private readonly MainViewModel _mainVM;
        public MainViewModel MainVM => _mainVM;  

        private readonly INotificationService _notificationService;
        private readonly DomainService _domainService;

        private RegisterModelWindow? _registerModelWindow;

        private CancellationTokenSource? _reloadCts;

        // Incrémenté à chaque message reçu : permet à LoadAsync de détecter qu'une lecture est périmée
        private int _changeVersion;

        #endregion

        #region Collections

        public ObservableCollection<ModelMeta> Models { get; } = new ObservableCollection<ModelMeta>();
        public ListCollectionView FilteredModels { get; }

        #endregion

        #region Commands

        public ICommand ToggleEditCommand { get; }
        public ICommand OpenCommand { get; }
        public ICommand OpenFromFileCommand { get; }
        public ICommand DuplicateCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand CreateCommand { get; }
        public ICommand DeleteActiveModelCommand { get; }
        public ICommand DuplicateActiveModelCommand { get; }
        public ICommand OpenRegisterWindowCommand { get; }

        #endregion

        #region Properties

        private PanelModelMeta? _currentEditablePanel;
        public PanelModelMeta? CurrentEditablePanel
        {
            get => _currentEditablePanel;
            set
            {
                if (_currentEditablePanel == value)
                    return;

                _currentEditablePanel?.SetEditable(false);
                _currentEditablePanel = value;
                _currentEditablePanel?.SetEditable(true);

                OnPropertyChanged(nameof(CurrentEditablePanel));
            }
        }

        private ModelMeta? _selectedModel;
        public ModelMeta? SelectedModel
        {
            get => _selectedModel;
            set
            {
                if (SetProperty(ref _selectedModel, value, nameof(SelectedModel)))
                {
                    OnPropertyChanged(nameof(ModelName));
                }
            }
        }

        private string? _pathModel;
        public string? PathModel
        {
            get => _pathModel;
            set
            {
                if (_pathModel != value)
                {
                    _pathModel = value;
                    OnPropertyChanged(nameof(PathModel));
                }
            }
        }

        private string? _modelName;
        public string? ModelName
        {
            get => _modelName;
            set
            {
                if (_modelName != value)
                {
                    _modelName = value;
                    OnPropertyChanged(nameof(ModelName));
                }
            }
        }

        private int _numberOfParts;
        public int NumberOfParts
        {
            get => _numberOfParts;
            set
            {
                if (_numberOfParts != value)
                {
                    _numberOfParts = value;
                    OnPropertyChanged(nameof(NumberOfParts));
                }
            }
        }

        private int _numberOfReq;
        public int NumberOfReq
        {
            get => _numberOfReq;
            set
            {
                if (_numberOfReq != value)
                {
                    _numberOfReq = value;
                    OnPropertyChanged(nameof(NumberOfReq));
                }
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
                RefreshView();
            }
        }

        #endregion

        #region Constructor

        public ModelsViewModel(MainViewModel mainVM)
        {
            _mainVM = mainVM;
            _domainService = mainVM.DomainService;
            _notificationService = App.NotificationService;

            FilteredModels = new ListCollectionView(Models);
            FilteredModels.Filter = FilterModel;
            FilteredModels.SortDescriptions.Add(
                new SortDescription(nameof(ModelMeta.CreatedAtmodel), ListSortDirection.Descending));

            #region Messaging

            WeakReferenceMessenger.Default.Register<ModelsViewModel, ModelOpenedMessage>(
                this, static (r, m) => r.OnModelOpened(m));

            WeakReferenceMessenger.Default.Register<ModelsViewModel, ModelMetaChangedMessage>(
                this, static (r, m) => r.OnModelMetaChanged(m));

            WeakReferenceMessenger.Default.Register<ModelsViewModel, ModelCountsChangedMessage>(
                this, static (r, m) => r.OnModelCountsChanged(m));

            #endregion

            #region Commands

            ToggleEditCommand = new TtCore.AsyncRelayCommand<PanelModelMeta>(ToggleEdit);
            OpenCommand = new TtCore.AsyncRelayCommand<ModelMeta>(Open);
            OpenFromFileCommand = new TtCore.AsyncRelayCommand(OpenFromFile);
            DuplicateCommand = new TtCore.AsyncRelayCommand<ModelMeta>(Duplicate);
            DeleteCommand = new TtCore.AsyncRelayCommand<ModelMeta>(Delete);
            CreateCommand = new TtCore.AsyncRelayCommand(Create);
            DeleteActiveModelCommand = new TtCore.AsyncRelayCommand(DeleteActiveModel);
            DuplicateActiveModelCommand = new TtCore.AsyncRelayCommand(DuplicateActiveModel);
            OpenRegisterWindowCommand = new TtCore.RelayCommand(() => OpenRegisterWindow(mainVM));

            #endregion

            RunSafeAsync(ReloadSafe, nameof(ModelsViewModel));
        }

        private void OpenRegisterWindow(MainViewModel mainVM)
        {
            _registerModelWindow = new RegisterModelWindow(mainVM);
            _registerModelWindow.ShowDialog();
        }

        #endregion

        #region Messages reçus

        private void OnModelOpened(ModelOpenedMessage e)
            => RunSafeAsync(() => OnUiAsync(() => OnModelOpenedAsync(e)), nameof(OnModelOpened));

        private async Task OnModelOpenedAsync(ModelOpenedMessage e)
        {
            var model = Models.FirstOrDefault(m => m.FilePathModel == e.Path);
            if (model is null)
            {
                await LoadAsync();
                model = Models.FirstOrDefault(m => m.FilePathModel == e.Path);
            }
            if (model is null) return;

            SelectedModel = model;
            PathModel = model.FilePathModel;
            SyncActiveModelInfo();
        }

        private void OnModelMetaChanged(ModelMetaChangedMessage m) => OnUi(() =>
        {
            Interlocked.Increment(ref _changeVersion);

            // Added / Updated sans entités : rien à appliquer, on recharge depuis la base
            if (m.Operation != CrudOperation.Deleted && m.Entities is null)
            {
                RunSafeAsync(ReloadSafe, nameof(OnModelMetaChanged));
                return;
            }

            ApplyModelChange(m.Operation, m.ModelIds, m.Entities);
        });

        /// <summary>Mise à jour partielle des compteurs (ancien événement MetaChanged).</summary>
        private void OnModelCountsChanged(ModelCountsChangedMessage m) => OnUi(() =>
        {
            var model = Models.FirstOrDefault(x => x.IdModel == m.ModelId);
            if (model is null)
                return;

            if (m.PartCount is int parts)
                model.PartCount = parts;

            if (m.ReqCount is int reqs)
                model.RequirementCount = reqs;

            SyncActiveModelInfo();   // met à jour NumberOfParts / NumberOfReq si c'est le modèle ouvert
        });

        #endregion

        #region Application des changements sur Models

        /// <summary>Point d'entrée unique pour toute modification de Models.</summary>
        private void ApplyModelChange(
            CrudOperation operation,
            IReadOnlyList<Guid> ids,
            IReadOnlyList<ModelMeta>? entities,
            bool refresh = true)
        {
            Models.ApplyChange(
                operation, ids, entities,
                getId: m => m.IdModel,
                updateInPlace: (existing, incoming) => existing.UpdateFrom(incoming),
                afterUpdate: m =>
                {
                    // Si l'instance a été remplacée, la sélection doit suivre
                    if (SelectedModel?.IdModel == m.IdModel && !ReferenceEquals(SelectedModel, m))
                        SelectedModel = m;
                });

            if (operation == CrudOperation.Deleted)
            {
                if (SelectedModel is { } selected && ids.Contains(selected.IdModel))
                    SelectedModel = null;
            }
            else
            {
                SyncActiveModelInfo();
            }

            if (refresh)
                RefreshView();
        }

        /// <summary>Recopie les infos du modèle ouvert (compteurs, nom) après un changement.</summary>
        private void SyncActiveModelInfo()
        {
            var path = PathModel ?? ModelManager.ModelActif;
            if (string.IsNullOrEmpty(path))
                return;

            var active = Models.FirstOrDefault(m => m.FilePathModel == path);
            if (active is null)
                return;

            NumberOfParts = active.PartCount;
            NumberOfReq = active.RequirementCount;
            ModelName = active.NameData;
        }

        private void RefreshView()
        {
            // Refresh() lève une exception si une ligne est en cours d'édition
            if (!FilteredModels.IsEditingItem && !FilteredModels.IsAddingNew)
                FilteredModels.Refresh();   // un renommage peut changer le résultat du filtre et le tri
        }

        private bool FilterModel(object obj)
        {
            if (obj is not ModelMeta model)
                return false;
            if (string.IsNullOrWhiteSpace(_searchText))
                return true;
            return model.NameData?.Contains(_searchText, StringComparison.OrdinalIgnoreCase) == true;
        }

        #endregion

        #region Chargement complet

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

        private async Task LoadAsync(CancellationToken token = default)
        {
            Debug.WriteLine("[ModelsViewModel] - LoadAsync()");

            for (var attempt = 0; attempt < 3; attempt++)
            {
                token.ThrowIfCancellationRequested();
                var version = Volatile.Read(ref _changeVersion);

                var result = await _domainService.LoadModelsAsync();
                if (result.IsFailure)
                {
                    _dialog.Error(result.Error, "Chargement échoué");
                    return;
                }
                token.ThrowIfCancellationRequested();

                // Un message est arrivé pendant la lecture : cette liste est peut-être périmée
                // (elle supprimerait un modèle tout juste ajouté) : on relit.
                if (version != Volatile.Read(ref _changeVersion))
                    continue;

                OnUi(() => ApplyFullReload(result.Value));
                return;
            }

            // Trois lectures périmées de suite : on réessaie plus tard plutôt que d'appliquer une liste fausse
            RunSafeAsync(ReloadSafe, nameof(LoadAsync));
        }

        private void ApplyFullReload(IReadOnlyList<ModelMeta> source)
        {
            var sourceIds = source.Select(m => m.IdModel).ToHashSet();
            var obsolete = Models.Where(m => !sourceIds.Contains(m.IdModel))
                                 .Select(m => m.IdModel)
                                 .ToList();

            ApplyModelChange(CrudOperation.Deleted, obsolete, null, refresh: false);
            ApplyModelChange(CrudOperation.Updated, source.Select(m => m.IdModel).ToList(), source, refresh: false);
            RefreshView();   // un seul rafraîchissement pour tout le lot
        }

        #endregion

        #region CRUD (les commandes n'appellent que le service : Models est mis à jour par les messages)

        private async Task SaveModelAsync(ModelMeta meta)
        {
            var saveResult = await _domainService.SaveModelAsync(meta);
            if (saveResult.IsFailure)
                HandleError(saveResult);
        }

        private async Task ToggleEdit(PanelModelMeta panel)
        {
            if (panel == null)
                return;

            CurrentEditablePanel = CurrentEditablePanel == panel ? null : panel;

            if (CurrentEditablePanel == null && panel.DataContext is ModelMeta meta)
                await SaveModelAsync(meta);
        }

        private async Task Open(ModelMeta model)
        {
            if (model == null)
                return;

            string path = model.FilePathModel;

            var openFileDialog = new OpenFileDialog
            {
                InitialDirectory = Directory.Exists(ModelManager.AppDataPath)
                    ? ModelManager.AppDataPath
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Filter = "Fichier Toltech (*.tolx)|*.tolx",
                Title = "Ouvrir un modèle Toltech",
                DefaultExt = ".tolx",
                CheckFileExists = true,
                CheckPathExists = true
            };

            string selectedFile;

            if (File.Exists(path))
            {
                selectedFile = path;
            }
            else
            {
                _dialog.Error("Fichier introuvable, il a peut-être été déplacé ou supprimé. \n Veuillez sélectionner le fichier pour associer le modèle.");
                if (openFileDialog.ShowDialog() != true)
                    return;

                selectedFile = openFileDialog.FileName;
            }

            var openResult = await _domainService.OpenModelAsync(selectedFile);
            if (openResult.IsFailure)
            {
                HandleError(openResult);
                return;
            }

            // => Enregistrer dans la bibliothèque si absent
            var exists = await _domainService.IsExistModelRegisterAsync(selectedFile);
            if (exists.IsSuccess)
                return;

            bool confirmRegister = _dialog.Ask(
                "Ce modèle n'est pas présent. Voulez-vous l'ajouter ?",
                "Information");

            if (confirmRegister)
            {
                var registerResult = await _domainService.RegisterModelAsync(model.NameData, selectedFile);
                if (registerResult.IsFailure)
                    HandleError(registerResult);
            }
        }

        private async Task OpenFromFile()
        {
            var openFileDialog = new OpenFileDialog
            {
                InitialDirectory = Directory.Exists(ModelManager.AppDataPath)
                    ? ModelManager.AppDataPath
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Filter = "Fichier Toltech (*.tolx)|*.tolx",
                Title = "Ouvrir un modèle Toltech",
                DefaultExt = ".tolx",
                CheckFileExists = true,
                CheckPathExists = true
            };

            if (openFileDialog.ShowDialog() != true)
                return;

            var openResult = await _domainService.OpenModelAsync(openFileDialog.FileName);
            if (openResult.IsFailure)
                HandleError(openResult);
        }

        private async Task Create()
        {
            string? modelName = null;

            var dlg = new TemplateCreateWindow(TemplateCreateWindowType.Model, null);
            if (dlg.ShowDialog() == true)
                modelName = dlg.EnteredName?.Trim();

            if (string.IsNullOrEmpty(modelName))
                return;

            var createResult = await _domainService.CreateModelAsync(modelName);
            if (createResult.IsFailure)
                _dialog.Warning(createResult.Error, "Création impossible");
        }

        private async Task Delete(ModelMeta model)
        {
            if (model == null)
                return;

            if (!_dialog.Confirm("Voulez-vous vraiment supprimer le modèle ?"))
                return;

            var deleteResult = await _domainService.DeleteModelAsync(model.FilePathModel);
            if (deleteResult.IsFailure)
                HandleError(deleteResult);
        }

        private async Task DeleteActiveModel()
        {
            if (!ModelValidationHelper.CheckModelActif(false))
                return;

            var path = ModelManager.ModelActif;
            var name = Path.GetFileNameWithoutExtension(path);

            if (!_dialog.Ask($"Voulez-vous vraiment supprimer le modèle actif '{name}' ?"))
                return;

            var deleteResult = await _domainService.DeleteModelAsync(path);
            if (deleteResult.IsFailure)
                HandleError(deleteResult);
        }

        private async Task Duplicate(ModelMeta model)
        {
            if (model == null)
                return;

            await DuplicateWithPath(model.FilePathModel);
        }

        private async Task DuplicateActiveModel()
        {
            var path = ModelManager.ModelActif;
            if (path == null)
                return;

            await DuplicateWithPath(path);
        }

        private async Task DuplicateWithPath(string path)
        {
            string selectedPath = _dialog.OpenFolder("Select folder");

            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(selectedPath))
                return;

            var duplicateResult = await _domainService.DuplicateModelAsync(path, selectedPath);
            if (duplicateResult.IsFailure)
                HandleError(duplicateResult);
        }

        #endregion
    }
}