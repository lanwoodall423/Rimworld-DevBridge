using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace RimWorldDevBridge
{
    [DataContract]
    public sealed class BridgeTrustedBuildRegistration
    {
        [DataMember(Order = 1)] public string ProjectId;
        [DataMember(Order = 2)] public string ProjectPath;
        [DataMember(Order = 3)] public string BuildProvider;
        [DataMember(Order = 4)] public string TargetFramework;
        [DataMember(Order = 5)] public string OutputName;
        [DataMember(Order = 6)] public List<string> DependencyRoots = new List<string>();
    }

    [DataContract]
    public sealed class BridgeTrustedBuildRequest
    {
        [DataMember(Order = 1)] public string OperationId;
        [DataMember(Order = 2)] public string AgentId;
        [DataMember(Order = 3)] public string ClientInstanceId;
        [DataMember(Order = 4)] public string ProjectId;
        [DataMember(Order = 5)] public string SourceRevision;
        [DataMember(Order = 6)] public string DirtySourceFingerprint;
        [DataMember(Order = 7)] public string BuildConfiguration;
        [DataMember(Order = 8)] public string TargetFramework;
        [DataMember(Order = 9)] public string DependencyFingerprint;
        [DataMember(Order = 10)] public string ModFingerprint;
        [DataMember(Order = 11)] public string ModLoadOrderFingerprint;
        [DataMember(Order = 12)] public string DeploymentSlot;
        [DataMember(Order = 13)] public string OutputRoot;
        [DataMember(Order = 14)] public string ToolchainFingerprint;
        [DataMember(Order = 15)] public string BuildFingerprint;
    }

    [DataContract]
    public sealed class BridgeBuildDiagnostic
    {
        [DataMember(Order = 1)] public string Severity;
        [DataMember(Order = 2)] public string Code;
        [DataMember(Order = 3)] public string Message;
        [DataMember(Order = 4)] public string File;
        [DataMember(Order = 5)] public int Line;
        [DataMember(Order = 6)] public int Column;
    }

    [DataContract]
    public sealed class BridgeTrustedBuildManifest
    {
        [DataMember(Order = 1)] public int Version = 1;
        [DataMember(Order = 2)] public string OperationId;
        [DataMember(Order = 3)] public string ProjectId;
        [DataMember(Order = 4)] public string AgentId;
        [DataMember(Order = 5)] public string ClientInstanceId;
        [DataMember(Order = 6)] public string BuildProvider;
        [DataMember(Order = 7)] public string SourceRevision;
        [DataMember(Order = 8)] public string DirtySourceFingerprint;
        [DataMember(Order = 9)] public string BuildConfiguration;
        [DataMember(Order = 10)] public string TargetFramework;
        [DataMember(Order = 11)] public string ToolchainFingerprint;
        [DataMember(Order = 12)] public string DependencyFingerprint;
        [DataMember(Order = 13)] public string BuildFingerprint;
        [DataMember(Order = 14)] public string ArtifactFingerprint;
        [DataMember(Order = 15)] public string LoadedAssemblyFingerprint;
        [DataMember(Order = 16)] public string DeploymentSlot;
        [DataMember(Order = 17)] public string OutputRoot;
        [DataMember(Order = 18)] public DateTime CreatedAtUtc;
        [DataMember(Order = 19)] public List<BridgeBuildDiagnostic> Diagnostics = new List<BridgeBuildDiagnostic>();
        [DataMember(Order = 20)] public List<string> OutputFiles = new List<string>();
    }

    public sealed class BridgeTrustedBuildProvider
    {
        private readonly Dictionary<string, BridgeTrustedBuildRegistration> registrations =
            new Dictionary<string, BridgeTrustedBuildRegistration>(StringComparer.OrdinalIgnoreCase);

        public void Register(BridgeTrustedBuildRegistration registration)
        {
            if (registration == null || !BridgeIdentityRules.IsValid(registration.ProjectId) ||
                string.IsNullOrWhiteSpace(registration.ProjectPath) ||
                string.IsNullOrWhiteSpace(registration.BuildProvider))
                throw new ArgumentException("build_registration_invalid");
            registrations[registration.ProjectId] = registration;
        }

        public BridgeTrustedBuildRegistration Resolve(string projectId)
        {
            BridgeTrustedBuildRegistration registration;
            if (string.IsNullOrWhiteSpace(projectId) || !registrations.TryGetValue(projectId, out registration))
                throw new InvalidOperationException("build_provider_unregistered");
            return registration;
        }

        public BridgeArtifactIdentity CreateArtifact(BridgeTrustedBuildRequest request,
            IEnumerable<string> outputFiles)
        {
            if (request == null || !BridgeIdentityRules.IsValid(request.OperationId) ||
                !BridgeIdentityRules.IsValid(request.AgentId) || !BridgeIdentityRules.IsValid(request.ClientInstanceId) ||
                !BridgeIdentityRules.IsValid(request.DeploymentSlot))
                throw new ArgumentException("build_request_identity_invalid");
            BridgeTrustedBuildRegistration registration = Resolve(request.ProjectId);
            if (!File.Exists(registration.ProjectPath)) throw new FileNotFoundException("registered_project_missing",
                registration.ProjectPath);
            string outputRoot = RequireRoot(request.OutputRoot, "build_output_root_invalid");
            List<string> files = (outputFiles ?? Enumerable.Empty<string>()).ToList();
            if (files.Count == 0) throw new InvalidDataException("build_output_empty");
            foreach (string file in files) EnsureUnderRoot(outputRoot, file, "build_output_outside_root");
            string targetFramework = request.TargetFramework ?? registration.TargetFramework ?? string.Empty;
            string provenance = string.Join("|", "trusted-build", registration.ProjectId,
                registration.BuildProvider, request.ToolchainFingerprint, request.BuildFingerprint,
                request.OperationId, request.AgentId, request.ClientInstanceId);
            BridgeArtifactIdentity artifact = BridgeArtifactIdentity.FromFiles(files,
                request.SourceRevision, request.DirtySourceFingerprint, request.BuildConfiguration,
                targetFramework, request.DependencyFingerprint, request.ModFingerprint,
                request.ModLoadOrderFingerprint, request.DeploymentSlot, request.OperationId,
                request.AgentId, provenance);
            artifact.BuildProvider = registration.BuildProvider;
            artifact.ToolchainFingerprint = request.ToolchainFingerprint ?? string.Empty;
            string computedBuildFingerprint = BridgeHashing.Sha256(string.Join("\n", request.SourceRevision ?? string.Empty,
                request.DirtySourceFingerprint ?? string.Empty, request.BuildConfiguration ?? string.Empty,
                targetFramework, request.DependencyFingerprint ?? string.Empty,
                request.ToolchainFingerprint ?? string.Empty));
            if (!string.IsNullOrWhiteSpace(request.BuildFingerprint) &&
                !string.Equals(request.BuildFingerprint, computedBuildFingerprint, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("build_fingerprint_mismatch");
            artifact.BuildFingerprint = computedBuildFingerprint;
            artifact.ArtifactFingerprint = artifact.ComputeFingerprint();
            return artifact;
        }

        public BridgeTrustedBuildManifest CreateManifest(BridgeTrustedBuildRequest request,
            BridgeArtifactIdentity artifact, IEnumerable<BridgeBuildDiagnostic> diagnostics = null)
        {
            if (request == null || artifact == null) throw new ArgumentException("build_manifest_input_invalid");
            return new BridgeTrustedBuildManifest
            {
                OperationId = request.OperationId,
                ProjectId = request.ProjectId,
                AgentId = request.AgentId,
                ClientInstanceId = request.ClientInstanceId,
                BuildProvider = Resolve(request.ProjectId).BuildProvider,
                SourceRevision = request.SourceRevision,
                DirtySourceFingerprint = request.DirtySourceFingerprint,
                BuildConfiguration = request.BuildConfiguration,
                TargetFramework = request.TargetFramework,
                ToolchainFingerprint = request.ToolchainFingerprint,
                DependencyFingerprint = request.DependencyFingerprint,
                BuildFingerprint = artifact.BuildFingerprint,
                ArtifactFingerprint = artifact.ArtifactFingerprint,
                LoadedAssemblyFingerprint = artifact.LoadedAssemblyFingerprint,
                DeploymentSlot = request.DeploymentSlot,
                OutputRoot = Path.GetFullPath(request.OutputRoot),
                CreatedAtUtc = DateTime.UtcNow,
                Diagnostics = (diagnostics ?? Enumerable.Empty<BridgeBuildDiagnostic>()).Take(128).ToList(),
                OutputFiles = artifact.OutputArtifactHashes.Keys.OrderBy(item => item,
                    StringComparer.OrdinalIgnoreCase).ToList()
            };
        }

        public bool ValidatePrebuilt(BridgeTrustedBuildRequest request, BridgeArtifactIdentity artifact,
            IDictionary<string, string> sourceFiles)
        {
            if (request == null || artifact == null) return false;
            if (!string.Equals(artifact.ProducingOperationId, request.OperationId, StringComparison.Ordinal) ||
                !string.Equals(artifact.ProducingAgentId, request.AgentId, StringComparison.Ordinal) ||
                !string.Equals(artifact.DeploymentSlot, request.DeploymentSlot, StringComparison.Ordinal) ||
                !string.Equals(artifact.SourceRevision ?? string.Empty, request.SourceRevision ?? string.Empty,
                    StringComparison.Ordinal) ||
                !string.Equals(artifact.DirtySourceFingerprint ?? string.Empty,
                    request.DirtySourceFingerprint ?? string.Empty, StringComparison.Ordinal) ||
                !string.Equals(artifact.BuildConfiguration ?? string.Empty,
                    request.BuildConfiguration ?? string.Empty, StringComparison.Ordinal) ||
                !string.Equals(artifact.TargetFramework ?? string.Empty,
                    request.TargetFramework ?? string.Empty, StringComparison.Ordinal) ||
                !string.Equals(artifact.DependencyFingerprint ?? string.Empty,
                    request.DependencyFingerprint ?? string.Empty, StringComparison.Ordinal) ||
                !string.Equals(artifact.ToolchainFingerprint ?? string.Empty,
                    request.ToolchainFingerprint ?? string.Empty, StringComparison.Ordinal) ||
                (!string.IsNullOrWhiteSpace(request.BuildFingerprint) &&
                 !string.Equals(artifact.BuildFingerprint, request.BuildFingerprint,
                     StringComparison.OrdinalIgnoreCase))) return false;
            return artifact.MatchesSourceFiles(sourceFiles);
        }

        private static string RequireRoot(string value, string code)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException(code);
            return Path.GetFullPath(value);
        }

        private static void EnsureUnderRoot(string root, string path, string code)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                throw new FileNotFoundException(code, path);
            string full = Path.GetFullPath(path);
            string prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            if (!string.Equals(full, root, StringComparison.OrdinalIgnoreCase) &&
                !full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(code);
        }
    }

    public enum BridgeActivationPath
    {
        RefuseExternal = 0,
        ReuseManagedSession = 1,
        ReloadAdapter = 2,
        ReplaceManagedProcess = 3
    }

    [DataContract]
    public sealed class BridgeActivationSelectionRequest
    {
        [DataMember(Order = 1)] public bool CurrentProcessPresent;
        [DataMember(Order = 2)] public bool CurrentProcessManaged;
        [DataMember(Order = 3)] public bool ExternalProcess;
        [DataMember(Order = 4)] public bool AdapterOnlyChange;
        [DataMember(Order = 5)] public bool AdapterReloadSupported;
        [DataMember(Order = 6)] public string CurrentProfileFingerprint;
        [DataMember(Order = 7)] public string RequiredProfileFingerprint;
        [DataMember(Order = 8)] public string CurrentConfigurationFingerprint;
        [DataMember(Order = 9)] public string RequiredConfigurationFingerprint;
        [DataMember(Order = 10)] public string CurrentDeploymentFingerprint;
        [DataMember(Order = 11)] public string RequiredDeploymentFingerprint;
        [DataMember(Order = 12)] public string CurrentLoadedFingerprint;
        [DataMember(Order = 13)] public string RequiredLoadedFingerprint;
        [DataMember(Order = 14)] public string RuntimeSlotId;
        [DataMember(Order = 15)] public string RequiredRuntimeSlotId;
    }

    [DataContract]
    public sealed class BridgeActivationSelection
    {
        [DataMember(Order = 1)] public BridgeActivationPath Path;
        [DataMember(Order = 2)] public string Code;
        [DataMember(Order = 3)] public string NextAction;
        [DataMember(Order = 4)] public bool RequiresProcessReplacement;
        [DataMember(Order = 5)] public string RuntimeSlotId;
    }

    public static class BridgeActivationSelector
    {
        public static BridgeActivationSelection Select(BridgeActivationSelectionRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.RequiredRuntimeSlotId))
                return Refuse("activation_input_invalid", "provide a managed runtime slot");
            if (request.ExternalProcess || (request.CurrentProcessPresent && !request.CurrentProcessManaged))
                return Refuse("attached_live_process_requires_operator",
                    "do not claim or reuse the external process; drain the verified installation before managed replacement");
            if (!string.Equals(request.RuntimeSlotId, request.RequiredRuntimeSlotId, StringComparison.Ordinal))
                return Replace(request.RequiredRuntimeSlotId, "runtime_slot_mismatch");
            if (request.CurrentProcessPresent && request.CurrentProcessManaged && ExactMatch(request))
                return new BridgeActivationSelection
                {
                    Path = BridgeActivationPath.ReuseManagedSession,
                    Code = "managed_session_reusable",
                    NextAction = "reuse the managed session without replacement",
                    RuntimeSlotId = request.RequiredRuntimeSlotId
                };
            if (request.CurrentProcessPresent && request.CurrentProcessManaged && request.AdapterOnlyChange &&
                request.AdapterReloadSupported)
                return new BridgeActivationSelection
                {
                    Path = BridgeActivationPath.ReloadAdapter,
                    Code = "adapter_reload_selected",
                    NextAction = "reload the supported adapter and verify its loaded fingerprint",
                    RuntimeSlotId = request.RequiredRuntimeSlotId
                };
            return Replace(request.RequiredRuntimeSlotId, "managed_process_replacement_required");
        }

        public static string ValidateReplacement(BridgeProcessIdentity previous, BridgeProcessIdentity next,
            string requiredSlot, string requiredLoadedFingerprint, long requiredLifecycleGeneration)
        {
            if (next == null || string.IsNullOrWhiteSpace(requiredSlot)) return "replacement_identity_invalid";
            if (previous != null && previous.Pid == next.Pid &&
                string.Equals(previous.ProcessStartIdentity, next.ProcessStartIdentity, StringComparison.Ordinal))
                return "replacement_process_identity_not_changed";
            if (!string.Equals(next.RuntimeSlotId, requiredSlot, StringComparison.Ordinal))
                return "replacement_runtime_slot_mismatch";
            if (string.IsNullOrWhiteSpace(next.SessionId))
                return "replacement_session_identity_missing";
            if (requiredLifecycleGeneration > 0 && next.LifecycleGeneration != requiredLifecycleGeneration)
                return "replacement_lifecycle_generation_mismatch";
            if (!string.IsNullOrWhiteSpace(requiredLoadedFingerprint) &&
                !string.Equals(next.LoadedAssemblyFingerprint, requiredLoadedFingerprint, StringComparison.OrdinalIgnoreCase))
                return "replacement_loaded_fingerprint_mismatch";
            return null;
        }

        private static bool ExactMatch(BridgeActivationSelectionRequest request)
        {
            return EqualRequired(request.CurrentProfileFingerprint, request.RequiredProfileFingerprint) &&
                EqualRequired(request.CurrentConfigurationFingerprint, request.RequiredConfigurationFingerprint) &&
                EqualRequired(request.CurrentDeploymentFingerprint, request.RequiredDeploymentFingerprint) &&
                EqualRequired(request.CurrentLoadedFingerprint, request.RequiredLoadedFingerprint);
        }

        private static bool EqualRequired(string current, string required)
        {
            return !string.IsNullOrWhiteSpace(current) && !string.IsNullOrWhiteSpace(required) &&
                string.Equals(current, required, StringComparison.OrdinalIgnoreCase);
        }

        private static BridgeActivationSelection Replace(string slot, string code)
        {
            return new BridgeActivationSelection
            {
                Path = BridgeActivationPath.ReplaceManagedProcess,
                Code = code,
                NextAction = "start a coordinator-owned replacement and verify process/session/lifecycle/loaded identities",
                RequiresProcessReplacement = true,
                RuntimeSlotId = slot
            };
        }

        private static BridgeActivationSelection Refuse(string code, string nextAction)
        {
            return new BridgeActivationSelection
            {
                Path = BridgeActivationPath.RefuseExternal,
                Code = code,
                NextAction = nextAction,
                RequiresProcessReplacement = false
            };
        }
    }

    public enum BridgeAdapterLifecycleAction
    {
        Validate = 0,
        Publish = 1,
        Activate = 2,
        Reload = 3,
        Rollback = 4
    }

    [DataContract]
    public sealed class BridgeAdapterLifecycleResult
    {
        [DataMember(Order = 1)] public BridgeAdapterLifecycleAction Action;
        [DataMember(Order = 2)] public bool Succeeded;
        [DataMember(Order = 3)] public string Code;
        [DataMember(Order = 4)] public string AdapterFingerprint;
        [DataMember(Order = 5)] public string DeploymentId;
        [DataMember(Order = 6)] public string RuntimeSlotId;
        [DataMember(Order = 7)] public string LoadedAssemblyFingerprint;
        [DataMember(Order = 8)] public string NextAction;
    }

    public sealed class BridgeAdapterLifecycleManager
    {
        private readonly BridgeDeploymentManager deployment;

        public BridgeAdapterLifecycleManager(BridgeDeploymentManager deployment)
        {
            this.deployment = deployment ?? throw new ArgumentNullException(nameof(deployment));
        }

        public BridgeAdapterLifecycleResult Validate(BridgeArtifactIdentity artifact, string runtimeSlotId,
            string expectedFingerprint)
        {
            if (artifact == null || string.IsNullOrWhiteSpace(runtimeSlotId))
                return Result(BridgeAdapterLifecycleAction.Validate, "adapter_validation_input_invalid",
                    "provide an artifact and managed runtime slot");
            if (!string.Equals(artifact.DeploymentSlot, runtimeSlotId, StringComparison.Ordinal) ||
                (!string.IsNullOrWhiteSpace(expectedFingerprint) &&
                 !string.Equals(artifact.ArtifactFingerprint, expectedFingerprint, StringComparison.OrdinalIgnoreCase)))
                return Result(BridgeAdapterLifecycleAction.Validate, "adapter_artifact_fingerprint_mismatch",
                    "the adapter artifact is not bound to the requested slot or fingerprint");
            return new BridgeAdapterLifecycleResult
            {
                Action = BridgeAdapterLifecycleAction.Validate,
                Succeeded = true,
                Code = "adapter_validated",
                AdapterFingerprint = artifact.ArtifactFingerprint,
                LoadedAssemblyFingerprint = artifact.LoadedAssemblyFingerprint,
                RuntimeSlotId = runtimeSlotId,
                NextAction = "publish atomically before activation"
            };
        }

        public BridgeAdapterLifecycleResult Publish(BridgeArtifactIdentity artifact,
            IDictionary<string, string> sourceFiles, string deploymentId, string operationId,
            string agentId, string clientInstanceId, TimeSpan lockDuration)
        {
            BridgeAdapterLifecycleResult validation = Validate(artifact, artifact == null ? null : artifact.DeploymentSlot,
                artifact == null ? null : artifact.ArtifactFingerprint);
            if (!validation.Succeeded) { validation.Action = BridgeAdapterLifecycleAction.Publish; return validation; }
            try
            {
                BridgeDeploymentManifest manifest = deployment.Deploy(artifact, sourceFiles, deploymentId,
                    operationId, agentId, clientInstanceId, lockDuration);
                return new BridgeAdapterLifecycleResult
                {
                    Action = BridgeAdapterLifecycleAction.Publish,
                    Succeeded = true,
                    Code = "adapter_published",
                    AdapterFingerprint = manifest.ArtifactFingerprint,
                    DeploymentId = manifest.DeploymentId,
                    RuntimeSlotId = manifest.DeploymentSlot,
                    LoadedAssemblyFingerprint = manifest.LoadedAssemblyFingerprint,
                    NextAction = "activate only through the selected managed runtime path"
                };
            }
            catch (InvalidOperationException error)
            {
                return Result(BridgeAdapterLifecycleAction.Publish, error.Message, "deployment was not activated");
            }
            catch (InvalidDataException error)
            {
                return Result(BridgeAdapterLifecycleAction.Publish, error.Message, "correct the artifact before publication");
            }
        }

        public BridgeAdapterLifecycleResult Activate(BridgeActivationSelectionRequest request)
        {
            BridgeActivationSelection selection = BridgeActivationSelector.Select(request);
            return new BridgeAdapterLifecycleResult
            {
                Action = BridgeAdapterLifecycleAction.Activate,
                Succeeded = selection.Path != BridgeActivationPath.RefuseExternal,
                Code = selection.Code,
                RuntimeSlotId = selection.RuntimeSlotId,
                NextAction = selection.NextAction
            };
        }

        public BridgeAdapterLifecycleResult Reload(bool supported, string runtimeSlotId,
            string expectedFingerprint, string loadedFingerprint)
        {
            if (!supported) return Result(BridgeAdapterLifecycleAction.Reload, "adapter_reload_unsupported",
                "select managed process replacement");
            if (string.IsNullOrWhiteSpace(expectedFingerprint) ||
                !string.Equals(expectedFingerprint, loadedFingerprint, StringComparison.OrdinalIgnoreCase))
                return Result(BridgeAdapterLifecycleAction.Reload, "adapter_loaded_fingerprint_mismatch",
                    "do not retain the runtime after reload");
            return new BridgeAdapterLifecycleResult
            {
                Action = BridgeAdapterLifecycleAction.Reload,
                Succeeded = true,
                Code = "adapter_reloaded",
                RuntimeSlotId = runtimeSlotId,
                AdapterFingerprint = expectedFingerprint,
                LoadedAssemblyFingerprint = loadedFingerprint,
                NextAction = "continue with the existing managed session"
            };
        }

        public BridgeAdapterLifecycleResult Rollback(string runtimeSlotId, string operationId,
            string agentId, string clientInstanceId, TimeSpan lockDuration)
        {
            try
            {
                BridgeDeploymentManifest manifest = deployment.Rollback(runtimeSlotId, operationId, agentId,
                    clientInstanceId, lockDuration);
                return new BridgeAdapterLifecycleResult
                {
                    Action = BridgeAdapterLifecycleAction.Rollback,
                    Succeeded = true,
                    Code = "adapter_rolled_back",
                    DeploymentId = manifest.DeploymentId,
                    RuntimeSlotId = manifest.DeploymentSlot,
                    AdapterFingerprint = manifest.ArtifactFingerprint,
                    LoadedAssemblyFingerprint = manifest.LoadedAssemblyFingerprint,
                    NextAction = "verify the loaded fingerprint before continuing"
                };
            }
            catch (Exception error)
            {
                return Result(BridgeAdapterLifecycleAction.Rollback, error.Message, "rollback requires operator review");
            }
        }

        private static BridgeAdapterLifecycleResult Result(BridgeAdapterLifecycleAction action, string code,
            string nextAction)
        {
            return new BridgeAdapterLifecycleResult { Action = action, Succeeded = false, Code = code,
                NextAction = nextAction };
        }
    }
}
