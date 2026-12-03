using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Messaging;
using Toltech.App.Models;
using Toltech.App.Resources;
using Toltech.App.Services;
using Toltech.App.Services.CAD;
using Toltech.App.Utilities;
using Toltech.App.ViewModels;
using Toltech.Cad.Model;
using Toltech.Solver.Contracts;


namespace Toltech.App.FrontEnd.Controls
{
    /// <summary>
    /// Contrôle affichant une ligne ModelData dans la liste.
    /// </summary>
    public sealed partial class PanelData : UserControl, INotifyPropertyChanged
    {

        public event PropertyChangedEventHandler? PropertyChanged;

        private void NotifyPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }

        // Contrôleur de sélection CAO : créé au Loaded, libéré au Unloaded
        // (un contrôle WPF peut être déchargé puis réaffiché).
        private CadSelectionController? _cadSelectionController;

        public ObservableCollection<LinkageTypeItem> AvailableLinkageTypes { get; }
            = new ObservableCollection<LinkageTypeItem>();

        #region Constructeur

        public PanelData()
        {
            InitializeComponent();

            Loaded += OnLoaded;
        }

        public ObservableCollection<Part> AvailableParts { get; } = new();

        private static void OnParentViewModelChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            if (d is PanelData control)
            {
                control.UpdateAvailableParts();
                control.NotifyPropertyChanged(nameof(ExtremitePart));
            }
        }

        private void UpdateAvailableParts()
        {
            var source = ParentViewModel?.Parts;
            if (source == null)
            {
                AvailableParts.Clear();
                return;
            }

            // Liste attendue : toutes les pièces sauf l'extrémité courante
            var wanted = source
                .Where(p => Data == null || p.Id != Data.ExtremitePartId)
                .ToList();

            // 1) Retire ce qui ne doit plus être là
            for (int i = AvailableParts.Count - 1; i >= 0; i--)
            {
                if (!wanted.Contains(AvailableParts[i]))
                    AvailableParts.RemoveAt(i);
            }

            // 2) Ajoute / replace pour respecter l'ordre de la source (tri par nom)
            for (int i = 0; i < wanted.Count; i++)
            {
                if (i < AvailableParts.Count && ReferenceEquals(AvailableParts[i], wanted[i]))
                    continue;

                int current = AvailableParts.IndexOf(wanted[i]);
                if (current >= 0)
                    AvailableParts.Move(current, i);
                else
                    AvailableParts.Insert(i, wanted[i]);
            }
        }
        #endregion

        #region Dependency properties

        public DatasViewModel ParentViewModel
        {
            get => (DatasViewModel)GetValue(ParentViewModelProperty);
            set => SetValue(ParentViewModelProperty, value);
        }



        public static readonly DependencyProperty ParentViewModelProperty =
            DependencyProperty.Register(
                nameof(ParentViewModel),
                typeof(DatasViewModel),
                typeof(PanelData),
                new PropertyMetadata(null, OnParentViewModelChanged));

        // Création d'une DependencyProperty pour faciliter le binding
        public static readonly DependencyProperty DataProperty =
            DependencyProperty.Register(
                nameof(Data),
                typeof(ModelData),
                typeof(PanelData),
                new PropertyMetadata(null, OnDataChanged));

        private static void OnDataChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            if (d is PanelData control)
            {
                control.UpdateAvailableParts();
                control.NotifyPropertyChanged(nameof(ExtremitePart));
            }
        }

        public ModelData Data
        {
            get => (ModelData)GetValue(DataProperty);
            set => SetValue(DataProperty, value);
        }

        public Part? ExtremitePart => ParentViewModel?.Parts?.FirstOrDefault(p => p.Id == Data?.ExtremitePartId);

        #endregion

        #region Cycle de vie

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            //InitializeAvailableLinkageTypes();

            // FIX lier a la reqvm
            var messenger = WeakReferenceMessenger.Default; // ou un Messenger exposé publiquement
            if (!messenger.IsRegistered<PartChangedMessage>(this))
            {
                messenger.Register<PanelData, PartChangedMessage>(
                    this, static (r, m) => r.PartCrudMessage(m));
            }

            AppSettings.UnitsChanged -= OnUnitsChanged;
            AppSettings.UnitsChanged += OnUnitsChanged;

            if (_cadSelectionController is null)
            {
                var cadSelectionService = ((App)Application.Current).CadSelectionService;

                _cadSelectionController = new CadSelectionController(cadSelectionService);
                _cadSelectionController.SelectionChanged += OnSelectionChanged;
            }
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            // Un événement maintenu par un service global (ou statique) garde une
            // référence vers ce UserControl : on se désabonne au déchargement,
            // dans le même ordre que l'abonnement.
            AppSettings.UnitsChanged -= OnUnitsChanged;
            //PartCrud -= OnPartCrudAsync;

            if (_cadSelectionController is not null)
            {
                _cadSelectionController.SelectionChanged -= OnSelectionChanged;
                _cadSelectionController.Dispose();
                _cadSelectionController = null;
            }
        }

        #endregion

        #region Events

        private Task PartCrudMessage(PartChangedMessage e)
        {
            if (e.Operation != CrudOperation.Updated)
                return Task.CompletedTask;

            App.Current.Dispatcher.Invoke(() =>
            {
                UpdateAvailableParts();
            });

            return Task.CompletedTask;
        }


        #endregion

        #region Functions

        private async void ToggleSwitch_Changed(
            object sender,
            RoutedEventArgs e)
        {
            if (Data is not ModelData modelData)
                return;

            if (ParentViewModel is not DatasViewModel viewModel)
                return;

            // Force le Save pour que le changement de l'état IsFixed soit pris en compte immédiatement
            await viewModel.SavePanelAsync(modelData, false);
        }

        private void OnUnitsChanged(object? sender, UnitsChangedEventArgs e)
        {
            if (!e.LengthChanged) return;

            Dispatcher.Invoke(() =>
            {
                foreach (var box in new[] { PointXText, PointYText, PointZText, DirectionXText, DirectionYText, DirectionZText })
                    BindingOperations.GetBindingExpression(box, Wpf.Ui.Controls.NumberBox.ValueProperty)?.UpdateTarget();
            });
        }

        #endregion

        #region Sélection CAO

        // Déclenché par la commande CadCommands.PickPoint (menu contextuel des NumberBox).
        private async void PickPointMenuItem_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            if (e.Parameter is not TextBox)
                return;

            if (_cadSelectionController is null)
                return;

            await _cadSelectionController.StartSelectionAsync(
                Window.GetWindow(this),
                CadSelectionType.Point);
        }

        // Déclenché par la commande CadCommands.PickEdge.
        private async void PickEdgeMenuItem_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            if (e.Parameter is not TextBox)
                return;

            if (_cadSelectionController is null)
                return;

            await _cadSelectionController.StartSelectionAsync(
                Window.GetWindow(this),
                CadSelectionType.Edge);
        }

        // Le contrôleur ne relaie le résultat qu'à celui qui a lancé la demande,
        private void OnSelectionChanged(object? sender, CadSelection selection)
        {
            switch (selection.Type)
            {
                case CadSelectionType.Point:
                    HandlePointSelection(selection);
                    break;

                case CadSelectionType.Direction:
                    HandleDirectionSelection(selection);
                    break;
            }
        }

        private void HandlePointSelection(CadSelection selection)
        {
            if (selection.Point is not CadPoint point)
                return;

            Dispatcher.Invoke(() =>
            {
                if (Data is not ModelData target)
                    return;

                target.CoordX = point.X;
                target.CoordY = point.Y;
                target.CoordZ = point.Z;
            });

        }

        private void HandleDirectionSelection(CadSelection selection)
        {
            if (selection.Direction is not CadDirection direction)
                return;

            Dispatcher.Invoke(() =>
            {
                if (Data is not ModelData data)
                    return;

                data.CoordU = direction.U;
                data.CoordV = direction.V;
                data.CoordW = direction.W;
            });

        }

        #endregion
    }
}