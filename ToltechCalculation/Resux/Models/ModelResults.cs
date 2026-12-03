
using Toltech.Solver.Contracts;

namespace Toltech.App.ToltechCalculation.Resux.Models
{
    #region Modèles internes (consommés par l'UI)

    public class ResultFileMetadata
    {
        public string Projet { get; set; }
        public string USerName { get; set; }
        public string VersionToltech { get; set; }
        public string TypeCalcul { get; set; }
        public string Format { get; set; }
        public string Separator { get; set; }
        public string? ToleranceDbPath { get; set; }
    }
    public class ResultsForReq
    {
        public int IdReq { get; set; }
        public string NameReq { get; set; }
        public double CoordU { get; set; }
        public double CoordV { get; set; }
        public double CoordW { get; set; }

        public int IdPart1 { get; set; }
        public int IdPart2 { get; set; }
        public string NamePart1 { get; set; }
        public string NamePart2 { get; set; }

        public double TargetWC { get; set; }
        public double TargetSTAT { get; set; }

        public List<ResultLinkage> Linkages { get; set; } = new();

        public ResultsForReq ShallowCopy() => (ResultsForReq)MemberwiseClone();

    }
    public class ResultLinkage
    {

        public int IdData { get; set; }
        public string NameData { get; set; }
        public LinkageType Linkage { get; set; }

        public int IdOri { get; set; }
        public int IdExtre { get; set; }

        public string NameOri { get; set; }

        public string NameExtre { get; set; }

        public ToleranceTriplet N { get; set; } = new();
        public ToleranceTriplet T1 { get; set; } = new();
        public ToleranceTriplet T2 { get; set; } = new();
        public ToleranceTriplet Rn { get; set; } = new();
        public ToleranceTriplet RT1 { get; set; } = new();
        public ToleranceTriplet RT2 { get; set; } = new();

        // Construit lors de la lecture
        public double InfluencWCN { get; set; }
        public double InfluencWCT1 { get; set; }
        public double InfluencWCT2 { get; set; }
        public double RotationInfluencWCN { get; set; }
        public double RotationInfluencWCRT1 { get; set; }
        public double RotationInfluencWCRT2 { get; set; }

        public double GlobalContribWCOri { get; set; } // TODO a enlever
        public double GlobalContribWCInt { get; set; } // TODO a enlever
        public double GlobalContribWCExtr { get; set; } // TODO a enlever

        public ResultLinkage ShallowCopy() => (ResultLinkage)MemberwiseClone();


    }
    public class ToleranceTriplet
    {
        public ToleranceDefinition Origin { get; set; }
        public ToleranceDefinition Intermediate { get; set; }
        public ToleranceDefinition Extremity { get; set; }

        public double InflX { get; set; }
        public double InflY { get; set; }
        public double InflZ { get; set; }
        public double Infl { get; set; }
    }
    public class ToleranceDefinition
    {
        public string Id { get; set; }
        public string? Name { get; set; }
        public string? Comment { get; set; }
        public double Value { get; set; }
        public double Infl { get; set; }

        public bool IsDb { get; set; }

    }


    #endregion

    public class ResultSet
    {
        public ResultFileMetadata Metadata { get; set; } = new();
        public List<ResultsForReq> Requirements { get; set; } = new();
    }

    public enum ReqValue { CoordU, CoordV, CoordW, TargetWC, TargetSTAT }

}
