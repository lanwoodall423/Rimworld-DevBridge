using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RimWorldDevBridge
{
    internal static class BridgeWorkflowRuntime
    {
        internal static BridgeResult DeployTrustedArtifact(BridgeRequest request)
        {
            try
            {
                if (request == null || string.IsNullOrWhiteSpace(request.Argument))
                    return BridgeResult.Fail(BridgeStatus.INVALID_ARGUMENT, "workflow_artifact_manifest_required");
                Dictionary<string, string> values = Parse(request.Argument);
                string manifestPath;
                if (!values.TryGetValue("manifestPath", out manifestPath) || string.IsNullOrWhiteSpace(manifestPath))
                    return BridgeResult.Fail(BridgeStatus.INVALID_ARGUMENT, "workflow_artifact_manifest_required");
                string root = Path.GetFullPath(manifestPath);
                string trustedRoot = Path.GetFullPath(Path.Combine(BridgePaths.UserRoot, "Coordination", "trusted-builds"));
                if (!UnderRoot(trustedRoot, root) || !File.Exists(root))
                    return BridgeResult.Fail(BridgeStatus.FORBIDDEN, "workflow_artifact_source_forbidden");
                string artifactRoot = Path.GetDirectoryName(root);
                Dictionary<string, string> manifest = ReadManifest(root);
                string operationId = Require(manifest, "operationId");
                string agentId = Require(manifest, "agentId");
                string clientId = Require(manifest, "clientInstanceId");
                string slot = Require(manifest, "deploymentSlot");
                if (!string.Equals(operationId, request.OperationId, StringComparison.Ordinal) ||
                    !string.Equals(agentId, request.AgentId, StringComparison.Ordinal) ||
                    !string.Equals(clientId, request.ClientInstanceId, StringComparison.Ordinal) ||
                    !string.Equals(slot, request.RuntimeSlotId, StringComparison.Ordinal))
                    return BridgeResult.Fail(BridgeStatus.FORBIDDEN, "workflow_artifact_identity_mismatch");
                List<string> files = Directory.GetFiles(artifactRoot, "*", SearchOption.TopDirectoryOnly)
                    .Where(file => !string.Equals(Path.GetFileName(file), "artifact.manifest.json",
                        StringComparison.OrdinalIgnoreCase) && !string.Equals(Path.GetFileName(file),
                        "artifact.manifest.txt", StringComparison.OrdinalIgnoreCase)).ToList();
                Dictionary<string, string> sourceFiles = files.ToDictionary(
                    file => BridgeArtifactIdentity.NormalizeArtifactPath(Path.GetFileName(file)),
                    file => file, StringComparer.OrdinalIgnoreCase);
                BridgeArtifactIdentity artifact = BridgeArtifactIdentity.FromFiles(files,
                    Require(manifest, "sourceRevision"), Require(manifest, "dirtySourceFingerprint"),
                    Require(manifest, "configuration"), Require(manifest, "targetFramework"),
                    Require(manifest, "dependencyFingerprint"), Value(manifest, "modFingerprint"),
                    Value(manifest, "modLoadOrderFingerprint"), slot, operationId, agentId,
                    Require(manifest, "provenance"));
                artifact.BuildProvider = Require(manifest, "buildProvider");
                artifact.ToolchainFingerprint = Require(manifest, "toolchainFingerprint");
                artifact.BuildFingerprint = Require(manifest, "buildFingerprint");
                artifact.ArtifactFingerprint = artifact.ComputeFingerprint();
                if (!string.Equals(artifact.LoadedAssemblyFingerprint, Require(manifest, "loadedAssemblyFingerprint"),
                    StringComparison.OrdinalIgnoreCase) || !string.Equals(artifact.ArtifactFingerprint,
                    Require(manifest, "artifactFingerprint"), StringComparison.OrdinalIgnoreCase))
                    return BridgeResult.Fail(BridgeStatus.INCOMPATIBLE, "workflow_artifact_fingerprint_mismatch");
                string deploymentId = values.ContainsKey("deploymentId") ? values["deploymentId"] :
                    (!string.IsNullOrWhiteSpace(request.DeploymentId) ? request.DeploymentId :
                    "deployment-" + artifact.ArtifactFingerprint.Substring(0, 16).ToLowerInvariant());
                if (!string.IsNullOrWhiteSpace(request.DeploymentId) &&
                    !string.Equals(request.DeploymentId, deploymentId, StringComparison.Ordinal))
                    return BridgeResult.Fail(BridgeStatus.INCOMPATIBLE, "workflow_deployment_identity_mismatch");
                BridgeDeploymentManifest deployment = BridgeRuntime.DeploymentManagerForWorkflow.Deploy(artifact,
                    sourceFiles, deploymentId, request.OperationId, request.AgentId,
                    request.ClientInstanceId, TimeSpan.FromMinutes(2));
                BridgeResult result = BridgeResult.Ok("workflow_artifact_deployed");
                result.OperationId = request.OperationId;
                result.RuntimeSlotId = slot;
                result.DeploymentId = deployment.DeploymentId;
                result.ArtifactFingerprint = deployment.ArtifactFingerprint;
                result.LoadedAssemblyFingerprint = deployment.LoadedAssemblyFingerprint;
                result.Add("deploymentManifestFingerprint", deployment.ManifestFingerprint)
                    .Add("buildFingerprint", artifact.BuildFingerprint).Add("sourceRevision", artifact.SourceRevision)
                    .Add("dirtySourceFingerprint", artifact.DirtySourceFingerprint);
                return result;
            }
            catch (InvalidOperationException exception)
            {
                return BridgeResult.Fail(BridgeStatus.BUSY, "workflow_deployment_busy", BridgeText.Clean(exception.Message));
            }
            catch (InvalidDataException exception)
            {
                return BridgeResult.Fail(BridgeStatus.INCOMPATIBLE, "workflow_deployment_invalid", BridgeText.Clean(exception.Message));
            }
            catch (Exception exception)
            {
                return BridgeResult.Fail(BridgeStatus.ERROR, "workflow_deployment_failed", BridgeText.Clean(exception.Message));
            }
        }

        private static Dictionary<string, string> Parse(string argument)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in (argument ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int separator = part.IndexOf('=');
                if (separator <= 0 || separator == part.Length - 1) throw new ArgumentException("workflow_argument_invalid");
                string key = part.Substring(0, separator);
                string value = Uri.UnescapeDataString(part.Substring(separator + 1));
                if (key.Length > 64 || value.Length > 512 || value.IndexOfAny(new[] { '\r', '\n', '\0', '|' }) >= 0)
                    throw new ArgumentException("workflow_argument_invalid");
                values[key] = value;
            }
            return values;
        }

        private static Dictionary<string, string> ReadManifest(string path)
        {
            string[] lines = File.ReadAllLines(path);
            if (lines.Length > 512) throw new InvalidDataException("workflow_manifest_too_large");
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in lines)
            {
                int separator = line.IndexOf('=');
                if (separator <= 0) continue;
                values[line.Substring(0, separator)] = line.Substring(separator + 1);
            }
            return values;
        }

        private static string Require(Dictionary<string, string> values, string key)
        {
            string value = Value(values, key);
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidDataException("workflow_manifest_" + key + "_missing");
            return value;
        }

        private static string Value(Dictionary<string, string> values, string key)
        {
            string value;
            return values != null && values.TryGetValue(key, out value) ? value : string.Empty;
        }

        private static bool UnderRoot(string root, string path)
        {
            string prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }
    }
}
