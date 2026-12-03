using System.Text.Json.Serialization;

namespace Toltech.App.ToltechCalculation.Resux.DTO
{
    public class ResultFileMetadataJson
    {
        [JsonPropertyName("projet")] public string Projet { get; set; }
        [JsonPropertyName("utilisateur")] public string UserName { get; set; }
        [JsonPropertyName("version")] public string Version { get; set; }
        [JsonPropertyName("typeCalcul")] public string TypeCalcul { get; set; }
        [JsonPropertyName("resultats")] public List<ResultsForReqJson> Resultats { get; set; } = new();
        [JsonPropertyName("toleranceDbPath")] public string? ToleranceDbPath { get; set; }
    }

}
