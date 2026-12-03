using System.Text.Json.Serialization;

namespace Toltech.App.ToltechCalculation.Resux.DTO
{
    public class ResultsForReqJson
    {
        [JsonPropertyName("idReq")] public int IdReq { get; set; }
        [JsonPropertyName("nameReq")] public string NameReq { get; set; }
        [JsonPropertyName("coordU")] public double CoordU { get; set; }
        [JsonPropertyName("coordV")] public double CoordV { get; set; }
        [JsonPropertyName("coordW")] public double CoordW { get; set; }
        [JsonPropertyName("idPart1")] public int IdPart1 { get; set; }
        [JsonPropertyName("idPart2")] public int IdPart2 { get; set; }

        [JsonPropertyName("namePart1")]
        public string NamePart1 { get; set; }

        [JsonPropertyName("namePart2")]
        public string NamePart2 { get; set; }

        [JsonPropertyName("targetWC")] public double TargetWC { get; set; }
        [JsonPropertyName("targetSTAT")] public double TargetSTAT { get; set; }
        [JsonPropertyName("linkages")] public List<ResultLinkageJson> Linkages { get; set; } = new();
    }
}
