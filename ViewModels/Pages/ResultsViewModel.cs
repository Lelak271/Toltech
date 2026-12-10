using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Data;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Toltech.App.Models;
using Toltech.App.Models.Mapping;
using Toltech.App.Services;
using Toltech.App.Services.Notification;
using Toltech.App.ToltechCalculation.Helpers;
using Toltech.App.ToltechCalculation.Resux;
using Toltech.App.ToltechCalculation.Resux.Services;
using Toltech.Solver.Contracts;

namespace Toltech.App.ViewModels
{
    public partial class ResultsViewModel : BaseViewModel
    {
        #region Fields

        private readonly MainViewModel _mainVM;
        private readonly RequirementsViewModel _requirementsVM;
        private readonly IComputeEngine _computeEngine;
        private readonly ComputeValidationService _computeValidationService;
        private readonly ResuxSerializer2 _resux;

        private readonly INotificationService _notificationService;
        private readonly DomainService _domainService;
        #endregion

        #region Events (la vue s'abonne pour rafraîchir ses contrôles graphiques)

        /// <summary>Levé après un calcul réussi.</summary>
        public event EventHandler? ResultsComputed;

        /// <summary>Levé après l'import d'un fichier .resux.</summary>
        public event EventHandler? ResultsImported;

        #endregion

        #region Properties

        public MainViewModel MainVM => _mainVM;

        public ObservableCollection<Requirements> Requirements => _requirementsVM.Requirements;
        public ListCollectionView AllRequirements => _requirementsVM.AllRequirements;

        /// <summary>Exigences cochées dans la vue (synchronisées via UpdateSelection).</summary>
        public ObservableCollection<Requirements> SelectedRequirements { get; } = new();

        public ResultsSession? Session => _resux.Session;

        private string? _filePathResx;
        /// <summary> Current file result</summary>
        public string? FilePathResx
        {
            get => _filePathResx;
            private set
            {
                if (_filePathResx == value) return;
                _filePathResx = value;
                OnPropertyChanged(nameof(FilePathResx));
            }
        }

        private bool _isBusy;
        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (_isBusy == value) return;
                _isBusy = value;
                OnPropertyChanged(nameof(IsBusy));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        private string? _busyMessage;
        public string? BusyMessage
        {
            get => _busyMessage;
            private set
            {
                if (_busyMessage == value) return;
                _busyMessage = value;
                OnPropertyChanged(nameof(BusyMessage));
            }
        }

        #endregion


        public ResultsViewModel(
            MainViewModel mainVM,
            RequirementsViewModel requirementsVM,
            DomainService domainService,
            IComputeEngine computeEngine,
            ComputeValidationService computeValidationService)
        {
            _mainVM = mainVM;
            _requirementsVM = requirementsVM;
            _domainService = domainService;
            _computeEngine = computeEngine;
            _computeValidationService = computeValidationService;
            _resux = new ResuxSerializer2();

            _notificationService = App.NotificationService;

            _requirementsVM.Requirements.CollectionChanged += (s, e) =>
            {
                Debug.WriteLine($"[ResultsVM] Collection : {e.Action}");
            };

            foreach (var req in Requirements)
            {
                req.PropertyChanged += (s, e) =>
                {
                    Debug.WriteLine(
                        $"[ResultsVM] {req.NameReq} : {e.PropertyName}");
                };
            }

            //Messenger.Register<ResultsViewModel, ModelOpenedMessage>(
            //    this, static (r, m) => r.OnModelOpened(m));

            //// Le destinataire est bien ResultsViewModel
            //Messenger.Register<ResultsViewModel, RequirementChangedMessage>(
            //    this, static (r, m) => r.OnRequirementChanged(m));

        }

     
        #region Sélection

        /// <summary>Appelée par la vue (ListBox.SelectedItems n'est pas bindable).</summary>
        public void UpdateSelection(IEnumerable<Requirements> selected)
        {
            SelectedRequirements.Clear();
            foreach (var r in selected)
                SelectedRequirements.Add(r);
        }

