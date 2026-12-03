using Toltech.App.ToltechCalculation.Resux.Models;
using Toltech.App.ToltechCalculation.Resux.DTO;

namespace Toltech.App.ToltechCalculation.Resux.Services
{
    /// <summary>
    /// Provides methods for mapping JSON representations of calculation results to strongly typed models for further
    /// processing.
    /// </summary>
    public static class ResuxMapper
    {
        public static ResultSet ToModel(ResultFileMetadataJson root) => new()
        {
            Metadata = new ResultFileMetadata
            {
                Projet = root.Projet,
                USerName = root.UserName,
                VersionToltech = root.Version,
                TypeCalcul = root.TypeCalcul,
                Format = "JSON (.resux)",
                Separator = "N/A",
            },
            Requirements = root.Resultats.Select(ToRequirement).ToList(),
        };

        private static ResultsForReq ToRequirement(ResultsForReqJson r) => new()
        {
            IdReq = r.IdReq,
            NameReq = r.NameReq,
            CoordU = r.CoordU,
            CoordV = r.CoordV,
            CoordW = r.CoordW,
            IdPart1 = r.IdPart1,
            IdPart2 = r.IdPart2,
            NamePart1 = r.NamePart1,
            NamePart2 = r.NamePart2,
            TargetWC = r.TargetWC,
            TargetSTAT = r.TargetSTAT,
            Linkages = r.Linkages.Select(ToLinkage).ToList(),
        };

        // Simple recopie : aucun calcul WC ici (fait par InfluenceCalculator.ForDirection)
        private static ResultLinkage ToLinkage(ResultLinkageJson d) => new()
        {
            IdData = d.IdData,
            NameData = d.NameData,
            Linkage = d.Linkage,
            IdOri = d.IdOri,
            IdExtre = d.IdExtre,
            NameOri = d.NameOri,
            NameExtre = d.NameExtre,
            N = MapTriplet(d.N),
            T1 = MapTriplet(d.T1),
            T2 = MapTriplet(d.T2),
            Rn = MapTriplet(d.Rn),
            RT1 = MapTriplet(d.RT1),
            RT2 = MapTriplet(d.RT2),
        };

        private static ToleranceTriplet MapTriplet(ToleranceTripletJson? t) => new()
        {
            InflX = t?.InflX ?? 0,
            InflY = t?.InflY ?? 0,
            InflZ = t?.InflZ ?? 0,
            Infl = t?.Infl ?? 0,
            Origin = MapDef(t?.Origin),
            Intermediate = MapDef(t?.Intermediate),
            Extremity = MapDef(t?.Extremity),
        };

        private static ToleranceDefinition MapDef(ToleranceDefinitionJson? dto) => new()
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
    }
}
