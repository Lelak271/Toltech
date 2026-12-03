using Toltech.App.FrontEnd.Controls;
using Toltech.App.ViewModels;
using Toltech.App.Services;

namespace Toltech.App.Front
{
    /// <summary>
    /// Fenêtre de sélection d'une tolérance de la base de données.
    /// Surcouche de <see cref="TolerancePanelWindow"/> en mode sélection : aucun XAML propre,
    /// l'API utilisée par les appelants (constructeur, Owner, ToleranceSelected, ShowDialog) est conservée.
    /// </summary>
    public sealed class SelectFloatingPanelDB : TolerancePanelWindow
    {
        public MainViewModel MainVM { get; }

        /// <summary>Levé quand l'utilisateur lie une tolérance ; la fenêtre se ferme ensuite.</summary>
        public event EventHandler<ToleranceSelectedEventArgs>? ToleranceSelected;

        public SelectFloatingPanelDB(MainViewModel mainVM) : base(CreateViewModel(mainVM), true)
        {
            MainVM = mainVM;

            Title = "Sélection d'une tolérance";

            ViewModel.ToleranceSelected += OnViewModelToleranceSelected;
            Closed += (_, _) => ViewModel.ToleranceSelected -= OnViewModelToleranceSelected;
        }

        private static TolerancesViewModel CreateViewModel(MainViewModel mainVM)
        {
            ArgumentNullException.ThrowIfNull(mainVM);

            mainVM.ToleranceVM.IsSelectionMode = true;
            return mainVM.ToleranceVM;
        }

        private void OnViewModelToleranceSelected(object? sender, ToleranceSelectedEventArgs e)
        {
            ToleranceSelected?.Invoke(this, e);
            Close();
        }
    }
}
