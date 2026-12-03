using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using Toltech.App.FrontEnd.Controls;
using Toltech.App.FrontEnd.GraphePage.Controls;
using Toltech.App.ToltechCalculation.Helpers;
using Toltech.App.Utilities;
using Toltech.App.ViewModels;

namespace Toltech.App.Views
{
    public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
    {
        private readonly MainViewModel _mainVM;

        private MainGraphe? _maingraphe;
        private readonly ComputeValidationService _computeValidationService;

        #region Constructeur
        public MainWindow(MainViewModel mainVM)
        {
            InitializeComponent();

            _mainVM = mainVM;
            DataContext = _mainVM;

            _computeValidationService = _mainVM.ComputeValidationService;

            RestoreWindowPosition();

            _mainVM.PropertyChanged -= MainViewModel_PropertyChanged;
            _mainVM.PropertyChanged += MainViewModel_PropertyChanged;

        }

        private void MainViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.IsTreeViewVisible))
            {
                UpdateTreeLayout();
            }
        }

        #endregion

        #region Interface UI "Calculs"

        // Vérification de l'isostatisme de toutes les parts
        private async void CheckInverseButton_Click(object sender, RoutedEventArgs e)
        {
            if (!ModelValidationHelper.CheckModelActif(true))
                return;

            Debug.WriteLine("[MainWindow] - CheckInverseButton_Click");
            await _computeValidationService.CheckIsoForAllPartAsync();
        }

        private async void ValidateGraphDataButton_Click(object sender, RoutedEventArgs e)
        {
            // Vérification du graphe avant d'afficher la matrice 
            // null paramètre pour verifier toutes les requirments de la DB
            bool isGraphValid = await _computeValidationService.ValidateGraphDataAsync(true, null);
        }

        private void GenerateGraph_Click(object sender, RoutedEventArgs e)
        {
            _maingraphe = new MainGraphe(_mainVM);
            _maingraphe.Show();
        }

        #endregion

        #region Database

        private readonly Dictionary<Type, Window> _openWindows = new();

        private void ShowSingle<T>(Func<T> create) where T : Window
        {
            if (_openWindows.TryGetValue(typeof(T), out var existing))
            {
                if (existing.WindowState == WindowState.Minimized)
                    existing.WindowState = WindowState.Normal;

                existing.Activate();
                return;
            }

            var window = create();
            window.Owner = this;
            window.Closed += (_, _) => _openWindows.Remove(typeof(T));
            _openWindows[typeof(T)] = window;
            window.Show();
        }

        private void OpenFloatingPartPanel_Click(object sender, RoutedEventArgs e)
        {
            if (!ModelValidationHelper.CheckModelActif(true))
                return;

            ShowSingle(() => new PartPanelWindow(_mainVM.PartVM));
        }
        private void OpenFloatingTolerancePanel_Click(object sender, RoutedEventArgs e)
        {
            if (!ModelValidationHelper.CheckModelActif(true))
                return;

            ShowSingle(() => new TolerancePanelWindow(_mainVM.ToleranceVM));
        }

        #endregion

        #region Paramètre
        private void OpenFloatingParametre_Click(object sender, RoutedEventArgs e)
        {
            var floatingWindow = new SettingsPage();
            floatingWindow.Owner = this; // Associe à la fenêtre principale
            floatingWindow.Show(); // Non modal

        }
        #endregion

        #region Main Ribbon Custom

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // Enregistre la géométrie uniquement lorsque la fenêtre
            // est dans son état normal.
            if (WindowState == WindowState.Normal)
            {
                Properties.Settings.Default.WindowLeft = Left;
                Properties.Settings.Default.WindowTop = Top;
                Properties.Settings.Default.WindowWidth = Width;
                Properties.Settings.Default.WindowHeight = Height;
            }

            // Conserve séparément l'état maximisé.
            Properties.Settings.Default.WindowMaximized =
                WindowState == WindowState.Maximized;

            // Persiste les paramètres utilisateur.
            Properties.Settings.Default.Save();

            base.OnClosing(e);
        }

        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            _mainVM.Logger.LogDebug("Main window minimized.");
        }

        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            _mainVM.Logger.LogDebug("Main window maximized.");
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            _mainVM.Logger.LogDebug("Main window closed.");
        }

        private void ThemeChanged_Click(object sender, RoutedEventArgs e)
        {
            // Changement de theme via Binding sur Instance de App.Setting
            _mainVM.ThemeChanged();
        }

        private void RestoreWindowPosition()
        {
            var settings = Properties.Settings.Default;

            // Restaure la position et les dimensions enregistrées.
            Left = settings.WindowLeft;
            Top = settings.WindowTop;
            Width = settings.WindowWidth;
            Height = settings.WindowHeight;

            // Restaure l'état de la fenêtre.
            WindowState = settings.WindowMaximized
                ? WindowState.Maximized
                : WindowState.Normal;
        }


        #endregion


        #region Pin Tree

        private bool _isTreePinned = true;

        private double _treeWidth = 250;

        private const double TreeCollapsedWidth = 25;

        private void UpdateTreeLayout(bool animate = true)
        {
            bool isVisible = DataContext is MainViewModel vm && vm.IsTreeViewVisible;

            if (!isVisible)
            {
                if (_isTreePinned && TreeColumn.ActualWidth > TreeCollapsedWidth)
                    _treeWidth = TreeColumn.ActualWidth;

                // Changement d'onglet : masquage immédiat, sans animation
                TreeColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
                TreeColumn.Width = new GridLength(0);
                TreeSplitterColumn.Width = new GridLength(0);
                return;
            }

            TreeSplitterColumn.Width = new GridLength(5);

            if (_isTreePinned)
            {
                // DÉPLOIEMENT : on affiche le contenu d'abord, puis la colonne s'agrandit
                TreeBorder.Width = double.NaN;
                TreeSplitter.IsEnabled = true;

                TreeView.Visibility = Visibility.Visible;
                TreeHideText.Visibility = Visibility.Collapsed;
                PinTreeButton.HorizontalAlignment = HorizontalAlignment.Right;

                AnimateColumnWidth(TreeColumn, _treeWidth, animate);
            }
            else
            {
                // RÉDUCTION : la colonne rétrécit, puis on bascule l'affichage à la fin
                if (TreeColumn.ActualWidth > TreeCollapsedWidth)
                    _treeWidth = TreeColumn.ActualWidth;

                TreeSplitter.IsEnabled = false;

                AnimateColumnWidth(TreeColumn, TreeCollapsedWidth, animate, () =>
                {
                    TreeBorder.Width = TreeCollapsedWidth;
                    TreeView.Visibility = Visibility.Collapsed;
                    TreeHideText.Visibility = Visibility.Visible;
                    PinTreeButton.HorizontalAlignment = HorizontalAlignment.Center;
                });
            }

            PinTreeButton.Icon = new Wpf.Ui.Controls.SymbolIcon(
                _isTreePinned
                    ? Wpf.Ui.Controls.SymbolRegular.Pin24
                    : Wpf.Ui.Controls.SymbolRegular.PinOff24);

            PinTreeButton.ToolTip = _isTreePinned
                ? "Désépingler l'arborescence"
                : "Épingler l'arborescence";
        }

        #region Animation Tree Border
     
        private const int TreeAnimationMs = 220;

        private void AnimateColumnWidth(ColumnDefinition column, double to, bool animate, Action? completed = null)
        {
            double from = column.ActualWidth;

            // Pas d'animation (premier affichage) ou rien à animer
            if (!animate || Math.Abs(from - to) < 0.5)
            {
                column.BeginAnimation(ColumnDefinition.WidthProperty, null);
                column.Width = new GridLength(to);
                completed?.Invoke();
                return;
            }

            var animation = new GridLengthAnimation
            {
                From = new GridLength(from),
                To = new GridLength(to),
                Duration = TimeSpan.FromMilliseconds(TreeAnimationMs),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
                FillBehavior = FillBehavior.Stop   // important : libère la propriété à la fin
            };

            animation.Completed += (_, _) => completed?.Invoke();

            // Valeur finale locale : c'est elle qui reste une fois l'animation terminée
            // (et qui permet au GridSplitter de refonctionner ensuite).
            column.Width = new GridLength(to);
            column.BeginAnimation(ColumnDefinition.WidthProperty, animation);
        }

        public class GridLengthAnimation : AnimationTimeline
        {
            public static readonly DependencyProperty FromProperty =
                DependencyProperty.Register(nameof(From), typeof(GridLength), typeof(GridLengthAnimation));

            public static readonly DependencyProperty ToProperty =
                DependencyProperty.Register(nameof(To), typeof(GridLength), typeof(GridLengthAnimation));

            public static readonly DependencyProperty EasingFunctionProperty =
                DependencyProperty.Register(nameof(EasingFunction), typeof(IEasingFunction), typeof(GridLengthAnimation));

            public GridLength From
            {
                get => (GridLength)GetValue(FromProperty);
                set => SetValue(FromProperty, value);
            }

            public GridLength To
            {
                get => (GridLength)GetValue(ToProperty);
                set => SetValue(ToProperty, value);
            }

            public IEasingFunction? EasingFunction
            {
                get => (IEasingFunction?)GetValue(EasingFunctionProperty);
                set => SetValue(EasingFunctionProperty, value);
            }

            public override Type TargetPropertyType => typeof(GridLength);

            protected override Freezable CreateInstanceCore() => new GridLengthAnimation();

            public override object GetCurrentValue(object defaultOriginValue,
                                                   object defaultDestinationValue,
                                                   AnimationClock animationClock)
            {
                double from = From.Value;
                double to = To.Value;
                double progress = animationClock.CurrentProgress ?? 0;

                if (EasingFunction != null)
                    progress = EasingFunction.Ease(progress);

                return new GridLength(from + (to - from) * progress, GridUnitType.Pixel);
            }
        }

        #endregion
        private void PinTreeButton_Click(object sender, RoutedEventArgs e)
        {
            _isTreePinned = !_isTreePinned;

            // Mémorise la largeur avant de réduire l'arborescence.
            if (!_isTreePinned && TreeColumn.ActualWidth > TreeCollapsedWidth)
            {
                _treeWidth = TreeColumn.ActualWidth;
            }

            // Applique la nouvelle disposition.
            UpdateTreeLayout();
        }

        #endregion
    }

}
