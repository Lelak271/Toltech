using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Messaging;
using Toltech.App.Models;
using Toltech.App.Resources;
using Toltech.App.Services;
using Toltech.App.Services.Logging;
using Toltech.App.ToltechCalculation.Helpers;
using Toltech.App.ToltechCalculation.Resux;
using Toltech.App.Utilities;
using Toltech.App.Views;
using Toltech.App.Views.Controls.TreeView;
using Toltech.Solver.Contracts;

namespace Toltech.App.ViewModels
{
    // <summary>
    /// ViewModel principal de l’application TOLTECH.
    /// Gère la navigation entre les pages, la centralisation des services,
    /// et la communication entre les différents sous-ViewModels.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Le <see cref="MainViewModel"/> constitue le point d’entrée de la logique applicative :
    /// — il instancie les pages WPF et leurs ViewModels associés,
    /// - il gère l’état global et la navigation via<see cref="SelectedPage"/>,
    /// — il centralise les services partagés (base de données, notifications, sérialisation),
    /// et il fournit un accès hiérarchique aux sous-ViewModels(ex. <see cref = "RequirementsViewModel" />).
    /// </para>
    /// <para>
    /// Ce modèle respecte le pattern MVVM tout en permettant une communication descendante contrôlée
    /// entre le ViewModel principal et ses sous-modules via des références passées au constructeur.
    /// </para>
    /// </remarks>
    public partial class MainViewModel : INotifyPropertyChanged
    {
        #region Fields & Services

        public static ILoggerService _logger;
        public ILoggerService Logger => _logger;
        public IMessenger Messenger => App.Messenger;

        private AppSettings _appSettings;
        public AppSettings AppSettings => _appSettings;

        private ResuxSerializer _resuxSerializer;

        public HomePageViewModel HomeVM { get; private set; }
        public DatasViewModel DataVM { get; private set; }
        public RequirementsViewModel RequirementVM { get; private set; }
        public PartsViewModel PartVM { get; private set; }
        public ModelsViewModel ModelsVM { get; private set; }
        public ResultsViewModel ResultsVM { get; private set; }
        public V3DViewModel V3DVM { get; private set; }

        public TolerancesViewModel ToleranceVM { get; private set; }

        public TreeViewAreaV3ViewModel TreeViewViewModel { get; private set; }
        public LogViewerViewModel StatusBarVM { get; private set; }
        public TreeNodeService TreeNodeService { get; private set; }
        public NodeSyncService NodeSyncService { get; private set; }
        public MetaModelSyncService MetaModelSyncService { get; private set; }

        public MetaModelDatabaseService MetaModelDatabaseService { get; }
        public DomainService DomainService { get; }
        public DatabaseService DatabaseService { get; }

        public IComputeEngine ComputeEngine { get; }
        public ComputeValidationService ComputeValidationService { get; }


        #endregion

        #region Pages Instances & Navigation

        public bool IsTreeViewVisible => SelectedTabIndex is 2 or 3;

        private int _selectedTabIndex;
        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set
            {
                if (_selectedTabIndex == value)
                    return;

                // Mémorise l'ancien état de visibilité.
                bool wasTreeViewVisible = IsTreeViewVisible;

                _selectedTabIndex = value;

                OnPropertyChanged(nameof(SelectedTabIndex));

                // Notifie uniquement si la visibilité a réellement changé.
                if (wasTreeViewVisible != IsTreeViewVisible)
                    OnPropertyChanged(nameof(IsTreeViewVisible));

                Debug.WriteLine($"{IsTreeViewVisible.ToString()}");
                SelectedView = GetOrCreatePage(value);
            }
        }

        private readonly Dictionary<object, FrameworkElement> _pageCache = new();

        private FrameworkElement? _selectedView;

        public FrameworkElement? SelectedView
        {
            get => _selectedView;
            private set
            {
                if (ReferenceEquals(_selectedView, value))
                    return;

                _selectedView = value;
                OnPropertyChanged(nameof(SelectedView));
            }
        }
        private FrameworkElement GetOrCreatePage(int index)
        {
            var stopwatch = Stopwatch.StartNew();

            if (_pageCache.TryGetValue(index, out var existingPage))
            {
                return existingPage;
            }

            FrameworkElement page = index switch
            {
                0 => new HomePage
                {
                    DataContext = HomeVM
                },

                1 => new PageModels
                {
                    DataContext = ModelsVM
                },

                2 => new PageData
                {
                    DataContext = DataVM
                },

                3 => new PageReq
                {
                    DataContext = RequirementVM
                },

                4 => new PageResultats
                {
                    DataContext = ResultsVM
                },

                5 => new VSTWindow
                {
                    DataContext = V3DVM
                },

                _ => new PageResultats
                {
                    DataContext = ResultsVM
                }
            };

            _pageCache[index] = page;

            return page;
        }

