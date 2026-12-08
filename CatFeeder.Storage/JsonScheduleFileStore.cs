using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using CatFeeder.Core.Abstractions;
using CatFeeder.Core.Models;

namespace CatFeeder.Storage;

public sealed class JsonScheduleFileStore : IScheduleFileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public ScheduleFileData Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Файл расписания не найден.", path);
        }

        ScheduleFileDto? dto;
        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            dto = JsonSerializer.Deserialize<ScheduleFileDto>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Некорректный JSON: {ex.Message}", ex);
        }

        if (dto is null)
        {
            throw new InvalidDataException("Файл не содержит объекта расписания.");
        }

        if (dto.FormatVersion is < 1 or > 1)
        {
            throw new InvalidDataException("Неподдерживаемая версия формата расписания.");
        }

        if (dto.Feedings is null)
        {
            throw new InvalidDataException("В файле отсутствует список кормлений.");
        }

        var result = new ScheduleFileData
        {
            Name = dto.Name ?? string.Empty,
            CycleDays = dto.CycleDays
        };

        foreach (var entry in dto.Feedings)
        {
            if (entry is null)
            {
                throw new InvalidDataException("В списке кормлений есть пустая запись.");
            }

            if (string.IsNullOrWhiteSpace(entry.Time) ||
                !TimeOnly.TryParseExact(
                    entry.Time,
                    new[] { "HH:mm", "HH:mm:ss" },
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var time))
            {
                throw new InvalidDataException(
                    $"Некорректное время кормления: «{entry.Time}». Ожидается формат HH:mm.");
            }

            result.Feedings.Add(new ScheduledFeeding
            {
                Day = entry.Day,
                Time = time,
                Portions = entry.Portions,
                TargetGrams = entry.TargetGrams
            });
        }

        return result;
    }

    public void Write(string path, ScheduleFileData data)
    {
        var dto = new ScheduleFileDto
        {
            FormatVersion = 1,
            Name = data.Name,
            CycleDays = data.CycleDays,
            Feedings = data.Feedings
                .Select(feeding => new ScheduleFileEntryDto
                {
                    Day = feeding.Day,
                    Time = feeding.Time.ToString("HH:mm", CultureInfo.InvariantCulture),
                    Portions = feeding.Portions,
                    TargetGrams = feeding.TargetGrams
                })
                .ToList()
        };

        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Некорректный путь к файлу расписания.", nameof(path));
        }

        Directory.CreateDirectory(directory);
        var tempPath = path + ".tmp";
        try
        {
            var json = JsonSerializer.Serialize(dto, JsonOptions);
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Основная ошибка важнее, чем судьба временного файла.
                }
            }

            throw;
        }
    }

    private sealed class ScheduleFileDto
    {
        public int FormatVersion { get; set; } = 1;

        public string? Name { get; set; }

        public int CycleDays { get; set; }

        public List<ScheduleFileEntryDto>? Feedings { get; set; } = new();
    }

    private sealed class ScheduleFileEntryDto
    {
        public int Day { get; set; }

        public string? Time { get; set; }

        public int Portions { get; set; }

        public decimal TargetGrams { get; set; }
    }
}
