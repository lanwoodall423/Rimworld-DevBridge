using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace RimWorldDevBridge.McpServer;

public sealed record McpToolResponse
{
    public bool Ok { get; init; }
    public string Code { get; init; } = "mcp_error";
    public string Message { get; init; } = "";
    public string CorrelationId { get; init; } = "";
    public string AgentId { get; init; } = "";
    public string ClientInstanceId { get; init; } = "";
    public string ParticipantId { get; init; } = "";
    public string OperationId { get; init; } = "";
    public string GoalId { get; init; } = "";
    public int OperationVersion { get; init; }
    public string OperationKind { get; init; } = "";
    public string OperationState { get; init; } = "";
    public string OperationPhase { get; init; } = "";
    public string RequestedWorkflow { get; init; } = "";
    public string OperationDeadlineUtc { get; init; } = "";
    public string ProgressDeadlineUtc { get; init; } = "";
    public string CleanupStatus { get; init; } = "";
    public string TerminalResultCode { get; init; } = "";
    public string TerminalResultDetail { get; init; } = "";
    public bool Terminal { get; init; }
    public string CompatibilityKey { get; init; } = "";
    public string DesiredState { get; init; } = "";
    public string RuntimeSlotId { get; init; } = "";
    public string DeploymentId { get; init; } = "";
    public string CoreFingerprint { get; init; } = "";
    public string AdapterFingerprint { get; init; } = "";
    public string BuildFingerprint { get; init; } = "";
    public string ArtifactFingerprint { get; init; } = "";
    public string LoadedAssemblyFingerprint { get; init; } = "";
    public int Pid { get; init; }
    public string ProcessStartIdentity { get; init; } = "";
    public string SessionId { get; init; } = "";
    public long LifecycleGeneration { get; init; }
    public long ProgressSequence { get; init; }
    public string CapacityState { get; init; } = "";
    public string ActivationState { get; init; } = "inactive";
    public string WaitFor { get; init; } = "none";
    public bool Recoverable { get; init; }
    public string RequiredAction { get; init; } = "none";
    public bool KeepRunning { get; init; }
    public bool RetrySafe { get; init; }
    public bool OperatorActionRequired { get; init; }
    public string NextAction { get; init; } = "none";
    public string CapabilityVersion { get; init; } = "";
    public int SupportedRuntimeSlotCount { get; init; }
    public bool ConcurrentReadDiagnostics { get; init; }
    public string AuthorizationMechanism { get; init; } = "";
    public IReadOnlyList<McpEvidenceHandle> Evidence { get; init; } = Array.Empty<McpEvidenceHandle>();
    public JsonElement? Data { get; init; }