        #endregion

        #region Construction / Initialisation

        private object _currentNotification;
        public object CurrentNotification
        {
            get => _currentNotification;
            set => SetField(ref _currentNotification, value);
        }

        public MainViewModel(IComputeEngine computeEngine)
        {
            DatabaseService = new DatabaseService(); // Instance Unique

            MetaModelDatabaseService = new MetaModelDatabaseService(); // Instance Unique
            MetaModelSyncService = new MetaModelSyncService(MetaModelDatabaseService, DatabaseService, Messenger);

            ComputeEngine = computeEngine; // Instance Unique
            ComputeValidationService = new ComputeValidationService(ComputeEngine, DatabaseService); // Instance QUASI Unique => Page Resultats

            _logger = App.Logger;
            _appSettings = App.Settings;
            //MetaModelSyncService.MetaChanged += OnMetaChanged;

            DomainService = new DomainService(
                DatabaseService,
                MetaModelDatabaseService,
                ComputeValidationService,
                Messenger,
                _logger
                ); // Instance Unique

            TreeNodeService = new TreeNodeService(DatabaseService, DomainService);
            NodeSyncService = new NodeSyncService(DatabaseService);

            LoadVM();

            ModelsVM.PropertyChanged += OnModelsVMPropertyChanged;

            SubscribeToModelManagerEvents();

            _resuxSerializer = new ResuxSerializer();

            StatusBarVM = new LogViewerViewModel(App.Logger);

            SelectedView = GetOrCreatePage(0);
        }

        private void LoadVM()
        {
            TreeViewViewModel = new TreeViewAreaV3ViewModel(this, TreeNodeService, NodeSyncService);
            RequirementVM = new RequirementsViewModel(this, DomainService);
            PartVM = new PartsViewModel(this);
            DataVM = new DatasViewModel(this);
            HomeVM = new HomePageViewModel();
            ModelsVM = new ModelsViewModel(this);
            ResultsVM = new ResultsViewModel(this, RequirementVM, DomainService,ComputeEngine, ComputeValidationService);
            V3DVM = new V3DViewModel(this);

            ToleranceVM = new TolerancesViewModel(this);

        }

        public async Task InitializeAsync()
        {
            await DatabaseService.InitializeEmptyDatabaseAsync();
        }
        #endregion

        #region Messenger TreeView

        private void OnNodeDoubleClicked(NodeDoubleClickedMessage m)
        {
            if (m.Type == NodesDefinition.NodeType.RequirementNode)
                SelectedTabIndex = 3;
            if (m.Type == NodesDefinition.NodeType.PartNode || m.Type == NodesDefinition.NodeType.DataNode)
                SelectedTabIndex = 2;

        }

        #endregion

        #region  Binding vers les propriétés de PartVM pour faciliter le binding dans l'UI

        public ObservableCollection<Part> Parts => PartVM.Parts;


        #endregion

        #region Binding vers les propriétés de ModelsVM pour faciliter le binding dans l'UI

