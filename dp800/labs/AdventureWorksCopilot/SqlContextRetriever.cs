using System.Data;
using Microsoft.Data.SqlClient;

namespace App.AdventureWorksAi;

internal sealed record RetrievedContext(string Json, string Mode);

internal sealed class SqlContextRetriever(string connectionString)
{
    private readonly string connectionString = connectionString ??
        throw new ArgumentNullException(nameof(connectionString));

    // Execute only the fixed read-only procedure. The model cannot choose SQL.
    internal async Task<RetrievedContext> RetrieveAsync(SampleOptions options, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("ai_demo.GetContext", connection)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = 30
        };
        command.Parameters.Add("@SearchText", SqlDbType.NVarChar, 200).Value = options.SearchText;
        command.Parameters.Add("@Top", SqlDbType.Int).Value = 5;
        command.Parameters.Add("@UseFullText", SqlDbType.Bit).Value = options.UseFullText;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || reader.IsDBNull(0))
        {
            throw new InvalidOperationException("SQL returned no retrieval result.");
        }

        var json = reader.GetString(0);
        var mode = reader.GetString(1);
        return new RetrievedContext(json, mode);
    }
}
