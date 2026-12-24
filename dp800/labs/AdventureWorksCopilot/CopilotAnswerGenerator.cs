using Microsoft.Copilot;
using Microsoft.Copilot.Rpc;

namespace App.AdventureWorksAi;

internal sealed class CopilotAnswerGenerator
{
    // Empty mode, no tools, and rejected permissions separate generation from database access.
    internal async Task<string> GenerateAsync(string model, string prompt, CancellationToken cancellationToken)
    {
        var clientOptions = CreateClientOptions();
        await using var client = new CopilotClient(clientOptions);
        await using var session = await client.CreateSessionAsync(new CreateSessionOptions
        {
            Model = model,
            EnableConfigDiscovery = false,
            Tools = new SessionToolOptions { AvailableTools = [] },
            Permissions = new SessionPermissionOptions
            {
                // The pinned SDK marks permission decisions experimental. Keep the policy fail-closed.
#pragma warning disable MCPSDK001
                OnRequest = (_, _) => Task.FromResult(PermissionDecision.Reject("This sample does not permit tools."))
#pragma warning restore MCPSDK001
            }
        }, cancellationToken);
        var response = await session.SendAndWaitAsync(new MessageOptions { Prompt = prompt },
            cancellationToken: cancellationToken);
        var answer = response?.Data.Content;
        if (string.IsNullOrWhiteSpace(answer))
        {
            throw new InvalidOperationException("Copilot returned no answer. No success fallback was generated.");
        }

        return answer;
    }

    // Empty mode requires isolated state. Authentication explicitly uses the signed-in desktop user.
    internal static CopilotClientOptions CreateClientOptions()
    {
        var stateDirectory = Path.Combine(AppContext.BaseDirectory, ".copilot-state");
        return new CopilotClientOptions
        {
            Mode = CopilotClientMode.Empty,
            Runtime = RuntimeConnection.ForInProcess(baseDirectory: stateDirectory),
            GitHub = new ClientGitHubOptions { UseLoggedInUser = true }
        };
    }
}
