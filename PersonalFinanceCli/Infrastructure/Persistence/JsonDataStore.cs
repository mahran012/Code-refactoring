using System.Text.Json;
using PersonalFinanceCli.Domain.Entities;

namespace PersonalFinanceCli.Infrastructure.Persistence;

public sealed class JsonDataStore
{
    private readonly string _filePath;
    private readonly JsonSerializerOptions _serializerOptions;

    public JsonDataStore(string filePath)
    {
        _filePath = filePath;
        _serializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };
    }

    public DataFile Load()
    {
        if (!File.Exists(_filePath))
        {
            var empty = new DataFile();
            Save(empty);
            return empty;
        }

        var json = File.ReadAllText(_filePath);
        if (string.IsNullOrWhiteSpace(json))
        {
            var empty = new DataFile();
            Save(empty);
            return empty;
        }

        var result = JsonSerializer.Deserialize<DataFile>(json, _serializerOptions);
        if (result == null)
        {
            var empty = new DataFile();
            Save(empty);
            return empty;
        }

        result.Cards ??= new List<Card>();
        result.Transactions ??= new List<Transaction>();
        result.DailyLimits ??= new List<DailyLimit>();

        return result;
    }

    public void Save(DataFile data)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(data, _serializerOptions);
        File.WriteAllText(_filePath, json);
    }
}