        private void OnModelsVMPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ModelsViewModel.NumberOfParts) ||
                e.PropertyName == nameof(ModelsViewModel.NumberOfReq))
            {
                OnPropertyChanged(e.PropertyName);
            }
            if (e.PropertyName == nameof(ModelsViewModel.SelectedModel))
            {
                OnPropertyChanged(nameof(ModelActif));
                OnPropertyChanged(nameof(ModelName));
            }

        }

        public int NumberOfParts => ModelsVM.NumberOfParts;
        public int NumberOfReq => ModelsVM.NumberOfReq;
        public string ModelActif => ModelsVM.SelectedModel?.FilePathModel ?? "";
        public string ModelName => ModelsVM.SelectedModel?.NameData ?? "";
        #endregion

        #region Fichier Resx

        private string _filePathResx;
        public string FilePathResx
        {
            get => string.IsNullOrEmpty(_filePathResx) ? "Fichier .Resx" : _filePathResx;
            set
            {
                if (_filePathResx != value)
                {
                    _filePathResx = value;
                    OnPropertyChanged(nameof(FilePathResx));
                    OnPropertyChanged(nameof(FileResxName));
                }
            }
        }

        public string FileResxName
        {
            get
            {
                if (string.IsNullOrEmpty(_filePathResx) || !File.Exists(_filePathResx))
                    return "(aucun)";

                try
                {
                    // Récupération des métadonnées
                    var meta = _resuxSerializer.ExtractMetadataFromFile(_filePathResx);
                    return string.IsNullOrEmpty(meta.Projet) ? Path.GetFileNameWithoutExtension(_filePathResx)
                                                                  : meta.Projet;
                }
                catch
                {
                    // En cas d'erreur de lecture, retourner le nom du fichier
                    return Path.GetFileNameWithoutExtension(_filePathResx);
                }
            }
        }

        #endregion

        #region ModelManager Events

        private void SubscribeToModelManagerEvents()
        {
            Messenger.Register<MainViewModel, NodeDoubleClickedMessage>(
                   this, static (r, m) => r.OnNodeDoubleClicked(m));

            ModelManager.FilePathResxChanged += filresx =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    FilePathResx = filresx as string;
                });
            };

        }


        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(field, value))
                return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion

        #region RelayCommand

        // TODO : Voir la pertinence des fonctions appélées dans les commandes, et si elles doivent être dans les VM respectives ou dans la MainVM

        #region ModelsVM

        public ICommand CreateModelCommand => ModelsVM.CreateCommand;
        public ICommand DeleteModelCommand => ModelsVM.DeleteCommand;
        public ICommand DuplicateModelCommand => ModelsVM.DuplicateCommand;
        public ICommand OpenModelCommand => ModelsVM.OpenCommand;
        public ICommand OpenModelFileCommand => ModelsVM.OpenFromFileCommand;
        public ICommand ToggleEditCommand => ModelsVM.ToggleEditCommand;
        public ICommand DeleteActiveModelCommand => ModelsVM.DeleteActiveModelCommand;
        public ICommand DuplicateActiveModelCommand => ModelsVM.DuplicateActiveModelCommand;
        public ICommand OpenRegisterWindowCommand => ModelsVM.OpenRegisterWindowCommand;


        #endregion

        #region DatasVM

        public ICommand LoadDatasCommand => DataVM.LoadCommand;
        public ICommand CreatePartCommand => DataVM.CreatePartCommand;
        public ICommand ShowWindowDeletePartCommand => DataVM.ShowWindowDeletePartCommand;
        public ICommand DeletePartCommand => DataVM.DeletePartCommand;
        public ICommand CheckIsoPartCommand => DataVM.CheckIsoPartCommand;
        public ICommand SaveAllCommand => DataVM.SaveAllCommand;
        public ICommand FocusDataByPartIdCommand => DataVM.FocusDataByPartIdCommand;

        #endregion

        #region ReqsVM
        public ICommand LoadReqsCommand => RequirementVM.LoadCommand;
        public ICommand SaveReqsCommand => RequirementVM.SaveCommand;
        public ICommand SaveUniqueCommand => RequirementVM.SaveUniqueCommand;
        public ICommand RemoveUniqueCommand => RequirementVM.RemoveUniqueCommand;
        public ICommand ClearPanelCommand => RequirementVM.ClearPanelCommand;
        public ICommand CreateRequirementCommand => RequirementVM.CreateRequirementCommand;
        public ICommand DeleteRequirementCommand => RequirementVM.DeleteRequirementCommand;

        #endregion

        #region PartsVM
        public ICommand LoadPartCommand => PartVM.LoadCommand;
        //public ICommand CreatePartCommand => PartVM.CreateCommand;
        public ICommand SaveCommand => PartVM.SaveCommand;
        //public ICommand DeletePartCommand => PartVM.DeleteCommand;
        public ICommand EraseImageCommand => PartVM.EraseImageCommand;
        public ICommand InsertImageCommand => PartVM.InsertImageCommand;

        #endregion

        #endregion


        public void ThemeChanged()
        {
            _appSettings.SaveToUserConfig();

            _logger.LogInfo($"Application theme changed to: {_appSettings.Theme}");
        }

    }

}
