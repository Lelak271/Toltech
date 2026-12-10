using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Toltech.App.Converters;
using Toltech.App.Models;
using Toltech.App.Services;
using Toltech.Solver.Contracts;
using Toltech.App.ToltechCalculation.Resux.Models;
using Toltech.App.ToltechCalculation.Resux.Services;
using Toltech.App.ToltechCalculation.Resux.DTO;
using QuickGraph;

namespace Toltech.App.ToltechCalculation.Resux
{
    /// ResuxSerializer — sérialisation et lecture des fichiers .resux (JSON)
    public class ResuxSerializer
    {

        #region Options JSON partagées

        private static readonly JsonSerializerOptions WriteOptions = new()
        {
            WriteIndented = true
        };

        private static readonly JsonSerializerOptions ReadOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        #endregion

        #region Lecture

        public ResultsForReq LoadInfluencedWCFromFile(
            int targetIdReq,
            string filePath,
            double Ucoord = 0, double Vcoord = 0, double Wcoord = 0)
        {
            var result = new ResultsForReq { IdReq = targetIdReq };

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return result;

            var root = new ResuxFileStore().Load(filePath);
            var reqJson = root?.Resultats.FirstOrDefault(r => r.IdReq == targetIdReq);
            if (reqJson == null) return result;

            // Direction : libre si fournie, sinon direction de l'exigence
            double freeNorm = Math.Sqrt(Ucoord * Ucoord + Vcoord * Vcoord + Wcoord * Wcoord);
            double dirU = freeNorm > 0 ? Ucoord : reqJson.CoordU;
            double dirV = freeNorm > 0 ? Vcoord : reqJson.CoordV;
            double dirW = freeNorm > 0 ? Wcoord : reqJson.CoordW;

            result.NameReq = reqJson.NameReq;
            result.CoordU = reqJson.CoordU;
            result.CoordV = reqJson.CoordV;
            result.CoordW = reqJson.CoordW;
            result.IdPart1 = reqJson.IdPart1;

            result.TargetWC = reqJson.TargetWC;
            result.TargetStat = reqJson.TargetSTAT;

            result.Linkages = reqJson.Linkages.Select(d =>
            {
                // Mappe un ToleranceTripletJson → ToleranceTriplet (modèle interne)
                Models.ToleranceTriplet MapTriplet(ToleranceTripletJson t) => new()
                {
                    Origin = MapDef(t?.Origin),
                    Intermediate = MapDef(t?.Intermediate),
                    Extremity = MapDef(t?.Extremity),
                    InflX = t?.InflX ?? 0,
                    InflY = t?.InflY ?? 0,
                    InflZ = t?.InflZ ?? 0,
                    Infl = t?.Infl ?? 0
                };

                //// Calcule l'influence WC pour chaque position d'un triplet
                //double InflWC(ToleranceDefinitionJson def) =>
                //    ComputeInfluenceWC(def?.InflX ?? 0, def?.InflY ?? 0, def?.InflZ ?? 0, dirU, dirV, dirW);

                // Somme absolue des influences WC sur tous les axes et toutes les positions
                double SumTripletInfl(ToleranceTripletJson t) =>
                    Math.Abs(ComputeInfluenceWC(t?.InflX ?? 0, t?.InflY ?? 0, t?.InflZ ?? 0, dirU, dirV, dirW));

                var allTriplets = new[] { d.N, d.T1, d.T2, d.Rn, d.RT1, d.RT2 };

                var translationTriplets = new[] { d.N, d.T1, d.T2 };
                var rotationTriplets = new[] { d.Rn, d.RT1, d.RT2 };

                double globalInfluencWCN = SumTripletInfl(d.N);
                double globalInfluencWCT1 = SumTripletInfl(d.T1);
                double globalInfluencWCT2 = SumTripletInfl(d.T2);
                double globalRotationInfluencWCRn = SumTripletInfl(d.Rn);
                double globalRotationInfluencWCRT1 = SumTripletInfl(d.RT1);
                double globalRotationInfluencWCRT2 = SumTripletInfl(d.RT2);

                return new ResultLinkage
                {
                    IdData = d.IdData,
                    NameData = d.NameData,
                    IdOri = d.IdOri,
                    IdExtre = d.IdExtre,
                    Linkage = d.Linkage,

                    N = MapTriplet(d.N),
                    T1 = MapTriplet(d.T1),
                    T2 = MapTriplet(d.T2),
                    Rn = MapTriplet(d.Rn),
                    RT1 = MapTriplet(d.RT1),
                    RT2 = MapTriplet(d.RT2),

                    InfluencWCN = globalInfluencWCN,
                    InfluencWCT1 = globalInfluencWCT1,
                    InfluencWCT2 = globalInfluencWCT2,
                    RotationInfluencWCN = globalRotationInfluencWCRn,
                    RotationInfluencWCRT1 = globalRotationInfluencWCRT1,
                    RotationInfluencWCRT2 = globalRotationInfluencWCRT2,


                    GlobalContribWCOri =
                      Math.Abs((translationTriplets[0]?.Origin?.Value ?? 0) * globalInfluencWCN)
                    + Math.Abs((translationTriplets[1]?.Origin?.Value ?? 0) * globalInfluencWCT1)
                    + Math.Abs((translationTriplets[2]?.Origin?.Value ?? 0) * globalInfluencWCT2)
                    + Math.Abs((rotationTriplets[0]?.Origin?.Value ?? 0) * globalRotationInfluencWCRn)
                    + Math.Abs((rotationTriplets[1]?.Origin?.Value ?? 0) * globalRotationInfluencWCRT1)
                    + Math.Abs((rotationTriplets[2]?.Origin?.Value ?? 0) * globalRotationInfluencWCRT2),

                    GlobalContribWCInt =
                      Math.Abs((translationTriplets[0]?.Intermediate?.Value ?? 0) * globalInfluencWCN)
                    + Math.Abs((translationTriplets[1]?.Intermediate?.Value ?? 0) * globalInfluencWCT1)
                    + Math.Abs((translationTriplets[2]?.Intermediate?.Value ?? 0) * globalInfluencWCT2)
                    + Math.Abs((rotationTriplets[0]?.Intermediate?.Value ?? 0) * globalRotationInfluencWCRn)
                    + Math.Abs((rotationTriplets[1]?.Intermediate?.Value ?? 0) * globalRotationInfluencWCRT1)
                    + Math.Abs((rotationTriplets[2]?.Intermediate?.Value ?? 0) * globalRotationInfluencWCRT2),

                    GlobalContribWCExtr =
                      Math.Abs((translationTriplets[0]?.Extremity?.Value ?? 0) * globalInfluencWCN)
                    + Math.Abs((translationTriplets[1]?.Extremity?.Value ?? 0) * globalInfluencWCT1)
                    + Math.Abs((translationTriplets[2]?.Extremity?.Value ?? 0) * globalInfluencWCT2)
                    + Math.Abs((rotationTriplets[0]?.Extremity?.Value ?? 0) * globalRotationInfluencWCRn)
                    + Math.Abs((rotationTriplets[1]?.Extremity?.Value ?? 0) * globalRotationInfluencWCRT1)
                    + Math.Abs((rotationTriplets[2]?.Extremity?.Value ?? 0) * globalRotationInfluencWCRT2),
                };
            }).ToList();

            return result;
        }

        public HashSet<int> GetAllReqIdsFromFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return new HashSet<int>();

            var root = JsonSerializer.Deserialize<ResultFileMetadataJson>(File.ReadAllText(filePath), ReadOptions);
            return root?.Resultats.Select(r => r.IdReq).ToHashSet() ?? new HashSet<int>();
        }

        public ResultFileMetadata ExtractMetadataFromFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            var root = JsonSerializer.Deserialize<ResultFileMetadataJson>(File.ReadAllText(filePath), ReadOptions);
            if (root == null) return null;

            return new ResultFileMetadata
            {
                Projet = root.Projet,
                USerName = root.UserName,
                VersionToltech = root.Version,
                TypeCalcul = root.TypeCalcul,
                Format = "JSON (.resux)",
                Separator = "N/A",
            };
        }

        #endregion

        #region Helpers privés

        private static Models.ToleranceDefinition MapDef(ToleranceDefinitionJson? dto) => new()
        {
            Id = dto?.Id,
            IsDb = dto?.IsDb ?? false,
            Name = dto?.Name,
            Comment = dto?.Comment,
            Value = dto?.Value ?? 0,
            //InflX = dto?.InflX ?? 0,
            //InflY = dto?.InflY ?? 0,
            //InflZ = dto?.InflZ ?? 0,
            //Infl = dto?.Infl ?? 0,
        };

        #endregion

        #region Helpers privés

        /// <summary>
        /// Projection signée du vecteur d'influence sur la direction unitaire (u, v, w).
        /// </summary>
        public static double ComputeInfluenceWC(
            double inflX, double inflY, double inflZ,
            double dirU, double dirV, double dirW)
        {
            if (double.IsNaN(inflX) || double.IsNaN(inflY) || double.IsNaN(inflZ) ||
                double.IsNaN(dirU) || double.IsNaN(dirV) || double.IsNaN(dirW))
                return 0.0;

            double dirNorm = Math.Sqrt(dirU * dirU + dirV * dirV + dirW * dirW);
            if (Math.Abs(dirNorm) < Constants.EPSILON) return 0.0;

            return (inflX * dirU + inflY * dirV + inflZ * dirW) / dirNorm;
        }


        public List<(int IdReq, string Name)> ExtractReqHeaders(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return new List<(int, string)>();

            var root = JsonSerializer.Deserialize<ResultFileMetadataJson>(File.ReadAllText(filePath), ReadOptions);

            return root?.Resultats
                .Select(r => (r.IdReq, r.NameReq))
                .ToList()
                ?? new List<(int, string)>();
        }

        public double? ReadValueFromFile(int targetIdReq, string filePath, string key)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            var root = JsonSerializer.Deserialize<ResultFileMetadataJson>(File.ReadAllText(filePath), ReadOptions);
            var reqJson = root?.Resultats.FirstOrDefault(r => r.IdReq == targetIdReq);

            if (reqJson == null) return null;

            return key switch
            {
                "CoordU" => reqJson.CoordU,
                "CoordV" => reqJson.CoordV,
                "CoordW" => reqJson.CoordW,
                "TargetWC" => reqJson.TargetWC,
                "TargetSTAT" => reqJson.TargetSTAT,
                _ => null
            };
        }

        #endregion
    }
}