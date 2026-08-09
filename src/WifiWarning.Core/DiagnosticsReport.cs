using System.Text;

namespace WifiWarning.Core;

/// <summary>
/// Renders what the app currently sees. The exclusion list almost always needs one pass of
/// tuning against a specific machine, and guessing at adapter names from Network Connections
/// does not work — Windows shows friendly names there that differ from what the interface
/// table reports.
/// </summary>
public static class DiagnosticsReport
{
    public static string Build(
        IReadOnlyList<AdapterInfo> adapters, AppConfig config, EvaluationResult result)
    {
        var text = new StringBuilder();

        text.AppendLine("Wifi Warning — adapter diagnostics");
        text.AppendLine($"Generated {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        text.AppendLine($"Config: {config.LoadedFrom ?? AppConfig.DefaultPath}");
        text.AppendLine();

        text.AppendLine($"Current verdict: {result.Level}");
        if (result.Level != WarningLevel.None)
        {
            text.AppendLine($"  {result.Headline}");
            text.AppendLine($"  {result.Detail}");
        }

        text.AppendLine();
        text.AppendLine($"Counted toward the tally: {result.ActiveAdapters.Count}");
        text.AppendLine();
        text.AppendLine("All interfaces:");
        text.AppendLine(new string('-', 100));
        text.AppendLine($"{"Counted",-9} {"Name",-30} {"Media",-14} {"Admin",-7} {"Oper",-14} {"Gateway",-8} Physical");
        text.AppendLine(new string('-', 100));

        var evaluator = new AdapterEvaluator(config);

        foreach (var adapter in adapters.OrderByDescending(evaluator.IsCountable).ThenBy(a => a.Name))
        {
            var counted = evaluator.IsCountable(adapter) ? "  YES  " : "   -   ";
            text.AppendLine(
                $"{counted,-9} {Truncate(adapter.Name, 30),-30} {adapter.Media,-14} " +
                $"{adapter.AdminStatus,-7} {adapter.OperStatus,-14} " +
                $"{(adapter.HasDefaultGateway ? "yes" : "no"),-8} {(adapter.IsPhysical ? "yes" : "no")}");
            text.AppendLine($"          {adapter.Description}");
        }

        text.AppendLine();
        text.AppendLine("Exclusion patterns in effect:");
        foreach (var pattern in config.ExcludedAdapterPatterns)
        {
            text.AppendLine($"  {pattern}");
        }

        text.AppendLine();
        text.AppendLine("If an adapter above is counted but should not be, add part of its name or");
        text.AppendLine("description to ExcludedAdapterPatterns in the config file and restart.");

        return text.ToString();
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..(max - 1)] + "…";
}
