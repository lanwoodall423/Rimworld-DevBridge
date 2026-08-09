using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace RimWorldDevBridge.McpServer;

internal static class Program
{
    private const string Instructions =
        "Restart only after verifying installation and process identity. " +
        "Complete autonomous work before human review. " +
        "Every connected game is live and non-disposable. " +
        "bridge_not_active is recoverable for managed-test. " +
        "Never claim, reuse, mutate through, or accept evidence from manual/external processes. " +
        "Verified matching installations may be drained. " +
        "Restart authorization is not mutation authorization.";

    public static async Task Main(string[] args)
    {
        McpServerOptions options;
        try
        {
            options = McpServerOptions.FromArgs(args);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("mcp_configuration_error: " + McpRedaction.RedactText(exception.Message));
            Environment.ExitCode = 3;
            return;
        }
        var builder = Host.CreateApplicationBuilder(args);
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(logging => logging.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton<CanonicalClient>();
        builder.Services.AddSingleton<BridgeMcpTools>();
        builder.Services.AddMcpServer(server => server.ServerInstructions = Instructions)
            .WithStdioServerTransport()
            .WithTools<BridgeMcpTools>();

        await builder.Build().RunAsync().ConfigureAwait(false);
    }
}
