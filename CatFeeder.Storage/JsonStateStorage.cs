using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using CatFeeder.Core.Models;

namespace CatFeeder.Storage;

public sealed class StateStorageException : Exception
{
    public StateStorageException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public sealed class JsonStateStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public AppState Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new StateStorageException("Не указан путь к файлу состояния.");
        }

        if (!File.Exists(path))
        {
            throw new StateStorageException($"Файл состояния не найден: {path}");
        }

        AppState? state;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            state = JsonSerializer.Deserialize<AppState>(stream, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new StateStorageException(
                $"Файл состояния повреждён и не будет перезаписан. Путь: {path}. Ошибка JSON: {ex.Message}",
                ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StateStorageException($"Не удалось прочитать файл состояния: {path}. {ex.Message}", ex);
        }

        if (state is null)
        {
            throw new StateStorageException(
                $"Файл состояния повреждён: {path}. Не удалось получить объект состояния.");
        }

        StateValidator.Validate(state);
        return state;
    }

    public void Save(AppState state, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new StateStorageException("Не указан путь к файлу состояния.");
        }

        StateValidator.Validate(state);

        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new StateStorageException($"Некорректный путь к файлу состояния: {path}");
        }

        Directory.CreateDirectory(directory);
        var tempPath = path + ".tmp";

        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, state, JsonOptions);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            TryDelete(tempPath);
            throw new StateStorageException(
                $"Не удалось сохранить состояние в файл: {path}. {ex.Message}",
                ex);
        }
        catch (StateStorageException)
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Временный файл не должен маскировать основную ошибку сохранения.
        }
    }
}
