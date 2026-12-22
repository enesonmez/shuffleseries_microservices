namespace ShuffleSeries.Shared.Core.Web.Logging;

public sealed class ConsoleSinkOptions
{
    public bool Enabled { get; set; } = true;
    public bool UseJsonFormat { get; set; } = true;
}
