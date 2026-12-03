using System.IO;
using Toltech.App.Models;
using Toltech.App.Services;
using Toltech.App.ToltechCalculation.Resux.DTO;
using Toltech.Solver.Contracts;

namespace Toltech.App.ToltechCalculation.Resux.Services
{
    // Services/ResultFileBuilder.cs
    public sealed class ResultFileBuilder
    {
        private readonly NameResolver _names;
        public ResultFileBuilder(NameResolver names) => _names = names;

        public async Task<ResultFileMetadataJson> BuildAsync(ComputeResult allResults, List<Requirements> reqCompute)
        {
            var root = new ResultFileMetadataJson
            {
                Projet = Path.GetFileNameWithoutExtension(ModelManager.ModelActif),
                UserName = Environment.UserName,
                Version = "2.0.0",
                TypeCalcul = "OneMatrix",
            };

            foreach (var (idReq, reqResult) in allResults.RawResults)
            {
                var requirement = reqCompute.FirstOrDefault(r => r.Id_req == idReq);
                if (requirement is null) continue;                       // évite le NullReference

                var reqDto = BuildRequirement(idReq, requirement, reqResult);
                await AddLinkagesAsync(reqDto, reqResult);
                root.Resultats.Add(reqDto);
            }
            return root;
        }

        private ResultsForReqJson BuildRequirement(int idReq, Requirements req, /* type de reqResult */ dynamic reqResult)
        {
            // TODO : remplacer le random par les vrais résultats du solver
            var rng = new Random();
            double v1 = rng.NextDouble() * 20, v2 = rng.NextDouble() * 20;

            return new ResultsForReqJson
            {
                IdReq = idReq,
                NameReq = req.NameReq,
                CoordU = req.CoordU,
                CoordV = req.CoordV,
                CoordW = req.CoordW,
                IdPart1 = req.PartReq1Id!.Value,
                IdPart2 = req.PartReq2Id!.Value,
                NamePart1 = _names.Resolve(req.PartReq1Id.Value),
                NamePart2 = _names.Resolve(req.PartReq2Id.Value),
                TargetWC = Math.Max(v1, v2),
                TargetSTAT = Math.Min(v1, v2),
            };
        }

