using System.Diagnostics;
using System.Text.Json;

namespace RimWorldDevBridge.McpServer;

public sealed class CanonicalClient
{
    private readonly McpServerOptions _options;

    public CanonicalClient(McpServerOptions options)
    {
        _options = options;
    }

    public Task<McpToolResponse> InvokeAsync(string operation, IEnumerable<string> values,
        string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        var arguments = new List<string> { operation };
        arguments.AddRange(values);
        return RunAsync(arguments, correlationId, timeoutMs, cancellationToken, true, true);
    }

    public Task<McpToolResponse> InvokeScriptAsync(string scriptPath, IEnumerable<string> values,
        string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        var arguments = new List<string> { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", scriptPath };
        arguments.AddRange(values);
        return RunAsync(arguments, correlationId, timeoutMs, cancellationToken, false, false);
    }

    public Task<McpToolResponse> DiscoverCapabilitiesAsync(string correlationId, int timeoutMs,
        CancellationToken cancellationToken)
    {
        return InvokeDiagnosticAsync("call", "CAPABILITIES", null, null, correlationId, timeoutMs, cancellationToken);
    }

    public Task<McpToolResponse> CaptureScreenshotAsync(string? name, string? operationId, string correlationId,
        int timeoutMs, CancellationToken cancellationToken)
    {
        return InvokeDiagnosticAsync("read", "SCREENSHOT", name, operationId, correlationId, timeoutMs,
            cancellationToken);
    }

    public Task<McpToolResponse> CaptureStateAsync(string? name, string? operationId, string correlationId,
        int timeoutMs, CancellationToken cancellationToken)
    {
        return InvokeDiagnosticAsync("read", "CAPTURE_STATE", name, operationId, correlationId, timeoutMs,
            cancellationToken);
    }

    public Task<McpToolResponse> DiffStateAsync(string beforeEvidenceId, string afterEvidenceId,
        int limit, string? operationId, string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        if (!SafeId(beforeEvidenceId) || !SafeId(afterEvidenceId))
            return Task.FromResult(McpToolResponse.Error("evidence_handle_invalid", "Evidence handles are invalid.", correlationId));
        if (limit < 1 || limit > 500)
            return Task.FromResult(McpToolResponse.Error("diff_limit_invalid", "Diff limit must be between 1 and 500.", correlationId));
        var argument = $"beforeEvidenceId={beforeEvidenceId};afterEvidenceId={afterEvidenceId};limit={limit}";
        return InvokeDiagnosticAsync("read", "DIFF_STATE", argument, operationId, correlationId, timeoutMs,
            cancellationToken);
    }

    public Task<McpToolResponse> GetLogsAsync(string? category, string? filter, int limit, string? cursor,
        string? operationId, string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        if (!SafeText(category, 64, true) || !SafeText(filter, 256, true) || !SafeText(cursor, 256, true))
            return Task.FromResult(McpToolResponse.Error("log_filter_invalid", "The log filter is invalid.", correlationId));
        if (limit < 1 || limit > 500)
            return Task.FromResult(McpToolResponse.Error("log_limit_invalid", "Log limit must be between 1 and 500.", correlationId));
        var argument = string.Join(";", new[]
        {
            string.IsNullOrWhiteSpace(category) ? null : "category=" + category,
            string.IsNullOrWhiteSpace(filter) ? null : "filter=" + filter,
            "limit=" + limit,
            string.IsNullOrWhiteSpace(cursor) ? null : "cursor=" + cursor
        }.Where(value => value != null));
        return InvokeDiagnosticAsync("read", "LOG_DELTA", argument, operationId, correlationId, timeoutMs,
            cancellationToken);
    }

    public Task<McpToolResponse> InspectHarmonyAsync(string? assembly, string? owner, string? method,
        string? patchType, int limit, string? cursor, string? operationId, string correlationId, int timeoutMs,
        CancellationToken cancellationToken)
    {
        if (!SafeText(assembly, 256, true) || !SafeText(owner, 256, true) || !SafeText(method, 512, true) ||
            !SafeText(patchType, 64, true) || !SafeText(cursor, 256, true))
            return Task.FromResult(McpToolResponse.Error("harmony_filter_invalid", "The Harmony filter is invalid.", correlationId));
        if (limit < 1 || limit > 200)
            return Task.FromResult(McpToolResponse.Error("harmony_limit_invalid", "Harmony limit must be between 1 and 200.", correlationId));
        var argument = string.Join(";", new[]
        {
            string.IsNullOrWhiteSpace(assembly) ? null : "assembly=" + assembly,
            string.IsNullOrWhiteSpace(owner) ? null : "owner=" + owner,
            string.IsNullOrWhiteSpace(method) ? null : "method=" + method,
            string.IsNullOrWhiteSpace(patchType) ? null : "patchType=" + patchType,
            "limit=" + limit,
            string.IsNullOrWhiteSpace(cursor) ? null : "cursor=" + cursor
        }.Where(value => value != null));
        return InvokeDiagnosticAsync("read", "HARMONY_PATCHES", argument, operationId, correlationId, timeoutMs,
            cancellationToken);
    }

    public Task<McpToolResponse> DiscoverFeatureTestsAsync(string? operationId, string correlationId,
        int timeoutMs, CancellationToken cancellationToken)
    {
        return InvokeDiagnosticAsync("read", "FEATURE_TESTS", null, operationId, correlationId, timeoutMs,
            cancellationToken);
    }

    public Task<McpToolResponse> RunFeatureTestsAsync(string? suite, string? test, string? operationId,
        string idempotencyKey, string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        if (!SafeText(suite, 128, true) || !SafeText(test, 256, true) || !SafeId(idempotencyKey))
            return Task.FromResult(McpToolResponse.Error("feature_test_input_invalid", "The feature-test input is invalid.", correlationId));
        var argument = string.Join(";", new[]
        {
            string.IsNullOrWhiteSpace(suite) ? null : "suite=" + suite,
            string.IsNullOrWhiteSpace(test) ? null : "test=" + test
        }.Where(value => value != null));
        var values = DiagnosticValues("RUN_FEATURE_TESTS", argument, operationId);
        values.Add("--idempotency-key=" + idempotencyKey);
        values.Add("--allow-expensive");
        return InvokeAsync("mutate", values, correlationId, timeoutMs, cancellationToken);
    }

    public Task<McpToolResponse> GetFingerprintStatusAsync(string correlationId, int timeoutMs,
        CancellationToken cancellationToken)
    {
        return InvokeDiagnosticAsync("read", "STATUS", null, null, correlationId, timeoutMs, cancellationToken);
    }

    public Task<McpToolResponse> ValidateAdapterAsync(string repositoryRoot, string correlationId, int timeoutMs,
        CancellationToken cancellationToken)
    {
        if (!SafeText(repositoryRoot, 512, false))
            return Task.FromResult(McpToolResponse.Error("adapter_repository_invalid",
                "The adapter repository path is invalid.", correlationId));
        return InvokeAsync("adapter", new[] { "validate", "--repo-root=" + repositoryRoot }, correlationId,
            timeoutMs, cancellationToken);
    }

    public Task<McpToolResponse> BuildTrustedArtifactAsync(string operationId, string runtimeSlotId,
        string? configuration, string? targetFramework, string? prebuiltArtifactPath, string correlationId,
        int timeoutMs, CancellationToken cancellationToken)
    {
        if (!SafeId(operationId) || !SafeId(runtimeSlotId) ||
            (!string.IsNullOrWhiteSpace(configuration) && !SafeId(configuration)) ||
            (!string.IsNullOrWhiteSpace(targetFramework) && !SafeId(targetFramework)) ||
            (!string.IsNullOrWhiteSpace(prebuiltArtifactPath) && !SafeText(prebuiltArtifactPath, 1024, false)))
            return Task.FromResult(McpToolResponse.Error("trusted_build_input_invalid",
                "The trusted build identity is invalid.", correlationId));
        var values = new List<string> { "--operation-id=" + operationId,
            "--runtime-slot-id=" + runtimeSlotId };
        if (!string.IsNullOrWhiteSpace(configuration)) values.Add("--configuration=" + configuration);
        if (!string.IsNullOrWhiteSpace(targetFramework)) values.Add("--target-framework=" + targetFramework);
        if (!string.IsNullOrWhiteSpace(prebuiltArtifactPath)) values.Add("--prebuilt-artifact-path=" + prebuiltArtifactPath);
        return InvokeAsync("build", values, correlationId, timeoutMs, cancellationToken);
    }

    public Task<McpToolResponse> EnsureBuildToVerificationAsync(string goalId, string? savePath,
        string? fixtureId, string? prebuiltArtifactPath, int timeoutMs, int noProgressTimeoutMs, string? agentId,
        string? clientInstanceId, string? participantId, string correlationId, CancellationToken cancellationToken)
    {
        if (!SafeId(goalId) || (string.IsNullOrWhiteSpace(savePath) && string.IsNullOrWhiteSpace(fixtureId)) ||
            (!string.IsNullOrWhiteSpace(savePath) && !SafeText(savePath, 1024, false)) ||
            (!string.IsNullOrWhiteSpace(fixtureId) && !SafeId(fixtureId)) ||
            (!string.IsNullOrWhiteSpace(prebuiltArtifactPath) && !SafeText(prebuiltArtifactPath, 1024, false)))
            return Task.FromResult(McpToolResponse.Error("workflow_input_invalid",
                "The registered workflow input is invalid.", correlationId));
        var values = new List<string> { "ensure", "--goal-id=" + goalId,
            "--desired-state=test_ready", "--requested-workflow=build-to-verification-v1",
            "--timeout-ms=" + timeoutMs, "--no-progress-timeout-ms=" + noProgressTimeoutMs };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlationId);
        if (!string.IsNullOrWhiteSpace(savePath)) values.Add("--save-path=" + savePath);
        if (!string.IsNullOrWhiteSpace(fixtureId)) values.Add("--fixture-id=" + fixtureId);
        if (!string.IsNullOrWhiteSpace(prebuiltArtifactPath)) values.Add("--prebuilt-artifact-path=" + prebuiltArtifactPath);
        return InvokeAsync("goal", values, correlationId, timeoutMs, cancellationToken);
    }

