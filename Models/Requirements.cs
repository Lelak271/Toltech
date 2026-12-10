using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using DocumentFormat.OpenXml.Wordprocessing;
using SQLite;
using Toltech.App.ViewModels;
using Toltech.App.Views;

namespace Toltech.App.Models
{
    public partial class Requirements : BaseViewModel
    {
        public Requirements()
        {
            CreateToleranceGroups();
        }

        #region Propriétés éditables (dirty-aware via OnPropertyChanged)

        [PrimaryKey, AutoIncrement]
        public int Id_req { get; set; }

        [ObservableProperty] private double _coordX;
        [ObservableProperty] private double _coordY;
        [ObservableProperty] private double _coordZ;

        [ObservableProperty] private string _nameReq;
        [ObservableProperty] private string _nameTolOri;
        [ObservableProperty] private string _nameTolExtre;

        [ObservableProperty] private string _description1;
        [ObservableProperty] private string _description2;
        [ObservableProperty] private string _commentaire;

        [ObservableProperty] private int _id_tol1;   // -> Id_tol1
        [ObservableProperty] private int _id_tol2;   // -> Id_tol2

        [ObservableProperty] private double _coordU;
        [ObservableProperty] private double _coordV;
        [ObservableProperty] private double _coordW;

        [ObservableProperty] private bool _isActive;