    public static McpToolResponse FromJson(JsonElement root, string correlationId)
    {
        var ok = ReadBool(root, "ok") || ReadBool(root, "available") ||
            string.Equals(ReadString(root, "status"), "available", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ReadString(root, "status"), "OK", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ReadString(root, "status"), "PARTIAL", StringComparison.OrdinalIgnoreCase);
        var code = FirstNonEmpty(ReadString(root, "reason"), ReadString(root, "error"), ok ? "ok" : "bridge_unavailable");
        var activation = FirstNonEmpty(ReadString(root, "activationState"), ReadString(root, "state"), ok ? "ready" : "inactive");
        var waitFor = FirstNonEmpty(ReadString(root, "waitFor"), ok ? "none" : "bridge");
        var message = McpRedaction.RedactText(FirstNonEmpty(ReadString(root, "detail"), ReadString(root, "message"), code));
        var redactedRoot = McpRedaction.RedactJson(root);

        return new McpToolResponse
        {
            Ok = ok,
            Code = code,
            Message = message,
            CorrelationId = correlationId,
            AgentId = ReadString(root, "agentId") ?? "",
            ClientInstanceId = ReadString(root, "clientInstanceId") ?? "",
            ParticipantId = ReadString(root, "participantId") ?? "",
            OperationId = ReadString(root, "operationId") ?? "",
            GoalId = ReadString(root, "goalId") ?? "",
            OperationVersion = ReadInt(root, "operationVersion", 0),
            OperationKind = ReadString(root, "operationKind") ?? "",
            OperationState = ReadString(root, "operationState") ?? ReadString(root, "state") ?? "",
            OperationPhase = ReadString(root, "operationPhase") ?? "",
            RequestedWorkflow = ReadString(root, "requestedWorkflow") ?? "",
            OperationDeadlineUtc = ReadString(root, "operationDeadlineUtc") ?? "",
            ProgressDeadlineUtc = ReadString(root, "progressDeadlineUtc") ?? "",
            CleanupStatus = ReadString(root, "cleanupStatus") ?? "",
            TerminalResultCode = ReadString(root, "terminalResultCode") ?? "",
            TerminalResultDetail = McpRedaction.RedactText(ReadString(root, "terminalResultDetail") ?? ""),
            Terminal = ReadBool(root, "terminal"),
            CompatibilityKey = ReadString(root, "compatibilityKey") ?? "",
            DesiredState = ReadString(root, "desiredState") ?? "",
            RuntimeSlotId = ReadString(root, "runtimeSlotId") ?? "",
            DeploymentId = ReadString(root, "deploymentId") ?? "",
            CoreFingerprint = ReadString(root, "coreFingerprint") ?? ReadDataString(root, "coreFingerprint") ?? "",
            AdapterFingerprint = ReadString(root, "adapterFingerprint") ?? ReadDataString(root, "adapterFingerprint") ?? "",
            BuildFingerprint = ReadString(root, "buildFingerprint") ?? ReadDataString(root, "buildFingerprint") ?? "",
            ArtifactFingerprint = ReadString(root, "artifactFingerprint") ?? "",
            LoadedAssemblyFingerprint = ReadString(root, "loadedAssemblyFingerprint") ?? "",
            Pid = ReadInt(root, "pid", ReadInt(root, "processId", 0)),
            ProcessStartIdentity = ReadString(root, "processStartIdentity") ?? "",
            SessionId = ReadString(root, "sessionId") ?? ReadString(root, "session") ?? "",
            LifecycleGeneration = ReadLong(root, "lifecycleGeneration"),
            ProgressSequence = ReadLong(root, "progressSequence"),
            CapacityState = ReadString(root, "capacityState") ?? "",
            ActivationState = activation,
            WaitFor = waitFor,
            Recoverable = ReadBool(root, "recoverable", !ok && IsRecoverableCode(code)),
            RequiredAction = McpRedaction.RedactText(FirstNonEmpty(ReadString(root, "requiredAction"), ok ? "none" : "activate authorized managed-test instance")),
            KeepRunning = ReadBool(root, "keepRunning", ok),
            RetrySafe = ReadBool(root, "retrySafe", ok && IsReadResult(root)),
            OperatorActionRequired = ReadBool(root, "operatorActionRequired", false),
            NextAction = McpRedaction.RedactText(FirstNonEmpty(ReadString(root, "nextAction"), ok ? "none" : "retry bounded recovery")),
            CapabilityVersion = ReadString(root, "capabilityVersion") ?? "",
            SupportedRuntimeSlotCount = ReadInt(root, "supportedRuntimeSlotCount", 0),
            ConcurrentReadDiagnostics = ReadBool(root, "concurrentReadDiagnostics"),
            AuthorizationMechanism = McpRedaction.RedactText(ReadString(root, "authorizationMechanism") ?? ""),
            Evidence = ReadEvidence(root),
            Data = redactedRoot
        };
    }

    public static McpToolResponse Error(string code, string message, string correlationId,
        bool recoverable = false, string requiredAction = "none", string waitFor = "none",
        bool retrySafe = false, bool operatorActionRequired = false)
    {
        return new McpToolResponse
        {
            Ok = false,
            Code = code,
            Message = McpRedaction.RedactText(message),
            CorrelationId = correlationId,
            ActivationState = code == "activation_in_progress" ? "activation_in_progress" : "failed",
            WaitFor = waitFor,
            Recoverable = recoverable,
            RequiredAction = requiredAction,
            KeepRunning = true,
            RetrySafe = retrySafe,
            OperatorActionRequired = operatorActionRequired,
            NextAction = recoverable ? "retry bounded managed recovery" : "none"
        };
    }

