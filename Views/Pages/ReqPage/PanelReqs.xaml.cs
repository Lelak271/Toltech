using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Messaging;
using Toltech.App.Models;
using Toltech.App.Resources;
using Toltech.App.Services.CAD;
using Toltech.App.ViewModels;
using Toltech.Cad.Model;
using Toltech.App.Services;

namespace Toltech.App.FrontEnd.Controls
{
    public sealed partial class PanelReqs : UserControl
    {
        private string currentContextTarget = string.Empty; // "Part1" ou "Part2"

        private CadSelectionController? _cadSelectionController;

        #region Constructeur
        public PanelReqs()
        {
            InitializeComponent();

            Loaded += OnLoaded;

        }

        public RequirementsViewModel ParentViewModel
        {
            get => (RequirementsViewModel)GetValue(ParentViewModelProperty);
            set => SetValue(ParentViewModelProperty, value);
        }

        public static readonly DependencyProperty ParentViewModelProperty =
            DependencyProperty.Register(
                nameof(ParentViewModel),
                typeof(RequirementsViewModel),
                typeof(PanelReqs),
               new PropertyMetadata(null, OnParentViewModelChanged));


        // Création d'une DependencyProperty pour faciliter le binding
        public static readonly DependencyProperty RequirementProperty =
            DependencyProperty.Register(
                nameof(Requirement),
                typeof(Requirements),
                typeof(PanelReqs),
                 new PropertyMetadata(null));

        public Requirements Requirement
        {
            get => (Requirements)GetValue(RequirementProperty);
            set => SetValue(RequirementProperty, value);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // FIX lier a la reqvm
            var messenger = WeakReferenceMessenger.Default; // ou un Messenger exposé publiquement
            if (!messenger.IsRegistered<PartChangedMessage>(this))
            {
                messenger.Register<PanelReqs, PartChangedMessage>(
                    this, static (r, m) => r.PartCrudMessage(m));
            }

            AppSettings.UnitsChanged -= OnUnitsChanged;
            AppSettings.UnitsChanged += OnUnitsChanged;
        }

        #endregion

        #region ComboBox Gestion
        private static void OnParentViewModelChanged(
                        DependencyObject d,
                        DependencyPropertyChangedEventArgs e)
        {
            if (d is PanelReqs control)
                control.UpdateAvailableParts();
        }

        private bool _listsBuilt;

        private void UpdateAvailableParts()
        {
            if (ParentViewModel?.Parts == null)
                return;

            bool sameSet = _listsBuilt
                && AvailableParts1.Count == ParentViewModel.Parts.Count
                && AvailableParts1.Select(c => c.Part)
                                  .SequenceEqual(ParentViewModel.Parts, ReferenceEqualityComparer.Instance);

            if (!sameSet)
            {
                // Mémorise les sélections avant de vider (Clear() remet SelectedValue à null)
                var keep1 = Part1Text.SelectedValue;
                var keep2 = Part2Text.SelectedValue;

                foreach (var c in AvailableParts1) c.Dispose();
                foreach (var c in AvailableParts2) c.Dispose();
                AvailableParts1.Clear();
                AvailableParts2.Clear();

                foreach (var part in ParentViewModel.Parts)
                {
                    AvailableParts1.Add(new PartChoice(part));
                    AvailableParts2.Add(new PartChoice(part));
                }
                _listsBuilt = true;

                Part1Text.SelectedValue = keep1;
                Part2Text.SelectedValue = keep2;
            }

            var selected1 = Part1Text.SelectedValue as int? ?? Requirement?.PartReq1Id;
            var selected2 = Part2Text.SelectedValue as int? ?? Requirement?.PartReq2Id;

            foreach (var c in AvailableParts1) c.IsEnabled = selected2 == null || c.Id != selected2;
            foreach (var c in AvailableParts2) c.IsEnabled = selected1 == null || c.Id != selected1;
        }

        public ObservableCollection<PartChoice> AvailableParts1 { get; } = new();
        public ObservableCollection<PartChoice> AvailableParts2 { get; } = new();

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

            PointX.Text = point.X.ToString(CultureInfo.InvariantCulture);
            PointY.Text = point.Y.ToString(CultureInfo.InvariantCulture);
            PointZ.Text = point.Z.ToString(CultureInfo.InvariantCulture);
        }

        private void HandleDirectionSelection(CadSelection selection)
        {
            if (selection.Direction is not CadDirection direction)
                return;

            DirU.Text = direction.U.ToString(CultureInfo.InvariantCulture);
            DirV.Text = direction.V.ToString(CultureInfo.InvariantCulture);
            DirW.Text = direction.W.ToString(CultureInfo.InvariantCulture);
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

        private void OnUnitsChanged(object? sender, UnitsChangedEventArgs e)
        {
            if (!e.LengthChanged) return;

            Dispatcher.Invoke(() =>
            {
                foreach (var box in new[] { PointX, PointY, PointZ, DirU, DirV, DirW,TargetWCText,TargetStatText })
                    BindingOperations.GetBindingExpression(box, Wpf.Ui.Controls.NumberBox.ValueProperty)?.UpdateTarget();
            });
        }

    }

    /// <summary>
    /// Represents a selectable part with identification and state information, supporting property change notification
    /// and resource cleanup.
    /// </summary>
    /// <remarks>Implements INotifyPropertyChanged to notify clients of property changes and IDisposable to
    /// detach event handlers for resource management.</remarks>
    public sealed class PartChoice : INotifyPropertyChanged, IDisposable
    {
        public PartChoice(Part part)
        {
            Part = part;
            // Relaie les changements de Part (renommage...) vers le binding
            Part.PropertyChanged += OnPartPropertyChanged;
        }

        public Part Part { get; }
        public int Id => Part.Id;
        public string NamePart => Part.NamePart;

        private bool _isEnabled = true;
        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (_isEnabled == value) return;
                _isEnabled = value;
                OnPropertyChanged();
            }
        }

        private void OnPartPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(Part.NamePart) or null or "")
                OnPropertyChanged(nameof(NamePart));
        }

        public void Dispose() => Part.PropertyChanged -= OnPartPropertyChanged;

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

}
