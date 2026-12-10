using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Toltech.App.FrontEnd.Controls;
using Toltech.App.Models;
using Toltech.App.Services;
using Toltech.App.ViewModels;

namespace Toltech.App.Views
{
    public partial class PageResultats : UserControl
    {
        private ResultsViewModel? _vm;
        private LoadingWindow? _loader;
        private bool _isUpdatingSelection;

        public PageResultats()
         {
            InitializeComponent();

            Loaded += PageResultats_Loaded;
            Unloaded += PageResultats_Unloaded;

            BarChartControl1.ParentPage = this;
            CrossTableControl1.ParentPage = this;
            BchartReqsControl.ParentPage = this;
        }

        #region Cycle de vie / abonnements VM

        private void PageResultats_Loaded(object sender, RoutedEventArgs e)
        {
            CbAllReqs.IsChecked = false;

            if (DataContext is not ResultsViewModel vm || ReferenceEquals(_vm, vm))
                return;

            Detach();
            _vm = vm;
            _vm.PropertyChanged += Vm_PropertyChanged;
            _vm.ResultsComputed += Vm_ResultsComputed;
            _vm.ResultsImported += Vm_ResultsImported;
        }

        private void PageResultats_Unloaded(object sender, RoutedEventArgs e) => Detach();

        private void Detach()
        {
            if (_vm is null) return;
            _vm.PropertyChanged -= Vm_PropertyChanged;
            _vm.ResultsComputed -= Vm_ResultsComputed;
            _vm.ResultsImported -= Vm_ResultsImported;
            _vm = null;
        }

        #endregion

        #region Réactions aux événements du ViewModel

        // Loader piloté par IsBusy / BusyMessage
        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_vm is null) return;

            switch (e.PropertyName)
            {
                case nameof(ResultsViewModel.IsBusy):
                    if (_vm.IsBusy)
                    {
                        _loader = new LoadingWindow();
                        _loader.Show();
                    }
                    else
                    {
                        _loader?.Close();
                        _loader = null;
                    }
                    break;

                case nameof(ResultsViewModel.BusyMessage):
                    if (_vm.BusyMessage is not null)
                        _loader?.UpdateMessage(_vm.BusyMessage);
                    break;
            }
        }

        private async void Vm_ResultsComputed(object? sender, EventArgs e)
        {
            await BarChartControl1.LoadRequirementsToComboBox(ModelManager.FilePathResx);
            await CrossTableControl1.GenerateAndDisplayCrossTable(ModelManager.FilePathResx);
            BchartReqsControl.LoadBartChartReqs();
            StackChainControl1.Initialize(_vm!.Session);  
        }

        private async void Vm_ResultsImported(object? sender, EventArgs e)
        {
            await CrossTableControl1.GenerateAndDisplayCrossTable(ModelManager.FilePathResx);
            BchartReqsControl.LoadBartChartReqs();
        }

        #endregion

        #region Fonctions UI

        private void ToggleRowHeight_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button || button.Tag is not string rowName)
                return;

            if (FindName(rowName) is not RowDefinition targetRow)
                return;

            bool isMinimized = targetRow.Height.IsAbsolute && targetRow.Height.Value <= 40;

            targetRow.Height = isMinimized
                ? new GridLength(1, GridUnitType.Star)
                : new GridLength(40, GridUnitType.Pixel);

            button.Content = isMinimized ? "\uE77A" : "\uE718"; // expand / collapse
        }

        private readonly GridLength _collapsedRightWidth = new(50);
        private readonly GridLength _expandedRightWidth = new(1.2, GridUnitType.Star);
        private readonly GridLength _leftExpandedWidth = new(3, GridUnitType.Star);
        private readonly GridLength _leftCollapsedWidth = new(1, GridUnitType.Star);

        private void Expander_Collapsed(object sender, RoutedEventArgs e)
        {
            RightColumn.Width = _collapsedRightWidth;
            LeftColumn.Width = _leftCollapsedWidth;
        }

        private void Expander_Expanded(object sender, RoutedEventArgs e)
        {
            RightColumn.Width = _expandedRightWidth;
            LeftColumn.Width = _leftExpandedWidth;
        }

        private void CbAllReqs_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSelection) return;

            _isUpdatingSelection = true;
            if (CbAllReqs.IsChecked == true) RequirementsList.SelectAll();
            else RequirementsList.UnselectAll();
            _isUpdatingSelection = false;

            PushSelectionToVm();
        }

        private void RequirementsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUpdatingSelection && CbAllReqs.IsChecked == true)
                CbAllReqs.IsChecked = false;

            PushSelectionToVm();
        }

        private void PushSelectionToVm()
            => _vm?.UpdateSelection(RequirementsList.SelectedItems.Cast<Requirements>());

        private void CopyPath_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(PathResuxText.Text)) return;

            Clipboard.SetText(PathResuxText.Text);
            // La notification/log peuvent aussi être déplacés dans une commande VM si besoin
        }

        #endregion
    }
}
