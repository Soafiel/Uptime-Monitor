using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Monitor.Checker;

public sealed record MonitorDefinition
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public int IntervalSeconds { get; set; } = 30;
    public int TimeoutSeconds { get; set; } = 10;
    public int ExpectedStatus { get; set; } = 200;
    public int MaxAttempts { get; set; } = 3;
    public double RetryBaseDelaySeconds { get; set; } = 1;
}

public sealed class MonitorsFile
{
    public List<MonitorDefinition> Monitors { get; set; } = new();
}

public static class MonitorConfigLoader
{
    public static IReadOnlyList<MonitorDefinition> Load(string path)
    {
        var yaml = File.ReadAllText(path);
        var deserializer = new DeserializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();

        var file = deserializer.Deserialize<MonitorsFile>(yaml) ?? new MonitorsFile();
        foreach (var m in file.Monitors)
        {
            if (string.IsNullOrWhiteSpace(m.Name) || !Uri.IsWellFormedUriString(m.Url, UriKind.Absolute))
                throw new InvalidOperationException($"Niepoprawny monitor: '{m.Name}' / '{m.Url}'");
            if (m.IntervalSeconds < 1) m.IntervalSeconds = 1;
            if (m.MaxAttempts < 1) m.MaxAttempts = 1;
        }
        return file.Monitors;
    }
}
