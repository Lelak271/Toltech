using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Messaging;
using Toltech.App.Models;
using Toltech.App.Services;
using Toltech.App.Services.Dialog;
using Toltech.App.Services.Notification;
using Toltech.App.Utilities;
using static Toltech.App.Models.NodesDefinition;


namespace Toltech.App.ViewModels
{
    public class PartsViewModel : BaseViewModel
    {
        private readonly MainViewModel _mainVM;
        public MainViewModel MainVM => _mainVM;
        private readonly INotificationService _notificationService;
        private readonly IDialogService _dialog;

        private DomainService _domainService;
        private static bool _subscribed = false;
        public PartsViewModel(MainViewModel mainVM)
        {
            _mainVM = mainVM;
            _domainService = mainVM.DomainService;

            _dialog = App.DialogService;
            _notificationService = App.NotificationService;

            Parts = new ObservableCollection<Part>();
            SelectedParts = new ObservableCollection<Part>();

            #region Commandes
            LoadCommand = new AsyncRelayCommand(LoadAsync);
            CreateCommand = new AsyncRelayCommand(CreateAsync);
            SaveCommand = new AsyncRelayCommand(SaveAsync);
            DeleteCommand = new AsyncRelayCommand(DeleteAsync);
            InsertImageCommand = new AsyncRelayCommand(InsertImageAsync, () => SelectedParts != null);
            EraseImageCommand = new AsyncRelayCommand(EraseImageAsync, () => SelectedParts != null);
            #endregion

            #region Events

            Messenger.Register<PartsViewModel, PartChangedMessage>(
                 this, static (r, m) => r.OnPartChanged(m));

            Messenger.Register<PartsViewModel, NodeChangedMessage>(
                 this, static (r, m) => r.OnNodeChanged(m));

            Messenger.Register<PartsViewModel, ModelOpenedMessage>(
                this, (r, m) => r.OnOpenModel(m));

           #endregion

        }

        #region Collections

        public ObservableCollection<Part> Parts { get; set; } = new ObservableCollection<Part>();
        private ObservableCollection<Part> _selectedParts = new ObservableCollection<Part>();
        public ObservableCollection<Part> SelectedParts
        {
            get => _selectedParts;
            set => SetProperty(ref _selectedParts, value); // Permet au binding TwoWay de fonctionner
        }
        #endregion

        #region Properties

        private Part? _fixedPart;
        public Part? FixedPart
        {
            get => _fixedPart;
            set
            {
                if (_fixedPart == value) return;
                if (_fixedPart == value)
                {
                    Debug.WriteLine("");
                }
                    _fixedPart = value;
                OnPropertyChanged();
            }
        }

        public void NotifyFixedPartChanged()
        {
            OnPropertyChanged(nameof(FixedPart));
        }

        #endregion

        #region Commands

        public ICommand LoadCommand { get; }
        public ICommand CreateCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand EraseImageCommand { get; }
        public ICommand InsertImageCommand { get; }

        #endregion

        #region Méthodes

        private void OnPartChanged(PartChangedMessage m)
            => ApplyPartChange(m.Operation, m.PartIds, m.Entities);

        private async void OnNodeChanged(NodeChangedMessage m)
        {
            if (m.Type != NodeType.PartNode)
                return;

            try
            {
                if (m.Operation == CrudOperation.Deleted)
                {
                    ApplyPartChange(m.Operation, [m.LinkedOriginalId], null);
                    return;
                }

                // Added / Updated : le node ne porte que l'id, on recharge la part
                var part = await _domainService.GetPartByIdAsync(m.LinkedOriginalId);
                if (part == null)
                    return;

                ApplyPartChange(m.Operation, [m.LinkedOriginalId], [part.Value]);
            }
            catch (Exception ex)
            {
                // log
            }
        }

        /// <summary>Point d'entrée unique pour toute modification de Parts.</summary>
        private void ApplyPartChange(
            CrudOperation operation,
            IReadOnlyList<int> ids,
            IReadOnlyList<Part>? entities)
            => Parts.ApplyChange(
                operation, ids, entities,
                getId: p => p.Id,
                updateInPlace: (existing, incoming) => existing.UpdateFrom(incoming),
                getInsertIndex: p => GetSortedIndex(p, ignore: null),
                 afterUpdate: p => p.MarkAsClean(),
                afterInsert: p => p.MarkAsClean());

        #region Helpers

        /// <summary>Index d'insertion pour garder la liste triée par nom.</summary>
        private int GetSortedIndex(Part part, Part? ignore) =>
            Parts.Count(p => !ReferenceEquals(p, ignore) &&
                             StringComparer.CurrentCultureIgnoreCase.Compare(p.NamePart, part.NamePart) < 0);

        /// <summary>Replace l'élément dans la liste triée après un renommage.</summary>
        private void Reposition(Part part)
        {
            int oldIndex = Parts.IndexOf(part);
            int newIndex = GetSortedIndex(part, ignore: part);

            if (oldIndex != newIndex)
                Parts.Move(oldIndex, newIndex);
        }

        #endregion

        #endregion

        public void Dispose()
        {
            WeakReferenceMessenger.Default.UnregisterAll(this);
        }