    private static void AddIdentity(List<string> values, string? agentId, string? clientInstanceId,
        string? participantId, string correlationId)
    {
        if (!string.IsNullOrWhiteSpace(agentId)) values.Add("--agent-id=" + agentId);
        if (!string.IsNullOrWhiteSpace(clientInstanceId)) values.Add("--client-instance-id=" + clientInstanceId);
        if (!string.IsNullOrWhiteSpace(participantId)) values.Add("--participant-id=" + participantId);
        values.Add("--correlation-id=" + correlationId);
    }

    public Task<McpToolResponse> PublishAdapterAsync(string repositoryRoot, string operationId,
        string runtimeSlotId, string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        if (!SafeText(repositoryRoot, 512, false) || !SafeId(operationId) || !SafeId(runtimeSlotId))
            return Task.FromResult(McpToolResponse.Error("adapter_repository_invalid",
                "The adapter publication identity is invalid.", correlationId));
        return InvokeAsync("adapter", new[] { "publish", "--repo-root=" + repositoryRoot,
            "--operation-id=" + operationId, "--runtime-slot-id=" + runtimeSlotId }, correlationId,
            timeoutMs, cancellationToken);
    }

    public Task<McpToolResponse> ActivateAdapterAsync(string? operationId, string? runtimeSlotId,
        string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        if (!SafeText(operationId, 256, true) || !SafeId(runtimeSlotId))
            return Task.FromResult(McpToolResponse.Error("adapter_activation_input_invalid",
                "The adapter activation identity is invalid.", correlationId));
        return InvokeAsync("adapter", new[] { "activate", "--operation-id=" + (operationId ?? string.Empty),
            "--runtime-slot-id=" + runtimeSlotId }, correlationId, timeoutMs, cancellationToken);
    }

