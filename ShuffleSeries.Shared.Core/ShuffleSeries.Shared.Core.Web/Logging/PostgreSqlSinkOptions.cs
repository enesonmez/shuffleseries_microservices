namespace ShuffleSeries.Shared.Core.Web.Logging;

public sealed class PostgreSqlSinkOptions
{
    public bool Enabled { get; set; } = false;
    public string? ConnectionString { get; set; }
    public string ConnectionStringKey { get; set; } = "Database:ConnectionString";
    public string TableName { get; set; } = "AppLogs";
    public string SchemaName { get; set; } = "public";
    public bool AutoCreateSqlTable { get; set; } = true;
}
