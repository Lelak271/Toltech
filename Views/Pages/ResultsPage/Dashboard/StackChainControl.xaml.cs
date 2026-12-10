using System.Globalization;
using System.Windows.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Toltech.App.ToltechCalculation.Resux.Services;
using Toltech.App.Views.Pages.ResultsPage.Dashboard;

namespace Toltech.App.FrontEnd.Controls.Dashboard
{
    public partial class StackChainControl : UserControl
    {
        private readonly StackChainViewModel _vm = new();
        private StackChainViewMode? _groupedMode;
        public StackChainControl()
        {
            InitializeComponent();

            DataContext = _vm;
            ApplyGrouping();
            _vm.DisplayViewChanged += OnDisplayViewChanged;

            Loaded += (_, _) => RefreshColumnWidths();
            ResultsGrid.SizeChanged += (_, e) =>
            {
                if (e.WidthChanged)
                    RefreshColumnWidths();
            };

            _vm.ErrorOccurred += message =>
                MessageBox.Show(
                    message,
                    "Erreur de lecture",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
        }

        //private void ApplyGrouping()
        //{
        //    if (_groupedMode == _vm.ViewMode ||
        //        Resources["RowsView"] is not CollectionViewSource src)
        //        return;

        //    _groupedMode = _vm.ViewMode;

        //    src.GroupDescriptions.Clear();
        //    src.GroupDescriptions.Add(new PropertyGroupDescription("RequirementId"));

        //    if (_vm.ViewMode != StackChainViewMode.AllTolerances)
        //        src.GroupDescriptions.Add(new PropertyGroupDescription("DisplayGroupKey"));

        //    // La colonne Liaisons est redondante en mode "Par liaison" (déjà groupé par liaison)
        //    LinkageColumn.Visibility = _vm.ViewMode == StackChainViewMode.ByLinkage
        //        ? Visibility.Collapsed
        //        : Visibility.Visible;

        //    // Suffixe du compteur du niveau 1
        //    Resources["CountSuffix"] = _vm.ViewMode == StackChainViewMode.ByLinkage
        //        ? "liaisons"
        //        : "tolérances";

        //}

        private void OnDisplayViewChanged()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
            {
                ApplyGrouping();                   // <-- ajout
                if (Resources["RowsView"] is CollectionViewSource rowsView)
                    rowsView.View?.Refresh();
            }));
        }

       

        public void Initialize(ResultsSession session)
        {
            _vm.SetSession(session);
        }

        public void LoadFile(string path)
        {
            _vm.LoadFile(path);
        }

        public void Refresh()
        {
            _vm.Refresh();
        }

        #region Groupement et colonnes

        private void ApplyGrouping()
        {
            if (_groupedMode == _vm.ViewMode ||
                Resources["RowsView"] is not CollectionViewSource src)
                return;

            _groupedMode = _vm.ViewMode;

            src.GroupDescriptions.Clear();
            src.GroupDescriptions.Add(new PropertyGroupDescription("RequirementId"));

            if (_vm.ViewMode != StackChainViewMode.AllTolerances)
                src.GroupDescriptions.Add(new PropertyGroupDescription("DisplayGroupKey"));

            // La colonne Liaisons est redondante en mode "Par liaison" (déjà groupé par liaison).
            // On ne touche à la Visibility que si elle change, pour éviter une invalidation inutile.
            Visibility linkageVisibility = _vm.ViewMode == StackChainViewMode.ByLinkage
                ? Visibility.Collapsed
                : Visibility.Visible;

            if (LinkageColumn.Visibility != linkageVisibility)
                LinkageColumn.Visibility = linkageVisibility;

            // Suffixe du compteur du niveau 1
            Resources["CountSuffix"] = _vm.ViewMode == StackChainViewMode.ByLinkage
                ? "liaisons"
                : "tolérances";
        }

        /// <summary>Force le recalcul de la répartition des largeurs (colonne *).</summary>
        private void RefreshColumnWidths()
        {
            DataGridLength width = CommentColumn.Width;   // "*"
            CommentColumn.Width = DataGridLength.Auto;    // invalide le calcul
            CommentColumn.Width = width;                  // restaure "*"
            ResultsGrid.UpdateLayout();
        }

        private void CloseSettings_Click(object sender, RoutedEventArgs e) => BtnSettings.IsChecked = false;


        #endregion
    }



}