using Serilog;

namespace ShuffleSeries.Shared.Core.Web.Logging;

public sealed class FileSinkOptions
{
    public bool Enabled { get; set; } = false;
    public string Path { get; set; } = "logs/log-.json";
    public RollingInterval RollingInterval { get; set; } = RollingInterval.Day;
    public int RetainedFileCountLimit { get; set; } = 31;
    public bool UseJsonFormat { get; set; } = true;
}