        #endregion

        #region Calcul (méthode OneMatrix)
      
        [RelayCommand]
        public async Task LaunchCompute()
        {
            if (SelectedRequirements.Count == 0)
            {
                _dialog.Error("Veuillez sélectionner au moins une exigence.", "Toltech information");
                return;
            }

            var stopwatch = Stopwatch.StartNew();
            var selected = SelectedRequirements.ToList();

            try
            {
                IsBusy = true;
                BusyMessage = "Préparation des données...";

                var activePartIds = (await _domainService.GetAllPartsAsync()).Value
                    .Where(p => p.IsActive)
                    .Select(p => p.Id)
                    .ToHashSet();

                var computeModelData = (await _domainService.GetAllModelDataWrapper())
                    .Where(m => m.Active
                                && activePartIds.Contains(m.OriginePartId)
                                && m.ExtremitePartId.HasValue
                                && activePartIds.Contains(m.ExtremitePartId.Value))
                    .Select(m => m.ToCompute())
                    .ToList();

                var computeRequirements = selected.Select(r => r.ToCompute()).ToList();

                if (!await _computeValidationService.ValidationCalculsAsync(computeModelData, computeRequirements))
                    return;

                BusyMessage = "Calcul en cours...";
                var fixPart = await _domainService.GetFixedPartAsync();

                var request = new ComputeRequest
                {
                    ModelData = computeModelData,
                    Requirements = computeRequirements,
                    IdFixPart = fixPart.Value.Id
                };

                var allResults = await _computeEngine.ComputeAsync(request);

                BusyMessage = "Écriture des résultats...";
                string filePathResx = await _resux.WriteResultsToFileV3Async(allResults, selected);
                SetFileResx(filePathResx);

                _notificationService.ShowNotifAsync("Fin des résultats", false);
                ResultsComputed?.Invoke(this, EventArgs.Empty);

                stopwatch.Stop();
            }
            catch (Exception ex)
            {
                _dialog.Error($"Erreur lors du calcul : {ex.Message}", "Erreur");
            }
            finally
            {
                IsBusy = false;
                BusyMessage = null;
            }
        }

        #endregion

        #region Import / Export RESUX

        public void SetFileResx(string filePathResx)
        {
            ModelManager.FilePathResx = filePathResx;
            FilePathResx = filePathResx;
        }

        [RelayCommand]
        private void ImportResx()
        {
            var initialDir = string.IsNullOrEmpty(ModelManager.FilePathResx)
                ? ""
                : Path.GetDirectoryName(ModelManager.FilePathResx) ?? "";

            var path = _dialog.OpenFile(
                "Fichiers texte (*.resux)|*.resux|Tous les fichiers (*.*)|*.*",
                "Sélectionnez un fichier de résultats",
                initialDir);

            if (path is null) return;

            SetFileResx(path);
            ResultsImported?.Invoke(this, EventArgs.Empty);
        }

        [RelayCommand]
        private void ExportResx()
        {
            try
            {
                string source = ModelManager.FilePathResx;
                if (string.IsNullOrEmpty(source) || !File.Exists(source))
                {
                    _dialog.Error("Le fichier source est introuvable.");
                    return;
                }

                const string extension = ".resux";
                string nameModel = Path.GetFileNameWithoutExtension(ModelManager.ModelActif);

                var destination = _dialog.SaveFile(
                    $"{extension.ToUpper()} files (*{extension})|*{extension}|Tous les fichiers (*.*)|*.*",
                    "Enregistrer les résultats sous",
                    $"Resultats_{nameModel}{extension}");

                if (destination is null) return;

                File.Copy(source, destination, overwrite: true);
                _dialog.Info("Exportation réussie.", "Succès");
            }
            catch (Exception ex)
            {
                _dialog.Error($"Erreur lors de l'exportation : {ex.Message}");
            }
        }

        #endregion
    }
}