        // CheckBox change => DisplayTolX change aussi
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayTol1))]
        private bool _checkBox1;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayTol2))]
        private bool _checkBox2;

        // tol1 / tol2 : manuels pour conserver le nom de colonne SQLite (minuscule)
        private double _tol1;
        public double tol1
        {
            get => _tol1;
            set
            {
                if (SetProperty(ref _tol1, value))
                    OnPropertyChanged(nameof(DisplayTol1));
            }
        }

        private double _tol2;
        public double tol2
        {
            get => _tol2;
            set
            {
                if (SetProperty(ref _tol2, value))
                    OnPropertyChanged(nameof(DisplayTol2));
            }
        }

        [ObservableProperty] private double _targetWC;
        [ObservableProperty] private double _targetStat;

        #region Parts

        [ObservableProperty] private int? _partReq1Id;
        [ObservableProperty] private int? _partReq2Id;

        private Part _partReq1;
        private Part _partReq2;

        [Ignore]
        public Part PartReq1
        {
            get => _partReq1;
            set
            {
                if (SetProperty(ref _partReq1, value))
                {
                    PartReq1Id = value?.Id ?? 0;
                    OnPropertyChanged(nameof(Part1));
                }
            }
        }

        [Ignore]
        public Part PartReq2
        {
            get => _partReq2;
            set
            {
                if (SetProperty(ref _partReq2, value))
                {
                    PartReq2Id = value?.Id ?? 0;
                    OnPropertyChanged(nameof(Part2));
                }
            }
        }

        [Ignore] public string Part1 => PartReq1?.NamePart;
        [Ignore] public string Part2 => PartReq2?.NamePart;

        #endregion

        #region CheckBox 1

        private double _calculatedTol1;

        [Ignore]
        public double DisplayTol1
        {
            get => CheckBox1 ? _calculatedTol1 : tol1;
            set
            {
                if (CheckBox1)
                    SetCalculatedTol1(value);
                else
                    tol1 = value;   // notifie DisplayTol1 via le setter de tol1
            }
        }

        public void SetCalculatedTol1(double value)
        {
            _calculatedTol1 = value;
            OnPropertyChanged(nameof(DisplayTol1));
        }

        #endregion

        #region CheckBox 2

        private double _calculatedTol2;

        [Ignore]
        public double DisplayTol2
        {
            get => CheckBox2 ? _calculatedTol2 : tol2;
            set
            {
                if (CheckBox2)
                    SetCalculatedTol2(value);
                else
                    tol2 = value;
            }
        }

        public void SetCalculatedTol2(double value)
        {
            _calculatedTol2 = value;
            OnPropertyChanged(nameof(DisplayTol2));
        }

        #endregion

        #endregion

        #region Flags d’état

        private bool _isDirty;
        private bool _isSaving;
        private bool _isOutOfSync;
        private bool _isLoading;

        public bool IsDirty
        {
            get => _isDirty;
            private set
            {
                if (SetProperty(ref _isDirty, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsSaving
        {
            get => _isSaving;
            private set => SetProperty(ref _isSaving, value);
        }

        public bool IsOutOfSync
        {
            get => _isOutOfSync;
            private set => SetProperty(ref _isOutOfSync, value);
        }

        #endregion

        #region Dirty helpers

        /// <summary>Propriétés métier qui rendent l'objet « dirty » quand elles changent.</summary>
        private static readonly HashSet<string> _trackedProperties = new()
        {
            nameof(IsActive),
            nameof(PartReq1Id), nameof(PartReq2Id),
            nameof(CoordX), nameof(CoordY), nameof(CoordZ),
            nameof(CoordU), nameof(CoordV), nameof(CoordW),
            nameof(NameReq), nameof(NameTolOri), nameof(NameTolExtre),
            nameof(Description1), nameof(Description2), nameof(Commentaire),
            nameof(tol1), nameof(tol2),
            nameof(Id_tol1), nameof(Id_tol2),
            nameof(CheckBox1), nameof(CheckBox2),
            nameof(TargetWC), nameof(TargetStat)
        };

        protected override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);

            if (!_isLoading && e.PropertyName is { } name && _trackedProperties.Contains(name))
                MarkDirty();
        }

        private void MarkDirty()
        {
            if (!IsDirty)
                IsDirty = true;

            IsOutOfSync = false;
        }

        public void ClearDirty() => IsDirty = false;
        public void MarkSaving() => IsSaving = true;
        public void ClearSaving() => IsSaving = false;
        public void MarkOutOfSync() => IsOutOfSync = true;

        #endregion

        #region Load / Sync

        public void LoadFromDb(Requirements db)
        {
            if (db == null)
                return;

            BeginLoad();

            Id_req = db.Id_req;

            ApplyValues(db);

            EndLoad();
        }

        /// <summary>
        /// Actualise les propriétés de l'instance courante depuis une autre instance.
        /// Les notifications PropertyChanged sont conservées pour actualiser les bindings.
        /// </summary>
        public void UpdateFrom(Requirements source)
        {
            if (source == null)
                return;

            BeginLoad();

            ApplyValues(source);

            EndLoad();
        }

        /// <summary>
        /// Applique les propriétés communes depuis une autre instance Requirements.
        /// Ne modifie pas l'identifiant de l'entité.
        /// </summary>
        private void ApplyValues(Requirements source)
        {
            IsActive = source.IsActive;

            PartReq1Id = source.PartReq1Id;
            PartReq2Id = source.PartReq2Id;

            CoordX = source.CoordX;
            CoordY = source.CoordY;
            CoordZ = source.CoordZ;

            NameReq = source.NameReq;

            NameTolOri = source.NameTolOri;
            NameTolExtre = source.NameTolExtre;

            Description1 = source.Description1;
            Description2 = source.Description2;

            Commentaire = source.Commentaire;

            tol1 = source.tol1;
            tol2 = source.tol2;

            Id_tol1 = source.Id_tol1;
            Id_tol2 = source.Id_tol2;

            CoordU = source.CoordU;
            CoordV = source.CoordV;
            CoordW = source.CoordW;

            CheckBox1 = source.CheckBox1;
            CheckBox2 = source.CheckBox2;

            TargetWC = source.TargetWC;
            TargetStat = source.TargetStat;
        }
        private void BeginLoad()
        {
            _isLoading = true;
        }

        private void EndLoad()
        {
            _isLoading = false;
            IsDirty = false;
            IsOutOfSync = false;
        }

        #endregion

        #region Tolerances Types

        public ToleranceGroupViewModel Basic { get; private set; }

        private void CreateToleranceGroups()
        {
            // =====================================================
            // R
            // =====================================================

            Basic = new ToleranceGroupViewModel(

                ToleranceKind.R,

                new ToleranceSlotViewModel(
                    this,
                    ToleranceKind.R,
                    TolerancePosition.Extremity,
                    x => x.NameTolExtre,
                    x => x.Description1,
                    x => x.tol1,
                    x => x.Id_tol1,
                    x => x.CheckBox1),

                new ToleranceSlotViewModel(
                    this,
                     ToleranceKind.R,
                    TolerancePosition.Intermediate,
                    x => x.NameTolExtre,
                    x => x.Description1,
                    x => x.tol1,
                    x => x.Id_tol1,
                    x => x.CheckBox1),

                new ToleranceSlotViewModel(
                    this,
                    ToleranceKind.R,
                    TolerancePosition.Origin,
                    x => x.NameTolOri,
                    x => x.Description2,
                    x => x.tol2,
                    x => x.Id_tol2,
                    x => x.CheckBox2));

        }
            #endregion
       
    }
}