    public Task<McpToolResponse> ReloadAdapterAsync(string? operationId, string? leaseToken,
        string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        if (!SafeText(operationId, 256, true) || !SafeText(leaseToken, 512, true))
            return Task.FromResult(McpToolResponse.Error("adapter_reload_input_invalid",
                "The adapter reload identity is invalid.", correlationId));
        return InvokeAsync("adapter", new[] { "reload", "--operation-id=" + (operationId ?? string.Empty),
            "--lease-token=" + (leaseToken ?? string.Empty) }, correlationId, timeoutMs, cancellationToken);
    }

    public Task<McpToolResponse> RollbackAdapterAsync(string runtimeSlotId, string deploymentId,
        string operationId, string leaseToken, string idempotencyKey, string correlationId, int timeoutMs,
        CancellationToken cancellationToken)
    {
        if (!SafeId(runtimeSlotId) || !SafeId(deploymentId) || !SafeId(operationId) ||
            !SafeText(leaseToken, 512, false) || !SafeId(idempotencyKey))
            return Task.FromResult(McpToolResponse.Error("adapter_rollback_input_invalid",
                "The adapter rollback identity is invalid.", correlationId));
        return InvokeAsync("adapter", new[] { "rollback", "--runtime-slot-id=" + runtimeSlotId,
            "--deployment-id=" + deploymentId, "--operation-id=" + operationId,
            "--lease-token=" + leaseToken, "--idempotency-key=" + idempotencyKey }, correlationId,
            timeoutMs, cancellationToken);
    }

