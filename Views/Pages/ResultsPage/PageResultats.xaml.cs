using System.Data;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Toltech.App.FrontEnd.Controls;
using Toltech.App.Models;
using Toltech.App.Models.Mapping;
using Toltech.App.Services;
using Toltech.App.Services.Dialog;
using Toltech.App.Services.Logging;
using Toltech.App.Services.Notification;
using Toltech.App.ToltechCalculation.Helpers;
using Toltech.App.ToltechCalculation.Resux;
using Toltech.App.ViewModels;
using Toltech.Solver.Contracts;

namespace Toltech.App.Views
{
    public partial class PageResultats : UserControl
    {
        #region Champs privés

        private readonly ComputeValidationService _computeValidationService;
        private IComputeEngine _computeEngine;
        private ResuxSerializer _resuxSerializer;
        private readonly ResuxSerializer2 _resux = new();

        private INotificationService _notificationService;
        private IDialogService _dialog;
        private ILoggerService _logger;

        private ResultsViewModel ResultsVM; // TODO pas joli l'appel

        private readonly MainViewModel mainVM; // TODO pas joli l'appel
        public PageResultats()
        {
            InitializeComponent();

            Loaded += PageResultats_Loaded;

            _computeEngine = App.MainVM.ComputeEngine; // TODO enlever couplage en passant par la VM avec injection de Icompute
            _computeValidationService = App.MainVM.ComputeValidationService;

            _resuxSerializer = new ResuxSerializer();
            this.Loaded += PageResultats_Loaded;

            BarChartControl1.ParentPage = this;
            CrossTableControl1.ParentPage = this;
            BchartReqsControl.ParentPage = this;

        }


        #endregion

        #region Méthodes d'initialisation

        private void PageResultats_Loaded(object sender, RoutedEventArgs e)
        {
            CbAllReqs.IsChecked = false;

            if (DataContext is ResultsViewModel vm)
            {
                ResultsVM = vm;

                _dialog = App.DialogService;
                _logger = App.Logger;
                _notificationService = App.NotificationService;
            }
        }
        #endregion

        #region Zone de calculs -Méthode OneMatrix

        private async Task LaunchStudyV2()
        {
            var stopwatch = Stopwatch.StartNew();

            var activePartIds = (await DatabaseService.ActiveInstance.GetAllPartsAsync())
            .Where(p => p.IsActive)
            .Select(p => p.Id)
            .ToHashSet();

            var modelData = (await DatabaseService.ActiveInstance.GetAllModelDataAsync())
           .Where(m =>
               m.Active &&
               activePartIds.Contains(m.OriginePartId) &&
               m.ExtremitePartId.HasValue && activePartIds.Contains(m.ExtremitePartId.Value))
           .ToList();

            var computeModelData = modelData
                        .Select(m => m.ToCompute())
                        .ToList();

            var exigencesSelectionnees = RequirementsList.SelectedItems.Cast<Requirements>().ToList();
            var computeRequirements = exigencesSelectionnees
                        .Select(r => r.ToCompute())
                        .ToList();


            if (!await _computeValidationService.ValidationCalculsAsync(computeModelData, computeRequirements))
                return;

            var loader = new LoadingWindow();
            loader.Show();

            IProgress<string> progress = new Progress<string>(message =>
            {
                loader.UpdateMessage(message);
            });

            int total = exigencesSelectionnees.Count;
            int index = 0;
            ComputeResult AllResults;

            try
            {
                Debug.WriteLine("Initialisation de MainComputeService...");

                var fixPart = await DatabaseService.ActiveInstance.GetFixedPartAsync();

                var request = new ComputeRequest
                {
                    ModelData = computeModelData,

                    Requirements = computeRequirements,

                    IdFixPart = fixPart.Id
                };

                AllResults = await _computeEngine.ComputeAsync(request);

                //string filePathResx = await _resuxSerializer.WriteResultsToFileV3Async(AllResults, exigencesSelectionnees);

                string filePathResx = await _resux.WriteResultsToFileV3Async(AllResults, exigencesSelectionnees);

                ResultsVM.SetFileResx(filePathResx);

                await Application.Current.Dispatcher.InvokeAsync(async () =>
                        {
                            _notificationService.ShowNotifAsync("Fin des résultats", false);

                            await BarChartControl1.LoadRequirementsToComboBox(ModelManager.FilePathResx);
                            await CrossTableControl1.GenerateAndDisplayCrossTable(ModelManager.FilePathResx);
                            BchartReqsControl.LoadBartChartReqs();
                            StackChainControl1.Initialize(_resux.Session);
                        }); ;
                loader.Close();
                Debug.WriteLine("Fin de l'étude des Exigences !");

                stopwatch.Stop();
                var elapsedMs = stopwatch.ElapsedMilliseconds;

            }
            catch (Exception ex)
            {
                loader.Close();
            }
        }