    private static bool IsReadResult(JsonElement root) =>
        string.Equals(ReadString(root, "operation"), "read", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(ReadString(root, "command"), "STATUS", StringComparison.OrdinalIgnoreCase);

    private static bool IsRecoverableCode(string code) => code is
        "bridge_not_active" or "status_unavailable" or "process_not_running" or "stale_status" or
        "disk_runtime_mismatch" or "core_fingerprint_mismatch" or "bridge_did_not_wake" or
        "activation_in_progress" or "managed_process_exited_before_ready" or "managed_launch_retrying" or
        "managed_launch_failed" or "bridge_handshake_timeout" or "bridge_load_failed";

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static string? ReadString(JsonElement root, string name)
    {
        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) &&
            value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private static string? ReadDataString(JsonElement root, string name)
    {
        if (!root.TryGetProperty("data", out var data)) return null;
        if (data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                string? itemName = ReadString(item, "name") ?? ReadString(item, "Name");
                if (string.Equals(itemName, name, StringComparison.OrdinalIgnoreCase))
                    return ReadString(item, "value") ?? ReadString(item, "Value");
            }
        }
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out var value))
            return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
        return null;
    }

    private static bool ReadBool(JsonElement root, string name, bool fallback = false)
    {
        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) &&
            (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False)
            ? value.GetBoolean() : fallback;
    }

    private static int ReadInt(JsonElement root, string name, int fallback)
    {
        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) &&
            value.TryGetInt32(out var parsed) ? parsed : fallback;
    }

    private static long ReadLong(JsonElement root, string name)
    {
        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) &&
            value.TryGetInt64(out var parsed) ? parsed : 0;
    }

    private static IReadOnlyList<McpEvidenceHandle> ReadEvidence(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("evidence", out var values) ||
            values.ValueKind != JsonValueKind.Array) return Array.Empty<McpEvidenceHandle>();
        return values.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object).Take(32)
            .Select(item => new McpEvidenceHandle
            {
                EvidenceId = ReadString(item, "evidenceId") ?? "",
                EvidenceKind = ReadString(item, "evidenceKind") ?? "",
                OperationId = ReadString(item, "operationId") ?? "",
                RuntimeSlotId = ReadString(item, "runtimeSlotId") ?? "",
                ProcessId = ReadInt(item, "processId", ReadInt(item, "pid", 0)),
                ProcessStartIdentity = ReadString(item, "processStartIdentity") ?? "",
                SessionId = ReadString(item, "sessionId") ?? "",
                LifecycleGeneration = ReadLong(item, "lifecycleGeneration"),
                DeploymentId = ReadString(item, "deploymentId") ?? "",
                ArtifactFingerprint = ReadString(item, "artifactFingerprint") ?? "",
                LoadedAssemblyFingerprint = ReadString(item, "loadedAssemblyFingerprint") ?? "",
                AuthorizationReference = McpRedaction.RedactText(ReadString(item, "authorizationReference") ?? ""),
                Sha256 = ReadString(item, "sha256") ?? "",
                SizeBytes = ReadLong(item, "sizeBytes"),
                ItemCount = ReadInt(item, "itemCount", 0),
                Redacted = ReadBool(item, "redacted", true),
                RuntimeProvenanceVerified = ReadBool(item, "runtimeProvenanceVerified", false)
            }).ToArray();
    }
}

public sealed record McpEvidenceHandle
{
    public string EvidenceId { get; init; } = "";
    public string EvidenceKind { get; init; } = "";
    public string OperationId { get; init; } = "";
    public string RuntimeSlotId { get; init; } = "";
    public int ProcessId { get; init; }
    public string ProcessStartIdentity { get; init; } = "";
    public string SessionId { get; init; } = "";
    public long LifecycleGeneration { get; init; }
    public string DeploymentId { get; init; } = "";
    public string ArtifactFingerprint { get; init; } = "";
    public string LoadedAssemblyFingerprint { get; init; } = "";
    public string AuthorizationReference { get; init; } = "";
    public string Sha256 { get; init; } = "";
    public long SizeBytes { get; init; }
    public int ItemCount { get; init; }
    public bool Redacted { get; init; }
    public bool RuntimeProvenanceVerified { get; init; }
}

internal static class McpRedaction
{
    private static readonly Regex Secret = new(
        @"(?i)(token|lease|authToken|secret|password)\s*[:=]\s*[^,;|\s]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex WindowsPath = new(
        @"(?i)([a-z]:\\|\\\\|/users/|/home/|appdata|locallow)[^\r\n,;|]*",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string RedactText(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var redacted = Secret.Replace(value, "$1=[redacted]");
        return WindowsPath.Replace(redacted, "[private-path]");
    }

    public static JsonElement RedactJson(JsonElement value)
    {
        var node = JsonNode.Parse(value.GetRawText());
        RedactNode(node, null);
        return JsonSerializer.SerializeToElement(node, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    }

    private static void RedactNode(JsonNode? node, string? propertyName)
    {
        if (node is JsonObject objectNode)
        {
            foreach (var property in objectNode.ToList())
            {
                if (IsSensitive(property.Key))
                {
                    objectNode[property.Key] = "[redacted]";
                }
                else
                {
                    RedactNode(property.Value, property.Key);
                }
            }
        }
        else if (node is JsonArray arrayNode)
        {
            for (var index = 0; index < arrayNode.Count; index++)
            {
                if (arrayNode[index] is JsonValue arrayValue && arrayValue.TryGetValue<string>(out var arrayText))
                {
                    arrayNode[index] = RedactText(arrayText);
                }
                else
                {
                    RedactNode(arrayNode[index], propertyName);
                }
            }
        }
        else if (node is JsonValue valueNode && valueNode.TryGetValue<string>(out var text))
        {
            valueNode.ReplaceWith(RedactText(text));
        }
    }

    private static bool IsSensitive(string name) =>
        name.Equals("token", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith("Token", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("lease", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("secret", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("password", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("path", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith("Path", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("bridgeRoot", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("statusPath", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("gamePath", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("savePath", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("profilePath", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("root", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("userRoot", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("executable", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("workingDirectory", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("userDataRoot", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("gameIdentity", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("saveIdentity", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("saveName", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("saveFile", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("username", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("userName", StringComparison.OrdinalIgnoreCase);
}