    private Task<McpToolResponse> InvokeDiagnosticAsync(string operation, string command, string? argument,
        string? operationId, string correlationId, int timeoutMs, CancellationToken cancellationToken)
    {
        var values = DiagnosticValues(command, argument, operationId);
        values.Add("--allow-expensive");
        return InvokeAsync(operation, values, correlationId, timeoutMs, cancellationToken);
    }

    private static List<string> DiagnosticValues(string command, string? argument, string? operationId)
    {
        var values = new List<string> { "--command=" + command };
        if (!string.IsNullOrWhiteSpace(argument)) values.Add("--argument=" + argument);
        if (!string.IsNullOrWhiteSpace(operationId)) values.Add("--operation-id=" + operationId);
        return values;
    }

    private static bool SafeId(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 256 &&
        value.All(character => char.IsLetterOrDigit(character) || character is '.' or '-' or '_' or ':');

    private static bool SafeText(string? value, int maximum, bool allowEmpty) =>
        (allowEmpty || !string.IsNullOrWhiteSpace(value)) && value != null && value.Length <= maximum &&
        value.All(character => !char.IsControl(character) && character != ';' && character != '|');

    private async Task<McpToolResponse> RunAsync(IReadOnlyList<string> arguments, string correlationId,
        int timeoutMs, CancellationToken cancellationToken, bool includeClientRoots, bool parseJson)
    {
        if (includeClientRoots && string.IsNullOrWhiteSpace(_options.ClientPath))
        {
            return McpToolResponse.Error("client_missing", "The canonical client is not configured.", correlationId);
        }

        timeoutMs = Math.Clamp(timeoutMs, 100, 600000);
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = _options.PowerShellPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }
        if (arguments.Count > 0 && arguments[0] != "-NoProfile")
        {
            process.StartInfo.ArgumentList.Insert(0, "-NoProfile");
            process.StartInfo.ArgumentList.Insert(1, "-ExecutionPolicy");
            process.StartInfo.ArgumentList.Insert(2, "Bypass");
            process.StartInfo.ArgumentList.Insert(3, "-File");
            process.StartInfo.ArgumentList.Insert(4, _options.ClientPath);
        }

            if (includeClientRoots)
            {
                AddClientRoots(process.StartInfo, correlationId);
        }
        try
        {
            if (!process.Start())
            {
                return McpToolResponse.Error("client_start_failed", "The canonical client could not start.", correlationId, true,
                    "check the configured canonical client", retrySafe: true);
            }
            process.StandardInput.Close();

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            var exitTask = process.WaitForExitAsync(cancellationToken);
            var completed = await Task.WhenAny(exitTask, Task.Delay(timeoutMs)).ConfigureAwait(false);
            if (completed != exitTask)
            {
                TryKill(process);
                return McpToolResponse.Error("mcp_tool_timeout", "The canonical client exceeded its bounded timeout.", correlationId,
                    true, "retry the bounded operation", "bridge", true);
            }

            await exitTask.ConfigureAwait(false);
            var stdout = await stdoutTask.ConfigureAwait(false);
            var stderr = await stderrTask.ConfigureAwait(false);
            if (!parseJson)
            {
                var output = McpRedaction.RedactText((stdout + Environment.NewLine + stderr).Trim());
                var data = JsonSerializer.SerializeToElement(new { exitCode = process.ExitCode, output });
                return new McpToolResponse
                {
                    Ok = process.ExitCode == 0,
                    Code = process.ExitCode == 0 ? "owner_validation_passed" : "owner_validation_failed",
                    Message = process.ExitCode == 0 ? "Owner validation passed." : "Owner validation failed.",
                    CorrelationId = correlationId,
                    ActivationState = "ready",
                    WaitFor = "none",
                    Recoverable = false,
                    RequiredAction = process.ExitCode == 0 ? "none" : "inspect the sanitized validation output",
                    KeepRunning = true,
                    RetrySafe = true,
                    OperatorActionRequired = false,
                    NextAction = process.ExitCode == 0 ? "none" : "fix the owner adapter and retry",
                    Data = data
                };
            }
            var json = FindJson(stdout);
            if (json is null)
            {
                var detail = string.IsNullOrWhiteSpace(stderr) ? "The canonical client returned no JSON." : stderr;
                return McpToolResponse.Error("mcp_protocol_error", detail, correlationId);
            }

            var response = McpToolResponse.FromJson(json.Value, correlationId);
            return response with
            {
                AgentId = string.IsNullOrWhiteSpace(response.AgentId) ? _options.AgentId : response.AgentId,
                ClientInstanceId = string.IsNullOrWhiteSpace(response.ClientInstanceId) ? _options.ClientInstanceId : response.ClientInstanceId
            };
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            return McpToolResponse.Error("mcp_cancelled", "The MCP operation was cancelled.", correlationId, true,
                "retry the operation when ready", retrySafe: true);
        }
        catch (Exception exception)
        {
            TryKill(process);
            return McpToolResponse.Error("mcp_client_error", exception.Message, correlationId);
        }
    }

