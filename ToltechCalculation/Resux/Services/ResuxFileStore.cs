using System.IO;
using System.Text.Json;
using Toltech.App.ToltechCalculation.Resux.DTO;

namespace Toltech.App.ToltechCalculation.Resux.Services
{
    public class ResuxFileStore
    {
        private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };
        private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };

        public async Task SaveAsync(ResultFileMetadataJson root, string filePath)
        => await File.WriteAllTextAsync(filePath, JsonSerializer.Serialize(root, WriteOptions));

        public ResultFileMetadataJson? Load(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            return JsonSerializer.Deserialize<ResultFileMetadataJson>(File.ReadAllText(filePath), ReadOptions);
        }
    }
}
