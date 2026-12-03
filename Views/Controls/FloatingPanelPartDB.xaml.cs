using System.Windows;
using System.Windows.Controls;
using Toltech.App.Models;
using Toltech.App.ViewModels;

namespace Toltech.App.FrontEnd.Controls
{
    public partial class PartPanelWindow : Wpf.Ui.Controls.FluentWindow
    {
        PartsViewModel ViewModel { get;  }
        public PartPanelWindow(PartsViewModel toleranceVM)
        {
            DataContext = toleranceVM;
            ViewModel = toleranceVM;

            InitializeComponent();
        }

        private void PartsGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            var grid = (DataGrid)sender;

            // Y a-t-il une ligne sous le curseur ?
            var row = e.OriginalSource is DependencyObject source
                ? ItemsControl.ContainerFromElement(grid, source) as DataGridRow
                : null;

            grid.ContextMenu = (ContextMenu)FindResource(row != null ? "RowMenu" : "EmptyMenu");
        }

        private async void Window_Closed(object sender, EventArgs e)
        {
            try
            {
                if (DataContext is PartsViewModel vm && vm.LoadCommand.CanExecute(null))
                {
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur lors du LoadAsync à la fermeture : {ex}");
            }
        }

        private async void FixedPart_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is not RadioButton radioButton)
                return;

            // Récupère la pièce associée à la ligne sélectionnée.
            if (radioButton.DataContext is not Part part)
                return;

            // Demande au ViewModel de changer la pièce fixe.
            await ViewModel.SetFixedPartAsync(ViewModel.FixedPart, part);
        }

    }
}
