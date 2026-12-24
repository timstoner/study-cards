/*
Run adventureworks2025_ai_examples.sql first. Leave Azure flags at zero unless needed.
This application uses retrieval-augmented generation (RAG): retrieve evidence, then answer.
It does not need Azure OpenAI or an embedding provider. Retrieval is keyword-based.

From this directory, use PowerShell:
  copilot login
  $env:AW_SQL_CONNECTION = 'Server=YOUR_SERVER;Database=AdventureWorks2025;Integrated Security=True;Encrypt=True;TrustServerCertificate=False'
  $env:COPILOT_MODEL = 'YOUR_ENABLED_COPILOT_MODEL_ID'
  dotnet run -- helmet 'Which helmets are listed? Give product IDs and list prices.'
The command above retrieves and prints context only. It makes no Copilot call.
To send that sample context and question to Copilot, run:
  dotnet run -- helmet 'Which helmets are listed? Give product IDs and list prices.' --send-to-copilot
To use populated SQL full-text indexing instead of literal keyword retrieval, add --full-text.
Use one search term or phrase for the first argument. It is separate from the question.
To run offline checks without SQL, credentials, login, or inference:
  dotnet run -- --self-test

Use .NET 10 SDK on Windows x64.
The project bundles patched runtime 10.0.16 and pins its package versions.
Microsoft.Data.SqlClient provides parameterized SQL access.
Microsoft.Copilot.SDK provides subscription-backed generation through its bundled runtime.
SDK usage consumes your Copilot allowance. Organization policy can restrict access.
Use a dedicated SQL user with EXECUTE only on ai_demo.GetContext, not db_owner.
Use a valid SQL Server certificate. Do not store passwords or tokens in this project.
Only the question and at most five retrieved product documents enter the model prompt.
No connection string, database credentials, customer data, or model-generated SQL is sent.
Model tools and configuration discovery are disabled. No MCP database tool is registered.
This is a learning sample, not a production authorization or citation-verification system.
Copilot can still produce incorrect or unsupported claims. Compare ProductID citations with JSON.

References:
https://github.com/github/copilot-sdk#faq
https://github.com/github/copilot-sdk/blob/main/dotnet/README.md
https://learn.microsoft.com/en-us/sql/connect/ado-net/introduction-microsoft-data-sqlclient-namespace
*/
using App.AdventureWorksAi;
using Microsoft.Data.SqlClient;

if (args is ["--self-test"])
{
    await OfflineChecks.RunAsync();
    return 0;
}

using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(3));
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

try
{
    var options = SampleOptions.Parse(args);
    var retriever = new SqlContextRetriever(options.ConnectionString);
    var context = await retriever.RetrieveAsync(options, cancellation.Token);
    var prompt = GroundedPrompt.Create(options.Question, context);
    Console.WriteLine($"Retrieval: {context.Mode}");
    Console.WriteLine(context.Json);
    if (!options.SendToCopilot)
    {
        Console.WriteLine("No context was sent to Copilot. Add --send-to-copilot to generate an answer.");
        return 0;
    }

    Console.WriteLine("Sending the displayed sample-product context and question to Copilot.");
    var generator = new CopilotAnswerGenerator();
    var answer = await generator.GenerateAsync(options.Model, prompt, cancellation.Token);
    Console.WriteLine(answer);
    return 0;
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
catch (SqlException exception)
{
    Console.Error.WriteLine($"SQL failed ({exception.Number}). Check connectivity, permissions, and the SQL setup script.");
    return 1;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled or exceeded the three-minute deadline. No answer was accepted.");
    return 1;
}
// Other SDK/provider failures propagate with a nonzero process exit. Never print a success fallback.
