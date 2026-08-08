using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace RimWorldDevBridge.McpServer;

[McpServerToolType]
public sealed class BridgeMcpTools
{
    private const string PackageId = "Lan.RimWorldDevBridge";
    private readonly CanonicalClient _client;
    private readonly McpServerOptions _options;

    public BridgeMcpTools(CanonicalClient client, McpServerOptions options)
    {
        _client = client;
        _options = options;
    }

    [McpServerTool(ReadOnly = false, Destructive = true, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Activate the authorized managed-test RimWorld instance, wait for bridge readiness, refresh context, and leave the coordinator-owned process running.")]
    public Task<McpToolResponse> EnsureBridgeReadyAsync(
        [Description("Bounded activation timeout in milliseconds.")] int startupTimeoutMs = 180000,
        [Description("Progress interval in milliseconds.")] int progressIntervalMs = 2000,
        [Description("Maximum managed launch attempts, from 1 through 5.")] int maxLaunchAttempts = 2,
        [Description("Backoff between managed launch attempts in milliseconds.")] int launchBackoffMs = 500,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for a shared activation operation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = RequireCorrelation(correlationId, out var error);
        if (error != null) return Task.FromResult(error);
        if (!TryBounds(startupTimeoutMs, 100, 600000, "startupTimeoutMs", correlation!, out error) ||
            !TryBounds(progressIntervalMs, 100, 10000, "progressIntervalMs", correlation!, out error) ||
            !TryBounds(maxLaunchAttempts, 1, 5, "maxLaunchAttempts", correlation!, out error) ||
            !TryBounds(launchBackoffMs, 0, 10000, "launchBackoffMs", correlation!, out error))
        {
            return Task.FromResult(error!);
        }

        var values = new List<string>();
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation!);
        values.AddRange(new[]
        {
            $"--startup-timeout-ms={startupTimeoutMs}",
            $"--progress-interval-ms={progressIntervalMs}",
            $"--max-launch-attempts={maxLaunchAttempts}",
            $"--launch-backoff-ms={launchBackoffMs}"
        });
        return _client.InvokeAsync("discover", values, correlation!, startupTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = true, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Drive one durable runtime goal to bridge, map, or test-ready completion through the authorized managed-test coordinator workflow." )]
    public Task<McpToolResponse> EnsureRuntimeGoalAsync(
        [Description("Stable durable goal identifier.")] string goalId,
        [Description("Desired terminal postcondition: bridge, map, or test_ready.")] string desiredState = "test_ready",
        [Description("Bounded total goal timeout in milliseconds.")] int timeoutMs = 300000,
        [Description("Bounded no-progress watchdog timeout in milliseconds.")] int noProgressTimeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for this durable goal participation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(goalId)) return Task.FromResult(McpToolResponse.Error("goal_id_invalid", "The goal ID is invalid.", correlation));
        if (desiredState is not ("bridge" or "map" or "test_ready")) return Task.FromResult(McpToolResponse.Error("desired_state_invalid", "Use bridge, map, or test_ready.", correlation));
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error) ||
            !TryBounds(noProgressTimeoutMs, 1000, 600000, "noProgressTimeoutMs", correlation, out error)) return Task.FromResult(error!);
        var values = new List<string> { "ensure", $"--goal-id={goalId}", $"--desired-state={desiredState}", $"--timeout-ms={timeoutMs}", $"--no-progress-timeout-ms={noProgressTimeoutMs}" };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("goal", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = true, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Run the registered build-to-verification workflow: validate, build or verify a prebuilt artifact, deploy atomically, establish the managed test-ready runtime, load the configured save or fixture, run registered tests, collect evidence, and return one durable terminal result." )]
    public Task<McpToolResponse> EnsureBuildToVerificationAsync(
        [Description("Stable durable goal identifier.")] string goalId,
        [Description("Configured development save path; provide this or fixtureId.")] string? savePath = null,
        [Description("Registered fixture/setup identity; provide this or savePath.")] string? fixtureId = null,
        [Description("Optional provenance-bound prebuilt artifact path validated by the trusted provider.")] string? prebuiltArtifactPath = null,
        [Description("Bounded total workflow timeout in milliseconds.")] int timeoutMs = 600000,
        [Description("Bounded no-progress timeout in milliseconds.")] int noProgressTimeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for this durable workflow.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(goalId) || (string.IsNullOrWhiteSpace(savePath) && string.IsNullOrWhiteSpace(fixtureId)) ||
            (!string.IsNullOrWhiteSpace(savePath) && !IsOptionalText(savePath, 1024)) ||
            (!string.IsNullOrWhiteSpace(fixtureId) && !IsSafeId(fixtureId)) ||
            (!string.IsNullOrWhiteSpace(prebuiltArtifactPath) && !IsOptionalText(prebuiltArtifactPath, 1024)))
            return Task.FromResult(McpToolResponse.Error("workflow_input_invalid", "Provide a safe savePath or fixtureId.", correlation));
        if (!TryBounds(timeoutMs, 1000, 600000, "timeoutMs", correlation, out var error) ||
            !TryBounds(noProgressTimeoutMs, 1000, 600000, "noProgressTimeoutMs", correlation, out error))
            return Task.FromResult(error!);
        return _client.EnsureBuildToVerificationAsync(goalId, savePath, fixtureId, prebuiltArtifactPath, timeoutMs,
            noProgressTimeoutMs, agentId, clientInstanceId, participantId, correlation, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Read durable runtime-goal progress, identity, postcondition, and recovery state without starting or stopping RimWorld.")]
    public Task<McpToolResponse> GetRuntimeGoalStatusAsync(
        [Description("Stable durable goal identifier.")] string goalId,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for this durable goal participation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(goalId)) return Task.FromResult(McpToolResponse.Error("goal_id_invalid", "The goal ID is invalid.", correlation));
        var values = new List<string> { "status", $"--goal-id={goalId}" };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("goal", values, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Wait for a durable runtime goal to reach its requested postcondition or a bounded terminal result.")]
    public Task<McpToolResponse> WaitForGoalAsync(
        [Description("Stable durable goal identifier.")] string goalId,
        [Description("Bounded wait timeout in milliseconds.")] int timeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for this durable goal participation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(goalId)) return Task.FromResult(McpToolResponse.Error("goal_id_invalid", "The goal ID is invalid.", correlation));
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        var values = new List<string> { "wait", $"--goal-id={goalId}", $"--timeout-ms={timeoutMs}" };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("goal", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Cancel a durable runtime goal and release its client-side lease state without claiming or terminating an attached process.")]
    public Task<McpToolResponse> CancelRuntimeGoalAsync(
        [Description("Stable durable goal identifier.")] string goalId,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for this durable goal participation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(goalId)) return Task.FromResult(McpToolResponse.Error("goal_id_invalid", "The goal ID is invalid.", correlation));
        var values = new List<string> { "cancel", $"--goal-id={goalId}" };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("goal", values, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Persist a durable runtime-goal checkpoint and release optional client resources without granting human safety approval.")]
    public Task<McpToolResponse> CheckpointRuntimeGoalAsync(
        [Description("Stable durable goal identifier.")] string goalId,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for this durable goal participation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(goalId)) return Task.FromResult(McpToolResponse.Error("goal_id_invalid", "The goal ID is invalid.", correlation));
        var values = new List<string> { "checkpoint", $"--goal-id={goalId}" };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("goal", values, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = true, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Resume only the outstanding work of a durable runtime goal using its persisted desired postcondition and safety checks.")]
    public Task<McpToolResponse> ResumeRuntimeGoalAsync(
        [Description("Stable durable goal identifier.")] string goalId,
        [Description("Desired terminal postcondition: bridge, map, or test_ready.")] string desiredState = "test_ready",
        [Description("Bounded total goal timeout in milliseconds.")] int timeoutMs = 300000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for this durable goal participation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(goalId)) return Task.FromResult(McpToolResponse.Error("goal_id_invalid", "The goal ID is invalid.", correlation));
        if (desiredState is not ("bridge" or "map" or "test_ready")) return Task.FromResult(McpToolResponse.Error("desired_state_invalid", "Use bridge, map, or test_ready.", correlation));
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        var values = new List<string> { "resume", $"--goal-id={goalId}", $"--desired-state={desiredState}", $"--timeout-ms={timeoutMs}" };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("goal", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Get current bridge status. This may perform the documented safe managed-test activation recovery when the bridge is inactive.")]
    public Task<McpToolResponse> GetBridgeStatusAsync(
        [Description("Bounded status and recovery timeout in milliseconds.")] int timeoutMs = 10000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        return _client.InvokeAsync("discover", new[] { $"--startup-timeout-ms={timeoutMs}", "--progress-interval-ms=500" }, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Refresh the current package context after activation or a lifecycle transition.")]
    public Task<McpToolResponse> GetFreshContextAsync(
        [Description("Package ID used for the context handshake.")] string packageId = PackageId,
        [Description("Bounded context timeout in milliseconds.")] int timeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsSafePackageId(packageId)) return Task.FromResult(McpToolResponse.Error("package_id_invalid", "The package ID is invalid.", Correlation(correlationId)));
        var correlation = Correlation(correlationId);
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        return _client.InvokeAsync("context", new[] { $"--package-id={packageId}" }, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("List the bridge capabilities and descriptors for the Dev Bridge package.")]
    public Task<McpToolResponse> ListBridgeCapabilitiesAsync(
        [Description("Package ID used for the context handshake.")] string packageId = PackageId,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsSafePackageId(packageId)) return Task.FromResult(McpToolResponse.Error("package_id_invalid", "The package ID is invalid.", Correlation(correlationId)));
        return InvokeSimple("describe", new[] { $"--package-id={packageId}" }, correlationId, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Run a whitelisted pure-read bridge query. Mutation, lease, reload, restart, and generic calls are rejected.")]
    public Task<McpToolResponse> RunReadOnlyQueryAsync(
        [Description("Known pure-read bridge command, such as STATUS, SESSION, AGENT_CONTEXT, PAWNS, THINGS, DEFS, JOBS, LOGS, or SCHEDULER_METRICS.")] string command,
        [Description("Bounded command argument.")] string argument = "",
        [Description("Bounded query timeout in milliseconds.")] int timeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for a shared read/verification operation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (string.IsNullOrWhiteSpace(command) || command.Length > 128)
            return Task.FromResult(McpToolResponse.Error("read_only_command_invalid", "The command is invalid.", correlation));
        if (!IsSafeText(argument, 4096, true))
            return Task.FromResult(McpToolResponse.Error("query_argument_invalid", "The query argument is invalid.", correlation));
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        if (!ReadOnlyCommands.Contains(command.Trim().ToUpperInvariant()))
        {
            return Task.FromResult(McpToolResponse.Error("read_only_command_invalid", "The command is not in the explicit pure-read allowlist.", correlation));
        }

        var values = new List<string> { $"--command={command.Trim().ToUpperInvariant()}", $"--argument={Bound(argument, 4096)}", $"--timeout-ms={timeoutMs}" };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("read", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Discover the versioned diagnostic capabilities without starting a runtime or acquiring mutation authority.")]
    public Task<McpToolResponse> DiscoverDiagnosticCapabilitiesAsync(
        [Description("Bounded capability query timeout in milliseconds.")] int timeoutMs = 30000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        return _client.DiscoverCapabilitiesAsync(correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Capture a bounded screenshot and return an opaque, identity-bound evidence handle.")]
    public Task<McpToolResponse> CaptureScreenshotAsync(
        [Description("Optional safe screenshot name.")] string? name = null,
        [Description("Optional operation identity used to bind the evidence artifact.")] string? operationId = null,
        [Description("Bounded screenshot timeout in milliseconds.")] int timeoutMs = 30000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var screenshotCorrelation = Correlation(correlationId);
        if (!IsOptionalText(name, 128) || (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId)))
            return Task.FromResult(McpToolResponse.Error("screenshot_input_invalid", "The screenshot input is invalid.", screenshotCorrelation));
        return InvokeBoundedDiagnostic("SCREENSHOT", name, operationId, timeoutMs, correlationId,
            agentId, clientInstanceId, participantId, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Capture a bounded screen region and return an opaque evidence handle.")]
    public Task<McpToolResponse> CaptureScreenshotRegionAsync(
        [Description("Region argument: x,y,width,height within the bounded screen.")] string region,
        [Description("Optional safe screenshot name.")] string? name = null,
        [Description("Optional operation identity used to bind the evidence artifact.")] string? operationId = null,
        [Description("Bounded screenshot timeout in milliseconds.")] int timeoutMs = 30000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var regionCorrelation = Correlation(correlationId);
        if (!IsRegion(region) || !IsOptionalText(name, 128) ||
            (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId)))
            return Task.FromResult(McpToolResponse.Error("screenshot_region_invalid", "The screen region is invalid.", regionCorrelation));
        string[] regionParts = region.Split(',');
        string regionArgument = "x=" + regionParts[0] + ";y=" + regionParts[1] + ";width=" + regionParts[2] +
            ";height=" + regionParts[3] + (string.IsNullOrWhiteSpace(name) ? "" : ";name=" + name);
        return InvokeBoundedDiagnostic("SCREENSHOT_REGION", regionArgument,
            operationId, timeoutMs, correlationId, agentId, clientInstanceId, participantId, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Capture bounded semantic runtime state and return an opaque evidence handle.")]
    public Task<McpToolResponse> CaptureStateAsync(
        [Description("Optional safe capture name.")] string? name = null,
        [Description("Optional operation identity used to bind the evidence artifact.")] string? operationId = null,
        [Description("Bounded capture timeout in milliseconds.")] int timeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var captureCorrelation = Correlation(correlationId);
        if (!IsOptionalText(name, 128) || (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId)))
            return Task.FromResult(McpToolResponse.Error("capture_input_invalid", "The capture input is invalid.", captureCorrelation));
        return InvokeBoundedDiagnostic("CAPTURE_STATE", name, operationId, timeoutMs, correlationId,
            agentId, clientInstanceId, participantId, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Diff two evidence handles from the same operation and runtime identity.")]
    public Task<McpToolResponse> DiffStateAsync(
        [Description("First opaque state evidence handle.")] string beforeEvidenceId,
        [Description("Second opaque state evidence handle.")] string afterEvidenceId,
        [Description("Operation identity that owns both evidence handles.")] string operationId,
        [Description("Maximum returned changes, from 1 through 500.")] int limit = 100,
        [Description("Bounded diff timeout in milliseconds.")] int timeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeEvidenceId(beforeEvidenceId) || !IsSafeEvidenceId(afterEvidenceId) || !IsSafeId(operationId))
            return Task.FromResult(McpToolResponse.Error("evidence_identity_invalid", "Evidence and operation identities are invalid.", correlation));
        if (!TryBounds(limit, 1, 500, "limit", correlation, out var error) ||
            !TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out error)) return Task.FromResult(error!);
        var values = new List<string> { "--command=DIFF_STATE", "--operation-id=" + operationId,
            "--argument=beforeEvidenceId=" + beforeEvidenceId + ";afterEvidenceId=" + afterEvidenceId + ";limit=" + limit,
            "--allow-expensive", "--timeout-ms=" + timeoutMs };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("read", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Retrieve a bounded, redacted log page and return an opaque evidence handle.")]
    public Task<McpToolResponse> GetDiagnosticLogsAsync(
        [Description("Optional log category.")] string? category = null,
        [Description("Optional bounded log filter.")] string? filter = null,
        [Description("Maximum log items, from 1 through 500.")] int limit = 100,
        [Description("Optional pagination cursor.")] string? cursor = null,
        [Description("Optional operation identity used to bind the evidence artifact.")] string? operationId = null,
        [Description("Bounded log timeout in milliseconds.")] int timeoutMs = 60000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!TryBounds(limit, 1, 500, "limit", correlation, out var error) ||
            !TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out error)) return Task.FromResult(error!);
        if (!IsOptionalText(category, 64) || !IsOptionalText(filter, 256) || !IsOptionalText(cursor, 256) ||
            (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId)))
            return Task.FromResult(McpToolResponse.Error("log_filter_invalid", "The log filter is invalid.", correlation));
        var argument = string.Join(";", new[]
        {
            string.IsNullOrWhiteSpace(category) ? null : "category=" + category,
            string.IsNullOrWhiteSpace(filter) ? null : "filter=" + filter,
            "limit=" + limit,
            string.IsNullOrWhiteSpace(cursor) ? null : "cursor=" + cursor
        }.Where(value => value != null));
        return InvokeBoundedDiagnostic("LOG_DELTA", argument, operationId, timeoutMs, correlation,
            agentId, clientInstanceId, participantId, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Inspect only targeted Harmony patches by assembly, owner, method, or patch type.")]
    public Task<McpToolResponse> InspectHarmonyAsync(
        [Description("Optional assembly selector.")] string? assembly = null,
        [Description("Optional patch owner selector.")] string? owner = null,
        [Description("Optional method selector.")] string? method = null,
        [Description("Optional patch type selector.")] string? patchType = null,
        [Description("Maximum patches, from 1 through 200.")] int limit = 100,
        [Description("Optional pagination cursor.")] string? cursor = null,
        [Description("Optional operation identity used to bind the evidence artifact.")] string? operationId = null,
        [Description("Bounded inspection timeout in milliseconds.")] int timeoutMs = 60000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!TryBounds(limit, 1, 200, "limit", correlation, out var error) ||
            !TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out error)) return Task.FromResult(error!);
        if (!IsOptionalText(assembly, 256) || !IsOptionalText(owner, 256) || !IsOptionalText(method, 512) ||
            !IsOptionalText(patchType, 64) || !IsOptionalText(cursor, 256) ||
            (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId)))
            return Task.FromResult(McpToolResponse.Error("harmony_filter_invalid", "The Harmony filter is invalid.", correlation));
        var argument = string.Join(";", new[]
        {
            string.IsNullOrWhiteSpace(assembly) ? null : "assembly=" + assembly,
            string.IsNullOrWhiteSpace(owner) ? null : "owner=" + owner,
            string.IsNullOrWhiteSpace(method) ? null : "method=" + method,
            string.IsNullOrWhiteSpace(patchType) ? null : "patchType=" + patchType,
            "limit=" + limit,
            string.IsNullOrWhiteSpace(cursor) ? null : "cursor=" + cursor
        }.Where(value => value != null));
        return InvokeBoundedDiagnostic("HARMONY_PATCHES", argument, operationId, timeoutMs, correlation,
            agentId, clientInstanceId, participantId, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Discover bounded registered feature tests without executing them.")]
    public Task<McpToolResponse> DiscoverFeatureTestsAsync(
        [Description("Optional operation identity used to bind discovery evidence.")] string? operationId = null,
        [Description("Bounded discovery timeout in milliseconds.")] int timeoutMs = 60000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        return InvokeBoundedDiagnostic("FEATURE_TESTS", null, operationId, timeoutMs, correlationId,
            agentId, clientInstanceId, participantId, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Execute a bounded registered feature test. This uses the serialized mutation lane and requires existing authorization.")]
    public Task<McpToolResponse> RunRegisteredFeatureTestAsync(
        [Description("Optional registered suite selector.")] string? suite = null,
        [Description("Optional registered test selector.")] string? test = null,
        [Description("Stable idempotency key for the execution.")] string idempotencyKey = "feature-test",
        [Description("Optional operation identity.")] string? operationId = null,
        [Description("Bounded execution timeout in milliseconds.")] int timeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsOptionalText(suite, 128) || !IsOptionalText(test, 256) || !IsSafeId(idempotencyKey) ||
            (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId)))
            return Task.FromResult(McpToolResponse.Error("feature_test_input_invalid", "The feature-test input is invalid.", correlation));
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        var argument = string.Join(";", new[]
        {
            string.IsNullOrWhiteSpace(suite) ? null : "suite=" + suite,
            string.IsNullOrWhiteSpace(test) ? null : "test=" + test
        }.Where(value => value != null));
        var values = new List<string> { "--command=RUN_FEATURE_TESTS", "--argument=" + argument,
            "--idempotency-key=" + idempotencyKey, "--allow-expensive", "--timeout-ms=" + timeoutMs };
        if (!string.IsNullOrWhiteSpace(operationId)) values.Add("--operation-id=" + operationId);
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("mutate", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Read runtime, deployment, build, loaded-assembly, PID, session, and lifecycle fingerprints.")]
    public Task<McpToolResponse> GetRuntimeFingerprintStatusAsync(
        [Description("Bounded status timeout in milliseconds.")] int timeoutMs = 30000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity.")] string? agentId = null,
        [Description("Stable client-instance identity.")] string? clientInstanceId = null,
        [Description("Participant identity.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        return InvokeBoundedDiagnostic("STATUS", null, null, timeoutMs, correlationId,
            agentId, clientInstanceId, participantId, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Validate the registered adapter descriptor and its bounded local manifest inputs without publishing or loading it.")]
    public Task<McpToolResponse> ValidateAdapterAsync(
        [Description("Owner-controlled adapter repository path.")] string repositoryRoot,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeText(repositoryRoot, 512))
            return Task.FromResult(McpToolResponse.Error("adapter_repository_invalid", "The adapter repository path is invalid.", correlation));
        return _client.ValidateAdapterAsync(repositoryRoot, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Build or validate a caller-provided artifact through the registered trusted project provider; arbitrary shell commands are not accepted." )]
    public Task<McpToolResponse> BuildTrustedArtifactAsync(
        string operationId, string runtimeSlotId, string? configuration = null,
        string? targetFramework = null, string? prebuiltArtifactPath = null,
        string? correlationId = null, CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(operationId) || !IsSafeId(runtimeSlotId) ||
            (!string.IsNullOrWhiteSpace(configuration) && !IsSafeId(configuration)) ||
            (!string.IsNullOrWhiteSpace(targetFramework) && !IsSafeId(targetFramework)) ||
            (!string.IsNullOrWhiteSpace(prebuiltArtifactPath) && !IsSafeText(prebuiltArtifactPath, 1024)))
            return Task.FromResult(McpToolResponse.Error("trusted_build_input_invalid",
                "The trusted build identity is invalid.", correlation));
        return _client.BuildTrustedArtifactAsync(operationId, runtimeSlotId, configuration, targetFramework,
            prebuiltArtifactPath, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Publish a validated owner adapter through the trusted registered adapter publisher; this is not a public release operation.")]
    public Task<McpToolResponse> PublishAdapterAsync(
        [Description("Owner-controlled adapter repository path.")] string repositoryRoot,
        [Description("Serialized publication operation identity.")] string operationId,
        [Description("Managed runtime slot identity.")] string runtimeSlotId,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeText(repositoryRoot, 512) || !IsSafeId(operationId) || !IsSafeId(runtimeSlotId))
            return Task.FromResult(McpToolResponse.Error("adapter_publication_input_invalid", "The adapter publication identity is invalid.", correlation));
        return _client.PublishAdapterAsync(repositoryRoot, operationId, runtimeSlotId, correlation,
            _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Select adapter reuse, supported reload, managed replacement, or external-process refusal from exact runtime identities.")]
    public Task<McpToolResponse> SelectAdapterActivationAsync(
        string runtimeSlotId, string? operationId = null, string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(runtimeSlotId) || (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId)))
            return Task.FromResult(McpToolResponse.Error("adapter_activation_input_invalid", "The activation identity is invalid.", correlation));
        return _client.ActivateAdapterAsync(operationId, runtimeSlotId, correlation, _options.DefaultTimeoutMs,
            cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Reload the adapter only when the current capability and write authorization permit the serialized reload lane.")]
    public Task<McpToolResponse> ReloadAdapterAsync(
        string leaseToken, string? operationId = null, string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeText(leaseToken, 512) || (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId)))
            return Task.FromResult(McpToolResponse.Error("adapter_reload_input_invalid", "The reload identity is invalid.", correlation));
        return _client.ReloadAdapterAsync(operationId, leaseToken, correlation, _options.DefaultTimeoutMs,
            cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Rollback the current managed deployment to its verified previous manifest using the serialized mutation lane.")]
    public Task<McpToolResponse> RollbackAdapterAsync(
        string runtimeSlotId, string deploymentId, string operationId, string leaseToken,
        string idempotencyKey, string? correlationId = null, CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(runtimeSlotId) || !IsSafeId(deploymentId) || !IsSafeId(operationId) ||
            !IsSafeText(leaseToken, 512) || !IsSafeId(idempotencyKey))
            return Task.FromResult(McpToolResponse.Error("adapter_rollback_input_invalid", "The rollback identity is invalid.", correlation));
        return _client.RollbackAdapterAsync(runtimeSlotId, deploymentId, operationId, leaseToken,
            idempotencyKey, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    private Task<McpToolResponse> InvokeBoundedDiagnostic(string command, string? argument, string? operationId,
        int timeoutMs, string? correlationId, string? agentId, string? clientInstanceId, string? participantId,
        CancellationToken cancellationToken)
    {
        var correlation = Correlation(correlationId);
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        if (!string.IsNullOrWhiteSpace(operationId) && !IsSafeId(operationId))
            return Task.FromResult(McpToolResponse.Error("operation_id_invalid", "The operation ID is invalid.", correlation));
        if (!IsSafeArgument(argument, 4096))
            return Task.FromResult(McpToolResponse.Error("diagnostic_argument_invalid", "The diagnostic argument is invalid.", correlation));
        var values = new List<string> { "--command=" + command, "--timeout-ms=" + timeoutMs, "--allow-expensive" };
        if (!string.IsNullOrWhiteSpace(argument)) values.Add("--argument=" + argument);
        if (!string.IsNullOrWhiteSpace(operationId)) values.Add("--operation-id=" + operationId);
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("read", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = true, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Validate an owner-controlled adapter repository using the repository's targeted owner validation script.")]
    public Task<McpToolResponse> ValidateOwnerAdapterAsync(
        [Description("Explicit owner repository path, when validating one owner.")] string? repositoryRoot = null,
        [Description("Owner package ID, when selecting a descriptor under the configured Mods root.")] string? packageId = null,
        [Description("Use strict broad audit mode.")] bool strict = false,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (string.IsNullOrWhiteSpace(repositoryRoot) && string.IsNullOrWhiteSpace(packageId))
        {
            return Task.FromResult(McpToolResponse.Error("owner_target_required", "Provide repositoryRoot or packageId.", correlation));
        }
        if (!string.IsNullOrWhiteSpace(repositoryRoot) && !IsSafeText(repositoryRoot, 2048))
        {
            return Task.FromResult(McpToolResponse.Error("repository_root_invalid", "The repository root is invalid.", correlation));
        }
        if (!string.IsNullOrWhiteSpace(packageId) && !IsSafePackageId(packageId))
        {
            return Task.FromResult(McpToolResponse.Error("package_id_invalid", "The package ID is invalid.", correlation));
        }

        var script = Path.Combine(Path.GetDirectoryName(_options.ClientPath) ?? "", "Test-OwnerBridgeAdapters.ps1");
        if (!File.Exists(script)) return Task.FromResult(McpToolResponse.Error("owner_validator_missing", "The owner validation script is not available.", correlation));
        var values = new List<string>();
        if (!string.IsNullOrWhiteSpace(repositoryRoot)) values.AddRange(new[] { "-RepositoryRoot", repositoryRoot! });
        if (!string.IsNullOrWhiteSpace(packageId)) values.AddRange(new[] { "-PackageId", packageId! });
        if (strict) values.Add("-Strict");
        return _client.InvokeScriptAsync(script, values, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Request bounded coordinator-owned managed-test restart/recovery with bridge readiness, no save copy, and keep-running.")]
    public Task<McpToolResponse> RequestManagedRestartAsync(
        [Description("Bounded restart timeout in milliseconds.")] int timeoutMs = 180000,
        [Description("Maximum managed launch attempts, from 1 through 5.")] int maxLaunchAttempts = 2,
        [Description("Backoff between managed launch attempts in milliseconds.")] int launchBackoffMs = 500,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for the shared restart operation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error) ||
            !TryBounds(maxLaunchAttempts, 1, 5, "maxLaunchAttempts", correlation, out error) ||
            !TryBounds(launchBackoffMs, 0, 10000, "launchBackoffMs", correlation, out error)) return Task.FromResult(error!);
        var values = new List<string>();
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        values.AddRange(new[]
        {
            "ensure", "--readiness=bridge", "--save-policy=none", "--keep-running",
            $"--startup-timeout-ms={timeoutMs}", $"--timeout-ms={timeoutMs}",
            "--target-postcondition=bridge", "--requires-new-process", "--allow-supersede",
            $"--progress-interval-ms=2000",
            $"--max-launch-attempts={maxLaunchAttempts}", $"--launch-backoff-ms={launchBackoffMs}"
        });
        return _client.InvokeAsync("restart", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Wait for an existing coordinator ticket without claiming a process or granting mutation authority.")]
    public Task<McpToolResponse> WaitForRuntimeAsync(
        [Description("Existing coordinator restart ticket.")] string ticket,
        [Description("Bounded wait timeout in milliseconds.")] int timeoutMs = 120000,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        [Description("Explicit logical agent identity; labels never grant authorization.")] string? agentId = null,
        [Description("Stable client-instance identity for reconnect and quota accounting.")] string? clientInstanceId = null,
        [Description("Participant identity for the shared restart operation.")] string? participantId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(ticket)) return Task.FromResult(McpToolResponse.Error("ticket_invalid", "The ticket is invalid.", correlation));
        if (!TryBounds(timeoutMs, 100, 600000, "timeoutMs", correlation, out var error)) return Task.FromResult(error!);
        var values = new List<string> { "wait", $"--ticket={ticket}", $"--timeout-ms={timeoutMs}" };
        AddIdentity(values, agentId, clientInstanceId, participantId, correlation);
        return _client.InvokeAsync("restart", values, correlation, timeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("List durable human review tickets. Review never authorizes gameplay, attached-process control, or a write lease.")]
    public Task<McpToolResponse> ListHumanReviewsAsync(
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        return InvokeSimple("review", new[] { "list" }, correlationId, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Create a durable human review ticket. This never grants mutation, attached-process control, or a write lease.")]
    public Task<McpToolResponse> CreateHumanReviewAsync(
        [Description("human_review, human_approval, or hard_blocker.")] string category,
        [Description("Stable task identifier.")] string taskId,
        [Description("Exact question requiring human judgment.")] string question,
        [Description("Concrete options, up to three; at least two for human_review/human_approval.")] string[] options,
        [Description("Recommended default option.")] string recommendedDefault,
        [Description("Exact operation to run when resumed.")] string resumeOperation,
        [Description("Completed autonomous work.")] string completedWork = "",
        [Description("Verification evidence.")] string verificationEvidence = "",
        [Description("Dependent work that remains.")] string dependentWork = "",
        [Description("Independent work that will continue.")] string independentWork = "",
        [Description("Whether runtime state must be preserved.")] bool preserveRuntime = false,
        [Description("Screenshot or artifact references.")] string[]? artifactReferences = null,
        [Description("Screenshot references.")] string[]? screenshotReferences = null,
        [Description("Response window in milliseconds.")] int responseTimeoutMs = 60000,
        [Description("Deduplication key.")] string? deduplicationKey = null,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(taskId) || !IsSafeText(question, 4096) || !IsSafeText(resumeOperation, 512) ||
            !IsSafeText(recommendedDefault, 512) || options is null || options.Length > 3 ||
            options.Any(option => !IsSafeText(option, 4096)) ||
            !IsSafeText(completedWork, 4096, true) || !IsSafeText(verificationEvidence, 4096, true) ||
            !IsSafeText(dependentWork, 4096, true) || !IsSafeText(independentWork, 4096, true) ||
            !IsSafeReferences(artifactReferences) || !IsSafeReferences(screenshotReferences) ||
            (!string.IsNullOrWhiteSpace(deduplicationKey) && !IsSafeId(deduplicationKey)))
            return Task.FromResult(McpToolResponse.Error("review_input_invalid", "Review task, question, options, and resume operation are invalid.", correlation));
        if (category is not ("human_review" or "human_approval" or "hard_blocker"))
            return Task.FromResult(McpToolResponse.Error("review_category_invalid", "The review category is invalid.", correlation));
        if (category != "hard_blocker" && options.Length < 2)
            return Task.FromResult(McpToolResponse.Error("review_options_required", "At least two review options are required.", correlation));
        if (!TryBounds(responseTimeoutMs, 1000, 600000, "responseTimeoutMs", correlation, out var error)) return Task.FromResult(error!);
        var values = new List<string> { "request", $"--category={category}", $"--task-id={taskId}", $"--question={question}", $"--recommended={recommendedDefault}", $"--resume-operation={resumeOperation}", $"--completed-work={completedWork}", $"--verification-evidence={verificationEvidence}", $"--dependent-work={dependentWork}", $"--independent-work={independentWork}", $"--response-timeout-ms={responseTimeoutMs}", "--preserve-runtime=" + preserveRuntime };
        AddOptions(values, "--option-", options);
        AddOptions(values, "--artifact-ref", artifactReferences);
        AddOptions(values, "--screenshot-ref", screenshotReferences);
        if (!string.IsNullOrWhiteSpace(deduplicationKey)) values.Add($"--dedup-key={deduplicationKey}");
        return _client.InvokeAsync("review", values, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = false, Destructive = false, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Resolve a human review ticket. Resolution remains separate from gameplay mutation and safety confirmation.")]
    public Task<McpToolResponse> ResolveHumanReviewAsync(
        [Description("Review request ID.")] string requestId,
        [Description("Selected option, if applicable.")] string selectedOption = "",
        [Description("Human answer.")] string answer = "",
        [Description("Resolution category.")] string resolution = "human_response",
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(requestId)) return Task.FromResult(McpToolResponse.Error("review_request_id_invalid", "The review request ID is invalid.", correlation));
        if (!IsSafeText(selectedOption, 512, true) || !IsSafeText(answer, 4096, true) || !IsSafeText(resolution, 128))
            return Task.FromResult(McpToolResponse.Error("review_resolution_invalid", "The review resolution is invalid.", correlation));
        return _client.InvokeAsync("review", new[] { "resolve", $"--request-id={requestId}", $"--selected-option={selectedOption}", $"--answer={answer}", $"--resolution={resolution}" }, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    [McpServerTool(ReadOnly = true, Destructive = false, OpenWorld = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(McpToolResponse))]
    [Description("Get a durable review request and its resume checkpoint. Review authorization fields are always false.")]
    public Task<McpToolResponse> GetResumeCheckpointAsync(
        [Description("Review request ID.")] string requestId,
        [Description("Caller correlation identifier.")] string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var correlation = Correlation(correlationId);
        if (!IsSafeId(requestId)) return Task.FromResult(McpToolResponse.Error("review_request_id_invalid", "The review request ID is invalid.", correlation));
        return _client.InvokeAsync("review", new[] { "get", $"--request-id={requestId}" }, correlation, _options.DefaultTimeoutMs, cancellationToken);
    }

    private Task<McpToolResponse> InvokeSimple(string operation, IEnumerable<string> values, string? correlationId,
        int timeoutMs, CancellationToken cancellationToken)
    {
        var correlation = Correlation(correlationId);
        return _client.InvokeAsync(operation, values, correlation, timeoutMs, cancellationToken);
    }

    private static readonly HashSet<string> ReadOnlyCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "STATUS", "SESSION", "AGENT_CONTEXT", "CAPABILITIES", "SCHEDULER_METRICS", "HEALTH", "PAWNS", "THINGS", "DEFS", "JOBS", "LOGS", "LOG_DELTA", "DEF_ERRORS", "PATCH_ERRORS", "EVENTS", "HARMONY", "HARMONY_PATCHES", "PERFORMANCE", "SCREENSHOT", "SCREENSHOT_REGION", "CAPTURE_STATE", "DIFF_STATE", "FEATURE_TESTS", "FEATURE_TEST_DRY_RUN"
    };

    private static void AddOptions(List<string> values, string prefix, IReadOnlyList<string>? options)
    {
        if (options is null) return;
        for (var i = 0; i < options.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(options[i])) values.Add(prefix == "--option-" ? $"{prefix}{i + 1}={Bound(options[i], 4096)}" : $"{prefix}={Bound(options[i], 4096)}");
        }
    }

    private static void AddIdentity(List<string> values, string? agentId, string? clientInstanceId,
        string? participantId, string correlationId)
    {
        if (!string.IsNullOrWhiteSpace(agentId)) values.Add($"--agent-id={Bound(agentId, 128)}");
        if (!string.IsNullOrWhiteSpace(clientInstanceId)) values.Add($"--client-instance-id={Bound(clientInstanceId, 128)}");
        if (!string.IsNullOrWhiteSpace(participantId)) values.Add($"--participant-id={Bound(participantId, 128)}");
        values.Add($"--correlation-id={correlationId}");
    }

    private static string Bound(string? value, int length) => string.IsNullOrWhiteSpace(value) ? "" : value.Length <= length ? value : value[..length];

    private static bool IsSafePackageId(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 128 && value.All(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_');
    private static bool IsSafeId(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 128 && value.All(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or ':');
    private static bool IsSafeEvidenceId(string? value) => IsSafeId(value) && value!.StartsWith("evidence-", StringComparison.Ordinal);
    private static bool IsSafeText(string? value, int maximum) => !string.IsNullOrWhiteSpace(value) && value.Length <= maximum && value.All(c => !char.IsControl(c));
    private static bool IsSafeText(string? value, int maximum, bool allowEmpty) => (allowEmpty || !string.IsNullOrWhiteSpace(value)) && value is not null && value.Length <= maximum && value.All(c => !char.IsControl(c));
    private static bool IsOptionalText(string? value, int maximum) => string.IsNullOrWhiteSpace(value) ||
        value.Length <= maximum && value.All(c => !char.IsControl(c) && c != ';' && c != '|');
    private static bool IsSafeArgument(string? value, int maximum) => string.IsNullOrWhiteSpace(value) ||
        value.Length <= maximum && value.All(c => !char.IsControl(c) && c != '|');
    private static bool IsRegion(string? value)
    {
        if (!IsSafeText(value, 64)) return false;
        string[] parts = value!.Split(',');
        if (parts.Length != 4) return false;
        return parts.All(part => int.TryParse(part, out var parsed) && parsed >= 0 && parsed <= 8192);
    }
    private static bool IsSafeReferences(IReadOnlyList<string>? references) => references is null || references.Count <= 8 && references.All(reference => IsSafeText(reference, 512));

    private static string Correlation(string? value) => string.IsNullOrWhiteSpace(value) ? Guid.NewGuid().ToString("N") : value;

    private static string? RequireCorrelation(string? value, out McpToolResponse? error)
    {
        var correlation = Correlation(value);
        if (!IsSafeId(correlation))
        {
            error = McpToolResponse.Error("correlation_id_invalid", "The correlation ID is invalid.", correlation);
            return null;
        }

        error = null;
        return correlation;
    }

    private static bool TryBounds(int value, int minimum, int maximum, string name, string correlation, out McpToolResponse? error)
    {
        if (value < minimum || value > maximum)
        {
            error = McpToolResponse.Error(name + "_invalid", $"{name} must be between {minimum} and {maximum}.", correlation);
            return false;
        }

        error = null;
        return true;
    }
}