    private void AddClientRoots(ProcessStartInfo startInfo, string correlationId)
    {
        if (!string.IsNullOrWhiteSpace(_options.BridgeRoot))
        {
            startInfo.ArgumentList.Add("--bridge-root");
            startInfo.ArgumentList.Add(_options.BridgeRoot);
        }

        if (!string.IsNullOrWhiteSpace(_options.UserRoot))
        {
            startInfo.ArgumentList.Add("--user-root");
            startInfo.ArgumentList.Add(_options.UserRoot);
        }

        startInfo.ArgumentList.Add("--agent-id");
        startInfo.ArgumentList.Add(_options.AgentId);
        startInfo.ArgumentList.Add("--client-instance-id");
        startInfo.ArgumentList.Add(_options.ClientInstanceId);
        startInfo.ArgumentList.Add("--connection-session-id");
        startInfo.ArgumentList.Add(string.IsNullOrWhiteSpace(_options.ConnectionSessionId)
            ? "connection-" + Guid.NewGuid().ToString("N") : _options.ConnectionSessionId);
        startInfo.ArgumentList.Add("--correlation-id");
        startInfo.ArgumentList.Add(correlationId);

        startInfo.ArgumentList.Add("--json");
    }

    private static JsonElement? FindJson(string stdout)
    {
        var lines = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (var index = lines.Length - 1; index >= 0; index--)
        {
            try
            {
                using var document = JsonDocument.Parse(lines[index].Trim());
                return document.RootElement.Clone();
            }
            catch (JsonException)
            {
                // Continue until the final JSON document is found.
            }
        }

        return null;
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // The client owns cleanup of its child process; never expose cleanup details over MCP.
        }
    }
}
