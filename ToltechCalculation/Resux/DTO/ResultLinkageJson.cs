using System.Text.Json.Serialization;
using Toltech.Solver.Contracts;

namespace Toltech.App.ToltechCalculation.Resux.DTO
{
    public class ResultLinkageJson
    {
        [JsonPropertyName("idData")] public int IdData { get; set; }
        [JsonPropertyName("nameData")] public string NameData { get; set; } = "";
        [JsonPropertyName("idOri")] public int IdOri { get; set; }
        [JsonPropertyName("idExtre")] public int IdExtre { get; set; }
        [JsonPropertyName("nameOri")] public string NameOri { get; set; } = "";
        [JsonPropertyName("nameExtre")] public string NameExtre { get; set; } = "";
        [JsonPropertyName("linkage")] public LinkageType Linkage { get; set; }

        [JsonPropertyName("N")] public ToleranceTripletJson N { get; set; }
        [JsonPropertyName("T1")] public ToleranceTripletJson T1 { get; set; }
        [JsonPropertyName("T2")] public ToleranceTripletJson T2 { get; set; }
        [JsonPropertyName("Rn")] public ToleranceTripletJson Rn { get; set; }
        [JsonPropertyName("RT1")] public ToleranceTripletJson RT1 { get; set; }
        [JsonPropertyName("RT2")] public ToleranceTripletJson RT2 { get; set; }

        // Accès groupé : évite de réécrire les 6 propriétés partout
        [JsonIgnore]
        public IEnumerable<ToleranceTripletJson> AllTriplets => new[] { N, T1, T2, Rn, RT1, RT2 };
    }


    public class ToleranceTripletJson
    {
        [JsonPropertyName("inflX")] public double InflX { get; set; }
        [JsonPropertyName("inflY")] public double InflY { get; set; }
        [JsonPropertyName("inflZ")] public double InflZ { get; set; }
        [JsonPropertyName("infl")] public double Infl { get; set; }
        [JsonPropertyName("origin")] public ToleranceDefinitionJson Origin { get; set; }
        [JsonPropertyName("intermediate")] public ToleranceDefinitionJson Intermediate { get; set; }
        [JsonPropertyName("extremity")] public ToleranceDefinitionJson Extremity { get; set; }

    }

    public class ToleranceDefinitionJson
    {
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("isDb")] public bool IsDb { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; }
        [JsonPropertyName("comment")] public string Comment { get; set; }
        [JsonPropertyName("value")] public double Value { get; set; }

    }

}
