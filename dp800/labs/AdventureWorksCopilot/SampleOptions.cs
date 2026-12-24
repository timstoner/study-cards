using Microsoft.Data.SqlClient;

namespace App.AdventureWorksAi;

internal sealed record SampleOptions
{
    internal required string ConnectionString { get; init; }
    internal required string SearchText { get; init; }
    internal required string Question { get; init; }
    internal required string Model { get; init; }
    internal bool SendToCopilot { get; init; }
    internal bool UseFullText { get; init; }

    // Validate arguments before connecting to SQL or starting a model runtime.
    internal static SampleOptions Parse(string[] arguments)
    {
        var connection = Environment.GetEnvironmentVariable("AW_SQL_CONNECTION");
        var model = Environment.GetEnvironmentVariable("COPILOT_MODEL");
        return Parse(arguments, connection, model);
    }

    // The overload permits offline checks without reading or changing the environment.
    internal static SampleOptions Parse(string[] arguments, string? connection, string? model)
    {
        if (arguments.Length < 2 || string.IsNullOrWhiteSpace(arguments[0]) ||
            arguments[0].Length > 200 || string.IsNullOrWhiteSpace(arguments[1]) || arguments[1].Length > 2000)
        {
            throw new ArgumentException("Supply search text (1-200 characters) and a question (1-2000 characters).");
        }

        var flags = arguments.Skip(2).ToArray();
        if (flags.Any(flag => flag is not ("--send-to-copilot" or "--full-text")) ||
            flags.Distinct(StringComparer.Ordinal).Count() != flags.Length)
        {
            throw new ArgumentException("Use each optional flag once: --send-to-copilot and --full-text.");
        }

        var validatedConnection = ValidateConnection(connection);
        var send = flags.Contains("--send-to-copilot", StringComparer.Ordinal);
        if (send)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(model, "COPILOT_MODEL");
        }

        return new SampleOptions
        {
            ConnectionString = validatedConnection,
            SearchText = arguments[0].Trim(),
            Question = arguments[1].Trim(),
            Model = model ?? string.Empty,
            SendToCopilot = send,
            UseFullText = flags.Contains("--full-text", StringComparer.Ordinal)
        };
    }

    // Require the intended sample database and certificate validation.
    private static string ValidateConnection(string? connection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connection, "AW_SQL_CONNECTION");
        var builder = new SqlConnectionStringBuilder(connection);
        if (!string.Equals(builder.InitialCatalog, "AdventureWorks2025", StringComparison.OrdinalIgnoreCase) ||
            builder.TrustServerCertificate || builder.Encrypt == SqlConnectionEncryptOption.Optional)
        {
            throw new ArgumentException("Use AdventureWorks2025, Encrypt=True (or Strict), and TrustServerCertificate=False.");
        }

        return connection;
    }
}
