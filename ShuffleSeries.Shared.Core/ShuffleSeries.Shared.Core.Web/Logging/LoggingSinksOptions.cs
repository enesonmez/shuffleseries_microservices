namespace ShuffleSeries.Shared.Core.Web.Logging;

/// <summary>
/// Root options for configuring pluggable Serilog sinks via appsettings.json or HashiCorp Vault.
/// </summary>
public sealed class LoggingSinksOptions
{
    public const string SectionName = "Logging:Sinks";

    public ConsoleSinkOptions Console { get; set; } = new();
    public FileSinkOptions File { get; set; } = new();
    public PostgreSqlSinkOptions PostgreSql { get; set; } = new();
}
