using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace RimWorldDevBridge
{
    internal enum BridgeWorkflowSideEffect
    {
        ReadOnly,
        Capacity,
        Deployment,
        Runtime,
        Mutation,
        Cleanup
    }

    [DataContract]
    internal sealed class BridgeWorkflowPhaseDefinition
    {
        [DataMember(Order = 1)] public string Name { get; set; }
        [DataMember(Order = 2)] public List<string> Dependencies { get; set; }
        [DataMember(Order = 3)] public BridgeWorkflowSideEffect SideEffect { get; set; }
        [DataMember(Order = 4)] public int TimeoutMs { get; set; }
        [DataMember(Order = 5)] public int NoProgressTimeoutMs { get; set; }
        [DataMember(Order = 6)] public string RetryPolicy { get; set; }
        [DataMember(Order = 7)] public bool Checkpoint { get; set; }
        [DataMember(Order = 8)] public string Cleanup { get; set; }
        [DataMember(Order = 9)] public List<string> Evidence { get; set; }
        [DataMember(Order = 10)] public string SuccessPostcondition { get; set; }

        internal BridgeWorkflowPhaseDefinition Clone()
        {
            return new BridgeWorkflowPhaseDefinition
            {
                Name = Name,
                Dependencies = Dependencies == null ? new List<string>() : Dependencies.ToList(),
                SideEffect = SideEffect,
                TimeoutMs = TimeoutMs,
                NoProgressTimeoutMs = NoProgressTimeoutMs,
                RetryPolicy = RetryPolicy,
                Checkpoint = Checkpoint,
                Cleanup = Cleanup,
                Evidence = Evidence == null ? new List<string>() : Evidence.ToList(),
                SuccessPostcondition = SuccessPostcondition
            };
        }
    }

    [DataContract]
    internal sealed class BridgeRegisteredWorkflowDefinition
    {
        [DataMember(Order = 1)] public string WorkflowId { get; set; }
        [DataMember(Order = 2)] public int Version { get; set; }
        [DataMember(Order = 3)] public List<BridgeWorkflowPhaseDefinition> Phases { get; set; }
        [DataMember(Order = 4)] public int MaximumReadConcurrency { get; set; }
        [DataMember(Order = 5)] public int MaximumRuntimeSlots { get; set; }
        [DataMember(Order = 6)] public bool SupportsPrebuiltArtifacts { get; set; }
        [DataMember(Order = 7)] public bool SupportsSaveOrFixture { get; set; }
        [DataMember(Order = 8)] public string FinalRuntimePolicy { get; set; }

        internal BridgeRegisteredWorkflowDefinition Clone()
        {
            return new BridgeRegisteredWorkflowDefinition
            {
                WorkflowId = WorkflowId,
                Version = Version,
                Phases = Phases == null ? new List<BridgeWorkflowPhaseDefinition>() :
                    Phases.Select(phase => phase.Clone()).ToList(),
                MaximumReadConcurrency = MaximumReadConcurrency,
                MaximumRuntimeSlots = MaximumRuntimeSlots,
                SupportsPrebuiltArtifacts = SupportsPrebuiltArtifacts,
                SupportsSaveOrFixture = SupportsSaveOrFixture,
                FinalRuntimePolicy = FinalRuntimePolicy
            };
        }
    }

    internal static class BridgeRegisteredWorkflows
    {
        internal const string BuildToVerificationId = "build-to-verification-v1";

        internal static bool TryGet(string workflowId, out BridgeRegisteredWorkflowDefinition workflow)
        {
            workflow = null;
            if (!string.Equals(workflowId, BuildToVerificationId, StringComparison.OrdinalIgnoreCase))
                return false;
            workflow = BuildToVerification().Clone();
            return true;
        }

        internal static BridgeRegisteredWorkflowDefinition BuildToVerification()
        {
            return new BridgeRegisteredWorkflowDefinition
            {
                WorkflowId = BuildToVerificationId,
                Version = 1,
                MaximumReadConcurrency = 2,
                MaximumRuntimeSlots = 1,
                SupportsPrebuiltArtifacts = true,
                SupportsSaveOrFixture = true,
                FinalRuntimePolicy = "keep_running",
                Phases = new List<BridgeWorkflowPhaseDefinition>
                {
                    Phase("validate_input", BridgeWorkflowSideEffect.ReadOnly, "validate", "input_validated", 30000, 10000),
                    Phase("build_artifact", BridgeWorkflowSideEffect.Deployment, "retry_once", "artifact_verified", 600000, 120000, "validate_input"),
                    Phase("reserve_capacity", BridgeWorkflowSideEffect.Capacity, "wait", "capacity_reserved", 600000, 30000, "build_artifact"),
                    Phase("deploy_artifact", BridgeWorkflowSideEffect.Deployment, "retry_once", "deployment_verified", 180000, 30000, "reserve_capacity"),
                    Phase("activate_runtime", BridgeWorkflowSideEffect.Runtime, "replace_managed_only", "process_ready", 600000, 30000, "deploy_artifact"),
                    Phase("load_test_state", BridgeWorkflowSideEffect.Mutation, "idempotent", "state_ready", 180000, 30000, "activate_runtime"),
                    Phase("wait_test_ready", BridgeWorkflowSideEffect.ReadOnly, "retry", "test_ready", 600000, 30000, "load_test_state"),
                    Phase("setup", BridgeWorkflowSideEffect.Mutation, "idempotent", "setup_ready", 180000, 30000, "wait_test_ready"),
                    Phase("run_tests", BridgeWorkflowSideEffect.Mutation, "idempotent", "tests_complete", 600000, 60000, "setup"),
                    Phase("collect_evidence", BridgeWorkflowSideEffect.ReadOnly, "retry", "evidence_collected", 120000, 30000, "run_tests"),
                    Phase("cleanup", BridgeWorkflowSideEffect.Cleanup, "always", "cleanup_complete", 180000, 30000, "collect_evidence"),
                    Phase("finalize", BridgeWorkflowSideEffect.ReadOnly, "idempotent", "terminal_report", 30000, 10000, "cleanup")
                }
            };
        }

        private static BridgeWorkflowPhaseDefinition Phase(string name, BridgeWorkflowSideEffect effect,
            string retry, string success, int timeoutMs, int noProgressTimeoutMs, params string[] dependencies)
        {
            return new BridgeWorkflowPhaseDefinition
            {
                Name = name,
                Dependencies = dependencies == null ? new List<string>() : dependencies.ToList(),
                SideEffect = effect,
                TimeoutMs = timeoutMs,
                NoProgressTimeoutMs = noProgressTimeoutMs,
                RetryPolicy = retry,
                Checkpoint = true,
                Cleanup = "cleanup_registered_resources",
                Evidence = new List<string> { "runtime_identity", "fingerprints", "terminal_report" },
                SuccessPostcondition = success
            };
        }
    }
}
