using System.Globalization;
using System.Text;
using CatFeeder.Core.Abstractions;

namespace CatFeeder.Storage;

public sealed class CsvLogExporter : ILogCsvExporter
{
    private static readonly string[] Headers =
    {
        "Время симуляции",
        "Пользователь",
        "Кормушка",
        "Действие",
        "Результат",
        "Фактическая масса, г"
    };

    public void Export(string path, IReadOnlyList<LogExportRow> rows)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var builder = new StringBuilder();
        builder.AppendLine(string.Join(";", Headers.Select(Escape)));
        foreach (var row in rows)
        {
            var fields = new[]
            {
                row.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                row.User,
                row.Feeder,
                row.Action,
                row.Result,
                row.DispensedGrams?.ToString("0.###", CultureInfo.CurrentCulture) ?? string.Empty
            };

            builder.AppendLine(string.Join(";", fields.Select(Escape)));
        }

        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string Escape(string? value)
    {
        var text = value ?? string.Empty;
        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