        private async Task LoadAsync()
        {
            if (!ModelValidationHelper.CheckModelActif(false))
                return;

            // Preserve the fixed part from the source of truth.
            var fixedPartId = _mainVM.PartVM?.FixedPart?.Id;

            // Retrieve updated parts from the database.
            var partsResult = await _domainService.GetAllPartsAsync();

            if (partsResult.IsFailure)
                return;

            // Clear and reload the collection.
            Parts.Clear();

            foreach (var dbPart in partsResult.Value.OrderBy(p => p.NamePart))
            {
                // Create a new Part instance.
                var part = new Part();

                // Load database values and initialize IsDirty.
                part.LoadFromDb(dbPart);

                Parts.Add(part);
            }

            // Restore the fixed part using its database ID.
            if (fixedPartId.HasValue)
            {
                var restoredPart = Parts.FirstOrDefault(p => p.Id == fixedPartId.Value);

                _mainVM.PartVM!.FixedPart = restoredPart;
            }
        }

        // Wrapper void 
        private async Task OnOpenModel(ModelOpenedMessage e)
        {
            try
            {
                await LoadAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PartVM] Erreur lors du rechargement : {ex}");
            }
        }

        #region CRUD
        private async Task CreateAsync()
        {
            string namePart = Loc("NewPart");
            var newPart = new Part
            {
                NamePart = namePart,
                MasseVol = 0.0,
                Comment = string.Empty,
                IsActive = true
            };

            await _domainService.InsertPartAsync(newPart);
            _ = _notificationService.ShowNotifAsync($"Pièce ajoutée {namePart}.");

        }

        private async Task SaveAsync()
        {
            var toSave = Parts.Where(p => p.IsDirty).ToList();
            if (toSave.Count == 0)
                return;

            var result = await _domainService.UpdatePartsAsync(toSave);

            if (!result.IsSuccess)
            {
                HandleError(result);
                return;
            }

            _ = _notificationService.ShowNotifAsync("Données sauvegardées.");

        }

        public async Task DeleteByIdAsync(int idPart)
        {
            var namePartResult = await _domainService.GetPartNameByIdAsync(idPart);

            if (!namePartResult.IsSuccess)
                return;

            var namePart = namePartResult.Value;

            if (!_dialog.Confirm($"Voulez-vous supprimer la pièce {namePart}"))
                return;
            if (idPart == 0)
                return;
            await _domainService.DeletePartWithDatasByIdAsync(idPart);
        }
        private async Task DeleteAsync()
        {
            if (SelectedParts.Count == 0)
                return;

            // FIX Enlever le message box
            var result = MessageBox.Show(
                $"Supprimer {SelectedParts.Count} pièce(s) ?",
                "Confirmation",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes)
                return;

            var partsToDelete = SelectedParts.ToList();

            var idsToDelete = SelectedParts
                .Select(p => p.Id)
                .ToList();

            var deleteResult = await _domainService.DeletePartsWithDatasByIdsAsync(idsToDelete);

            if (!deleteResult.IsSuccess)
            {
                _ = _notificationService.ShowNotifAsync(deleteResult.Error);
                return;
            }

            foreach (var part in partsToDelete)
            {
                Parts.Remove(part);
            }

            _ = _notificationService.ShowNotifAsync($"{idsToDelete.Count} pièce(s) supprimée(s).");

            SelectedParts.Clear();

        }
        private async Task ReverseActivePartByIdAsync(Part part)
        {
            await _domainService.SetActivePartAsync(part);
        }
        public async Task ReverseActivePartByIdAsync(int idPart)
        {
            var part = await _domainService.GetPartByIdAsync(idPart);
            await _domainService.SetActivePartAsync(part.Value);
        }
        private async Task InsertImageAsync()
        {
            // On prend la première ligne sélectionnée uniquement
            var selectedPart = SelectedParts.FirstOrDefault();
            if (selectedPart == null)
                return;

            // Ouvrir un dialog pour choisir l'image
            var openFileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = Loc("Choose_an_image"),
                Filter = $"{Loc("Picture")}|*.png;*.jpg;*.jpeg;*.bmp",
                Multiselect = false,
            };

            bool? result = openFileDialog.ShowDialog();
            if (result != true)
                return;

            string filePath = openFileDialog.FileName;

            if (!File.Exists(filePath))
                return;

            // Lire le fichier en byte[]
            byte[] imageBytes = await File.ReadAllBytesAsync(filePath);

            // Mettre à jour la propriété ImagePart de la ligne sélectionnée
            selectedPart.ImagePart = imageBytes;

            // Sauvegarde en base
            await _domainService.UpdatePartsAsync(selectedPart);

            // Notifier l'UI si nécessaire
            OnPropertyChanged(nameof(SelectedParts));
        }

        private async Task EraseImageAsync()
        {
            // On prend la première ligne sélectionnée uniquement
            var selectedPart = SelectedParts.FirstOrDefault();
            if (selectedPart == null)
                return;

            // Mettre à jour la propriété ImagePart de la ligne sélectionnée
            selectedPart.ImagePart = null;

            // Sauvegarde en base
            await _domainService.UpdatePartsAsync(selectedPart);

            // Notifier l'UI si nécessaire
            OnPropertyChanged(nameof(SelectedParts));
        }

        public async Task SetFixedPartAsync(Part? previous, Part value)
        {
            try
            {
                var result = await _domainService.UpdateFixedPartAsync(value);
                if (result.IsFailure)
                {
                    RevertFixedPart(previous);
                    HandleError(result);
                }
                // Succès : le service publie PartChangedMessage(Updated), PartVM applique les IsFixed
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

        #endregion

    }
}