        private async void LauchComputeV2_Click(object sender, RoutedEventArgs e)
        {
            var exigencesSelectionnees = RequirementsList.SelectedItems.Cast<Requirements>().ToList();
            if (!exigencesSelectionnees.Any())
            {
                MessageBox.Show("Veuillez sélectionner au moins une exigence.", "Toltech information", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            await LaunchStudyV2();
        }
        #endregion

        #region Chargement de l'interface via RESUX et fonction IMP/EXP FICHIER

        // Fonction UI pour importer RESUX
        private async void ImportResx_Click(object sender, RoutedEventArgs e)
        {
            await ImportResxBack();
            //await BarChartControl1.LoadRequirementsToComboBox(ModelManager.FilePathResx);
            await CrossTableControl1.GenerateAndDisplayCrossTable(ModelManager.FilePathResx);
            BchartReqsControl.LoadBartChartReqs();
        }

        //Fonction INTERNE pour importer RESUX
        private async Task ImportResxBack()
        {
            string _selectedFilePath;
            string resultsPath = ModelManager.FilePathResx;

            var dlg = new OpenFileDialog
            {
                Title = "Sélectionnez un fichier de résultats",
                Filter = "Fichiers texte (*.resux)|*.resux|Tous les fichiers (*.*)|*.*",
                InitialDirectory = resultsPath
            };

            if (dlg.ShowDialog() == true)
            {
                _selectedFilePath = dlg.FileName;
                ModelManager.FilePathResx = _selectedFilePath;
            }
        }

        //Exporter un fichier resultats
        private void ExportResx_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Récupération du chemin source du fichier à exporter
                string sourceFilePath = ModelManager.FilePathResx;
                if (string.IsNullOrEmpty(sourceFilePath) || !File.Exists(sourceFilePath))
                {
                    MessageBox.Show("Le fichier source est introuvable.", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Dossier par défaut pour la sauvegarde
                string initialDirectory = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "TolTech\\Results"
                );
                Directory.CreateDirectory(initialDirectory);

                string nameModel = System.IO.Path.GetFileNameWithoutExtension(ModelManager.ModelActif);
                string extension = ".resux";

                // Boîte de dialogue pour choisir l’emplacement de sauvegarde
                var dlg = new SaveFileDialog
                {
                    Title = "Enregistrer les résultats sous",
                    Filter = $"{extension.ToUpper()} files (*{extension})|*{extension}|Tous les fichiers (*.*)|*.*",
                    InitialDirectory = initialDirectory,
                    FileName = $"Resultats_{nameModel}{extension}",
                    AddExtension = false,
                    OverwritePrompt = true
                };

                bool? result = dlg.ShowDialog();
                if (result == true)
                {
                    string destinationFilePath = dlg.FileName;

                    // Copie du fichier source vers la destination sélectionnée
                    File.Copy(sourceFilePath, destinationFilePath, overwrite: true);
                    MessageBox.Show("Exportation réussie.", "Succès", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erreur lors de l'exportation : {ex.Message}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Fonctions UI 

        private Dictionary<string, GridLength> originalRowHeights = new();
        private HashSet<string> minimizedRows = new();

        private void ToggleRowHeight_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button || button.Tag is not string rowName)
                return;

            if (FindName(rowName) is not RowDefinition targetRow)
                return;

            // Vérifier si la row est minimisée (40px)
            bool isMinimized = targetRow.Height.IsAbsolute && targetRow.Height.Value <= 40;

            if (isMinimized)
            {
                // Expand = 1*
                targetRow.Height = new GridLength(1, GridUnitType.Star);
                SetButtonIcon(button, "\uE77A"); // expand
            }
            else
            {
                // Minimize = 40px
                targetRow.Height = new GridLength(40, GridUnitType.Pixel);
                SetButtonIcon(button, "\uE718"); // collapse
            }
        }

        private void SetButtonIcon(Button button, string icon)
        {
            button.Content = icon;
            //button.FontFamily = new FontFamily("Segoe MDL2 Assets"); // TODO vérifier si nécessaire
        }

        private void MenuActivateV1_Click(object sender, RoutedEventArgs e)
        {
            // On met à jour le texte du bouton
            BtnCompute.Content = "Lancer V1";

            // On change dynamiquement l'événement associé
            BtnCompute.Click -= LauchComputeV2_Click; // retire V2 si présent
        }

        // Active le mode V2
        private void MenuActivateV2_Click(object sender, RoutedEventArgs e)
        {
            BtnCompute.Content = "Lancer V2";

            BtnCompute.Click -= LauchComputeV2_Click;
            BtnCompute.Click += LauchComputeV2_Click;
        }

        // Largeur minimale du panneau droit quand collapsé
        private readonly GridLength _collapsedRightWidth = new GridLength(50);
        // Largeur du panneau droit quand expandé
        private readonly GridLength _expandedRightWidth = new GridLength(1.2, GridUnitType.Star);

        // Largeur de la colonne gauche
        private readonly GridLength _leftExpandedWidth = new GridLength(3, GridUnitType.Star);
        private readonly GridLength _leftCollapsedWidth = new GridLength(1, GridUnitType.Star);

        private void Expander_Collapsed(object sender, RoutedEventArgs e)
        {
            RightColumn.Width = _collapsedRightWidth;   // réduire panneau droit
            LeftColumn.Width = _leftCollapsedWidth;     // agrandir colonne gauche proportionnellement
        }

        private void Expander_Expanded(object sender, RoutedEventArgs e)
        {
            RightColumn.Width = _expandedRightWidth;    // largeur normale panneau droit
            LeftColumn.Width = _leftExpandedWidth;      // largeur normale colonne gauche
        }


        private bool _isUpdatingSelection = false;
        private void CbAllReqs_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingSelection) return;

            _isUpdatingSelection = true;
            if (CbAllReqs.IsChecked == true)
            {
                // Sélectionner tous les éléments
                RequirementsList.SelectAll();
            }
            else
            {
                // Désélectionner tous les éléments
                RequirementsList.UnselectAll();
            }
            _isUpdatingSelection = false;
        }

        private void RequirementsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSelection) return; // Ignore si on met à jour depuis la CheckBox

            // Dès qu'un item est sélectionné/désélectionné manuellement, décocher CbAllReqs
            if (CbAllReqs.IsChecked == true)
            {
                CbAllReqs.IsChecked = false;
            }
        }


        private void CopyPath_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(PathResuxText.Text))
                Clipboard.SetText(PathResuxText.Text);

            _notificationService.ShowNotifAsync("Texte copier dans le presse papier...");
            _logger.LogInfo($"Texte copier dans le presse papier : {PathResuxText.Text}");
        }

        #endregion
    }
}
