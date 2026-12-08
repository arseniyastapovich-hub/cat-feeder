namespace CatFeeder.Core.Services;

public sealed record SimulationSpeedOption(int Multiplier, string Title);

public static class SimulationSpeeds
{
    public static IReadOnlyList<SimulationSpeedOption> All { get; } = new[]
    {
        new SimulationSpeedOption(1, "1 секунда за 1 секунду (1×)"),
        new SimulationSpeedOption(60, "1 минута за 1 секунду (60×)"),
        new SimulationSpeedOption(180, "3 минуты за 1 секунду (180×)"),
        new SimulationSpeedOption(720, "1 час за 5 секунд (720×)"),
        new SimulationSpeedOption(3600, "1 час за 1 секунду (3600×)")
    };

    public static bool IsAllowed(int multiplier)
    {
        return All.Any(option => option.Multiplier == multiplier);
    }

    public static string GetTitle(int multiplier)
    {
        return All.FirstOrDefault(option => option.Multiplier == multiplier)?.Title
               ?? $"{multiplier}×";
    }
}