        private async Task AddLinkagesAsync(ResultsForReqJson reqDto, /* type */ SolveResults reqResult)
        {
            // Regrouper les DecompositionResults par IdData,
            // puis indexer par Type pour récupérer les influences rapidement
            var byIdData = reqResult.Details
                                    .GroupBy(d => d.IdData)
                                    .ToDictionary(
                                        g => g.Key,
                                        g => g.ToDictionary(d => d.Type));

            foreach (var (idData, byType) in byIdData)
            {
                var md = await DatabaseService.ActiveInstance.GetModelDataByIdAsync(idData); // TODO enlever cela 
                if (md == null) continue;

                // Helper local : récupère (InflX, InflY, InflZ) pour un type donné,
                // retourne (0,0,0) si le type est absent pour cet idData
                (double X, double Y, double Z) Infl(UnknownType type) =>
                    byType.TryGetValue(type, out var d) ? (d.InflX, d.InflY, d.InflZ) : (0, 0, 0);

                // Helper local : récupère Infl pour un type donné,
                // retourne 0 si le type est absent pour cet idData.
                double Influence(UnknownType type) =>
                    byType.TryGetValue(type, out var d) ? d.Infl : 0;

                var inflN = Infl(UnknownType.Tu);
                var inflT1 = Infl(UnknownType.Tv);
                var inflT2 = Infl(UnknownType.Tw);
                var inflRn = Infl(UnknownType.RotA);
                var inflRT1 = Infl(UnknownType.RotB);
                var inflRT2 = Infl(UnknownType.RotC);
                var infl = Influence(UnknownType.Tu);
                // FAUX N pas forcement egal a Tu mais depend de la liaison putain ??

                reqDto.Linkages.Add(new ResultLinkageJson
                {
                    IdData = idData,
                    NameData = md.Model,
                    IdExtre = md.ExtremitePartId.Value,
                    IdOri = md.OriginePartId,
                    NameExtre = _names.Resolve(md.ExtremitePartId.Value),
                    NameOri = _names.Resolve(md.OriginePartId),
                    Linkage = md.Linkage,

                    #region Tolerances Types
                    N = ToleranceJsonFactory.MakeTriplet(
                        md.NOriginUseDatabase, md.NOriginToleranceId, md.NOriginName, md.NOriginDescription, md.NOriginValue,
                        md.NIntermediateUseDatabase, md.NIntermediateToleranceId, md.NIntermediateName, md.NIntermediateDescription, md.NIntermediateValue,
                        md.NExtremityUseDatabase, md.NExtremityToleranceId, md.NExtremityName, md.NExtremityDescription, md.NExtremityValue,
                        inflN.X, inflN.Y, inflN.Z, infl),

                    T1 = ToleranceJsonFactory.MakeTriplet(
                        md.T1OriginUseDatabase, md.T1OriginToleranceId, md.T1OriginName, md.T1OriginDescription, md.T1OriginValue,
                        md.T1IntermediateUseDatabase, md.T1IntermediateToleranceId, md.T1IntermediateName, md.T1IntermediateDescription, md.T1IntermediateValue,
                        md.T1ExtremityUseDatabase, md.T1ExtremityToleranceId, md.T1ExtremityName, md.T1ExtremityDescription, md.T1ExtremityValue,
                        inflT1.X, inflT1.Y, inflT1.Z, infl),

                    T2 = ToleranceJsonFactory.MakeTriplet(
                        md.T2OriginUseDatabase, md.T2OriginToleranceId, md.T2OriginName, md.T2OriginDescription, md.T2OriginValue,
                        md.T2IntermediateUseDatabase, md.T2IntermediateToleranceId, md.T2IntermediateName, md.T2IntermediateDescription, md.T2IntermediateValue,
                        md.T2ExtremityUseDatabase, md.T2ExtremityToleranceId, md.T2ExtremityName, md.T2ExtremityDescription, md.T2ExtremityValue,
                        inflT2.X, inflT2.Y, inflT2.Z, infl),

                    Rn = ToleranceJsonFactory.MakeTriplet(
                        md.RnOriginUseDatabase, md.RnOriginToleranceId, md.RnOriginName, md.RnOriginDescription, md.RnOriginValue,
                        md.RnIntermediateUseDatabase, md.RnIntermediateToleranceId, md.RnIntermediateName, md.RnIntermediateDescription, md.RnIntermediateValue,
                        md.RnExtremityUseDatabase, md.RnExtremityToleranceId, md.RnExtremityName, md.RnExtremityDescription, md.RnExtremityValue,
                        inflRn.X, inflRn.Y, inflRn.Z, infl),

                    RT1 = ToleranceJsonFactory.MakeTriplet(
                        md.RT1OriginUseDatabase, md.RT1OriginToleranceId, md.RT1OriginName, md.RT1OriginDescription, md.RT1OriginValue,
                        md.RT1IntermediateUseDatabase, md.RT1IntermediateToleranceId, md.RT1IntermediateName, md.RT1IntermediateDescription, md.RT1IntermediateValue,
                        md.RT1ExtremityUseDatabase, md.RT1ExtremityToleranceId, md.RT1ExtremityName, md.RT1ExtremityDescription, md.RT1ExtremityValue,
                        inflRT1.X, inflRT1.Y, inflRT1.Z, infl),

                    RT2 = ToleranceJsonFactory.MakeTriplet(
                        md.RT2OriginUseDatabase, md.RT2OriginToleranceId, md.RT2OriginName, md.RT2OriginDescription, md.RT2OriginValue,
                        md.RT2IntermediateUseDatabase, md.RT2IntermediateToleranceId, md.RT2IntermediateName, md.RT2IntermediateDescription, md.RT2IntermediateValue,
                        md.RT2ExtremityUseDatabase, md.RT2ExtremityToleranceId, md.RT2ExtremityName, md.RT2ExtremityDescription, md.RT2ExtremityValue,
                        inflRT2.X, inflRT2.Y, inflRT2.Z, infl),
                });
                #endregion
            }
        }
    }
}
