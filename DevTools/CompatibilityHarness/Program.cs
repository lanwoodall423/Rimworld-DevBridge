using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Globalization;
using System.Runtime.Serialization.Json;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using RimWorldDevBridge;

internal static class Program
{
    private static int passed;
    private static int failed;
    private static readonly string HarnessUserRoot = Path.Combine(Path.GetTempPath(),
        "RimWorldDevBridgeHarnessUser-" + Guid.NewGuid().ToString("N"));

    private static int Main()
    {
        Directory.CreateDirectory(HarnessUserRoot);
        BridgePaths.SetUserRootForTests(HarnessUserRoot);
        Run("legacy request", LegacyRequest);
        Run("structured request", StructuredRequest);
        Run("agent identity isolation", AgentIdentityIsolation);
        Run("multi-agent identity reconnect and spoofing", MultiAgentIdentityReconnectAndSpoofing);
        Run("shared operation coalescing and abandonment", SharedOperationCoalescingAndAbandonment);
        Run("registered workflow definition", RegisteredWorkflowDefinition);
        Run("managed shutdown policy", ManagedShutdownPolicy);
        Run("trusted workflow deployment", TrustedWorkflowDeployment);
        Run("serialized operation state machine", SerializedOperationStateMachine);
        Run("capability description matches topology", CapabilityDescriptionMatchesTopology);
        Run("artifact deployment fingerprint and lock isolation", ArtifactDeploymentFingerprintAndLockIsolation);
        Run("trusted build provenance and activation selection", TrustedBuildProvenanceAndActivationSelection);
        Run("adapter lifecycle fingerprint gates", AdapterLifecycleFingerprintGates);
        Run("runtime slot compatibility and fair capacity", RuntimeSlotCompatibilityAndFairCapacity);
        Run("coordination wire contract and slot boundary", CoordinationWireContractAndSlotBoundary);
        Run("durable evidence handle safety", DurableEvidenceHandleSafety);
        Run("coordinate request requires launch provenance", CoordinateRequestRequiresLaunchProvenance);
        Run("runtime boundary characterization", RuntimeBoundaryCharacterization);
        Run("finalize init defers before owner adoption", FinalizeInitDefersBeforeOwnerAdoption);
        Run("diagnostic command registration characterization", DiagnosticCommandRegistrationCharacterization);
        Run("event journal concurrent access", EventJournalConcurrentAccess);
        Run("invalid timeout rejected", InvalidTimeoutRejected);
        Run("out of range timeout rejected", OutOfRangeTimeoutRejected);
        Run("malformed option rejected", MalformedOptionRejected);
        Run("request bytes bounded", RequestBytesBounded);
        Run("response bytes bounded", ResponseBytesBounded);
        Run("line bytes bounded", LineBytesBounded);
        Run("result collections bounded", ResultCollectionsBounded);
        Run("typed result fields", TypedResultFields);
        Run("json value truncation flagged", JsonValueTruncationFlagged);
        Run("semantic adapter status", SemanticAdapterStatus);
        Run("legacy valid metric remains OK", LegacyValidMetric);
        Run("cursor scope", CursorScope);
        Run("cursor fields scope", CursorFieldsScope);
        Run("query snapshot mutation stability", QuerySnapshotMutationStability);
        Run("query snapshot cursor validation", QuerySnapshotCursorValidation);
        Run("query snapshot cleanup", QuerySnapshotCleanup);
        Run("query snapshot size limits", QuerySnapshotSizeLimits);
        Run("query snapshot bounded stress", QuerySnapshotBoundedStress);
        Run("scheduler cancellation", SchedulerCancellation);
        Run("expired queued request never executes", ExpiredQueuedRequest);
        Run("scheduler stale session", SchedulerStaleSession);
        Run("scheduler queue capacity", SchedulerQueueCapacity);
        Run("fair per-agent scheduler", FairPerAgentScheduler);
        Run("shared runtime lane fairness", SharedRuntimeLaneFairness);
        Run("restart drain barrier", RestartDrainBarrier);
        Run("restart coordinator state machine", RestartCoordinatorStateMachineTest);
        Run("restart postcondition does not coalesce stale cycle", RestartPostconditionDoesNotCoalesceStaleCycle);
        Run("restart supersession and identity contract", RestartSupersessionAndIdentityContract);
        Run("restart waiter follows replacement retry cycle", RestartWaiterFollowsReplacementRetryCycle);
        Run("session context transitions", SessionContextTransitions);
        Run("bridge indicator state transitions", BridgeIndicatorStateTransitions);
        Run("event-driven state publication", EventDrivenStatePublication);
        Run("status publication version guard", StatusPublicationVersionGuard);
        Run("remote mutation confirmation security", RemoteMutationConfirmationSecurity);
        Run("audit projection and redaction", AuditProjectionAndRedaction);
        Run("remote mutation settings fail closed", RemoteMutationSettingsFailClosed);
        Run("mutation confirmation prompt stages", MutationConfirmationPromptStages);
        Run("mutation identity boundaries", MutationIdentityBoundaries);
        Run("production pawn thing job snapshots", ProductionPawnThingJobSnapshots);
        Run("wake signal idempotence", WakeSignalIdempotence);
        Run("main thread dispatch queue", MainThreadDispatchQueue);
        Run("lifecycle queue coalescing", LifecycleQueueCoalescing);
        Run("main thread owner assertion", MainThreadOwnerAssertion);
        Run("main thread owner adoption", MainThreadOwnerAdoption);
        Run("worker game transition lifecycle", WorkerGameTransitionLifecycle);
        Run("cooperative scheduler yielding", CooperativeSchedulerYielding);
        Run("cooperative cancellation", CooperativeCancellation);
        Run("cooperative deadline", CooperativeDeadline);
        Run("large built-in query yields", LargeBuiltInQueryYields);
        Run("scheduler reconfiguration", SchedulerReconfiguration);
        Run("scheduler completion timing", SchedulerCompletionTiming);
        Run("in-flight cancellation", InFlightCancellation);
        Run("write lease and idempotency", WriteLeaseAndIdempotency);
        Run("idempotency conflict", IdempotencyConflict);
        Run("pre-execution failure not cached", PreExecutionFailureNotCached);
        Run("idempotency copy preserves bounds", IdempotencyCopyPreservesBounds);
        Run("adapter catalog concurrent readers", AdapterCatalogConcurrentReaders);
        Run("manifest adapter lifecycle", ManifestAdapterLifecycle);
        Run("owner adapter discovery and duplicate resolution", OwnerAdapterDiscoveryAndDuplicateResolution);
        string ownerAdapters = Environment.GetEnvironmentVariable("RIMWORLD_DEVBRIDGE_OWNER_ADAPTERS");
        if (!string.IsNullOrWhiteSpace(ownerAdapters))
            Run("owner packaged adapter integration", () => OwnerPackagedAdapterIntegration(ownerAdapters));
        Run("missing feature prerequisite blocked", MissingFeaturePrerequisiteBlocked);
        Run("typed feature assertions", TypedFeatureAssertions);
        Run("batch derives transitive write mode", BatchDerivesWriteMode);
        Run("macro derives transitive write mode", MacroDerivesWriteMode);
        Run("macro cycle quarantined", MacroCycleQuarantined);
        Run("manifest generation reuse rejected", ManifestGenerationReuseRejected);
        Run("slow legacy adapter circuit breaker", SlowLegacyAdapterCircuitBreaker);
        Run("production transport lifecycle", ProductionTransportLifecycle);
        Console.WriteLine("compatibility=" + (failed == 0 ? "PASS" : "FAIL") +
            " passed=" + passed + " failed=" + failed);
        int exitCode = failed == 0 ? 0 : 1;
        try { Directory.Delete(HarnessUserRoot, true); } catch { }
        return exitCode;
    }

    private static void RegisteredWorkflowDefinition()
    {
        Check(BridgeRegisteredWorkflows.TryGet(BridgeRegisteredWorkflows.BuildToVerificationId,
            out BridgeRegisteredWorkflowDefinition workflow), "registered workflow missing");
        Equal(1, workflow.Version, "workflow version");
        Equal(1, workflow.MaximumRuntimeSlots, "workflow slot topology");
        Check(workflow.SupportsPrebuiltArtifacts && workflow.SupportsSaveOrFixture,
            "workflow input capabilities");
        Equal("keep_running", workflow.FinalRuntimePolicy, "workflow final runtime policy");
        Check(workflow.Phases.Count == 12 && workflow.Phases.Any(phase => phase.Name == "run_tests") &&
            workflow.Phases.Any(phase => phase.Name == "cleanup"), "workflow phases");
        Check(workflow.Phases.All(phase => phase.TimeoutMs > 0 && phase.NoProgressTimeoutMs > 0 &&
            phase.Checkpoint && phase.Cleanup == "cleanup_registered_resources" &&
            phase.Evidence.Count > 0 && !string.IsNullOrWhiteSpace(phase.SuccessPostcondition)),
            "workflow phase contracts");
        Equal("build_artifact", workflow.Phases.Single(phase => phase.Name == "reserve_capacity").Dependencies.Single(),
            "workflow dependency chain");
        Equal("load_test_state", workflow.Phases.Single(phase => phase.Name == "wait_test_ready").Dependencies.Single(),
            "test-ready dependency");
        Check(!BridgeRegisteredWorkflows.TryGet("caller-defined-workflow", out _),
            "caller-defined workflow was accepted");
        BridgeRegisteredWorkflowDefinition copy;
        Check(BridgeRegisteredWorkflows.TryGet(BridgeRegisteredWorkflows.BuildToVerificationId, out copy) &&
            !ReferenceEquals(workflow, copy) && !ReferenceEquals(workflow.Phases[0], copy.Phases[0]),
            "workflow definition was not cloned");
    }

    private static void ManagedShutdownPolicy()
    {
        DateTime start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        BridgeManagedShutdownStateMachine state = new BridgeManagedShutdownStateMachine();
        Check(state.AllowsNewTests, "idle shutdown permits a new test");
        state.Begin(start, 1000, 2000);
        Check(!state.AllowsNewTests, "draining blocks new tests");
        Equal(BridgeManagedShutdownPhase.Draining, state.Phase, "shutdown starts draining");
        state.Observe(start.AddMilliseconds(500), true, true, false, false);
        Equal(BridgeManagedShutdownPhase.Draining, state.Phase, "active tests hold drain");
        Equal(start.AddMilliseconds(1000), state.DrainDeadlineUtc, "drain deadline is stable");
        state.Observe(start.AddMilliseconds(1000), true, true, false, false);
        Equal(BridgeManagedShutdownPhase.GracefulShutdown, state.Phase, "drain deadline permits shutdown");
        state.Observe(start.AddMilliseconds(2500), false, true, false, false);
        Equal(BridgeManagedShutdownPhase.GracefulShutdown, state.Phase, "grace period is bounded");
        state.Observe(start.AddMilliseconds(3000), false, true, false, false);
        Equal(BridgeManagedShutdownPhase.ForcedShutdown, state.Phase, "graceful failure escalates");
        state.Observe(start.AddMilliseconds(3001), false, true, false, false);
        Equal(BridgeManagedShutdownPhase.InfrastructureFailure, state.Phase, "failed force shutdown is infrastructure failure");
        Check(!state.AllowsNewTests, "failed shutdown keeps new tests blocked");

        foreach (string terminalObservation in new[] { "completed", "failed", "cancelled" })
        {
            BridgeManagedShutdownStateMachine terminal = new BridgeManagedShutdownStateMachine();
            terminal.Begin(start, 1000, 2000);
            terminal.Observe(start.AddMilliseconds(1), false, true, false, false);
            Equal(BridgeManagedShutdownPhase.GracefulShutdown, terminal.Phase,
                "" + terminalObservation + " observation did not permit shutdown");
        }

        BridgeManagedShutdownStateMachine forcedComplete = new BridgeManagedShutdownStateMachine();
        forcedComplete.Begin(start, 1000, 2000);
        forcedComplete.Observe(start.AddMilliseconds(1), false, true, false, false);
        forcedComplete.Observe(start.AddMilliseconds(2501), false, true, false, false);
        forcedComplete.Observe(start.AddMilliseconds(2502), false, true, false, true);
        Equal(BridgeManagedShutdownPhase.Complete, forcedComplete.Phase,
            "successful forced shutdown did not complete");

        BridgeManagedShutdownStateMachine complete = new BridgeManagedShutdownStateMachine();
        complete.Begin(start, 1000, 2000);
        complete.Observe(start.AddMilliseconds(1), false, true, false, false);
        complete.Observe(start.AddMilliseconds(2), false, true, true, false);
        Equal(BridgeManagedShutdownPhase.Complete, complete.Phase, "graceful shutdown completes idempotently");
        complete.Observe(start.AddMilliseconds(3000), false, true, false, false);
        Equal(BridgeManagedShutdownPhase.Complete, complete.Phase, "terminal shutdown does not regress");
        Check(!complete.AllowsNewTests, "completed shutdown keeps new tests blocked");

        BridgeManagedProcessTarget manual = new BridgeManagedProcessTarget
        {
            Pid = 44, ProcessStartIdentity = "start-a", ExecutablePath = @"C:\Games\RimWorld\RimWorldWin64.exe",
            ExecutableFingerprint = "HASH-A"
        };
        BridgeManagedProcessTarget reused = new BridgeManagedProcessTarget
        {
            Pid = 44, ProcessStartIdentity = "start-b", ExecutablePath = manual.ExecutablePath,
            ExecutableFingerprint = "HASH-A"
        };
        BridgeManagedProcessTarget unrelated = new BridgeManagedProcessTarget
        {
            Pid = 45, ProcessStartIdentity = "start-c", ExecutablePath = @"C:\Other\RimWorldWin64.exe",
            ExecutableFingerprint = "HASH-A"
        };
        Check(BridgeManagedProcessTarget.MatchesInstallation(manual, manual.ExecutablePath, "HASH-A"),
            "unproven matching installation remains terminable");
        Check(!BridgeManagedProcessTarget.SameProcess(manual, reused), "PID reuse is not the same process");
        Check(!BridgeManagedProcessTarget.MatchesInstallation(unrelated, manual.ExecutablePath, "HASH-A"),
            "unrelated installation is not terminable");
    }

    private static void TrustedWorkflowDeployment()
    {
        string operationId = "workflow-deploy-operation";
        string agentId = "workflow-deploy-agent";
        string clientId = "workflow-deploy-client";
        string slotId = "workflow-deploy-slot";
        string artifactRoot = Path.Combine(HarnessUserRoot, "Coordination", "trusted-builds", operationId,
            "builds", operationId);
        Directory.CreateDirectory(artifactRoot);
        string output = Path.Combine(artifactRoot, "artifact.txt");
        File.WriteAllText(output, "workflow-output");
        BridgeTrustedBuildProvider provider = new BridgeTrustedBuildProvider();
        string project = Path.Combine(HarnessUserRoot, "workflow.csproj");
        File.WriteAllText(project, "workflow-registration");
        provider.Register(new BridgeTrustedBuildRegistration
        {
            ProjectId = "Lan.RimWorldDevBridge", ProjectPath = project,
            BuildProvider = "dotnet-registered-project", TargetFramework = "net472", OutputName = "artifact.txt"
        });
        BridgeTrustedBuildRequest build = new BridgeTrustedBuildRequest
        {
            OperationId = operationId, AgentId = agentId, ClientInstanceId = clientId,
            ProjectId = "Lan.RimWorldDevBridge", SourceRevision = "workflow-source", DirtySourceFingerprint = "clean",
            BuildConfiguration = "Release", TargetFramework = "net472", DependencyFingerprint = "workflow-deps",
            ModFingerprint = "workflow-mods", ModLoadOrderFingerprint = "workflow-order", DeploymentSlot = slotId,
            OutputRoot = artifactRoot, ToolchainFingerprint = "workflow-toolchain"
        };
        BridgeArtifactIdentity artifact = provider.CreateArtifact(build, new[] { output });
        string manifestText = Path.Combine(artifactRoot, "artifact.manifest.txt");
        File.WriteAllLines(manifestText, new[]
        {
            "schemaVersion=1", "operationId=" + operationId, "agentId=" + agentId,
            "clientInstanceId=" + clientId, "sourceRevision=" + artifact.SourceRevision,
            "dirtySourceFingerprint=" + artifact.DirtySourceFingerprint, "configuration=" + artifact.BuildConfiguration,
            "targetFramework=" + artifact.TargetFramework, "dependencyFingerprint=" + artifact.DependencyFingerprint,
            "modFingerprint=" + artifact.ModFingerprint, "modLoadOrderFingerprint=" + artifact.ModLoadOrderFingerprint,
            "deploymentSlot=" + slotId, "buildProvider=" + artifact.BuildProvider,
            "toolchainFingerprint=" + artifact.ToolchainFingerprint, "buildFingerprint=" + artifact.BuildFingerprint,
            "loadedAssemblyFingerprint=" + artifact.LoadedAssemblyFingerprint,
            "artifactFingerprint=" + artifact.ArtifactFingerprint, "provenance=" + artifact.Provenance
        });
        BridgeRequest request = Request("workflow-deploy-request", "workflow-deploy-session");
        request.Command = "DEPLOY_TRUSTED_ARTIFACT";
        request.Argument = "manifestPath=" + Uri.EscapeDataString(manifestText);
        request.OperationId = operationId;
        request.AgentId = agentId;
        request.ClientInstanceId = clientId;
        request.ConnectionSessionId = "workflow-deploy-connection";
        request.ParticipantId = "workflow-deploy-participant";
        request.RuntimeSlotId = slotId;
        request.DeploymentId = "workflow-deployment";
        BridgeDeploymentManager deployment = new BridgeDeploymentManager(Path.Combine(HarnessUserRoot,
            "workflow-deployments"));
        BridgeResult result = BridgeRuntime.DeployTrustedArtifactForTests(request, deployment);
        Check(result.Status == BridgeStatus.OK && result.DeploymentId == request.DeploymentId &&
            result.ArtifactFingerprint == artifact.ArtifactFingerprint &&
            deployment.ReadCurrent(slotId)?.DeploymentId == request.DeploymentId,
            "registered workflow deployment did not preserve exact artifact identity");
    }

    private static void LegacyRequest()
    {
        Check(BridgeProtocol.TryParse("abc|STATUS|", "s1", out BridgeRequest request, out _), "parse");
        Equal("abc", request.RequestId, "id");
        Equal("STATUS", request.Command, "command");
        Equal("s1", request.SessionId, "session");
        Equal("line", request.OutputFormat, "format");
    }

    private static void StructuredRequest()
    {
        string raw = "x|MODS|filter=core|session=s2&format=json&timeoutMs=900&allowExpensive=true";
        Check(BridgeProtocol.TryParse(raw, "s1", out BridgeRequest request, out _), "parse");
        Equal("s2", request.SessionId, "explicit session");
        Equal("json", request.OutputFormat, "json");
        Check(request.AllowExpensive, "expensive");
        Check(request.DeadlineUtc > DateTime.UtcNow.AddMilliseconds(700), "deadline");
    }

    private static void AgentIdentityIsolation()
    {
        Check(BridgeProtocol.TryParse("x|STATUS||agentId=agent-a&workspaceId=workspace-a", "s1",
            out BridgeRequest parsed, out _), "agent request parse");
        Equal("agent-a", parsed.AgentId, "agent id");
        Equal("workspace-a", parsed.WorkspaceId, "workspace id");
        Check(BridgeCommands.Describe("AGENT_CONTEXT") != null, "agent context command missing");

        BridgeAuthorization authorization = new BridgeAuthorization();
        authorization.RotateSession("agent-session");
        BridgeResult acquired = authorization.Acquire("sandbox", true, "agent-a");
        string token = FieldValue(acquired, "lease");
        BridgeCommandDescriptor descriptor = new BridgeCommandDescriptor
        {
            Name = "AGENT_TEST_MUTATION",
            Mode = BridgeCommandMode.Reversible
        };
        BridgeRequest other = Request("agent-b", "agent-session");
        other.AgentId = "agent-b";
        other.AuthToken = token;
        other.IdempotencyKey = "agent-b-write";
        Check(authorization.Authorize(other, descriptor, token, true)?.Status == BridgeStatus.FORBIDDEN,
            "another agent used the lease");
        Check(authorization.Renew(token, true, "agent-b").Status == BridgeStatus.FORBIDDEN,
            "another agent renewed the lease");
        Check(authorization.Revoke(token, "agent-b").Status == BridgeStatus.FORBIDDEN,
            "another agent revoked the lease");
        Check(authorization.Renew(token, true, "agent-a").Status == BridgeStatus.OK,
            "owner agent could not renew the lease");

        QueuedContext context = new QueuedContext();
        BridgeScheduler scheduler = new BridgeScheduler(_ => BridgeResult.Ok("agent.test"),
            (_, __) => { });
        scheduler.Configure(context, "agent-session", 8, 3);
        BridgeRequest queued = Request("agent-cancel", "agent-session");
        queued.AgentId = "agent-a";
        Check(scheduler.Enqueue(queued) == null, "agent request was not queued");
        Check(!scheduler.Cancel(queued.RequestId, "agent-b"), "another agent cancelled a request");
        Check(scheduler.Cancel(queued.RequestId, "agent-a"), "owner agent could not cancel its request");
    }

    private static void MultiAgentIdentityReconnectAndSpoofing()
    {
        BridgeClientIdentity identity = BridgeClientIdentity.Create("agent/a", "client-one", "connection-one",
            "request-one", "participant-one");
        Equal("agent-a", identity.AgentId, "identity normalization");
        Check(identity.SanitizedAgentId != identity.AgentId && !identity.SanitizedAgentId.Contains("agent-a"),
            "diagnostic identity was not sanitized");

        BridgeIdentityAuthority authority = new BridgeIdentityAuthority();
        authority.Load(Path.Combine(HarnessUserRoot, "identity-authority.json"));
        BridgeClientRegistration registration = authority.Register(identity.AgentId, identity.ClientInstanceId);
        Check(authority.Authenticate(identity, registration.Credential, out _), "registered identity did not authenticate");
        BridgeIdentityAuthority recoveredAuthority = new BridgeIdentityAuthority();
        recoveredAuthority.Load(Path.Combine(HarnessUserRoot, "identity-authority.json"));
        Check(recoveredAuthority.Authenticate(identity, registration.Credential, out _),
            "persisted identity did not authenticate after recovery");
        Check(!authority.Authenticate(BridgeClientIdentity.Create("other-agent", identity.ClientInstanceId),
            registration.Credential, out _), "spoofed agent authenticated");

        BridgeClientIdentity reconnect = identity.ForRequest("request-two", "participant-two");
        Equal(identity.ClientInstanceId, reconnect.ClientInstanceId, "reconnect changed client identity");
        Equal(identity.ConnectionSessionId, reconnect.ConnectionSessionId, "request changed connection identity");
        Check(!string.Equals(identity.RequestCorrelationId, reconnect.RequestCorrelationId,
            StringComparison.Ordinal), "request correlation was not independent");
        Check(!BridgeIdentityRules.IsValid("agent/unsafe"), "unsafe identity accepted");
    }

    private static void SharedOperationCoalescingAndAbandonment()
    {
        BridgeManualClock clock = new BridgeManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        string statePath = Path.Combine(HarnessUserRoot, "shared-operations.json");
        BridgeOperationLimits limits = new BridgeOperationLimits
        {
            MaximumActiveOperations = 1,
            MaximumQueuedOperations = 8,
            MaximumActivePerAgent = 1,
            MaximumQueuedPerAgent = 8
        };
        BridgeOperationCompatibilityKey compatible = TestCompatibility("build-a", 4, false);
        BridgeSharedOperationCoordinator coordinator = new BridgeSharedOperationCoordinator(clock, statePath, limits);
        BridgeClientIdentity first = BridgeClientIdentity.Create("agent-a", "client-a", "connection-a",
            "correlation-a", "participant-a");
        BridgeOperationJoinResult created = coordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = first,
            OperationKind = BridgeOperationKind.Restart,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = compatible,
            GoalId = "goal-a",
            KeepRunning = true
        });
        Check(created.Created && created.Joined, "shared operation was not created");
        BridgeClientIdentity second = BridgeClientIdentity.Create("agent-b", "client-b", "connection-b",
            "correlation-b", "participant-b");
        BridgeOperationJoinResult joined = coordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = second,
            OperationKind = BridgeOperationKind.Restart,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = compatible,
            GoalId = "goal-b",
            KeepRunning = true
        });
        Equal(created.OperationId, joined.OperationId, "compatible callers did not coalesce");
        Check(joined.Operation.Participants.Count == 2, "participant was not attached");

        BridgeOperationCompatibilityKey incompatible = TestCompatibility("build-b", 4, false);
        BridgeOperationJoinResult separate = coordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = BridgeClientIdentity.Create("agent-c", "client-c", "connection-c", "correlation-c", "participant-c"),
            OperationKind = BridgeOperationKind.Restart,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = incompatible,
            GoalId = "goal-c",
            KeepRunning = true
        });
        Check(separate.OperationId != created.OperationId && separate.CapacityState != "agent_queue_limit",
            "incompatible operation coalesced or was rejected unexpectedly");
        Check(separate.Operation.OperationState == BridgeOperationState.Queued,
            "capacity queue did not preserve incompatible work");

        ExpectInvalidOperation(() => coordinator.Detach(created.OperationId,
            BridgeClientIdentity.Create("spoof", "client-a", "connection-x", "correlation-x", "participant-a")),
            "participant identity spoof bypassed detach");
        BridgeOperationRecord afterDetach = coordinator.Detach(created.OperationId, first);
        Check(!afterDetach.Terminal && afterDetach.ActiveParticipantCount == 1,
            "detaching one participant abandoned shared work");
        BridgeOperationRecord abandoned = coordinator.Detach(created.OperationId, second);
        Check(abandoned.Terminal && abandoned.OperationState == BridgeOperationState.Abandoned &&
            abandoned.KeepRunning, "final detach policy was not deterministic");

        BridgeSharedOperationCoordinator recovered = new BridgeSharedOperationCoordinator(clock, statePath, limits);
        BridgeOperationRecord recoveredRecord = recovered.RecoverAfterCoordinatorRestart(_ => true);
        Check(recoveredRecord != null, "durable shared operation was not recovered");
        Check(recovered.Snapshot().Count == coordinator.Snapshot().Count,
            "recovery duplicated shared operations");
        BridgeOperationJoinResult crossProcessJoin = recovered.Join(new BridgeOperationJoinRequest
        {
            Identity = BridgeClientIdentity.Create("agent-d", "client-d", "connection-d",
                "correlation-d", "participant-d"),
            OperationKind = BridgeOperationKind.Restart,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = incompatible,
            KeepRunning = true
        });
        Equal(separate.OperationId, crossProcessJoin.OperationId,
            "durable state lock did not preserve cross-instance coalescing");

        BridgeOperationLimits clientLimits = new BridgeOperationLimits
        {
            MaximumActiveOperations = 4,
            MaximumActivePerAgent = 4,
            MaximumActivePerClient = 1,
            MaximumQueuedOperations = 8,
            MaximumQueuedPerAgent = 8,
            MaximumQueuedPerClient = 8
        };
        BridgeSharedOperationCoordinator quotaCoordinator = new BridgeSharedOperationCoordinator(clock,
            Path.Combine(HarnessUserRoot, "client-quota.json"), clientLimits);
        BridgeOperationJoinResult quotaFirst = quotaCoordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = BridgeClientIdentity.Create("quota-agent", "quota-client", "quota-connection",
                "quota-correlation", "quota-participant"),
            OperationKind = BridgeOperationKind.Deployment,
             DesiredState = BridgeDesiredState.Bridge,
             Compatibility = TestCompatibility("quota-a", 1, false)
         });
        BridgeOperationJoinResult quotaShared = quotaCoordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = BridgeClientIdentity.Create("quota-agent", "quota-client-b", "quota-connection-b",
                "quota-correlation-b", "quota-participant-b"),
            OperationKind = BridgeOperationKind.Deployment,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = TestCompatibility("quota-a", 1, false)
        });
        BridgeOperationJoinResult quotaBlocked = quotaCoordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = BridgeClientIdentity.Create("quota-agent", "quota-client-b", "quota-connection-2",
                "quota-correlation-2", "quota-participant-2"),
            OperationKind = BridgeOperationKind.Deployment,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = TestCompatibility("quota-b", 1, false)
        });
        BridgeOperationJoinResult quotaNext = quotaCoordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = BridgeClientIdentity.Create("quota-agent", "quota-client-c", "quota-connection-c",
                "quota-correlation-c", "quota-participant-c"),
            OperationKind = BridgeOperationKind.Deployment,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = TestCompatibility("quota-c", 1, false)
        });
        Check(quotaFirst.Created && quotaShared.OperationId == quotaFirst.OperationId &&
            quotaBlocked.Operation != null && quotaBlocked.Operation.OperationState == BridgeOperationState.Queued &&
            quotaBlocked.CapacityState == "client_capacity" && quotaNext.Operation != null &&
            quotaNext.Operation.OperationState == BridgeOperationState.Running,
            "per-client active quota was bypassed during promotion or blocked the fair queue");
    }

    private static void TrustedBuildProvenanceAndActivationSelection()
    {
        string outputRoot = Path.Combine(HarnessUserRoot, "trusted-build-output");
        Directory.CreateDirectory(outputRoot);
        string output = Path.Combine(outputRoot, "artifact.txt");
        File.WriteAllText(output, "trusted-output");
        string registeredProject = Path.Combine(HarnessUserRoot, "registered.csproj");
        File.WriteAllText(registeredProject, "trusted-registration");
        BridgeTrustedBuildProvider provider = new BridgeTrustedBuildProvider();
        provider.Register(new BridgeTrustedBuildRegistration
        {
            ProjectId = "Lan.RimWorldDevBridge",
            ProjectPath = registeredProject,
            BuildProvider = "dotnet-registered-project",
            TargetFramework = "net472",
            OutputName = "RimWorldDevBridge.dll"
        });
        BridgeTrustedBuildRequest request = new BridgeTrustedBuildRequest
        {
            OperationId = "trusted-operation", AgentId = "trusted-agent", ClientInstanceId = "trusted-client",
            ProjectId = "Lan.RimWorldDevBridge", SourceRevision = "source-revision-a",
            DirtySourceFingerprint = "clean", BuildConfiguration = "Release", TargetFramework = "net472",
            DependencyFingerprint = "dependencies-a", ModFingerprint = "mods-a",
            ModLoadOrderFingerprint = "order-a", DeploymentSlot = "slot-trusted", OutputRoot = outputRoot,
            ToolchainFingerprint = "toolchain-a"
        };
        BridgeArtifactIdentity artifact = provider.CreateArtifact(request, new[] { output });
        BridgeTrustedBuildManifest buildManifest = provider.CreateManifest(request, artifact,
            new[] { new BridgeBuildDiagnostic { Severity = "info", Code = "build_ok", Message = "bounded" } });
        Check(buildManifest.ArtifactFingerprint == artifact.ArtifactFingerprint && buildManifest.OutputFiles.Count == 1,
            "trusted build manifest was not content-bound");
        Check(provider.ValidatePrebuilt(request, artifact,
            new Dictionary<string, string> { { "artifact.txt", output } }), "matching prebuilt artifact was rejected");
        BridgeTrustedBuildRequest changed = new BridgeTrustedBuildRequest
        {
            OperationId = request.OperationId, AgentId = request.AgentId, ClientInstanceId = request.ClientInstanceId,
            ProjectId = request.ProjectId, SourceRevision = "source-revision-b", DirtySourceFingerprint = "dirty",
            BuildConfiguration = request.BuildConfiguration, TargetFramework = request.TargetFramework,
            DependencyFingerprint = request.DependencyFingerprint, ModFingerprint = request.ModFingerprint,
            ModLoadOrderFingerprint = request.ModLoadOrderFingerprint, DeploymentSlot = request.DeploymentSlot,
            OutputRoot = request.OutputRoot, ToolchainFingerprint = request.ToolchainFingerprint
        };
        Check(!provider.ValidatePrebuilt(changed, artifact,
            new Dictionary<string, string> { { "artifact.txt", output } }),
            "stale prebuilt artifact satisfied changed source identity");

        BridgeActivationSelection reusable = BridgeActivationSelector.Select(new BridgeActivationSelectionRequest
        {
            CurrentProcessPresent = true, CurrentProcessManaged = true,
            RuntimeSlotId = "slot-trusted", RequiredRuntimeSlotId = "slot-trusted",
            CurrentProfileFingerprint = "profile", RequiredProfileFingerprint = "profile",
            CurrentConfigurationFingerprint = "config", RequiredConfigurationFingerprint = "config",
            CurrentDeploymentFingerprint = "deployment", RequiredDeploymentFingerprint = "deployment",
            CurrentLoadedFingerprint = "loaded", RequiredLoadedFingerprint = "loaded"
        });
        Check(reusable.Path == BridgeActivationPath.ReuseManagedSession, "exact managed activation did not reuse session");
        BridgeActivationSelection external = BridgeActivationSelector.Select(new BridgeActivationSelectionRequest
        {
            CurrentProcessPresent = true, ExternalProcess = true, RequiredRuntimeSlotId = "slot-trusted",
            RuntimeSlotId = "slot-trusted"
        });
        Check(external.Path == BridgeActivationPath.RefuseExternal &&
            external.Code == "attached_live_process_requires_operator", "external activation was not refused");
        BridgeActivationSelection replacement = BridgeActivationSelector.Select(new BridgeActivationSelectionRequest
        {
            CurrentProcessPresent = true, CurrentProcessManaged = true,
            RuntimeSlotId = "slot-trusted", RequiredRuntimeSlotId = "slot-trusted",
            CurrentDeploymentFingerprint = "old", RequiredDeploymentFingerprint = "new",
            CurrentLoadedFingerprint = "old-loaded", RequiredLoadedFingerprint = "new-loaded"
        });
        Check(replacement.Path == BridgeActivationPath.ReplaceManagedProcess && replacement.RequiresProcessReplacement,
            "changed deployment did not select managed replacement");
        BridgeProcessIdentity previous = new BridgeProcessIdentity { Pid = 10, ProcessStartIdentity = "start-a" };
        BridgeProcessIdentity same = new BridgeProcessIdentity { Pid = 10, ProcessStartIdentity = "start-a",
            RuntimeSlotId = "slot-trusted", SessionId = "session", LoadedAssemblyFingerprint = "new-loaded" };
        Check(BridgeActivationSelector.ValidateReplacement(previous, same, "slot-trusted", "new-loaded", 0) ==
            "replacement_process_identity_not_changed", "same process replacement was accepted");
    }

    private static void AdapterLifecycleFingerprintGates()
    {
        string root = Path.Combine(HarnessUserRoot, "adapter-lifecycle");
        string source = Path.Combine(HarnessUserRoot, "adapter-lifecycle.dll");
        File.WriteAllText(source, "adapter-lifecycle");
        BridgeArtifactIdentity artifact = BridgeArtifactIdentity.FromFiles(new[] { source }, "rev-adapter",
            "clean", "Release", "net472", "deps-adapter", "mods-adapter", "order-adapter", "slot-adapter",
            "adapter-operation", "adapter-agent", "adapter-provenance");
        BridgeDeploymentManager deployment = new BridgeDeploymentManager(root,
            new BridgeManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        BridgeAdapterLifecycleManager lifecycle = new BridgeAdapterLifecycleManager(deployment);
        BridgeAdapterLifecycleResult valid = lifecycle.Validate(artifact, "slot-adapter", artifact.ArtifactFingerprint);
        Check(valid.Succeeded && valid.Code == "adapter_validated", "adapter validation did not bind the artifact");
        Check(lifecycle.Reload(false, "slot-adapter", artifact.LoadedAssemblyFingerprint,
            artifact.LoadedAssemblyFingerprint).Code == "adapter_reload_unsupported",
            "unsupported adapter reload was accepted");
        Check(lifecycle.Reload(true, "slot-adapter", artifact.LoadedAssemblyFingerprint,
            "wrong-loaded").Code == "adapter_loaded_fingerprint_mismatch",
            "wrong loaded adapter fingerprint was accepted");
        Check(lifecycle.Reload(true, "slot-adapter", artifact.LoadedAssemblyFingerprint,
            artifact.LoadedAssemblyFingerprint).Succeeded, "matching adapter reload was rejected");
        BridgeAdapterLifecycleResult external = lifecycle.Activate(new BridgeActivationSelectionRequest
        {
            ExternalProcess = true, CurrentProcessPresent = true, RequiredRuntimeSlotId = "slot-adapter",
            RuntimeSlotId = "slot-adapter"
        });
        Check(!external.Succeeded && external.Code == "attached_live_process_requires_operator",
            "adapter activation did not refuse an external process");
    }

    private static void ArtifactDeploymentFingerprintAndLockIsolation()
    {
        string root = Path.Combine(HarnessUserRoot, "deployments");
        string source = Path.Combine(HarnessUserRoot, "artifact.txt");
        File.WriteAllText(source, "artifact-v1");
        BridgeArtifactIdentity artifact = BridgeArtifactIdentity.FromFiles(new[] { source }, "rev-a", "clean",
            "Release", "net472", "deps-a", "mods-a", "order-a", "slot-a", "operation-a", "agent-a", "harness");
        BridgeManualClock clock = new BridgeManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        BridgeDeploymentManager manager = new BridgeDeploymentManager(root, clock);
        BridgeDeploymentLockResult held = manager.TryAcquireLock("slot-a", "deployment-held", "operation-held",
            "agent-a", "client-a", TimeSpan.FromMinutes(1));
        Check(held.Acquired, "deployment lock was not acquired");
        BridgeDeploymentLockResult blocked = manager.TryAcquireLock("slot-a", "deployment-other", "operation-other",
            "agent-b", "client-b", TimeSpan.FromMinutes(1));
        Check(!blocked.Acquired && blocked.CapacityState == "deployment_locked", "scoped lock did not isolate writers");
        manager.ReleaseLock(held.Lock.LockId, "operation-held", "agent-a", "client-a");

        ExpectInvalidOperation(() => manager.Deploy(artifact,
            new Dictionary<string, string> { { "artifact.txt", source } }, "deployment-wrong-agent",
            "operation-wrong", "agent-b", "client-b", TimeSpan.FromMinutes(1)), "wrong agent deployed artifact");
        BridgeDeploymentManifest manifest = manager.Deploy(artifact,
            new Dictionary<string, string> { { "artifact.txt", source } }, "deployment-a", "operation-a",
            "agent-a", "client-a", TimeSpan.FromMinutes(1));
        Check(File.Exists(Path.Combine(root, "slot-a", "deployments", "deployment-a", "artifact.txt")),
            "deployed output missing");
        Check(manifest.OutputArtifactHashes.ContainsKey("artifact.txt"), "manifest output missing");
        Check(string.Equals(manifest.OutputArtifactHashes["artifact.txt"],
            BridgeHashing.FileSha256(Path.Combine(root, "slot-a", "deployments", "deployment-a", "artifact.txt")),
            StringComparison.OrdinalIgnoreCase), "deployed output hash mismatch");
        string expectedManifestFingerprint = BridgeHashing.Sha256(string.Join("\n", new[]
        {
            manifest.DeploymentId, manifest.ArtifactFingerprint, manifest.DeploymentSlot, manifest.SourceRevision,
            manifest.ProducingOperationId, manifest.ProducingAgentId, manifest.Provenance,
            manifest.LoadedAssemblyFingerprint,
            manifest.BuildProvider, manifest.ToolchainFingerprint, manifest.BuildFingerprint,
            manifest.PreviousDeploymentId, manifest.PreviousManifestFingerprint,
            manifest.RollbackAvailable ? "1" : "0",
            string.Join(";", manifest.OutputArtifactHashes.OrderBy(item => item.Key,
                StringComparer.OrdinalIgnoreCase).Select(item => item.Key + "=" + item.Value)),
            string.Join(";", manifest.Assemblies.OrderBy(item => item.RelativePath,
                StringComparer.OrdinalIgnoreCase).Select(item => string.Join("|", item.AssemblyName,
                item.AssemblyVersion, item.ModuleVersionId, item.Sha256, item.RelativePath)))
        }));
        Check(string.Equals(manifest.ManifestFingerprint, expectedManifestFingerprint,
            StringComparison.OrdinalIgnoreCase), "manifest fingerprint mismatch");
        Check(manager.VerifyDeployment(manifest), "atomic deployment did not verify");
        Check(manager.VerifyLoaded(manifest, manifest.LoadedAssemblyFingerprint), "loaded fingerprint did not bind exactly");
        Check(!manager.VerifyLoaded(manifest, "wrong-loaded-fingerprint"), "wrong loaded fingerprint accepted");
        Check(manifest.RollbackAvailable == false, "first deployment incorrectly advertised rollback");
        File.WriteAllText(source, "artifact-v2");
        BridgeArtifactIdentity replacement = BridgeArtifactIdentity.FromFiles(new[] { source }, "rev-b", "clean",
            "Release", "net472", "deps-b", "mods-b", "order-b", "slot-a", "operation-b", "agent-a", "harness");
        BridgeDeploymentManifest replacementManifest = manager.Deploy(replacement,
            new Dictionary<string, string> { { "artifact.txt", source } }, "deployment-b", "operation-b",
            "agent-a", "client-a", TimeSpan.FromMinutes(1));
        Check(replacementManifest.RollbackAvailable && string.Equals(replacementManifest.PreviousDeploymentId,
            "deployment-a", StringComparison.Ordinal), "deployment rollback metadata was not persisted");
        BridgeDeploymentManifest rolledBack = manager.Rollback("slot-a", "operation-b", "agent-a", "client-a",
            TimeSpan.FromMinutes(1));
        Check(string.Equals(rolledBack.DeploymentId, "deployment-a", StringComparison.Ordinal) &&
            string.Equals(manager.ReadCurrent("slot-a").DeploymentId, "deployment-a", StringComparison.Ordinal),
            "atomic deployment rollback did not restore the verified previous manifest");
        string deployed = Path.Combine(root, "slot-a", "deployments", "deployment-a", "artifact.txt");
        string extra = Path.Combine(root, "slot-a", "deployments", "deployment-a", "unexpected.txt");
        File.WriteAllText(extra, "unlisted");
        Check(!manager.VerifyDeployment(manifest), "unlisted deployment output was accepted");
        File.Delete(extra);
        File.WriteAllText(deployed, "modified-after-deploy");
        Check(!manager.VerifyDeployment(manifest), "modified deployment was not detected");
    }

    private static void SerializedOperationStateMachine()
    {
        DateTime initial = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        BridgeManualClock clock = new BridgeManualClock(initial);
        BridgeOperationLimits limits = new BridgeOperationLimits
        {
            MaximumActiveOperations = 1,
            MaximumActivePerAgent = 2,
            MaximumActivePerClient = 2,
            MaximumQueuedOperations = 8,
            MaximumQueuedPerAgent = 8,
            MaximumQueuedPerClient = 8
        };
        string path = Path.Combine(HarnessUserRoot, "stage2-operations.json");
        BridgeSharedOperationCoordinator coordinator = new BridgeSharedOperationCoordinator(clock, path, limits);
        BridgeClientIdentity first = BridgeClientIdentity.Create("stage2-agent-a", "stage2-client-a",
            "stage2-connection-a", "stage2-correlation-a", "stage2-participant-a");
        BridgeOperationJoinResult firstJoin = coordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = first,
            OperationId = "stage2-operation-a",
            OperationKind = BridgeOperationKind.Restart,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = TestCompatibility("stage2-a", 1, false),
            RequestedWorkflow = "restart-v1",
            DeadlineUtc = clock.UtcNow.AddMinutes(2),
            ProgressDeadlineUtc = clock.UtcNow.AddSeconds(20),
            AuthorizationReference = "auth-stage2-a"
        });
        Check(firstJoin.Operation.OperationState == BridgeOperationState.Running,
            "first operation did not enter the single serialized lane");
        Equal(2, firstJoin.Operation.Version, "operation version");
        Equal("restart-v1", firstJoin.Operation.RequestedWorkflow, "workflow persistence");
        Equal("runtime", firstJoin.Operation.CurrentPhase, "running phase");

        BridgeClientIdentity second = BridgeClientIdentity.Create("stage2-agent-b", "stage2-client-b",
            "stage2-connection-b", "stage2-correlation-b", "stage2-participant-b");
        BridgeOperationJoinResult secondJoin = coordinator.Join(new BridgeOperationJoinRequest
        {
            Identity = second,
            OperationId = "stage2-operation-b",
            OperationKind = BridgeOperationKind.Deployment,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = TestCompatibility("stage2-b", 1, false),
            RequestedWorkflow = "deployment-v1",
            DeadlineUtc = clock.UtcNow.AddMinutes(2),
            ProgressDeadlineUtc = clock.UtcNow.AddSeconds(20)
        });
        Check(secondJoin.Operation.OperationState == BridgeOperationState.Queued,
            "incompatible operation did not wait for serialized capacity");
        BridgeOperationRecord waiting = coordinator.SetCapacity(secondJoin.OperationId, second,
            "global_capacity", "wait for the single runtime lane", true);
        Check(waiting.OperationState == BridgeOperationState.WaitingForCapacity,
            "capacity wait did not use its explicit state");

        BridgeOperationRecord authorizationWait = coordinator.WaitForAuthorization(firstJoin.OperationId, first,
            "auth-stage2-required");
        Check(authorizationWait.OperationState == BridgeOperationState.WaitingForAuthorization,
            "authorization wait state was not persisted");
        BridgeOperationRecord denied = coordinator.Deny(firstJoin.OperationId, first,
            "authorization_denied", "operator approval was not present");
        Check(denied.OperationState == BridgeOperationState.Denied && denied.Terminal,
            "denial did not become terminal");

        BridgeOperationRecord admitted = coordinator.Snapshot().Single(item =>
            item.OperationId == secondJoin.OperationId);
        Check(admitted.OperationState == BridgeOperationState.Running,
            "capacity promotion did not advance after denial");
        BridgeOperationRecord completed = coordinator.Complete(secondJoin.OperationId, second);
        BridgeOperationRecord duplicate = coordinator.Complete(secondJoin.OperationId, second);
        Check(completed.OperationState == BridgeOperationState.Succeeded &&
            duplicate.OperationState == completed.OperationState &&
            duplicate.TerminalResultCode == completed.TerminalResultCode,
            "duplicate completion repeated or changed a terminal operation");
        BridgeOperationRecord cleaned = coordinator.MarkCleanup(secondJoin.OperationId, second, true);
        Equal("complete", cleaned.CleanupStatus, "cleanup completion");

        BridgeSharedOperationCoordinator recovered = new BridgeSharedOperationCoordinator(clock, path, limits);
        BridgeOperationRecord recoveredRecord = recovered.Reconnect(secondJoin.OperationId, second);
        Check(recoveredRecord.CleanupStatus == "complete", "cleanup state did not persist across reconnect");

        string deadlinePath = Path.Combine(HarnessUserRoot, "stage2-deadline.json");
        BridgeSharedOperationCoordinator deadlines = new BridgeSharedOperationCoordinator(clock, deadlinePath, limits);
        BridgeClientIdentity deadlineIdentity = BridgeClientIdentity.Create("stage2-agent-c", "stage2-client-c",
            "stage2-connection-c", "stage2-correlation-c", "stage2-participant-c");
        BridgeOperationJoinResult deadlineJoin = deadlines.Join(new BridgeOperationJoinRequest
        {
            Identity = deadlineIdentity,
            OperationKind = BridgeOperationKind.Verification,
            DesiredState = BridgeDesiredState.Bridge,
            Compatibility = TestCompatibility("stage2-deadline", 1, false),
            DeadlineUtc = clock.UtcNow.AddSeconds(1),
            ProgressDeadlineUtc = clock.UtcNow.AddSeconds(10)
        });
        clock.Advance(TimeSpan.FromSeconds(2));
        Check(deadlines.AdvanceDeadlines() == 1, "deadline did not advance once");
        BridgeOperationRecord timedOut = deadlines.Snapshot().Single(item => item.OperationId == deadlineJoin.OperationId);
        Check(timedOut.OperationState == BridgeOperationState.TimedOut && timedOut.Terminal,
            "deadline did not produce a terminal timeout");
        Check(deadlines.AdvanceDeadlines() == 0, "repeated deadline polling changed terminal state");
    }

    private static void CapabilityDescriptionMatchesTopology()
    {
        BridgeRequest capabilityRequest = Request("capability-agent", "capability-session");
        capabilityRequest.Command = "CAPABILITIES";
        BridgeResult capabilities = BridgeCommands.Execute(new BridgeExecutionContext(capabilityRequest,
            null, () => false));
        Equal(BridgeCapabilities.Version, capabilities.CapabilityVersion, "capability version");
        Check(capabilities.SupportedOperationStates.Contains("Pending") &&
            capabilities.SupportedOperationStates.Contains("TimedOut"), "state capability mismatch");
        Check(capabilities.SupportedRuntimeSlotCount == 1 && capabilities.SaveFixtureSupported,
            "registered workflow fixture capability missing");
        Check(capabilities.Data.Any(field => field.Name == "registeredWorkflows" &&
            field.Value == BridgeRegisteredWorkflows.BuildToVerificationId),
            "registered workflow capability missing");
        Check(capabilities.ConcurrentReadDiagnostics && capabilities.AdapterReloadSupported,
            "supported read/reload capability missing");
        Check(capabilities.MutationClasses.Contains("LeaseWrite") &&
            capabilities.MutationClasses.Contains("AdapterReload") &&
            capabilities.MutationClasses.Contains("RestartDrain"),
            "stateful runtime operations were omitted from capabilities");
        string json = BridgeProtocol.Serialize(capabilities, "json");
        Check(json.Contains("capabilityVersion") && json.Contains("supportedRuntimeSlotCount") &&
            json.Contains("platformRestrictions"), "capability fields missing from JSON");
    }

    private static void RuntimeSlotCompatibilityAndFairCapacity()
    {
        BridgeOperationCompatibilityKey firstKey = TestCompatibility("build-a", 1, false);
        BridgeOperationCompatibilityKey secondKey = TestCompatibility("build-b", 1, false);
        BridgeRuntimeSlotManager shared = new BridgeRuntimeSlotManager(2);
        BridgeRuntimeSlotAllocation first = shared.Allocate(new BridgeRuntimeSlotRequest
        {
            Compatibility = firstKey, AgentId = "agent-a", ClientInstanceId = "client-a", OperationId = "operation-a"
        });
        BridgeRuntimeSlotAllocation same = shared.Allocate(new BridgeRuntimeSlotRequest
        {
            Compatibility = firstKey, AgentId = "agent-b", ClientInstanceId = "client-b", OperationId = "operation-b"
        });
        BridgeRuntimeSlotAllocation isolated = shared.Allocate(new BridgeRuntimeSlotRequest
        {
            Compatibility = secondKey, AgentId = "agent-c", ClientInstanceId = "client-c", OperationId = "operation-c"
        });
        Check(first.Allocated && same.Allocated && isolated.Allocated, "compatible or isolated slot was not allocated");
        Equal(first.Slot.RuntimeSlotId, same.Slot.RuntimeSlotId, "compatible work did not share a slot");
        Check(first.Slot.RuntimeSlotId != isolated.Slot.RuntimeSlotId && shared.ValidateIsolation(first.Slot, isolated.Slot),
            "incompatible slot paths were not isolated");

        BridgeRuntimeSlotManager capacity = new BridgeRuntimeSlotManager(1);
        BridgeRuntimeSlotAllocation active = capacity.Allocate(new BridgeRuntimeSlotRequest
        {
            Compatibility = firstKey, AgentId = "agent-a", ClientInstanceId = "client-a", OperationId = "active"
        });
        BridgeRuntimeSlotAllocation queuedA = capacity.Allocate(new BridgeRuntimeSlotRequest
        {
            Compatibility = secondKey, AgentId = "agent-a", ClientInstanceId = "client-a", OperationId = "queued-a"
        });
        BridgeRuntimeSlotAllocation queuedB = capacity.Allocate(new BridgeRuntimeSlotRequest
        {
            Compatibility = secondKey, AgentId = "agent-b", ClientInstanceId = "client-b", OperationId = "queued-b"
        });
        Check(!queuedA.Allocated && !queuedB.Allocated && capacity.QueuedRequestCount == 2,
            "capacity queue did not retain structured requests");
        Check(!capacity.RecordCoordinatorLaunch(new BridgeRuntimeSlotRequest
        {
            Compatibility = secondKey, RequestedRuntimeSlotId = "coordinator-slot",
            AgentId = "coordinator-agent", ClientInstanceId = "coordinator-client",
            OperationId = "coordinator-operation"
        }, new BridgeProcessIdentity { Pid = 10, ProcessStartIdentity = "start-coordinator",
            RuntimeSlotId = "coordinator-slot" }) && capacity.QueuedRequestCount == 2,
            "unavailable coordinator launch left an orphaned slot queue entry");
        Check(capacity.RefuseAttachedProcess(active.Slot.RuntimeSlotId, new BridgeProcessIdentity { Pid = 10 }) ==
            "attached_live_process_requires_operator", "attached process was claimable");
        Check(!capacity.ClaimManagedProcess(active.Slot.RuntimeSlotId, new BridgeProcessIdentity
        {
            Pid = 10, ProcessStartIdentity = "start-a", RuntimeSlotId = active.Slot.RuntimeSlotId
        }, "slot-op", "slot-agent", "slot-client"),
            "attached process was claimable without coordinator provenance");
        System.Diagnostics.Process managedProcess = System.Diagnostics.Process.GetCurrentProcess();
        BridgeProcessIdentity expected = new BridgeProcessIdentity
        {
            Pid = managedProcess.Id,
            ProcessStartIdentity = managedProcess.StartTime.ToUniversalTime().Ticks.ToString(
                CultureInfo.InvariantCulture),
            SessionId = "session-a", LifecycleGeneration = 1, RuntimeSlotId = active.Slot.RuntimeSlotId,
            LoadedAssemblyFingerprint = "loaded", ExecutablePath = managedProcess.MainModule.FileName,
            ProfileFingerprint = BridgeHashing.Sha256("managed-test")
        };
        Check(capacity.RecordManagedLaunch(active.Slot.RuntimeSlotId, expected, "active", "agent-a", "client-a"),
            "managed launch expectation was not recorded");
        Check(capacity.ClaimManagedProcess(active.Slot.RuntimeSlotId, expected, "active", "agent-a", "client-a"),
            "managed process was not claimed");
        Check(!capacity.ClaimManagedProcess(active.Slot.RuntimeSlotId, new BridgeProcessIdentity
        {
            Pid = managedProcess.Id, ProcessStartIdentity = "start-reused", SessionId = "session-a",
            LifecycleGeneration = 1, RuntimeSlotId = active.Slot.RuntimeSlotId,
            LoadedAssemblyFingerprint = "loaded", ExecutablePath = managedProcess.MainModule.FileName,
            ProfileFingerprint = BridgeHashing.Sha256("managed-test")
        }), "PID reuse bypassed process identity");
        managedProcess.Dispose();
        Check(capacity.Release(active.Slot.RuntimeSlotId, "active", "agent-a", "client-a", false),
            "slot lease was not released");
        BridgeRuntimeSlotAllocation next = capacity.TryAllocateNext();
        Check(next.Allocated && next.QueueSequence > queuedA.QueueSequence,
            "fair capacity queue did not admit work after release");

        string durableRoot = Path.Combine(HarnessUserRoot, "durable-slots");
        BridgeRuntimeSlotManager owner = new BridgeRuntimeSlotManager(1,
            new BridgeManualClock(DateTime.UtcNow), durableRoot);
        BridgeRuntimeSlotAllocation owned = owner.Allocate(new BridgeRuntimeSlotRequest
        {
            Compatibility = firstKey, AgentId = "owner-agent", ClientInstanceId = "owner-client",
            OperationId = "owner-operation"
        });
        BridgeRuntimeSlotManager otherInstance = new BridgeRuntimeSlotManager(1,
            new BridgeManualClock(DateTime.UtcNow), durableRoot);
        BridgeRuntimeSlotAllocation crossInstanceQueued = otherInstance.Allocate(new BridgeRuntimeSlotRequest
        {
            Compatibility = secondKey, AgentId = "other-agent", ClientInstanceId = "other-client",
            OperationId = "other-operation"
        });
        Check(!crossInstanceQueued.Allocated && crossInstanceQueued.CapacityState == "global_process_capacity",
            "cross-instance slot state was not reloaded or capacity was bypassed");
        Check(owner.Release(owned.Slot.RuntimeSlotId, "owner-operation", "owner-agent", "owner-client", false),
            "durable slot owner could not release its lease");
        BridgeRuntimeSlotAllocation crossInstanceNext = otherInstance.TryAllocateNext();
        Check(crossInstanceNext.Allocated, "cross-instance slot queue was not promoted after release");
    }

    private static void CoordinationWireContractAndSlotBoundary()
    {
        string raw = "wire|STATUS||agentId=agent-a&clientInstanceId=client-a&connectionSessionId=conn-a" +
             "&participantId=participant-a&correlationId=corr-a&operationId=operation-a&goalId=goal-a" +
            "&operationKind=Restart&desiredState=Bridge&requestedWorkflow=restart-v1" +
            "&authorizationReference=auth-a&progressTimeoutMs=60000&keepRunning=true" +
            "&loadedAssemblyFingerprint=loaded-a&deploymentId=deployment-a&artifactFingerprint=artifact-a" +
            "&expectedProcessId=42&expectedProcessStartIdentity=start-a&expectedProcessSessionId=session-a" +
            "&expectedProcessLifecycleGeneration=7";
        Check(BridgeProtocol.TryParse(raw, "session-a", out BridgeRequest request, out _),
            "coordination request did not parse");
        Check(request.KeepRunning && request.ExpectedLoadedAssemblyFingerprint == "loaded-a",
            "coordination request fields were not parsed");
        Check(request.ExpectedProcessId == 42 && request.ExpectedProcessStartIdentity == "start-a" &&
            request.ExpectedProcessSessionId == "session-a" && request.ExpectedProcessLifecycleGeneration == 7,
            "expected process identity fields were not parsed");
        Equal("restart-v1", request.RequestedWorkflow, "workflow was not parsed");
        Equal("auth-a", request.AuthorizationReference, "authorization reference was not parsed");
        Check(request.ProgressDeadlineUtc > request.ReceivedUtc.AddSeconds(50), "progress deadline was not parsed");
        Check(!BridgeProtocol.TryParse(raw + "&expectedProcessLifecycleGeneration=8", "session-a",
            out _, out _), "duplicate expected process lifecycle option was accepted");
        Equal("operation-a", request.OperationId, "operation id round trip");
        Equal("goal-a", request.GoalId, "goal id round trip");
        BridgeResult result = BridgeResult.Ok("coordination.contract");
        result.CorrelationId = request.CorrelationId;
        result.AgentId = request.AgentId;
        result.ClientInstanceId = request.ClientInstanceId;
        result.ParticipantId = request.ParticipantId;
        result.OperationId = request.OperationId;
        result.GoalId = request.GoalId;
        result.OperationVersion = 2;
        result.OperationPhase = "runtime";
        result.RequestedWorkflow = request.RequestedWorkflow;
        result.CleanupStatus = "not_started";
        result.CapabilityVersion = BridgeCapabilities.Version;
        result.SupportedRuntimeSlotCount = 1;
        result.RuntimeSlotId = "slot-a";
        result.DeploymentId = request.DeploymentId;
        result.ArtifactFingerprint = request.ArtifactFingerprint;
        result.LoadedAssemblyFingerprint = request.ExpectedLoadedAssemblyFingerprint;
        result.KeepRunning = request.KeepRunning;
        string json = BridgeProtocol.Serialize(result, "json");
        Check(json.Contains("goalId") && json.Contains("loadedAssemblyFingerprint") && json.Contains("keepRunning") &&
            json.Contains("operationPhase") && json.Contains("capabilityVersion"),
            "coordination response fields were not serialized");

        BridgeOperationCompatibilityKey artifactA = BridgeOperationCompatibilityKey.Create(
            BridgeOperationKind.Deployment, BridgeDesiredState.Bridge, "managed-test", "1.6", "mods",
            "load-order", "source", "slot", "core", "adapter", "config", "user", "save", "map",
            false, 1, "deployment", "deployment-a", "artifact-a", "loaded-a");
        BridgeOperationCompatibilityKey artifactB = BridgeOperationCompatibilityKey.Create(
            BridgeOperationKind.Deployment, BridgeDesiredState.Bridge, "managed-test", "1.6", "mods",
            "load-order", "source", "slot", "core", "adapter", "config", "user", "save", "map",
            false, 1, "deployment", "deployment-b", "artifact-a", "loaded-a");
        Check(!artifactA.Equals(artifactB), "deployment identity was omitted from compatibility");

        string root = Path.Combine(HarnessUserRoot, "unsafe-slot-boundary");
        BridgeRuntimeSlotManager manager = new BridgeRuntimeSlotManager(1,
            new BridgeManualClock(DateTime.UtcNow), root);
        try
        {
            manager.Allocate(new BridgeRuntimeSlotRequest
            {
                Compatibility = artifactA,
                RequestedRuntimeSlotId = "..",
                AgentId = "agent-a",
                ClientInstanceId = "client-a",
                OperationId = "operation-a"
            });
            throw new InvalidOperationException("runtime slot path escaped");
        }
        catch (ArgumentException exception)
        {
            Equal("runtime_slot_id_invalid", exception.Message, "unsafe slot rejection");
        }
    }

    private static void CoordinateRequestRequiresLaunchProvenance()
    {
        string root = Path.Combine(HarnessUserRoot, "coordinate-provenance");
        BridgeSharedOperationCoordinator operations = new BridgeSharedOperationCoordinator(
            new BridgeManualClock(DateTime.UtcNow), Path.Combine(root, "operations.json"));
        BridgeRuntimeSlotManager slots = new BridgeRuntimeSlotManager(1,
            new BridgeManualClock(DateTime.UtcNow), Path.Combine(root, "slots"));
        BridgeRequest request = new BridgeRequest
        {
            RequestId = "coordinate-request",
            AgentId = "coordinate-agent",
            ClientInstanceId = "coordinate-client",
            ConnectionSessionId = "coordinate-connection",
            CorrelationId = "coordinate-correlation",
            ParticipantId = "coordinate-participant",
            OperationId = "coordinate-operation",
            OperationKind = "Restart",
            DesiredState = "Bridge",
            RuntimeSlotId = "coordinate-slot",
            ManagedProfile = "managed-test",
            RequiresProcessReplacement = true
        };
        BridgeResult result = BridgeRuntime.CoordinateRequestForTests(request, operations, slots);
        Check(result != null && result.Status == BridgeStatus.FORBIDDEN &&
            string.Equals(FieldValue(result, "error"), "managed_process_identity_required",
                StringComparison.Ordinal), "coordinate request claimed an unproven process");
        Check(slots.Snapshot().All(item => !item.ActiveProcess || item.Process != null),
            "failed coordinate request retained an unproven active slot");

        string successRoot = Path.Combine(HarnessUserRoot, "coordinate-provenance-success");
        BridgeSharedOperationCoordinator successOperations = new BridgeSharedOperationCoordinator(
            new BridgeManualClock(DateTime.UtcNow), Path.Combine(successRoot, "operations.json"));
        BridgeRuntimeSlotManager successSlots = new BridgeRuntimeSlotManager(1,
            new BridgeManualClock(DateTime.UtcNow), Path.Combine(successRoot, "slots"));
        BridgeOperationCompatibilityKey successCompatibility = BridgeOperationCompatibilityKey.Create(
            BridgeOperationKind.Restart, BridgeDesiredState.Bridge, "managed-test", "test-version", "test-mods",
            "test-order", "test-build", "coordinate-success-slot", "test-core", "test-adapter",
            "test-config", "test-user", null, null, false, 0, "none");
        BridgeRequest successRequest = new BridgeRequest
        {
            RequestId = "coordinate-success-request",
            AgentId = "coordinate-success-agent",
            ClientInstanceId = "coordinate-success-client",
            ConnectionSessionId = "coordinate-success-connection",
            CorrelationId = "coordinate-success-correlation",
            ParticipantId = "coordinate-success-participant",
            OperationId = "coordinate-success-operation",
            OperationKind = "Restart",
            DesiredState = "Bridge",
            RuntimeSlotId = "coordinate-success-slot",
            ManagedProfile = "managed-test",
            RimWorldVersion = "test-version",
            ModSetFingerprint = "test-mods",
            ModLoadOrderFingerprint = "test-order",
            SourceBuildIdentity = "test-build",
            ExpectedCoreFingerprint = "test-core",
            ExpectedAdapterFingerprint = "test-adapter",
            ConfigurationFingerprint = "test-config",
            UserRootFingerprint = "test-user",
            MutationScope = "none"
        };
        System.Diagnostics.Process current = System.Diagnostics.Process.GetCurrentProcess();
        string currentStart = current.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);
        bool recorded = successSlots.RecordCoordinatorLaunch(new BridgeRuntimeSlotRequest
        {
            Compatibility = successCompatibility, RequestedRuntimeSlotId = successRequest.RuntimeSlotId,
            AgentId = successRequest.AgentId, ClientInstanceId = successRequest.ClientInstanceId,
            OperationId = successRequest.OperationId
        }, new BridgeProcessIdentity
        {
            Pid = current.Id, ProcessStartIdentity = currentStart,
            ExecutablePath = current.MainModule.FileName, RuntimeSlotId = successRequest.RuntimeSlotId,
            ProfileFingerprint = BridgeHashing.Sha256(successRequest.ManagedProfile)
        });
        current.Dispose();
        Check(recorded, "coordinator launch provenance could not be recorded for the managed process");
        BridgeResult successResult = BridgeRuntime.CoordinateRequestForTests(successRequest,
            successOperations, successSlots);
        Check(successResult == null && successSlots.Snapshot().Single().Process != null,
            "coordinator launch provenance did not authorize the matching process");
        BridgeClientIdentity successIdentity = BridgeClientIdentity.Create(successRequest.AgentId,
            successRequest.ClientInstanceId, successRequest.ConnectionSessionId, successRequest.CorrelationId,
            successRequest.ParticipantId);
        successOperations.Complete(successRequest.OperationId, successIdentity, null, "ok");
        successSlots.Release(successRequest.RuntimeSlotId, successRequest.OperationId, successRequest.AgentId,
            successRequest.ClientInstanceId, false);
    }

    private static void DurableEvidenceHandleSafety()
    {
        string captureRoot = BridgePaths.CapturePath;
        Directory.CreateDirectory(captureRoot);
        string source = Path.Combine(captureRoot, "evidence-source.state");
        BridgeEvidenceStore.WriteAtomicFile(source, Encoding.UTF8.GetBytes("value=one\n"));
        BridgeRequest attachedRequest = Request("attached-evidence-request", "attached-evidence-session");
        attachedRequest.OperationId = "attached-evidence-operation";
        attachedRequest.RuntimeSlotId = "attached-evidence-slot";
        attachedRequest.Command = "CAPTURE_STATE";
        BridgeResult attachedEvidence = BridgeEvidenceIntegration.Attach(
            new BridgeExecutionContext(attachedRequest, null, () => false),
            BridgeResult.Ok("capture").Add("path", source));
        Check(attachedEvidence.Status == BridgeStatus.FORBIDDEN &&
            attachedEvidence.Data.Any(field => field.Name == "evidenceError" &&
                field.Value == "evidence_managed_provenance_required") &&
            !attachedEvidence.Data.Any(field => field.Name == "path"),
            "attached-process evidence was accepted");
        BridgeRequest request = Request("evidence-request", "evidence-session");
        request.OperationId = "evidence-operation";
        request.ConnectionSessionId = "evidence-connection";
        request.RuntimeSlotId = "evidence-slot";
        request.LifecycleGeneration = 7;
        request.ExpectedProcessId = 1234;
        request.ExpectedProcessStartIdentity = "evidence-process";
        request.RuntimeProvenanceVerified = true;
        request.Command = "CAPTURE_STATE";
        BridgeEvidenceStore store = new BridgeEvidenceStore(Path.Combine(HarnessUserRoot, "Evidence"));
        BridgeEvidenceHandle file = store.RegisterFile(request, "state-capture", source);
        Equal("evidence-operation", file.OperationId, "evidence operation binding");
        Equal("value=one\n", store.ReadText(request, file.EvidenceId), "evidence content");

        BridgeRequest wrongOperation = Request("evidence-other", "evidence-session");
        wrongOperation.OperationId = "other-operation";
        ExpectEvidenceFailure(() => store.Find(wrongOperation, file.EvidenceId), "evidence_operation_mismatch");
        BridgeRequest wrongSession = Request("evidence-session-other", "other-session");
        wrongSession.OperationId = request.OperationId;
        wrongSession.ConnectionSessionId = "other-connection";
        wrongSession.RuntimeProvenanceVerified = true;
        ExpectEvidenceFailure(() => store.Find(wrongSession, file.EvidenceId), "evidence_identity_mismatch");
        string stored = Path.Combine(HarnessUserRoot, "Evidence", file.EvidenceId + ".bin");
        File.AppendAllText(stored, "tampered");
        ExpectEvidenceFailure(() => store.ReadText(request, file.EvidenceId), "evidence_integrity_mismatch");
        BridgeEvidenceStore.WriteAtomicFile(stored, Encoding.UTF8.GetBytes("value=one\n"));

        BridgeEvidenceHandle before = store.RegisterText(request, "state-capture", "value=one\n");
        BridgeEvidenceHandle after = store.RegisterText(request, "state-capture", "value=two\n");
        request.Command = "DIFF_STATE";
        request.Argument = "beforeEvidenceId=" + before.EvidenceId + ";afterEvidenceId=" + after.EvidenceId;
        BridgeResult diff = BridgeEvidenceIntegration.Attach(new BridgeExecutionContext(request, null, () => false),
            BridgeDiagnosticArtifacts.DiffState(request));
        Check(diff.Status == BridgeStatus.OK && diff.Evidence.Count == 1 && diff.Lines.Any(line => line.Contains("changed")),
            "evidence diff identity or publication");
        string outside = Path.Combine(Path.GetTempPath(), "devbridge-evidence-outside-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(outside, "outside");
        try { ExpectEvidenceFailure(() => store.RegisterFile(request, "state-capture", outside), "evidence_source_forbidden"); }
        finally { if (File.Exists(outside)) File.Delete(outside); }

        BridgeEvidenceHandle text = store.RegisterText(request, "bounded-log",
            "token=secret path=" + BridgePaths.UserRoot + " value=visible");
        string redacted = store.ReadText(request, text.EvidenceId);
        Check(!redacted.Contains("secret") && redacted.Contains("<redacted>"), "evidence redaction");
        BridgeResult attached = BridgeEvidenceIntegration.Attach(new BridgeExecutionContext(request, null, () => false),
            BridgeResult.Ok("capture").Add("path", source));
        Check(attached.Evidence.Count == 1 && !attached.Data.Any(field => field.Name == "path"),
            "raw evidence path was exposed");
    }

    private static void ExpectEvidenceFailure(Action action, string expected)
    {
        try { action(); throw new InvalidOperationException("evidence failure was not rejected"); }
        catch (InvalidOperationException exception) { Equal(expected, exception.Message, "evidence failure code"); }
    }

    private static BridgeOperationCompatibilityKey TestCompatibility(string sourceBuild, long lifecycle,
        bool requiresReplacement)
    {
        return BridgeOperationCompatibilityKey.Create(BridgeOperationKind.Restart, BridgeDesiredState.Bridge,
            "managed-test", "1.6", "mods", "load-order", sourceBuild, "slot", "core", "adapter", "config",
            "user-root", "save", "map", requiresReplacement, lifecycle, "none");
    }

    private static void ExpectInvalidOperation(Action action, string message)
    {
        try
        {
            action();
            throw new InvalidOperationException(message);
        }
        catch (InvalidOperationException exception) when (exception.Message == message)
        {
            throw;
        }
        catch (InvalidOperationException)
        {
            // Expected authorization or ownership rejection.
        }
    }

    private static void RuntimeBoundaryCharacterization()
    {
        BridgeRuntime.BridgeRuntimeStateSnapshot snapshot = BridgeRuntime.StateSnapshot;
        Check(snapshot != null, "runtime snapshot missing");
        Check(BridgeCommands.Describe("STATUS") != null, "status descriptor missing");
        Check(BridgeCommands.Describe("AGENT_CONTEXT") != null, "agent context descriptor missing");
        Check(snapshot.Context != null, "session context missing");
        BridgeResult context = BridgeRuntime.AddSessionContext(BridgeResult.Ok("test.characterization"), snapshot);
        Equal(snapshot.Context.SessionId, FieldValue(context, "session"), "shared session");
        Equal(snapshot.Context.WriteContext, FieldValue(context, "context"), "shared lease context");
        Equal(snapshot.MutationConfirmation.State, FieldValue(context, "mutationConfirmation"),
            "shared confirmation state");
        Equal(BridgeText.Invariant(snapshot.RemoteMutationEnabled),
            FieldValue(context, "remoteMutationEnabled"), "shared mutation setting");
    }

    private static void FinalizeInitDefersBeforeOwnerAdoption()
    {
        int callerThread = Thread.CurrentThread.ManagedThreadId;
        int deferredBefore = BridgeRuntime.FinalizeInitDeferredCountForTests;
        long initialSequence = BridgeRuntime.LifecycleSequenceForTests;
        Exception workerException = null;
        Thread worker = new Thread(() =>
        {
            try { BridgeRuntime.OnFinalizeInit(); }
            catch (Exception exception) { workerException = exception; }
        });
        worker.Start();
        Check(worker.Join(5000), "pre-adoption finalize worker did not finish");
        Check(workerException == null, "pre-adoption finalize escaped an exception");
        Check(BridgeRuntime.FinalizeInitDeferredCountForTests > deferredBefore,
            "pre-adoption finalize was not queued");
        Equal(0, BridgeRuntime.FinalizeInitExecutionThreadIdForTests,
            "pre-adoption finalize touched game state on the worker");

        // Make the queued request stale before the first authoritative Root.Update. Its inert
        // callback must be discarded while the transition callback remains sequence-aware.
        worker = new Thread(() => BridgeRuntime.OnGameChanging(null));
        worker.Start();
        Check(worker.Join(5000), "pre-adoption transition worker did not finish");
        Check(BridgeRuntime.LifecycleSequenceForTests > initialSequence,
            "pre-adoption transition did not advance the lifecycle sequence");
        BridgeRuntime.OnRootUpdate();
        Equal(0, BridgeRuntime.FinalizeInitExecutionThreadIdForTests,
            "stale finalize callback executed");

        // A current request is still deferred, then executes exactly once on the owner thread.
        long currentSequence = BridgeRuntime.LifecycleSequenceForTests;
        workerException = null;
        worker = new Thread(() =>
        {
            try { BridgeRuntime.OnFinalizeInit(); }
            catch (Exception exception) { workerException = exception; }
        });
        worker.Start();
        Check(worker.Join(5000), "current finalize worker did not finish");
        Check(workerException == null, "current finalize escaped an exception");
        BridgeRuntime.OnRootUpdate();
        Equal(callerThread, BridgeRuntime.FinalizeInitExecutionThreadIdForTests,
            "deferred finalize executed off the owner thread");
        Equal(currentSequence, BridgeRuntime.FinalizedLifecycleSequenceForTests,
            "current finalize did not publish its lifecycle sequence");

        int executionThread = BridgeRuntime.FinalizeInitExecutionThreadIdForTests;
        workerException = null;
        worker = new Thread(() =>
        {
            try { BridgeRuntime.OnFinalizeInit(); }
            catch (Exception exception) { workerException = exception; }
        });
        worker.Start();
        Check(worker.Join(5000), "duplicate finalize worker did not finish");
        Check(workerException == null, "duplicate finalize escaped an exception");
        BridgeRuntime.OnRootUpdate();
        Equal(executionThread, BridgeRuntime.FinalizeInitExecutionThreadIdForTests,
            "duplicate finalize ran more than once");
    }

    private static void DiagnosticCommandRegistrationCharacterization()
    {
        Dictionary<string, string> commands = new Dictionary<string, string>(StringComparer.Ordinal);
        BridgeDiagnostics.Register((name, description, mode, cost, requiresMap, argumentSchema) =>
        {
            Check(!commands.ContainsKey(name), "duplicate diagnostic command " + name);
            commands[name] = mode + "|" + cost + "|" + requiresMap + "|" + argumentSchema + "|" + description;
        });

        Equal(28, commands.Count, "diagnostic command count");
        Check(commands.ContainsKey("PAWNS") && commands.ContainsKey("THINGS") &&
            commands.ContainsKey("EVENTS") && commands.ContainsKey("LOAD_GAME"),
            "diagnostic command set changed");
        Check(commands["PAWNS"].StartsWith("PureRead|Normal|True|filter,limit,cursor,fields|",
            StringComparison.Ordinal), "paged pawn descriptor changed");
        Check(commands["SELECT"].StartsWith("UiOnly|Trivial|True|[session:map:]thingId|",
            StringComparison.Ordinal), "selection descriptor changed");
        Check(commands["LOAD_GAME"].StartsWith("PotentiallyDestructive|Simulation|False|name|",
            StringComparison.Ordinal), "load descriptor changed");

        BridgeRequest harmonyRequest = Request("harmony-targeted", BridgeRuntime.SessionId);
        harmonyRequest.Command = "HARMONY_PATCHES";
        harmonyRequest.Argument = "limit=1";
        BridgeResult invalidHarmony = BridgeDiagnostics.HarmonyPatches(new BridgeExecutionContext(harmonyRequest,
            null, () => false));
        Equal(BridgeStatus.INVALID_ARGUMENT, invalidHarmony.Status, "Harmony selector is required");

    }

    private static void EventJournalConcurrentAccess()
    {
        int failures = 0;
        Thread[] workers = Enumerable.Range(0, 8).Select(workerIndex => new Thread(() =>
        {
            try
            {
                for (int index = 0; index < 100; index++)
                {
                    BridgeEventJournal.Record("characterization-" + workerIndex,
                        "detail-" + index + "|secret=should-be-clean");
                    BridgeRequest request = Request("journal-" + workerIndex + "-" + index,
                        BridgeRuntime.SessionId);
                    request.Command = "EVENTS";
                    request.Argument = "filter=characterization-" + workerIndex + "&limit=8";
                    BridgeResult report = BridgeEventJournal.Report(request);
                    Check(report.Status == BridgeStatus.OK, "concurrent event report failed");
                }
            }
            catch { Interlocked.Increment(ref failures); }
        })).ToArray();

        foreach (Thread worker in workers) worker.Start();
        foreach (Thread worker in workers) Check(worker.Join(5000), "event journal worker did not finish");
        Equal(0, failures, "event journal concurrent access failures");

        BridgeRequest finalRequest = Request("journal-final", BridgeRuntime.SessionId);
        finalRequest.Command = "EVENTS";
        finalRequest.Argument = "filter=characterization&limit=512";
        BridgeResult finalReport = BridgeEventJournal.Report(finalRequest);
        Equal(BridgeStatus.OK, finalReport.Status, "event journal final report status");
        Check(finalReport.Lines.Count > 0 && finalReport.Lines.All(line => line.Contains("kind:characterization-")),
            "event journal report lost concurrent records");
        Check(finalReport.Lines.All(line => !line.Contains("|secret=should-be-clean")),
            "event journal did not clean record delimiters");
    }

    private static void InvalidTimeoutRejected()
    {
        Check(!BridgeProtocol.TryParse("x|STATUS||timeoutMs=abc", "s", out _, out BridgeResult failure),
            "malformed timeout accepted");
        Equal(BridgeStatus.INVALID_ARGUMENT, failure.Status, "status");
    }

    private static void OutOfRangeTimeoutRejected()
    {
        Check(!BridgeProtocol.TryParse("x|STATUS||timeoutMs=49", "s", out _, out BridgeResult failure),
            "short timeout accepted");
        Equal(BridgeStatus.INVALID_ARGUMENT, failure.Status, "status");
    }

    private static void MalformedOptionRejected()
    {
        Check(!BridgeProtocol.TryParse("x|STATUS||session=%", "s", out _, out BridgeResult failure),
            "malformed escape accepted");
        Equal(BridgeStatus.INVALID_ARGUMENT, failure.Status, "status");
    }

    private static void RequestBytesBounded()
    {
        string raw = "x|STATUS|" + new string('a', BridgeProtocol.MaxRequestBytes);
        Check(!BridgeProtocol.TryParse(raw, "s", out _, out BridgeResult failure), "oversize accepted");
        Equal(BridgeStatus.INVALID_ARGUMENT, failure.Status, "status");
    }

    private static void ResponseBytesBounded()
    {
        BridgeResult result = BridgeResult.Ok();
        result.RequestId = "x";
        for (int i = 0; i < 1000; i++) result.AddLine(i + "=" + new string('z', 500));
        string text = BridgeProtocol.SerializeLines(result);
        Check(Encoding.UTF8.GetByteCount(text) <= BridgeProtocol.MaxResponseBytes, "response too large");
        Check(text.Contains("truncated=true"), "missing truncation marker");
    }

    private static void LineBytesBounded()
    {
        BridgeResult result = BridgeResult.Ok().AddLine(new string('x', BridgeProtocol.MaxLineBytes * 2));
        string text = BridgeProtocol.SerializeLines(result);
        Check(text.Contains("truncated=true reason:lineBytes"), "line truncation marker missing");
        Check(text.Split('\n').All(line => Encoding.UTF8.GetByteCount(line) <= BridgeProtocol.MaxLineBytes),
            "serialized line too large");
    }

    private static void ResultCollectionsBounded()
    {
        BridgeResult result = BridgeResult.Ok();
        for (int i = 0; i < 2000; i++)
        {
            result.Add("field" + i, i);
            result.AddLine("line" + i);
            result.Warn("warning" + i);
        }
        Equal(512, result.Data.Count, "field bound");
        Equal(1024, result.Lines.Count, "line bound");
        Equal(64, result.Warnings.Count, "warning bound");
        Check(result.Truncated, "collection truncation not reported");
    }

    private static void TypedResultFields()
    {
        BridgeResult result = BridgeResult.Ok().Add("boolean", true).Add("integer", 3)
            .Add("number", 1.5d).Add("text", "value");
        Equal("boolean", result.Data[0].ValueType, "boolean type");
        Equal("integer", result.Data[1].ValueType, "integer type");
        Equal("number", result.Data[2].ValueType, "number type");
        Equal("string", result.Data[3].ValueType, "string type");
    }

    private static void JsonValueTruncationFlagged()
    {
        BridgeResult result = BridgeResult.Ok().Add("large", "small");
        result.Data[0].Value = new string('x', 20000);
        string json = BridgeProtocol.Serialize(result, "json");
        Check(result.Truncated, "result truncation flag missing");
        Check(json.Contains("\"truncated\":true"), "JSON truncation flag missing");
    }

    private static void SemanticAdapterStatus()
    {
        Equal(BridgeStatus.NOT_FOUND, BridgeResult.FromLegacy(new[] { "thing=not_found" }).Status, "not found");
        Equal(BridgeStatus.INVALID_ARGUMENT,
            BridgeResult.FromLegacy(new[] { "speed=invalid expected:0-4" }).Status, "invalid");
        Equal(BridgeStatus.UNAVAILABLE, BridgeResult.FromLegacy(new[] { "map=none" }).Status, "map");
        Equal(BridgeStatus.ERROR, BridgeResult.FromLegacy(new[] { "validation=FAIL reason:broken" }).Status,
            "failure token");
    }

    private static void CursorScope()
    {
        string cursor = BridgeCursor.Encode("s1", "MODS", "x", 50);
        Check(BridgeCursor.TryDecode(cursor, "s1", "MODS", "x", out int offset), "decode");
        Equal(50, offset, "offset");
        Check(!BridgeCursor.TryDecode(cursor, "s2", "MODS", "x", out _), "cross-session cursor");
    }

    private static void CursorFieldsScope()
    {
        BridgeQuery first = BridgeQuery.Parse("filter=x&fields=id,label&limit=1", "s", "THINGS",
            out BridgeResult failure);
        Check(failure == null, "first query");
        BridgeQuerySnapshot snapshot = CreateSnapshot("s", "THINGS", first.CursorScope, 1,
            new[] { 1, 2, 3 });
        string cursor = BridgeCursor.EncodeSnapshot("s", "THINGS", first.CursorScope, first.Ordering,
            snapshot.Id, snapshot.ExpiresUtc.Ticks, 1);
        BridgeQuery same = BridgeQuery.Parse("filter=x&fields=id,label&cursor=" +
            Uri.EscapeDataString(cursor), "s", "THINGS", out failure);
        Check(failure == null && same.Offset == 1, "same fields rejected");
        BridgeQuery changed = BridgeQuery.Parse("filter=x&fields=id&cursor=" +
            Uri.EscapeDataString(cursor), "s", "THINGS", out failure);
        Check(changed == null && failure.Status == BridgeStatus.INVALID_ARGUMENT &&
            FieldValue(failure, "error") == "cursor_filter_mismatch", "cursor allowed changed fields");
        BridgeQuery legacy = BridgeQuery.Parse("filter=x&fields=id,label&cursor=" +
            Uri.EscapeDataString(BridgeCursor.Encode("s", "THINGS", first.CursorScope, 1)),
            "s", "THINGS", out failure);
        Check(legacy == null && FieldValue(failure, "error") == "snapshot_cursor_required",
            "legacy offset cursor accepted for snapshot query");
        BridgeQuerySnapshotStore.Remove(snapshot.Id);
    }

    private static void QuerySnapshotMutationStability()
    {
        BridgeQuerySnapshotStore.ResetLimitsForTests();
        try
        {
            List<BridgeQuerySnapshotRow> live = new List<BridgeQuerySnapshotRow>
            {
                new BridgeQuerySnapshotRow(30, "id=30"), new BridgeQuerySnapshotRow(10, "id=10"),
                new BridgeQuerySnapshotRow(40, "id=40"), new BridgeQuerySnapshotRow(20, "id=20")
            };
            BridgeQuerySnapshot snapshot = CreateSnapshot("s", "PAWNS", "\nfields=", 7,
                live.Select(row => new BridgeQuerySnapshotRow(row.StableId, row.Line)).ToArray());
            string cursor = BridgeCursor.EncodeSnapshot("s", "PAWNS", "\nfields=", "thingId:asc", snapshot.Id,
                snapshot.ExpiresUtc.Ticks, 2);
            live.Clear();
            live.Add(new BridgeQuerySnapshotRow(5, "id=5"));
            live.Add(new BridgeQuerySnapshotRow(40, "id=changed"));

            Check(BridgeQuerySnapshotStore.TryGet("s", "PAWNS", "\nfields=", "thingId:asc", 7, snapshot.Id,
                snapshot.ExpiresUtc.Ticks, out BridgeQuerySnapshot page, out BridgeResult failure),
                "snapshot lookup");
            Equal(30, page.Rows[2].StableId, "stable page first id");
            Equal(40, page.Rows[3].StableId, "stable page second id");
            BridgeQuery parsed = BridgeQuery.Parse("limit=2&cursor=" + Uri.EscapeDataString(cursor), "s",
                "PAWNS", out failure);
            Check(failure == null && parsed.Offset == 2 && parsed.SnapshotId == snapshot.Id,
                "stable cursor parse");
        }
        finally { BridgeQuerySnapshotStore.ResetLimitsForTests(); }
    }

    private static void QuerySnapshotCursorValidation()
    {
        BridgeQuerySnapshotStore.ResetLimitsForTests();
        try
        {
            BridgeQuerySnapshot snapshot = CreateSnapshot("s", "THINGS", "x\nfields=id", 2,
                new[] { 1, 2 });
            string cursor = BridgeCursor.EncodeSnapshot("s", "THINGS", "x\nfields=id", "thingId:asc",
                snapshot.Id, snapshot.ExpiresUtc.Ticks, 1);
            BridgeQuery crossSession = BridgeQuery.Parse("filter=x&fields=id&cursor=" +
                Uri.EscapeDataString(cursor), "other", "THINGS", out BridgeResult failure);
            Check(crossSession == null && FieldValue(failure, "error") == "cursor_session_mismatch",
                "cross-session cursor accepted");
            BridgeQuery malformed = BridgeQuery.Parse("filter=x&fields=id&cursor=not-a-cursor", "s",
                "THINGS", out failure);
            Check(malformed == null && FieldValue(failure, "error") == "invalid_cursor", "malformed cursor accepted");
            string expired = BridgeCursor.EncodeSnapshot("s", "THINGS", "x\nfields=id", "thingId:asc",
                snapshot.Id, DateTime.UtcNow.AddSeconds(-1).Ticks, 1);
            BridgeQuery expiredQuery = BridgeQuery.Parse("filter=x&fields=id&cursor=" +
                Uri.EscapeDataString(expired), "s", "THINGS", out failure);
            Check(expiredQuery == null && FieldValue(failure, "error") == "cursor_expired",
                "expired cursor accepted");
            Check(!BridgeQuerySnapshotStore.TryGet("s", "THINGS", "x\nfields=id", "other", 2, snapshot.Id,
                snapshot.ExpiresUtc.Ticks, out _, out failure) &&
                FieldValue(failure, "error") == "cursor_order_mismatch", "order mismatch accepted");
        }
        finally { BridgeQuerySnapshotStore.ResetLimitsForTests(); }
    }

    private static void QuerySnapshotCleanup()
    {
        BridgeQuerySnapshotStore.ResetLimitsForTests();
        try
        {
            BridgeQuerySnapshot first = CreateSnapshot("s", "PAWNS", "", 1, new[] { 1 });
            BridgeQuerySnapshot second = CreateSnapshot("s", "THINGS", "", 2, new[] { 2 });
            BridgeQuerySnapshotStore.CleanupStaleMaps(new[] { 2 });
            Equal(1, BridgeQuerySnapshotStore.ActiveCount, "map cleanup count");
            Check(!BridgeQuerySnapshotStore.TryGet("s", "PAWNS", "", "thingId:asc", 1, first.Id,
                first.ExpiresUtc.Ticks, out _, out BridgeResult failure) &&
                FieldValue(failure, "error") == "cursor_snapshot_unavailable", "removed map snapshot retained");
            BridgeQuerySnapshotStore.RotateSession();
            Equal(0, BridgeQuerySnapshotStore.ActiveCount, "session cleanup count");
            BridgeQuerySnapshotStore.Remove(second.Id);

            BridgeQuerySnapshotStore.ConfigureLimitsForTests(4, 8, 100000,
                TimeSpan.FromMilliseconds(1));
            CreateSnapshot("s", "JOBS", "", 3, new[] { 1 });
            Thread.Sleep(10);
            CreateSnapshot("s", "JOBS", "", 3, new[] { 2 });
            Equal(1, BridgeQuerySnapshotStore.ActiveCount, "expired snapshot cleanup");
        }
        finally { BridgeQuerySnapshotStore.ResetLimitsForTests(); }
    }

    private static void QuerySnapshotSizeLimits()
    {
        try
        {
            BridgeQuerySnapshotStore.ConfigureLimitsForTests(1, 2, 100000, TimeSpan.FromMinutes(1));
            CreateSnapshot("s", "PAWNS", "", 1, new[] { 1, 2 });
            Check(!BridgeQuerySnapshotStore.TryCreate("s", "THINGS", "", "thingId:asc", 1, 1, false,
                Rows(3), out _, out BridgeResult failure) && FieldValue(failure, "error") == "snapshot_count_limit",
                "snapshot count limit ignored");
            BridgeQuerySnapshotStore.RotateSession();

            Check(!BridgeQuerySnapshotStore.TryCreate("s", "THINGS", "", "thingId:asc", 1, 3, false,
                Rows(1, 2, 3), out _, out failure) && FieldValue(failure, "error") == "snapshot_row_limit",
                "snapshot row limit ignored");
            BridgeQuerySnapshotStore.ConfigureLimitsForTests(1, 2, 50, TimeSpan.FromMinutes(1));
            Check(!BridgeQuerySnapshotStore.TryCreate("s", "THINGS", "", "thingId:asc", 1, 1, false,
                new[] { new BridgeQuerySnapshotRow(1, new string('x', 100)) }, out _, out failure) &&
                FieldValue(failure, "error") == "snapshot_memory_limit", "snapshot memory limit ignored");
        }
        finally { BridgeQuerySnapshotStore.ResetLimitsForTests(); }
    }

    private static void QuerySnapshotBoundedStress()
    {
        try
        {
            BridgeQuerySnapshotStore.ConfigureLimitsForTests(4, 64, 40000, TimeSpan.FromMinutes(1));
            int enumerated = 0;
            IEnumerable<BridgeQuerySnapshotRow> unbounded = Enumerable.Range(0, 100000).Select(index =>
            {
                enumerated++;
                return new BridgeQuerySnapshotRow(index, "id=" + index);
            });
            Check(!BridgeQuerySnapshotStore.TryCreate("s", "PAWNS", "", "thingId:asc", 1, 100000, false,
                unbounded, out _, out BridgeResult failure) && FieldValue(failure, "error") == "snapshot_row_limit",
                "unbounded source accepted");
            Equal(65, enumerated, "unbounded source work");
            for (int index = 0; index < 4; index++)
                Check(BridgeQuerySnapshotStore.TryCreate("s", "PAWNS", index.ToString(), "thingId:asc", 1,
                    64, false, Rows(Enumerable.Range(0, 64).ToArray()), out _, out failure),
                    "bounded snapshot " + index);
            Equal(4, BridgeQuerySnapshotStore.ActiveCount, "snapshot count bound");
            Check(BridgeQuerySnapshotStore.ActiveBytes <= 40000, "snapshot memory bound");
        }
        finally { BridgeQuerySnapshotStore.ResetLimitsForTests(); }
    }

    private static void SchedulerCancellation()
    {
        QueuedContext context = new QueuedContext();
        int executions = 0;
        BridgeScheduler scheduler = new BridgeScheduler(_ => { executions++; return BridgeResult.Ok(); });
        scheduler.Configure(context, "s", 8, 3);
        BridgeRequest request = Request("c", "s");
        Check(scheduler.Enqueue(request) == null, "enqueue");
        request.ClientDisconnected = true;
        context.Drain();
        Equal(0, executions, "executed disconnected request");
        Equal(BridgeStatus.CANCELLED, request.Result.Status, "cancel status");
    }

    private static void ExpiredQueuedRequest()
    {
        QueuedContext context = new QueuedContext();
        int executions = 0;
        BridgeScheduler scheduler = new BridgeScheduler(_ => { executions++; return BridgeResult.Ok(); });
        scheduler.Configure(context, "s", 8, 3);
        BridgeRequest request = Request("expired", "s");
        Check(scheduler.Enqueue(request) == null, "enqueue");
        request.DeadlineUtc = DateTime.UtcNow.AddMilliseconds(-1);
        context.Drain();
        Equal(0, executions, "expired request executed");
        Equal(BridgeStatus.TIMEOUT, request.Result.Status, "expired status");
    }

    private static void SchedulerStaleSession()
    {
        BridgeScheduler scheduler = new BridgeScheduler(_ => BridgeResult.Ok());
        scheduler.Configure(new QueuedContext(), "new", 8, 3);
        BridgeResult result = scheduler.Enqueue(Request("old", "old"));
        Equal(BridgeStatus.INCOMPATIBLE, result.Status, "stale status");
    }

    private static void SchedulerQueueCapacity()
    {
        BridgeScheduler scheduler = new BridgeScheduler(_ => BridgeResult.Ok());
        scheduler.Configure(new QueuedContext(), "s", 8, 3);
        for (int i = 0; i < 8; i++) Check(scheduler.Enqueue(Request(i.ToString(), "s")) == null, "fill " + i);
        Equal(BridgeStatus.BUSY, scheduler.Enqueue(Request("overflow", "s")).Status, "queue bound");
    }

    private static void FairPerAgentScheduler()
    {
        QueuedContext context = new QueuedContext();
        List<string> order = new List<string>();
        BridgeScheduler scheduler = new BridgeScheduler(request =>
        {
            order.Add(request.AgentId);
            return BridgeResult.Ok("fair.test");
        });
        scheduler.Configure(context, "fair-session", 8, 12);
        for (int index = 0; index < 3; index++)
        {
            BridgeRequest first = Request("fair-a-" + index, "fair-session");
            first.AgentId = "agent-a";
            BridgeRequest second = Request("fair-b-" + index, "fair-session");
            second.AgentId = "agent-b";
            Check(scheduler.Enqueue(first) == null, "agent-a request was rejected");
            Check(scheduler.Enqueue(second) == null, "agent-b request was rejected");
        }
        context.Drain();
        Equal(6, order.Count, "fair request count");
        Equal("agent-a", order[0], "round robin first");
        Equal("agent-b", order[1], "round robin second");
        Equal("agent-a", order[2], "round robin third");
        Equal("agent-b", order[3], "round robin fourth");
        Equal("agent-a", order[4], "round robin fifth");
        Equal("agent-b", order[5], "round robin sixth");
        Check(scheduler.Metrics().Lines.Any(line => line.Contains("agent-")), "redacted agent metrics missing");

        QueuedContext boundedContext = new QueuedContext();
        BridgeScheduler bounded = new BridgeScheduler(_ => BridgeResult.Ok("bounded.test"));
        bounded.Configure(boundedContext, "bounded-session", 64, 12);
        for (int index = 0; index < bounded.PerAgentQueueCapacity; index++)
        {
            BridgeRequest request = Request("bounded-" + index, "bounded-session");
            request.AgentId = "single-agent";
            Check(bounded.Enqueue(request) == null, "per-agent queue rejected within bound");
        }
        BridgeRequest overflow = Request("bounded-overflow", "bounded-session");
        overflow.AgentId = "single-agent";
        BridgeResult rejected = bounded.Enqueue(overflow);
        Check(rejected != null && rejected.Status == BridgeStatus.BUSY &&
            FieldValue(rejected, "error") == "agent_queue_full", "per-agent queue limit missing");
        bounded.RotateSession("bounded-next");
    }

    private static void SharedRuntimeLaneFairness()
    {
        QueuedContext context = new QueuedContext();
        List<string> order = new List<string>();
        BridgeScheduler scheduler = new BridgeScheduler(request =>
        {
            order.Add(request.Command);
            return BridgeResult.Ok("lane.test");
        });
        scheduler.Configure(context, "lane-session", 8, 12);

        BridgeRequest read = Request("lane-read", "lane-session");
        read.AgentId = "read-agent";
        read.Mode = BridgeCommandMode.PureRead;
        BridgeRequest mutation = Request("lane-write", "lane-session");
        mutation.AgentId = "write-agent";
        mutation.Command = "SET_SPEED";
        mutation.Mode = BridgeCommandMode.PersistentMutation;
        BridgeRequest readAgain = Request("lane-read-again", "lane-session");
        readAgain.AgentId = "read-agent-again";
        BridgeRequest mutationAgain = Request("lane-write-again", "lane-session");
        mutationAgain.AgentId = "write-agent-again";
        mutationAgain.Command = "SET_SPEED";
        mutationAgain.Mode = BridgeCommandMode.PersistentMutation;
        Check(scheduler.Enqueue(read) == null, "read lane request rejected");
        Check(scheduler.Enqueue(mutation) == null, "runtime lane request rejected");
        Check(scheduler.Enqueue(readAgain) == null, "second read lane request rejected");
        Check(scheduler.Enqueue(mutationAgain) == null, "second runtime lane request rejected");
        context.Drain();
        Check(order.Count == 4 && order[0] != order[1] && order[1] != order[2] && order[2] != order[3] &&
            order.All(command => command == "STATUS" || command == "SET_SPEED") &&
            order.Count(command => command == "STATUS") == 2 && order.Count(command => command == "SET_SPEED") == 2,
            "runtime lane did not alternate fairly with ordinary work: " + string.Join(",", order));
        BridgeResult metrics = scheduler.Metrics();
        Equal("2", FieldValue(metrics, "runtimeLaneAcquired"), "runtime lane acquisition metric");
        Equal("2", FieldValue(metrics, "runtimeLaneCompleted"), "runtime lane completion metric");
        Equal("0", FieldValue(metrics, "runtimeLanePending"), "runtime lane pending metric");
    }

    private static void RestartDrainBarrier()
    {
        QueuedContext context = new QueuedContext();
        BridgeScheduler scheduler = new BridgeScheduler(_ => BridgeResult.Ok("barrier.test"));
        scheduler.Configure(context, "barrier-session", 8, 12);
        BridgeRequest before = Request("barrier-before", "barrier-session");
        before.AgentId = "agent-a";
        Check(scheduler.Enqueue(before) == null, "pre-barrier request rejected");
        long barrier = scheduler.BeginDrain();
        Check(barrier > 0 && scheduler.IsDraining, "drain barrier was not established");
        BridgeRequest after = Request("barrier-after", "barrier-session");
        after.AgentId = "agent-b";
        Check(scheduler.Enqueue(after)?.Status == BridgeStatus.BUSY, "ordinary post-barrier work accepted");
        BridgeRequest heartbeat = Request("barrier-heartbeat", "barrier-session");
        heartbeat.Command = "RESTART_HEARTBEAT";
        Check(scheduler.Enqueue(heartbeat) == null, "coordinator heartbeat rejected");
        context.Drain();
        Check(scheduler.IsDrainComplete(), "pre-barrier work did not drain");
        Check(scheduler.DrainStatus().Status == BridgeStatus.OK, "drain status failed");
    }

    private static void RestartCoordinatorStateMachineTest()
    {
        BridgeRestartCoordinatorStateMachine machine = new BridgeRestartCoordinatorStateMachine();
        BridgeRestartTicketRecord first = machine.Request("agent-a", "owner.a", "gameplay change",
            "game", "none", "core-a", "adapter-a", false, false);
        BridgeRestartTicketRecord second = machine.Request("agent-b", "owner.b", "adapter change",
            "bridge", "none", "core-a", "adapter-a", false, false);
        Equal(first.CycleId, second.CycleId, "compatible restart requests were not coalesced");
        BridgeRestartTicketRecord incompatible = machine.Request("agent-c", "owner.c", "different core",
            "game", "none", "core-b", "adapter-a", false, false);
        Check(incompatible.CycleId != first.CycleId, "incompatible fingerprint joined existing cycle");
        BridgeRestartTicketRecord checkpoint = machine.Request("agent-c", "owner.c", "checkpoint",
            "game", "development-copy", "core-a", "adapter-a", true, false);
        Check(checkpoint.CycleId != first.CycleId, "incompatible save policy joined existing cycle");
        BridgeRestartTicketRecord live = machine.Request("agent-d", "owner.d", "live test",
            "game", "none", "core-a", "adapter-a", false, false, true);
        Equal(BridgeRestartPhase.FAILED.ToString(), live.Phase, "unauthorized live restart accepted");
        machine.SetPhase(first.CycleId, BridgeRestartPhase.DRAINING, "barrier");
        machine.SetDrainDeadline(first.CycleId, DateTime.UtcNow.AddSeconds(2), 2000);
        machine.SetShutdownDeadline(first.CycleId, DateTime.UtcNow.AddSeconds(1), 1000);
        Equal(BridgeRestartPhase.DRAINING.ToString(), machine.Ticket(first.Ticket).Phase,
            "draining cycle did not remain resumable");

        string root = Path.Combine(Path.GetTempPath(), "RimWorldDevBridgeCoordinatorTest-" + Guid.NewGuid().ToString("N"));
        string statePath = Path.Combine(root, "state.json");
        string secretPath = Path.Combine(root, "secret.txt");
        try
        {
            BridgeRestartCoordinatorStateMachine.WriteAtomic(statePath, machine.Snapshot);
            BridgeRestartCoordinatorState restored = BridgeRestartCoordinatorStateMachine.Read(statePath);
            Check(restored != null && restored.Tickets.Count >= 4, "coordinator state was not recoverable");
            BridgeRestartCycleRecord restoredCycle = restored.Cycles.Single(item => item.CycleId == first.CycleId);
            Check(restoredCycle.DrainDeadlineUtc != default(DateTime) &&
                restoredCycle.ShutdownDeadlineUtc != default(DateTime),
                "drain and shutdown deadlines were not persisted");
            Check(!string.IsNullOrEmpty(BridgeRestartCoordinatorStateMachine.Secret(secretPath)),
                "coordinator secret was not created");
        }
        finally { try { Directory.Delete(root, true); } catch { } }
    }

    private static void RestartPostconditionDoesNotCoalesceStaleCycle()
    {
        BridgeRestartCoordinatorStateMachine machine = new BridgeRestartCoordinatorStateMachine();
        BridgeRestartTicketRecord old = machine.Request("agent-old", "owner.a", "old assembly is loaded",
            "game", "none", "core-old", "adapter-old", true, false, false, true);
        machine.SetPhase(old.CycleId, BridgeRestartPhase.WAITING_FOR_GAME, "waiting for old game context");

        BridgeRestartTicketRecord replacement = machine.Request("agent-new", "owner.a",
            "new assembly requires replacement process", "game", "none", "core-old", "adapter-old",
            true, false, false, false);
        Check(replacement.CycleId != old.CycleId,
            "replacement postcondition incorrectly joined stale WAITING_FOR_GAME cycle");
    }

    private static void RestartSupersessionAndIdentityContract()
    {
        BridgeRestartCoordinatorStateMachine machine = new BridgeRestartCoordinatorStateMachine();
        BridgeRestartTicketRecord old = machine.Request("agent-old", "owner.a", "runtime verification",
            "game", "none", "core-old", "adapter-old", true, false, false, true,
            2, 500, "game", false, 4, "41", "session-old", false, 1000);
        machine.SetCycleIdentity(old.CycleId, "41", "boot-old", "session-old", 4);
        machine.SetPhase(old.CycleId, BridgeRestartPhase.WAITING_FOR_GAME, "waiting for context");

        BridgeRestartCoordinatorState stale = machine.Snapshot;
        stale.Cycles.Single(item => item.CycleId == old.CycleId).ProgressDeadlineUtc = DateTime.UtcNow.AddMilliseconds(-1);
        machine = new BridgeRestartCoordinatorStateMachine(stale);
        Check(machine.IsProgressExpired(old.CycleId, DateTime.UtcNow), "stale cycle watchdog did not expire");

        BridgeRestartTicketRecord replacement = machine.Request("agent-new", "owner.a",
            "new assembly requires replacement process", "game", "none", "core-new", "adapter-old",
            true, false, false, false, 2, 500, "game", true, 5, "42", "session-new", true, 1000);
        Check(replacement.CycleId != old.CycleId, "stale cycle was not superseded");
        Equal(replacement.CycleId, machine.Ticket(old.Ticket).CycleId,
            "old waiter did not move to replacement cycle");
        Equal(replacement.CycleId, machine.Ticket(old.Ticket).ReplacementCycleId,
            "old waiter did not retain replacement link");
        Check(replacement.RequiresNewProcess && replacement.RequestedPid == "42" &&
            replacement.RequestedSessionId == "session-new" && replacement.RequestedLifecycleGeneration == 5,
            "replacement identity contract was not persisted");
        Check(machine.Snapshot.Cycles.Single(item => item.CycleId == old.CycleId).Phase ==
            BridgeRestartPhase.FAILED.ToString(), "superseded cycle was not terminal");
    }

    private static void RestartWaiterFollowsReplacementRetryCycle()
    {
        BridgeRestartCoordinatorStateMachine machine = new BridgeRestartCoordinatorStateMachine();
        BridgeRestartTicketRecord replacement = machine.Request("agent-owner", "owner.a",
            "replacement process required", "game", "none", "core-a", "adapter-a", true, false,
            false, false, 2, 500, "game", true, 4, null, null, true, 10000);
        machine.SetPhase(replacement.CycleId, BridgeRestartPhase.STARTING, "managed_launch_retrying");

        BridgeRestartTicketRecord waiter = machine.Request("agent-waiter", "owner.a",
            "runtime verification", "game", "none", "core-a", "adapter-a", true, false,
            false, false, 2, 500, "game", false, 0, null, null, true, 10000);
        Equal(replacement.CycleId, waiter.CycleId,
            "a compatible waiter did not follow the active replacement retry cycle");
        Check(machine.Snapshot.Cycles.Single(item => item.CycleId == waiter.CycleId).RequiresNewProcess,
            "replacement waiter lost the cycle replacement requirement");
    }

    private static void SessionContextTransitions()
    {
        InvokeRotateSession("context");
        string contextSession = BridgeRuntime.SessionContext.SessionId;
        FieldInfo authorizationField = typeof(BridgeRuntime).GetField("Authorization",
            BindingFlags.Static | BindingFlags.NonPublic);
        BridgeAuthorization authorization = (BridgeAuthorization)authorizationField.GetValue(null);

        AssertContext(BridgeRuntime.SessionContext, contextSession, "none", false, false, "none");
        authorization.Acquire("test", true);
        AssertContext(BridgeRuntime.SessionContext, contextSession, "sandbox", false, true, "sandbox");
        authorization.Acquire("live-confirmed", true);
        AssertContext(BridgeRuntime.SessionContext, contextSession, "live-confirmed", true, true, "live-confirmed");
        ExpireAllLeases(authorization);
        AssertContext(BridgeRuntime.SessionContext, contextSession, "none", false, false, "none");

        InvokeRotateSession("rotated");
        AssertContext(BridgeRuntime.SessionContext, BridgeRuntime.SessionContext.SessionId, "none", false, false,
            "none");
    }

    private static void WakeSignalIdempotence()
    {
        BridgeWakeSignal signal = new BridgeWakeSignal();
        Thread[] workers = Enumerable.Range(0, 8).Select(_ => new Thread(() =>
        {
            for (int i = 0; i < 100; i++) signal.Signal();
        })).ToArray();
        foreach (Thread worker in workers) worker.Start();
        foreach (Thread worker in workers) Check(worker.Join(5000), "wake signal worker did not finish");
        Check(signal.Consume(), "wake signal was lost");
        Check(!signal.Consume(), "wake signal was not coalesced");
        signal.Signal();
        Check(signal.Consume(), "wake signal was not reusable");
    }

    private static void MainThreadDispatchQueue()
    {
        BridgeMainThreadContext context = new BridgeMainThreadContext();
        int called = 0;
        Thread worker = new Thread(() => context.Post(_ => called++, null));
        worker.Start();
        Check(worker.Join(5000), "worker did not finish");
        Equal(0, called, "callback ran off main thread");
        Equal(1, context.Drain(16, 100), "callback not drained");
        Equal(1, called, "callback did not execute");
    }

    private static void LifecycleQueueCoalescing()
    {
        BridgeMainThreadContext context = new BridgeMainThreadContext();
        int executed = 0;
        long newest = -1;
        for (long sequence = 0; sequence < 10000; sequence++)
        {
            long captured = sequence;
            context.PostLifecycle(state =>
            {
                executed++;
                newest = (long)state;
            }, captured);
        }
        Equal(1, context.LifecyclePendingCount, "lifecycle queue was not bounded");
        Check(context.LifecycleCoalescedCount > 0, "lifecycle flood was not coalesced");
        Equal(1, context.DrainLifecycle(8, 100), "coalesced lifecycle callback was not drained");
        Equal(1, executed, "coalesced lifecycle callbacks executed more than once");
        Equal(9999L, newest, "newest lifecycle sequence was not preserved");

        context.PostLifecycle(state => executed++, 9998L);
        Check(context.LifecycleDroppedStaleCount > 0, "stale lifecycle callback was not dropped");
        Equal(0, context.DrainLifecycle(8, 100), "stale lifecycle callback was drained");

        BridgeResult metrics = BridgeRuntime.SchedulerMetrics();
        Check(FieldValue(metrics, "lifecyclePending") != null &&
            FieldValue(metrics, "lifecycleCoalesced") != null &&
            FieldValue(metrics, "lifecycleDroppedStale") != null,
            "lifecycle metrics were not projected");
    }

    private static void MainThreadOwnerAssertion()
    {
        BridgeMainThreadContext context = new BridgeMainThreadContext();
        bool rejected = false;
        Thread worker = new Thread(() =>
        {
            try { context.AssertOwnerThread("test worker"); }
            catch (InvalidOperationException) { rejected = true; }
        });
        worker.Start();
        Check(worker.Join(5000), "owner assertion worker did not finish");
        Check(rejected, "worker was treated as the game thread");
        bool callbackOnOwner = false;
        context.Post(_ =>
        {
            context.AssertOwnerThread("test callback");
            callbackOnOwner = true;
        }, null);
        Equal(1, context.Drain(16, 100), "owner callback was not drained");
        Check(callbackOnOwner, "owner callback did not execute");
    }

    private static void MainThreadOwnerAdoption()
    {
        BridgeMainThreadContext context = null;
        Thread loader = new Thread(() => context = new BridgeMainThreadContext());
        loader.Start();
        Check(loader.Join(5000), "loader did not finish");
        Check(context != null && !context.IsOwnerThread, "loader thread was unexpectedly the test owner");
        Check(context.AdoptOwnerThread(), "first authoritative callback did not adopt owner");
        context.AssertOwnerThread("adopted callback");

        bool workerAdopted = true;
        Thread worker = new Thread(() =>
        {
            workerAdopted = context.AdoptOwnerThread();
        });
        worker.Start();
        Check(worker.Join(5000), "post-adoption worker did not finish");
        Check(context.IsOwnerThread && !workerAdopted, "post-adoption worker adopted ownership");
        bool workerRejected = false;
        worker = new Thread(() =>
        {
            try { context.AssertOwnerThread("post-adoption worker"); }
            catch (InvalidOperationException) { workerRejected = true; }
        });
        worker.Start();
        Check(worker.Join(5000), "post-adoption assertion worker did not finish");
        Check(workerRejected, "post-adoption worker passed owner assertion");
    }

    private static void WorkerGameTransitionLifecycle()
    {
        BridgeRuntime.OnRootUpdate();
        InvokeRotateSession("lifecycle-test");
        FieldInfo authorizationField = typeof(BridgeRuntime).GetField("Authorization",
            BindingFlags.Static | BindingFlags.NonPublic);
        BridgeAuthorization authorization = (BridgeAuthorization)authorizationField.GetValue(null);
        authorization.Acquire("sandbox", true);
        string oldSession = BridgeRuntime.SessionId;

        BridgeQuerySnapshotStore.TryCreate(oldSession, "PAWNS", "lifecycle", "thingId:asc", 1, 1,
            false, Rows(new[] { 1 }), out _, out BridgeResult snapshotFailure);
        Check(snapshotFailure == null && BridgeQuerySnapshotStore.ActiveCount > 0,
            "lifecycle snapshot setup");
        FieldInfo schedulerField = typeof(BridgeRuntime).GetField("Scheduler",
            BindingFlags.Static | BindingFlags.NonPublic);
        BridgeScheduler scheduler = (BridgeScheduler)schedulerField.GetValue(null);
        BridgeRequest queued = Request("lifecycle-queued", oldSession);
        Check(scheduler.Enqueue(queued) == null, "lifecycle queued setup");

        long publishedBefore = BridgeRuntime.PublishedLifecycleSequenceForTests;
        Exception workerException = null;
        Thread worker = new Thread(() =>
        {
            try { BridgeRuntime.OnGameChanging(null); }
            catch (Exception exception) { workerException = exception; }
        });
        worker.Start();
        Check(worker.Join(5000), "null transition worker did not finish");
        Check(workerException == null, "null transition escaped exception");
        long nullSequence = BridgeRuntime.LifecycleSequenceForTests;
        Check(BridgeRuntime.SessionId != oldSession, "null transition did not rotate session");
        AssertContext(BridgeRuntime.SessionContext, BridgeRuntime.SessionId, "none", false, false, "none");
        Equal(0, BridgeQuerySnapshotStore.ActiveCount, "null transition snapshot cleanup");
        Check(queued.Done.IsSet && queued.Result.Status == BridgeStatus.CANCELLED,
            "old queued request retained authority");
        Equal(publishedBefore, BridgeRuntime.PublishedLifecycleSequenceForTests,
            "lifecycle publication was not deferred");

        BridgeRuntime.OnRootUpdate();
        Equal(nullSequence, BridgeRuntime.PublishedLifecycleSequenceForTests,
            "null transition was not published");
        Equal(Thread.CurrentThread.ManagedThreadId, BridgeRuntime.PublishedLifecycleThreadIdForTests,
            "lifecycle publication ran off owner thread");

        authorization.Acquire("live-confirmed", true);
        string beforeReplacement = BridgeRuntime.SessionId;
        Verse.Game replacement = (Verse.Game)System.Runtime.Serialization.FormatterServices
            .GetUninitializedObject(typeof(Verse.Game));
        workerException = null;
        worker = new Thread(() =>
        {
            try { BridgeRuntime.OnGameChanging(replacement); }
            catch (Exception exception) { workerException = exception; }
        });
        worker.Start();
        Check(worker.Join(5000), "replacement transition worker did not finish");
        Check(workerException == null, "replacement transition escaped exception");
        long replacementSequence = BridgeRuntime.LifecycleSequenceForTests;
        Check(BridgeRuntime.SessionId != beforeReplacement, "replacement did not rotate session");
        AssertContext(BridgeRuntime.SessionContext, BridgeRuntime.SessionId, "none", false, false, "none");

        // Two rapid transitions enqueue two callbacks; the first must be discarded by sequence.
        worker = new Thread(() => BridgeRuntime.OnGameChanging(null));
        worker.Start();
        Check(worker.Join(5000), "rapid null transition worker did not finish");
        worker = new Thread(() => BridgeRuntime.OnGameChanging(replacement));
        worker.Start();
        Check(worker.Join(5000), "rapid replacement transition worker did not finish");
        long newestSequence = BridgeRuntime.LifecycleSequenceForTests;
        Check(newestSequence > replacementSequence, "rapid transition sequence did not advance");
        BridgeRuntime.OnRootUpdate();
        Equal(newestSequence, BridgeRuntime.PublishedLifecycleSequenceForTests,
            "older lifecycle callback published after newer transition");
        Equal(Thread.CurrentThread.ManagedThreadId, BridgeRuntime.PublishedLifecycleThreadIdForTests,
            "rapid lifecycle publication ran off owner thread");
    }

    private static void ProductionTransportLifecycle()
    {
        BridgePaths.Initialize(AppDomain.CurrentDomain.BaseDirectory);
        BridgeRuntime.CaptureStatusPathForTests();
        Check(!BridgeRuntime.AuthenticateForTests("|STATUS|", string.Empty, out _),
            "empty expected token authenticated");
        Check(!BridgeRuntime.AuthenticateForTests("|STATUS|", "token", out _),
            "bare delimiter authenticated in parser");
        Check(BridgeRuntime.AuthenticateForTests("token|STATUS|", "token", out string payload) &&
            payload == "STATUS|", "valid token parser rejected");
        BridgeRuntime.OnRootUpdate();
        BridgeRuntime.SignalWakeForTests();
        BridgeRuntime.OnRootUpdate();
        Check(BridgeRuntime.Active, "wake did not activate transport");
        int oldGeneration = BridgeRuntime.TransportGenerationForTests;
        Equal(oldGeneration, BridgeRuntime.TransportResourceGenerationForTests,
            "active transport generation mismatch");
        int port = BridgeRuntime.TransportPortForTests;
        Check(port > 0, "active transport has no port");
        Check(SendUnauthenticatedRequest(port).Contains("authentication_failed"),
            "bare delimiter authenticated");

        Exception workerException = null;
        Thread worker = new Thread(() =>
        {
            try { BridgeRuntime.OnGameChanging(null); }
            catch (Exception exception) { workerException = exception; }
        });
        worker.Start();
        Check(worker.Join(5000), "active transition worker did not finish");
        Check(workerException == null, "active transition escaped exception");
        Check(!BridgeRuntime.Active, "transition left transport active");
        Equal(0, BridgeRuntime.TransportResourceGenerationForTests,
            "transition left transport resources attached");
        Check(!File.Exists(BridgePaths.StatusPath), "transition left stale status file");
        Check(!CanConnect(port), "old listener accepted after invalidation");

        int transitionSequence = (int)BridgeRuntime.LifecycleSequenceForTests;
        BridgeRuntime.SignalWakeForTests();
        BridgeRuntime.OnRootUpdate();
        Check(BridgeRuntime.Active, "immediate wake did not reactivate transport");
        int newGeneration = BridgeRuntime.TransportGenerationForTests;
        Check(newGeneration > oldGeneration, "transport generation did not advance");
        Equal(newGeneration, BridgeRuntime.TransportResourceGenerationForTests,
            "reactivated transport generation mismatch");
        Check(BridgeRuntime.PublishedLifecycleSequenceForTests != transitionSequence,
            "stale transition callback published after reactivation");
        Check(SendUnauthenticatedRequest(BridgeRuntime.TransportPortForTests)
            .Contains("authentication_failed"), "reactivated empty-token authentication changed");
        Check(!File.ReadAllText(BridgePaths.StatusPath).Contains("bridge=DORMANT"),
            "stale transition overwrote active status");

        workerException = null;
        worker = new Thread(() =>
        {
            try
            {
                Verse.Game replacement = (Verse.Game)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(Verse.Game));
                BridgeRuntime.OnGameChanging(replacement);
            }
            catch (Exception exception) { workerException = exception; }
        });
        worker.Start();
        Check(worker.Join(5000), "replacement transition worker did not finish");
        Check(workerException == null, "replacement transition escaped exception");
        Check(!BridgeRuntime.Active, "replacement transition left transport active");
        BridgeRuntime.OnRootUpdate();
        Equal(0, BridgeRuntime.TransportResourceGenerationForTests,
            "replacement cleanup did not run through root update");
    }

    private static string SendUnauthenticatedRequest(int port)
    {
        using (System.Net.Sockets.TcpClient client = new System.Net.Sockets.TcpClient())
        {
            client.Connect("127.0.0.1", port);
            using (NetworkStream stream = client.GetStream())
            {
                stream.ReadTimeout = 3000;
                byte[] request = Encoding.UTF8.GetBytes("|STATUS|\n");
                stream.Write(request, 0, request.Length);
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, false, 1024, true))
                    return reader.ReadToEnd();
            }
        }
    }

    private static bool CanConnect(int port)
    {
        try
        {
            using (System.Net.Sockets.TcpClient client = new System.Net.Sockets.TcpClient())
            {
                client.Connect("127.0.0.1", port);
                return true;
            }
        }
        catch (SocketException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    private static void BridgeIndicatorStateTransitions()
    {
        BridgeIndicatorState hidden = BridgeIndicatorState.Create(false, 0, 8, null, false);
        Equal(BridgeIndicatorMode.Hidden, hidden.Mode, "hidden mode");
        Check(!hidden.Visible, "inactive read-only indicator visible");

        BridgeIndicatorState readOnly = BridgeIndicatorState.Create(true, 2, 8, null, false);
        Equal(BridgeIndicatorMode.ReadOnly, readOnly.Mode, "read-only mode");
        Check(readOnly.Visible, "active read-only indicator hidden");
        Check(readOnly.CompactDetails(DateTime.UtcNow).Contains("clients:2/8"), "client details missing");

        BridgeSessionContextSnapshot sandbox = new BridgeSessionContextSnapshot("s", "sandbox", false,
            true, "sandbox", DateTime.UtcNow.AddSeconds(30));
        BridgeIndicatorState sandboxState = BridgeIndicatorState.Create(false, 0, 8, sandbox, false);
        Equal(BridgeIndicatorMode.Sandbox, sandboxState.Mode, "sandbox mode");
        Check(sandboxState.Visible && sandboxState.Tooltip(DateTime.UtcNow).Contains("sandbox"),
            "sandbox lease was hidden");

        BridgeSessionContextSnapshot live = new BridgeSessionContextSnapshot("s", "live-confirmed", true,
            true, "live-confirmed", DateTime.UtcNow.AddSeconds(30));
        BridgeIndicatorState liveState = BridgeIndicatorState.Create(false, 0, 8, live, false);
        Equal(BridgeIndicatorMode.LiveConfirmed, liveState.Mode, "live mode");
        Check(liveState.Visible, "live lease became invisible");
        Check(liveState.Label.Contains("LIVE-CONFIRMED") &&
            liveState.Tooltip(DateTime.UtcNow).Contains("LIVE-CONFIRMED writes"), "live warning missing");
    }

    private static void EventDrivenStatePublication()
    {
        InvokeRotateSession("event-driven");
        BridgeRuntime.OnRootUpdate();
        BridgeRuntime.ResetStatePublicationCountersForTests();
        for (int i = 0; i < 8; i++) BridgeRuntime.OnRootUpdate();
        Equal(0, BridgeRuntime.StatusWriteCountForTests, "dormant status was recomputed every frame");
        Equal(0, BridgeRuntime.IndicatorRefreshCountForTests, "dormant indicator was refreshed every frame");

        WithTestGame(true, () =>
        {
            BridgeRuntime.ConfirmMutationForCurrentGame();
            BridgeResult acquired = BridgeRuntime.AcquireWriteLease("sandbox");
            Check(acquired.Status == BridgeStatus.OK, "lease acquisition failed");
            int writesAfterAcquire = BridgeRuntime.StatusWriteCountForTests;
            Check(writesAfterAcquire > 0, "lease acquisition did not publish status");
            Check(BridgeRuntime.IndicatorRefreshCountForTests > 0, "lease acquisition did not refresh indicator");
            string leaseToken = FieldValue(acquired, "lease");
            BridgeResult renewed = BridgeRuntime.RenewWriteLease(leaseToken);
            Check(renewed.Status == BridgeStatus.OK, "lease renewal failed");
            Check(BridgeRuntime.StatusWriteCountForTests > writesAfterAcquire,
                "lease renewal did not publish status");

            FieldInfo authorizationField = typeof(BridgeRuntime).GetField("Authorization",
                BindingFlags.Static | BindingFlags.NonPublic);
            ExpireAllLeases((BridgeAuthorization)authorizationField.GetValue(null));
            FieldInfo expiryField = typeof(BridgeRuntime).GetField("leaseExpiryTicks",
                BindingFlags.Static | BindingFlags.NonPublic);
            expiryField.SetValue(null, DateTime.UtcNow.AddSeconds(-1).Ticks);
            BridgeRuntime.OnRootUpdate();
            Check(!BridgeRuntime.SessionContext.WriteLeaseActive, "expired lease remained active");
            Check(BridgeRuntime.StatusWriteCountForTests > writesAfterAcquire,
                "lease expiration did not publish status");
            int writesAfterExpiry = BridgeRuntime.StatusWriteCountForTests;
            BridgeRuntime.OnRootUpdate();
            Equal(writesAfterExpiry, BridgeRuntime.StatusWriteCountForTests,
                "post-expiry dormant status kept publishing");
            BridgeResult reacquired = BridgeRuntime.AcquireWriteLease("sandbox");
            BridgeResult revoked = BridgeRuntime.RevokeWriteLease(FieldValue(reacquired, "lease"));
            Check(revoked.Status == BridgeStatus.OK && !BridgeRuntime.SessionContext.WriteLeaseActive,
                "lease revocation did not invalidate authority");
        });
        InvokeRotateSession("event-driven-cleanup");
    }

    private static void StatusPublicationVersionGuard()
    {
        BridgeRuntime.BridgeRuntimeStateSnapshot snapshot = BridgeRuntime.StateSnapshot;
        int writes = BridgeRuntime.StatusWriteCountForTests;
        BridgeStatusPublication publication = new BridgeStatusPublication(snapshot, "DORMANT", null,
            BridgeRuntime.BootstrapMs, BridgeRuntime.HarmonyMs,
            BridgeRuntime.FinalizeInitMs, BridgeRuntime.ActivationMs,
            BridgeRuntime.BootstrapManagedDeltaBytes);
        Check(!BridgeStatusPublisher.Write(publication, () => snapshot.Version + 1),
            "stale status snapshot was accepted");
        Equal(writes, BridgeRuntime.StatusWriteCountForTests,
            "stale status snapshot changed write metrics");
    }

    private static void RemoteMutationConfirmationSecurity()
    {
        InvokeRotateSession("mutation-security");
        WithTestGame(false, () =>
        {
            BridgeResult disabled = BridgeRuntime.AcquireWriteLease("sandbox", "malicious-agent");
            Equal("remote_mutation_disabled", FieldValue(disabled, "error"),
                "default-disabled mutation lease error");
            Check(!BridgeRuntime.SessionContext.WriteLeaseActive, "disabled setting issued a lease");
        });

        WithTestGame(true, () =>
        {
            BridgeResult malicious = BridgeRuntime.AcquireWriteLease("sandbox", "malicious-agent");
            Equal("in_game_confirmation_required", FieldValue(malicious, "error"),
                "sandbox label was treated as confirmation");
            BridgeResult confirmed = BridgeRuntime.ConfirmMutationForCurrentGame();
            Check(confirmed.Status == BridgeStatus.OK, "in-game confirmation was not accepted");
            BridgeResult acquired = BridgeRuntime.AcquireWriteLease("sandbox", "agent-a");
            Check(acquired.Status == BridgeStatus.OK, "confirmed lease was not issued");
            string token = FieldValue(acquired, "lease");
            Equal("write_lease_agent_mismatch",
                FieldValue(BridgeRuntime.RenewWriteLease(token, "agent-b"), "error"),
                "wrong agent renewed lease");
            Equal("write_lease_agent_mismatch",
                FieldValue(BridgeRuntime.RevokeWriteLease(token, "agent-b"), "error"),
                "wrong agent revoked lease");
            BridgeResult revoked = BridgeRuntime.RevokeMutationConfirmation();
            Check(revoked.Status == BridgeStatus.OK && !BridgeRuntime.SessionContext.WriteLeaseActive,
                "confirmation revocation did not clear the lease");
            Equal("in_game_confirmation_required",
                FieldValue(BridgeRuntime.AcquireWriteLease("sandbox", "agent-a"), "error"),
                "lease was issued after confirmation revocation");

            BridgeResult auditRequestResult = BridgeRuntime.ConfirmMutationForCurrentGame();
            Check(auditRequestResult.Status == BridgeStatus.OK, "audit confirmation setup failed");
            BridgeResult auditLease = BridgeRuntime.AcquireWriteLease("sandbox", "agent-a");
            BridgeRequest auditRequest = Request("audit-security", BridgeRuntime.SessionId);
            auditRequest.Command = "SET_SPEED";
            auditRequest.Mode = BridgeCommandMode.Reversible;
            auditRequest.IdempotencyKey = "audit-security-key";
            auditRequest.AuthToken = "secret-token";
            auditRequest.MutationGameIdentity = "game-audit";
            auditRequest.MutationSaveIdentity = "save-audit";
            auditRequest.MutationGameLoaded = true;
            auditRequest.MutationSettingEnabled = true;
            auditRequest.MutationConfirmationState = "confirmed";
            auditRequest.AuthorizedLeaseContext = FieldValue(auditLease, "context");
            FieldInfo authorizationField = typeof(BridgeRuntime).GetField("Authorization",
                BindingFlags.Static | BindingFlags.NonPublic);
            ((BridgeAuthorization)authorizationField.GetValue(null)).Audit(auditRequest, BridgeResult.Ok());
            Thread.Sleep(100);
            string audit = File.Exists(BridgePaths.AuditPath) ? File.ReadAllText(BridgePaths.AuditPath) : string.Empty;
            Check(audit.Contains("gameLoaded=true") && audit.Contains("confirmation=confirmed") &&
                audit.Contains("leaseContext=sandbox") && audit.Contains("saveIdentity=save-audit"),
                "audit omitted server authorization state");
            Check(!audit.Contains("secret-token"), "audit leaked a transport/lease token");

            Exception workerError = null;
            Thread worker = new Thread(() =>
            {
                try { BridgeRuntime.OnGameChanging(null); } catch (Exception error) { workerError = error; }
            });
            worker.Start();
            worker.Join();
            Check(workerError == null && !BridgeRuntime.SessionContext.WriteLeaseActive &&
                !BridgeRuntime.StateSnapshot.MutationConfirmation.Confirmed,
                "game transition did not immediately invalidate mutation authority");
        });

        FieldInfo currentGameField = typeof(Verse.Current).GetField("gameInt",
            BindingFlags.Static | BindingFlags.NonPublic);
        object previousGame = currentGameField.GetValue(null);
        BridgeSettings previousSettings = RimWorldDevBridgeMod.Settings;
        try
        {
            RimWorldDevBridgeMod.Settings = new BridgeSettings { RemoteMutationEnabled = true };
            currentGameField.SetValue(null, null);
            BridgeRuntime.ApplyRemoteMutationSettings();
            Equal("no_game_loaded", FieldValue(BridgeRuntime.AcquireWriteLease("sandbox", "agent-a"), "error"),
                "no-game mutation lease error");
        }
        finally
        {
            currentGameField.SetValue(null, previousGame);
            RimWorldDevBridgeMod.Settings = previousSettings;
            BridgeRuntime.ApplyRemoteMutationSettings();
            InvokeRotateSession("mutation-security-cleanup");
        }
    }

    private static void RemoteMutationSettingsFailClosed()
    {
        BridgeSettings previousSettings = RimWorldDevBridgeMod.Settings;
        try
        {
            RimWorldDevBridgeMod.Settings = null;
            BridgeRuntime.ApplyRemoteMutationSettings();
            Check(!BridgeRuntime.StateSnapshot.RemoteMutationEnabled,
                "unavailable settings enabled remote mutation");
            Equal("remote_mutation_disabled",
                FieldValue(BridgeRuntime.AcquireWriteLease("sandbox", "settings-unavailable"), "error"),
                "unavailable settings lease error");

            RimWorldDevBridgeMod.Settings = new BridgeSettings();
            BridgeRuntime.ApplyRemoteMutationSettings();
            Check(!BridgeRuntime.StateSnapshot.RemoteMutationEnabled,
                "uninitialized settings enabled remote mutation");
            Equal("remote_mutation_disabled",
                FieldValue(BridgeRuntime.AcquireWriteLease("sandbox", "settings-uninitialized"), "error"),
                "uninitialized settings lease error");
        }
        finally
        {
            RimWorldDevBridgeMod.Settings = previousSettings;
            BridgeRuntime.ApplyRemoteMutationSettings();
            InvokeRotateSession("settings-fail-closed-cleanup");
        }
    }

    private static void AuditProjectionAndRedaction()
    {
        BridgeAuthorization authorization = new BridgeAuthorization();
        authorization.RotateSession("audit-characterization-session");
        string marker = "audit-characterization-" + Guid.NewGuid().ToString("N");
        BridgeRequest request = Request(marker, "audit-characterization-session");
        request.Command = "AUDIT_PROJECTION";
        request.Mode = BridgeCommandMode.Reversible;
        request.IdempotencyKey = marker + "-key";
        request.AuthToken = "secret-transport-token-" + marker;
        request.MutationGameLoaded = true;
        request.MutationGameIdentity = "game|identity\r\n";
        request.MutationSaveIdentity = "save-digest";
        request.MutationSettingEnabled = true;
        request.MutationConfirmationState = "confirmed";
        request.AuthorizedLeaseContext = "sandbox";
        request.AuthorizedLeaseExpiresUtc = DateTime.UtcNow.AddMinutes(1);
        authorization.Audit(request, BridgeResult.Ok().WithMutation("mutation|detail\r\n"));

        string line = null;
        DateTime deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline && line == null)
        {
            if (File.Exists(BridgePaths.AuditPath))
                line = File.ReadAllLines(BridgePaths.AuditPath).LastOrDefault(value => value.Contains(marker));
            if (line == null) Thread.Sleep(10);
        }
        Check(line != null, "audit projection was not written");
        Check(line.Contains("gameIdentity=game/identity  |saveIdentity=save-digest") &&
            line.Contains("mutation=mutation/detail  ") && line.Contains("leaseContext=sandbox") &&
            line.Contains("confirmation=confirmed"), "audit authorization projection changed");
        Check(!line.Contains("secret-transport-token-"), "audit projection leaked a transport token");
        Check(!line.Contains("AuthToken") && !line.Contains("lease="), "audit projection leaked secret fields");
    }

    private static void MutationConfirmationPromptStages()
    {
        BridgeMutationConfirmationSnapshot unconfirmed = new BridgeMutationConfirmationSnapshot(
            true, true, false, "missing", "session-prompt", "game-prompt", null, null);
        BridgeMutationConfirmationSnapshot confirmed = new BridgeMutationConfirmationSnapshot(
            true, true, true, "confirmed", "session-prompt", "game-prompt", null,
            DateTime.UtcNow);
        BridgeMutationConfirmationPrompt prompt = new BridgeMutationConfirmationPrompt();
        int confirmationCalls = 0;

        Equal(BridgeMutationConfirmation.Warning,
            "Remote tools may modify or destroy this game.", "confirmation warning text");
        Check(!prompt.ConfirmSecondStage(() => BridgeResult.Ok()),
            "confirmation callback ran before the second stage");
        Check(prompt.BeginSecondStage(unconfirmed) && prompt.IsAwaitingSecondConfirmation,
            "first confirmation stage did not open the second stage");
        prompt.CancelFirstStage();
        Check(!prompt.IsAwaitingSecondConfirmation && confirmationCalls == 0,
            "first-stage cancellation did not remain inert");
        Check(prompt.BeginSecondStage(unconfirmed), "second-stage dialog could not reopen");
        prompt.CancelSecondStage();
        Check(!prompt.IsAwaitingSecondConfirmation && confirmationCalls == 0,
            "second-stage cancellation invoked authority");
        Check(prompt.BeginSecondStage(unconfirmed), "second-stage dialog did not reopen");
        Check(prompt.ConfirmSecondStage(() => { confirmationCalls++; return BridgeResult.Ok(); }),
            "second-stage confirmation was not accepted");
        Check(confirmationCalls == 1 && !prompt.IsAwaitingSecondConfirmation,
            "confirmation authority was not invoked exactly once");
        Check(!prompt.BeginSecondStage(confirmed),
            "already confirmed state opened a second-stage dialog");
    }

    private static void MutationIdentityBoundaries()
    {
        Verse.Game game = (Verse.Game)FormatterServices.GetUninitializedObject(typeof(Verse.Game));
        string gameIdentity = BridgeMutationConfirmation.IdentityFor(game);
        Equal(null, BridgeMutationConfirmation.SaveIdentityFor(game),
            "new game unexpectedly received a save identity");

        object initData = FormatterServices.GetUninitializedObject(typeof(Verse.GameInitData));
        SetField(initData, "gameToLoad", "Save-A.rws");
        SetField(game, "initData", initData);
        string saveA = BridgeMutationConfirmation.SaveIdentityFor(game);
        Check(!string.IsNullOrWhiteSpace(saveA) && saveA != gameIdentity && !saveA.Contains("Save-A"),
            "loaded save identity was not independent and redacted");

        BridgeMutationConfirmation confirmation = new BridgeMutationConfirmation();
        confirmation.BindCurrentGame("session-identity", game);
        Check(confirmation.Confirm("session-identity", gameIdentity, saveA).Status == BridgeStatus.OK,
            "loaded save confirmation failed");
        SetField(initData, "gameToLoad", "Save-B.rws");
        string saveB = BridgeMutationConfirmation.SaveIdentityFor(game);
        Check(saveA != saveB && !confirmation.IsConfirmed("session-identity", gameIdentity, saveB),
            "changing the loaded save retained confirmation");
        confirmation.BindCurrentGame("session-identity", game);
        Check(confirmation.Confirm("session-identity", gameIdentity, saveB).Status == BridgeStatus.OK,
            "new loaded save could not be rebound and confirmed");
    }

    private static void WithTestGame(bool remoteMutationEnabled, Action action)
    {
        FieldInfo currentGameField = typeof(Verse.Current).GetField("gameInt",
            BindingFlags.Static | BindingFlags.NonPublic);
        object previousGame = currentGameField.GetValue(null);
        BridgeSettings previousSettings = RimWorldDevBridgeMod.Settings;
        try
        {
            RimWorldDevBridgeMod.Settings = new BridgeSettings
            {
                RemoteMutationEnabled = remoteMutationEnabled,
                ShowBridgeIndicator = false
            };
            Verse.Game game = (Verse.Game)FormatterServices.GetUninitializedObject(typeof(Verse.Game));
            currentGameField.SetValue(null, game);
            BridgeRuntime.BindCurrentGameForTests(game);
            BridgeRuntime.ApplyRemoteMutationSettings();
            action();
        }
        finally
        {
            BridgeRuntime.RevokeMutationConfirmation();
            currentGameField.SetValue(null, previousGame);
            RimWorldDevBridgeMod.Settings = previousSettings;
            BridgeRuntime.ApplyRemoteMutationSettings();
            InvokeRotateSession("mutation-test-game-cleanup");
        }
    }

    private static void ProductionPawnThingJobSnapshots()
    {
        InvokeRotateSession("production-query");
        FieldInfo currentGameField = typeof(Verse.Current).GetField("gameInt",
            BindingFlags.Static | BindingFlags.NonPublic);
        object previousGame = currentGameField.GetValue(null);
        TestMapFixture fixture = null;
        try
        {
            fixture = BuildTestMapFixture(1200);
            currentGameField.SetValue(null, fixture.Game);
            BridgeRuntime.OnRootUpdate();
            Check(fixture.Map.mapPawns.AllPawnsSpawned.Count == 1200,
                "pawn fixture count=" + fixture.Map.mapPawns.AllPawnsSpawned.Count);
            Check(fixture.Map.listerThings.AllThings.Count == 1200,
                "thing fixture count=" + fixture.Map.listerThings.AllThings.Count);
            Verse.Pawn removedPawn = fixture.Pawns[0];
            int mutationPawnFrames = RunProductionQuery(fixture.Map, "PAWNS",
                out BridgeResult mutationPawn, out BridgeRequest mutationPawnRequest,
                () => fixture.Pawns.RemoveAt(0));
            Check(mutationPawnFrames > 1 && mutationPawn.Status == BridgeStatus.PARTIAL &&
                mutationPawn.ContinuationCursor == null && mutationPawnRequest.CooperativeState == null,
                "pawn mutation during capture was not discarded");
            fixture.Pawns.Insert(0, removedPawn);

            Verse.Thing removedThing = fixture.Things[0];
            int mutationThingFrames = RunProductionQuery(fixture.Map, "THINGS",
                out BridgeResult mutationThing, out BridgeRequest mutationThingRequest,
                () => fixture.Things.RemoveAt(0));
            Check(mutationThingFrames > 1 && mutationThing.Status == BridgeStatus.PARTIAL &&
                mutationThing.ContinuationCursor == null && mutationThingRequest.CooperativeState == null,
                "thing mutation during capture was not discarded");
            fixture.Things.Insert(0, removedThing);

            Verse.Pawn removedJobPawn = fixture.Pawns[0];
            int mutationJobFrames = RunProductionQuery(fixture.Map, "JOBS",
                out BridgeResult mutationJob, out BridgeRequest mutationJobRequest,
                () => fixture.Pawns.RemoveAt(0));
            Check(mutationJobFrames > 1 && mutationJob.Status == BridgeStatus.PARTIAL &&
                mutationJob.ContinuationCursor == null && mutationJobRequest.CooperativeState == null,
                "job mutation during capture was not discarded");
            fixture.Pawns.Insert(0, removedJobPawn);

            BridgeDiagnostics.ResetProjectionMetricsForTests();
            int pawnFrames = RunProductionQuery(fixture.Map, "PAWNS", out BridgeResult pawnFirst,
                out BridgeRequest pawnRequest);
            int thingFrames = RunProductionQuery(fixture.Map, "THINGS", out BridgeResult thingFirst,
                out BridgeRequest thingRequest);
            int jobFrames = RunProductionQuery(fixture.Map, "JOBS", out BridgeResult jobFirst,
                out BridgeRequest jobRequest);
            Check(pawnFrames > 1 && thingFrames > 1 && jobFrames > 1,
                "production queries did not yield across frames pawn=" + pawnFrames +
                " thing=" + thingFrames + " job=" + jobFrames + " statuses=" +
                pawnFirst.Status + "/" + thingFirst.Status + "/" + jobFirst.Status + " errors=" +
                ResultDetails(pawnFirst) + "/" + ResultDetails(thingFirst) + "/" + ResultDetails(jobFirst));
            Check(pawnFrames < 200 && thingFrames < 200 && jobFrames < 200,
                "production query frame bounds were unbounded");
            int maxItems = BridgeDiagnostics.LastProjectionMaxItemsForTests;
            double maxStepMs = BridgeDiagnostics.LastProjectionMaxStepMsForTests;
            Console.WriteLine("productionSnapshotMetrics pawnFrames=" + pawnFrames +
                " thingFrames=" + thingFrames + " jobFrames=" + jobFrames +
                " mutationFrames=" + mutationPawnFrames + "/" + mutationThingFrames +
                "/" + mutationJobFrames + " maxItemsPerStep=" + maxItems +
                " maxStepMs=" + maxStepMs.ToString("F2", CultureInfo.InvariantCulture) +
                " budgetMs=" + BridgeRuntime.EffectiveMainThreadBudgetMs);
            Check(maxItems <= 32, "production snapshot step exceeded item bound: " + maxItems);
            Check(maxStepMs <= BridgeRuntime.EffectiveMainThreadBudgetMs + 20d,
                "production snapshot step exceeded timer tolerance: " + maxStepMs);
            Check(pawnFirst != null && thingFirst != null && jobFirst != null,
                "production query did not complete");
            Check(pawnFirst.ContinuationCursor != null && thingFirst.ContinuationCursor != null &&
                jobFirst.ContinuationCursor != null, "production query issued no stable cursor");

            fixture.Pawns.RemoveAt(0);
            fixture.Things.RemoveAt(0);
            BridgeResult pawnPage = RunCursorQuery(fixture.Map, "PAWNS", pawnFirst.ContinuationCursor);
            BridgeResult thingPage = RunCursorQuery(fixture.Map, "THINGS", thingFirst.ContinuationCursor);
            BridgeResult jobPage = RunCursorQuery(fixture.Map, "JOBS", jobFirst.ContinuationCursor);
            Check(pawnPage.Status == BridgeStatus.OK && thingPage.Status == BridgeStatus.OK &&
                jobPage.Status == BridgeStatus.OK, "immutable cursor page failed after live mutation");
            Check(pawnPage.Lines.Count > 0 && thingPage.Lines.Count > 0 && jobPage.Lines.Count > 0,
                "immutable cursor page omitted captured rows");
            Check(pawnPage.Lines[0].Contains(":26 "),
                "pawn snapshot ordering changed");
            Check(thingPage.Lines[0].Contains(":26 "),
                "thing snapshot ordering changed");
            Check(jobPage.Lines[0].Contains(":26 "),
                "job snapshot ordering changed");
            Check(pawnRequest.CooperativeState == null && thingRequest.CooperativeState == null &&
                jobRequest.CooperativeState == null, "partial production snapshot was retained");
        }
        finally
        {
            currentGameField.SetValue(null, previousGame);
            BridgeQuerySnapshotStore.RotateSession();
            InvokeRotateSession("production-query-cleanup");
        }
    }

    private static int RunProductionQuery(Verse.Map map, string command, out BridgeResult result,
        out BridgeRequest request, Action afterFirstYield = null)
    {
        BridgeRequest localRequest = Request("production-" + command, BridgeRuntime.SessionId);
        localRequest.Command = command;
        localRequest.Argument = "limit=25";
        BridgeExecutionContext context = new BridgeExecutionContext(localRequest, map, () => localRequest.Cancelled);
        int frames = 0;
        while (true)
        {
            frames++;
            result = BridgeDiagnostics.Execute(context);
            if (!localRequest.YieldExecution)
            {
                request = localRequest;
                return frames;
            }
            localRequest.YieldExecution = false;
            if (frames == 1) afterFirstYield?.Invoke();
            Check(frames < 200, command + " projection did not remain bounded");
        }
    }

    private static BridgeResult RunCursorQuery(Verse.Map map, string command, string cursor)
    {
        BridgeRequest request = Request("cursor-" + command, BridgeRuntime.SessionId);
        request.Command = command;
        request.Argument = "cursor=" + cursor;
        return BridgeDiagnostics.Execute(new BridgeExecutionContext(request, map, () => request.Cancelled));
    }

    private sealed class TestMapFixture
    {
        internal Verse.Game Game;
        internal Verse.Map Map;
        internal List<Verse.Pawn> Pawns;
        internal List<Verse.Thing> Things;
        internal int[] PawnIds;
        internal int[] ThingIds;
    }

    private sealed class HarnessPawn : Verse.Pawn
    {
        public override string LabelShortCap => "test pawn";
    }

    private sealed class HarnessThing : Verse.Thing
    {
        public override string LabelShortCap => "test thing";
    }

    private static TestMapFixture BuildTestMapFixture(int count)
    {
        Verse.Map map = new Verse.Map();
        SetField(map, "uniqueID", 7001);
        Verse.MapPawns mapPawns = new Verse.MapPawns(map);
        List<Verse.Pawn> pawns = new List<Verse.Pawn>();
        int[] pawnIds = new int[count];
        Verse.PawnKindDef kind = (Verse.PawnKindDef)FormatterServices.GetUninitializedObject(
            typeof(Verse.PawnKindDef));
        SetField(kind, "defName", "TestPawnKind");
        SetField(kind, "label", "test pawn");
        Verse.ThingDef pawnDef = (Verse.ThingDef)FormatterServices.GetUninitializedObject(
            typeof(Verse.ThingDef));
        SetField(pawnDef, "defName", "TestPawn");
        SetField(pawnDef, "label", "test pawn");
        Verse.JobDef jobDef = (Verse.JobDef)FormatterServices.GetUninitializedObject(
            typeof(Verse.JobDef));
        SetField(jobDef, "defName", "TestJob");
        SetField(jobDef, "label", "test job");
        for (int index = 0; index < count; index++)
        {
            int id = count - index;
            Verse.Pawn pawn = new HarnessPawn();
            SetField(pawn, "thingIDNumber", id);
            SetField(pawn, "mapIndexOrState", (sbyte)0);
            SetField(pawn, "def", pawnDef);
            SetField(pawn, "kindDef", kind);
            SetField(pawn, "health", FormatterServices.GetUninitializedObject(
                typeof(Verse.Pawn_HealthTracker)));
            Verse.AI.Pawn_JobTracker jobs = new Verse.AI.Pawn_JobTracker(pawn);
            Verse.AI.Job job = (Verse.AI.Job)FormatterServices.GetUninitializedObject(typeof(Verse.AI.Job));
            SetField(job, "def", jobDef);
            SetField(jobs, "curJob", job);
            SetField(pawn, "jobs", jobs);
            pawns.Add(pawn);
            pawnIds[index] = id;
        }
        SetField(mapPawns, "pawnsSpawned", pawns);
        SetField(mapPawns, "allPawnsResult", pawns);
        SetField(map, "mapPawns", mapPawns);

        Verse.ThingDef thingDef = (Verse.ThingDef)FormatterServices.GetUninitializedObject(
            typeof(Verse.ThingDef));
        SetField(thingDef, "defName", "TestThing");
        SetField(thingDef, "label", "test thing");
        List<Verse.Thing> things = new List<Verse.Thing>();
        int[] thingIds = new int[count];
        for (int index = 0; index < count; index++)
        {
            int id = count - index;
            Verse.Thing thing = new HarnessThing();
            SetField(thing, "thingIDNumber", id);
            SetField(thing, "mapIndexOrState", (sbyte)0);
            SetField(thing, "def", thingDef);
            SetField(thing, "stackCount", 1);
            things.Add(thing);
            thingIds[index] = id;
        }
        Verse.ListerThings lister = new Verse.ListerThings(Verse.ListerThingsUse.Global,
            new Verse.ThingListChangedCallbacks());
        var listsByDef = new Dictionary<Verse.ThingDef, List<Verse.Thing>>
        {
            [thingDef] = things
        };
        SetField(lister, "listsByDef", listsByDef);
        List<Verse.Thing>[] listsByGroup = new List<Verse.Thing>[128];
        for (int index = 0; index < listsByGroup.Length; index++) listsByGroup[index] = things;
        SetField(lister, "listsByGroup", listsByGroup);
        SetField(map, "listerThings", lister);

        Verse.Game game = (Verse.Game)FormatterServices.GetUninitializedObject(typeof(Verse.Game));
        SetField(game, "maps", new List<Verse.Map> { map });
        SetField(game, "currentMapIndex", (sbyte)0);
        return new TestMapFixture
        {
            Game = game,
            Map = map,
            Pawns = pawns,
            Things = things,
            PawnIds = pawnIds,
            ThingIds = thingIds
        };
    }

    private static void SetField(object target, string name, object value)
    {
        Type type = target.GetType();
        FieldInfo field = null;
        while (type != null && field == null)
        {
            field = type.GetField(name, BindingFlags.Instance | BindingFlags.Static |
                BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
            type = type.BaseType;
        }
        Check(field != null, "missing fixture field " + target.GetType().Name + "." + name);
        field.SetValue(target, value);
    }

    private static void CooperativeSchedulerYielding()
    {
        BridgeMainThreadContext context = new BridgeMainThreadContext();
        int steps = 0;
        BridgeScheduler scheduler = new BridgeScheduler(request =>
        {
            steps++;
            if (steps <= 4)
            {
                Thread.Sleep(2);
                request.YieldExecution = true;
                return null;
            }
            return BridgeResult.Ok("test.cooperative");
        });
        scheduler.Configure(context, "s", 8, 1);
        BridgeRequest request = Request("cooperative", "s");
        Check(scheduler.Enqueue(request) == null, "cooperative enqueue");
        for (int frame = 0; frame < 4; frame++)
        {
            Equal(1, context.Drain(1, 100), "cooperative step was not frame bounded");
            Check(!request.Done.IsSet, "cooperative request completed early");
        }
        Equal(1, context.Drain(1, 100), "cooperative completion was not scheduled");
        Check(request.Done.IsSet, "cooperative request did not complete");
        Equal(5, steps, "cooperative step count");
        Equal(5, request.Result.CooperativeSteps, "cooperative diagnostics steps");
        Check(request.Result.MainThreadOverrun, "cooperative overrun was not retained");
        Check(request.Result.MaxMainThreadStepMs >= 2d, "cooperative maximum step was not recorded");
    }

    private static void CooperativeCancellation()
    {
        BridgeMainThreadContext context = new BridgeMainThreadContext();
        int steps = 0;
        BridgeScheduler scheduler = new BridgeScheduler(request =>
        {
            steps++;
            request.YieldExecution = true;
            return null;
        });
        scheduler.Configure(context, "s", 8, 12);
        BridgeRequest request = Request("cooperative-cancel", "s");
        Check(scheduler.Enqueue(request) == null, "cancel enqueue");
        context.Drain(1, 100);
        request.Cancelled = true;
        context.Drain(1, 100);
        Equal(1, steps, "cancelled cooperative request resumed");
        Equal(BridgeStatus.CANCELLED, request.Result.Status, "cooperative cancel status");
    }

    private static void CooperativeDeadline()
    {
        BridgeMainThreadContext context = new BridgeMainThreadContext();
        int steps = 0;
        BridgeScheduler scheduler = new BridgeScheduler(request =>
        {
            steps++;
            request.YieldExecution = true;
            return null;
        });
        scheduler.Configure(context, "s", 8, 12);
        BridgeRequest request = Request("cooperative-deadline", "s");
        Check(scheduler.Enqueue(request) == null, "deadline enqueue");
        context.Drain(1, 100);
        request.DeadlineUtc = DateTime.UtcNow.AddMilliseconds(-1);
        context.Drain(1, 100);
        Equal(1, steps, "expired cooperative request resumed");
        Equal(BridgeStatus.TIMEOUT, request.Result.Status, "cooperative deadline status");
    }

    private static void LargeBuiltInQueryYields()
    {
        BridgeMainThreadContext context = new BridgeMainThreadContext();
        int processed = 0;
        int frames = 0;
        BridgeScheduler scheduler = new BridgeScheduler(request =>
        {
            int before = processed;
            processed += 500;
            if (processed < 10000)
            {
                request.YieldExecution = true;
                return null;
            }
            return BridgeResult.Ok("core.pawns").Add("processed", processed).Add("lastFrame", processed - before);
        });
        scheduler.Configure(context, "s", 8, 12);
        BridgeRequest request = Request("large-pawns", "s");
        request.Command = "PAWNS";
        Check(scheduler.Enqueue(request) == null, "large query enqueue");
        while (!request.Done.IsSet && frames < 30)
        {
            frames++;
            context.Drain(1, 100);
        }
        Check(request.Done.IsSet, "large query did not complete");
        Check(frames > 1, "large query monopolized one frame");
        Equal(10000, processed, "large query work");
        Equal(500, int.Parse(FieldValue(request.Result, "lastFrame")), "large query frame chunk");
    }

    private static void SchedulerReconfiguration()
    {
        QueuedContext context = new QueuedContext();
        BridgeScheduler scheduler = new BridgeScheduler(_ => BridgeResult.Ok());
        scheduler.Configure(context, "s", 8, 3);
        BridgeRequest first = Request("reconfigure-first", "s");
        Check(scheduler.Enqueue(first) == null, "initial enqueue");
        scheduler.Reconfigure(16, 9);
        Equal(16, scheduler.QueueCapacity, "effective queue capacity");
        Equal(9, scheduler.MainThreadBudgetMs, "effective budget");
        for (int i = 0; i < 15; i++)
            Check(scheduler.Enqueue(Request("reconfigure-" + i, "s")) == null, "queued request lost " + i);
        Equal(16, int.Parse(FieldValue(scheduler.Metrics(), "queueDepth")), "queued depth after reconfigure");
        context.Drain();
        Equal(BridgeStatus.OK, first.Result.Status, "queued request result");

        QueuedContext runningContext = new QueuedContext();
        ManualResetEventSlim entered = new ManualResetEventSlim(false);
        ManualResetEventSlim release = new ManualResetEventSlim(false);
        BridgeScheduler running = new BridgeScheduler(_ =>
        {
            entered.Set();
            Check(release.Wait(5000), "in-flight request was not released");
            return BridgeResult.Ok();
        });
        running.Configure(runningContext, "s", 8, 3);
        BridgeRequest inFlight = Request("reconfigure-running", "s");
        Check(running.Enqueue(inFlight) == null, "in-flight enqueue");
        Thread drain = new Thread(runningContext.Drain);
        drain.Start();
        Check(entered.Wait(5000), "in-flight request did not start");
        running.Reconfigure(32, 12);
        release.Set();
        Check(drain.Join(5000), "in-flight drain did not finish");
        Equal(BridgeStatus.OK, inFlight.Result.Status, "in-flight request result");
        Equal(32, running.QueueCapacity, "in-flight capacity reconfigure");
        Equal(12, running.MainThreadBudgetMs, "in-flight budget reconfigure");
    }

    private static void SchedulerCompletionTiming()
    {
        QueuedContext context = new QueuedContext();
        double recordedMs = 0d;
        BridgeScheduler scheduler = new BridgeScheduler(_ =>
        {
            Thread.Sleep(15);
            return BridgeResult.Ok();
        }, (_, result) => recordedMs = result.ExecutionMs);
        scheduler.Configure(context, "s", 8, 3);
        BridgeRequest request = Request("timing", "s");
        Check(scheduler.Enqueue(request) == null, "enqueue");
        context.Drain();
        Check(recordedMs >= 10d, "completion observed zero execution time");
        Check(request.Result.Warnings.Any(value => value.Contains("slow main-thread")), "slow warning missing");
    }

    private static void InFlightCancellation()
    {
        QueuedContext context = new QueuedContext();
        ManualResetEventSlim entered = new ManualResetEventSlim(false);
        BridgeScheduler scheduler = new BridgeScheduler(request =>
        {
            entered.Set();
            while (!request.Cancelled) Thread.Sleep(1);
            throw new OperationCanceledException();
        });
        scheduler.Configure(context, "s", 8, 3);
        BridgeRequest request = Request("running", "s");
        Check(scheduler.Enqueue(request) == null, "enqueue");
        Thread drain = new Thread(context.Drain);
        drain.Start();
        Check(entered.Wait(5000), "request did not start");
        Check(scheduler.Cancel(request.RequestId), "running request was not cancelled");
        Check(drain.Join(5000), "cancelled request did not finish");
        Equal(BridgeStatus.CANCELLED, request.Result.Status, "running cancel status");
    }

    private static void WriteLeaseAndIdempotency()
    {
        BridgeAuthorization auth = new BridgeAuthorization();
        auth.RotateSession("s");
        BridgeResult lease = auth.Acquire("sandbox", true);
        string token = lease.Data.Single(item => item.Name == "lease").Value;
        BridgeRequest request = Request("w1", "s");
        request.Command = "SET_SPEED";
        request.Argument = "1";
        request.Mode = BridgeCommandMode.Reversible;
        request.IdempotencyKey = "same";
        BridgeCommandDescriptor descriptor = new BridgeCommandDescriptor { Mode = request.Mode };
        Check(auth.Authorize(request, descriptor, token, true) == null, "authorized");
        BridgeResult original = BridgeResult.Ok().Add("value", 1);
        auth.Remember(request, original);
        BridgeRequest retry = Request("w2", "s");
        retry.Command = request.Command;
        retry.Argument = request.Argument;
        retry.Mode = request.Mode;
        retry.IdempotencyKey = request.IdempotencyKey;
        Check(auth.TryGetCompleted(retry, out BridgeResult replay), "cache miss");
        Equal("w2", replay.RequestId, "retry id");
        Check(replay.Warnings.Any(value => value.Contains("not executed again")), "replay warning");
    }

    private static void IdempotencyConflict()
    {
        BridgeAuthorization auth = new BridgeAuthorization();
        auth.RotateSession("s");
        BridgeRequest original = Request("one", "s");
        original.Command = "SET_SPEED";
        original.Argument = "1";
        original.Mode = BridgeCommandMode.Reversible;
        original.IdempotencyKey = "key";
        auth.Remember(original, BridgeResult.Ok());
        BridgeRequest conflict = Request("two", "s");
        conflict.Command = original.Command;
        conflict.Argument = "2";
        conflict.Mode = original.Mode;
        conflict.IdempotencyKey = original.IdempotencyKey;
        Check(auth.TryGetCompleted(conflict, out BridgeResult result), "conflict cache miss");
        Equal(BridgeStatus.INVALID_ARGUMENT, result.Status, "conflict status");
    }

    private static void PreExecutionFailureNotCached()
    {
        FieldInfo field = typeof(BridgeRuntime).GetField("Authorization",
            BindingFlags.Static | BindingFlags.NonPublic);
        BridgeAuthorization auth = (BridgeAuthorization)field.GetValue(null);
        auth.RotateSession("poison");
        BridgeRequest request = Request("denied", "poison");
        request.Command = "SET_SPEED";
        request.Argument = "1";
        request.Mode = BridgeCommandMode.Reversible;
        request.IdempotencyKey = "poison-key";
        request.PreparedDescriptor = new BridgeCommandDescriptor
        {
            Name = request.Command, Provider = "core", ProviderVersion = BridgeProtocol.BridgeVersion,
            Mode = request.Mode, Cost = BridgeCostClass.Trivial
        };
        FieldInfo executorField = typeof(BridgeRuntime).GetField("RequestExecutor",
            BindingFlags.Static | BindingFlags.NonPublic);
        object executor = executorField.GetValue(null);
        MethodInfo complete = executor.GetType().GetMethod("Complete",
            BindingFlags.Instance | BindingFlags.NonPublic);
        complete.Invoke(executor, new object[] { request,
            BridgeResult.Fail(BridgeStatus.FORBIDDEN, "write_lease_required") });
        Check(!auth.TryGetCompleted(request, out _), "pre-execution failure poisoned idempotency cache");
    }

    private static void IdempotencyCopyPreservesBounds()
    {
        BridgeResult source = BridgeResult.Ok();
        for (int i = 0; i < 513; i++) source.Data.Add(new BridgeField("field" + i, "value"));
        source.Data[0].Value = new string('x', 20000);

        BridgeResult copy = source.CopyFor("replay");

        Check(source.Truncated, "source truncation was not recorded before caching");
        Check(copy.Truncated, "cached copy lost truncation evidence");
        Equal(512, copy.Data.Count, "cached field bound");
        Check(copy.Data[0].Value.Length <= 16384, "cached field value was not bounded");
    }

    private static void ManifestAdapterLifecycle()
    {
        string root = Path.Combine(Path.GetTempPath(), "RimWorldDevBridgeHarness-" + Guid.NewGuid().ToString("N"));
        string adapters = Path.Combine(root, "DevTools", "HotAdapters");
        Directory.CreateDirectory(adapters);
        try
        {
            string built = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BridgeFixtureAdapter.dll");
            if (!File.Exists(built))
                built = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "..", "..", "..", "FixtureAdapter", "bin", "Release", "net472", "BridgeFixtureAdapter.dll"));
            Check(File.Exists(built), "fixture adapter was not built: " + built);
            byte[] bytes = File.ReadAllBytes(built);
            string identity = AssemblyName.GetAssemblyName(built).FullName;
            string hash = Sha256(bytes);
            WriteGeneration(adapters, bytes, identity, hash, "old", "2026-01-01T00:00:00Z", "FIXTURE_OLD", 1, 10);
            WriteGeneration(adapters, bytes, identity, hash, "new", "2026-02-01T00:00:00Z", "FIXTURE_ECHO", 1, 10);
            File.WriteAllBytes(Path.Combine(adapters, "unmanifested-history.dll"), bytes);
            File.WriteAllText(Path.Combine(adapters, "partial.manifest.json.tmp"), "{");
            File.WriteAllText(Path.Combine(adapters, "malformed.manifest.json"), "{");
            WriteGeneration(adapters, bytes, identity, hash, "collision", "2026-03-01T00:00:00Z", "STATUS", 1, 10,
                "collision-adapter");
            WriteGeneration(adapters, bytes, identity, hash, "incompatible", "2026-04-01T00:00:00Z", "FIXTURE_BAD", 99,
                100, "incompatible-adapter");

            BridgePaths.Initialize(root);
            BridgeAdapterCatalog.IndexSynchronouslyForTests(Array.Empty<string>());
            Check(!AppDomain.CurrentDomain.GetAssemblies().Any(item => item.GetName().Name == "BridgeFixtureAdapter"),
                "adapter loaded during indexing");
            Check(BridgeAdapterCatalog.Describe("FIXTURE_ECHO") != null, "new command missing");
            Check(BridgeAdapterCatalog.Describe("FIXTURE_OLD") == null, "old generation active");
            Check(BridgeAdapterCatalog.Describe("STATUS") == null, "colliding adapter command active");
            Equal("core", BridgeCommands.Describe("STATUS").Provider, "core collision displaced");
            BridgeRequest request = Request("fixture", "s");
            request.Command = "FIXTURE_ECHO";
            request.Argument = "hello";
            Check(BridgeAdapterCatalog.Prepare(request) == null, "prepare failed");
            Check(!AppDomain.CurrentDomain.GetAssemblies().Any(item => item.GetName().Name == "BridgeFixtureAdapter"),
                "adapter loaded during preparation");
            BridgeResult executed = BridgeAdapterCatalog.Execute(new BridgeExecutionContext(request, null, () => false));
            Check(AppDomain.CurrentDomain.GetAssemblies().Any(item => item.GetName().Name == "BridgeFixtureAdapter"),
                "adapter did not load on execution");
            Equal(BridgeStatus.OK, executed.Status, "execute status");
            Equal("hello", executed.Data.Single(item => item.Name == "value").Value, "echo");
            BridgeAdapterCatalog.IndexSynchronouslyForTests(Array.Empty<string>());
            Check(BridgeAdapterCatalog.Describe("FIXTURE_ECHO") != null, "loaded provider lost after reindex");
            BridgeResult health = BridgeAdapterCatalog.Health();
            Check(health.Data.Any(item => item.Name == "retainedGenerations" && item.Value == "1"), "retained count");
            Check(health.Warnings.Count > 0, "malformed manifest not reported");

        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    private static void AdapterCatalogConcurrentReaders()
    {
        string root = Path.Combine(Path.GetTempPath(), "RimWorldDevBridgeCatalogRace-" + Guid.NewGuid().ToString("N"));
        string adapters = Path.Combine(root, "DevTools", "HotAdapters");
        Directory.CreateDirectory(adapters);
        try
        {
            string built = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BridgeFixtureAdapter.dll");
            if (!File.Exists(built))
                built = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "..", "..", "..", "FixtureAdapter", "bin", "Release", "net472", "BridgeFixtureAdapter.dll"));
            byte[] bytes = File.ReadAllBytes(built);
            string command = "CATALOG_RACE_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string adapterId = "catalog-race-" + Guid.NewGuid().ToString("N");
            WriteGeneration(adapters, bytes, AssemblyName.GetAssemblyName(built).FullName, Sha256(bytes),
                "1", "2026-08-01T00:00:00Z", command, 1, 10, adapterId);
            BridgePaths.Initialize(root);
            BridgeAdapterSourceRecord source = new BridgeAdapterSourceRecord(
                BridgeAdapterSourceKind.LegacyDevelopment, "Lan.RimWorldDevBridge", "legacy", adapters,
                "legacy:catalog-race", 1, Array.Empty<BridgeLoadedModuleRecord>());
            BridgeAdapterCatalog.IndexSynchronouslyForTests(Array.Empty<string>(), new[] { source });

            List<Exception> failures = new List<Exception>();
            object failureGate = new object();
            Thread[] readers = Enumerable.Range(0, 8).Select(_ => new Thread(() =>
            {
                try
                {
                    for (int i = 0; i < 100; i++)
                    {
                        string state = BridgeAdapterCatalog.State;
                        string fingerprint = BridgeAdapterCatalog.Fingerprint;
                        List<BridgeCommandDescriptor> commands = BridgeAdapterCatalog.Commands.ToList();
                        BridgeCommandDescriptor descriptor = BridgeAdapterCatalog.Describe(command);
                        bool available = BridgeAdapterCatalog.IsAvailable(adapterId);
                        BridgeResult health = BridgeAdapterCatalog.Health();
                    }
                }
                catch (Exception exception)
                {
                    lock (failureGate) failures.Add(exception);
                }
            })).ToArray();
            foreach (Thread reader in readers) reader.Start();
            for (int i = 0; i < 5; i++)
                BridgeAdapterCatalog.IndexAsynchronouslyForTests(Array.Empty<string>(), new[] { source }, i == 0 ? 150 : 0);
            foreach (Thread reader in readers) reader.Join();
            DateTime waitUntil = DateTime.UtcNow.AddSeconds(5);
            while (BridgeAdapterCatalog.Indexing && DateTime.UtcNow < waitUntil) Thread.Sleep(10);
            Check(failures.Count == 0, "concurrent catalog reader failed: " +
                (failures.Count == 0 ? string.Empty : failures[0].GetBaseException().Message));
            Check(!BridgeAdapterCatalog.Indexing, "concurrent catalog index did not settle");
            Check(BridgeAdapterCatalog.Describe(command) != null, "concurrent catalog lost active command");
        }
        finally
        {
            try { RestoreFixtureAdapterCatalog(); } catch { }
            try { Directory.Delete(root, true); } catch { }
        }
    }

    private static void OwnerAdapterDiscoveryAndDuplicateResolution()
    {
        string root = Path.Combine(Path.GetTempPath(), "RimWorldDevBridgeOwner-" + Guid.NewGuid().ToString("N"));
        string ownerRoot = Path.Combine(root, "OwnerMod");
        string secondOwnerRoot = Path.Combine(root, "SecondOwner");
        string legacyRoot = Path.Combine(root, "DevTools", "HotAdapters");
        string ownerDirectory = Path.Combine(ownerRoot, "DevTools", "BridgeAdapters");
        string secondDirectory = Path.Combine(secondOwnerRoot, "DevTools", "BridgeAdapters");
        Directory.CreateDirectory(ownerDirectory);
        Directory.CreateDirectory(secondDirectory);
        Directory.CreateDirectory(legacyRoot);
        try
        {
            string built = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BridgeFixtureAdapter.dll");
            if (!File.Exists(built))
                built = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "..", "..", "..", "FixtureAdapter", "bin", "Release", "net472", "BridgeFixtureAdapter.dll"));
            Check(File.Exists(built), "fixture adapter was not built for owner discovery");
            byte[] bytes = File.ReadAllBytes(built);
            string identity = AssemblyName.GetAssemblyName(built).FullName;
            string hash = Sha256(bytes);
            string ownerId = "owner.mod." + Guid.NewGuid().ToString("N");
            string secondId = "second.owner." + Guid.NewGuid().ToString("N");
            string ownerAdapter = "OWNER_DISCOVERY_" + Guid.NewGuid().ToString("N").Substring(0, 8);

            WriteGeneration(ownerDirectory, bytes, identity, hash, "1", "2026-07-01T00:00:00Z", ownerAdapter,
                1, 10, adapterId: ownerAdapter.ToLowerInvariant(), requiredPackageId: ownerId);
            WriteGeneration(legacyRoot, bytes, identity, hash, "1", "2026-07-01T00:00:00Z", ownerAdapter,
                1, 10, adapterId: ownerAdapter.ToLowerInvariant(), requiredPackageId: ownerId);

            BridgeAdapterSourceRecord ownerSource = new BridgeAdapterSourceRecord(
                BridgeAdapterSourceKind.OwnerMod, ownerId, "1.0", ownerRoot, "owner:" + ownerId,
                1, Array.Empty<BridgeLoadedModuleRecord>());
            BridgeAdapterSourceRecord legacySource = new BridgeAdapterSourceRecord(
                BridgeAdapterSourceKind.LegacyDevelopment, "Lan.RimWorldDevBridge", "legacy", legacyRoot,
                "legacy:DevTools/HotAdapters", 1, Array.Empty<BridgeLoadedModuleRecord>());
            BridgeAdapterCatalog.IndexSynchronouslyForTests(new[] { ownerId },
                new[] { legacySource, ownerSource });
            Check(BridgeAdapterCatalog.Commands.Any(item =>
                string.Equals(item.Name, ownerAdapter, StringComparison.OrdinalIgnoreCase)),
                "owner file adapter was not selected");
            BridgeResult health = BridgeAdapterCatalog.Health();
            Check(health.Lines.Any(line => line.Contains("sourceKind:OwnerMod") && line.Contains("sourcePackage:" + ownerId)),
                "owner source provenance was not reported");
            Check(health.Lines.Any(line => line.Contains("migration-duplicate") && line.Contains("owner copy preferred")),
                "identical owner/legacy migration duplicate was not reported");
            BridgeAdapterCatalog.IndexAsynchronouslyForTests(new[] { ownerId }, new[] { ownerSource }, 0);
            DateTime ownerWaitUntil = DateTime.UtcNow.AddSeconds(5);
            while (BridgeAdapterCatalog.Indexing && DateTime.UtcNow < ownerWaitUntil) Thread.Sleep(10);
            Check(BridgeAdapterCatalog.LastIndexThreadIdForTests != Thread.CurrentThread.ManagedThreadId,
                "adapter indexing unexpectedly ran on the harness thread");

            string loadedAdapter = "LOADED_DISCOVERY_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string loadedModulePath = Path.Combine(ownerRoot, "Framework.dll");
            File.Copy(built, loadedModulePath, true);
            Guid moduleMvid = Assembly.LoadFrom(built).ManifestModule.ModuleVersionId;
            WriteGeneration(ownerDirectory, bytes, identity, hash, "1", "2026-07-01T00:00:01Z", loadedAdapter,
                1, 10, adapterId: loadedAdapter.ToLowerInvariant(), requiredPackageId: ownerId);
            string loadedManifestPath = Path.Combine(ownerDirectory, loadedAdapter.ToLowerInvariant() + ".1.manifest.json");
            AdapterManifest loadedManifest = ReadManifest(loadedManifestPath);
            string generatedFile = Path.Combine(ownerDirectory, loadedAdapter.ToLowerInvariant() + ".1.dll");
            if (File.Exists(generatedFile)) File.Delete(generatedFile);
            loadedManifest.assemblySource = "loaded";
            loadedManifest.assemblyFile = null;
            loadedManifest.modulePackageId = ownerId;
            loadedManifest.moduleRelativePath = "Framework.dll";
            loadedManifest.moduleMvid = moduleMvid.ToString("D");
            WriteManifest(loadedManifestPath, loadedManifest);
            BridgeLoadedModuleRecord loadedModule = new BridgeLoadedModuleRecord(ownerId, "Framework.dll",
                loadedModulePath, identity, moduleMvid, bytes.Length);
            BridgeAdapterSourceRecord loadedSource = new BridgeAdapterSourceRecord(
                BridgeAdapterSourceKind.OwnerMod, ownerId, "1.0", ownerRoot, "owner:" + ownerId,
                2, new[] { loadedModule });
            BridgeAdapterCatalog.IndexSynchronouslyForTests(new[] { ownerId }, new[] { loadedSource });
            Check(BridgeAdapterCatalog.Commands.Any(item =>
                string.Equals(item.Name, loadedAdapter, StringComparison.OrdinalIgnoreCase)),
                "owner loaded-assembly adapter was not selected");

            string missingOwner = "missing.owner." + Guid.NewGuid().ToString("N");
            string missingRoot = Path.Combine(root, "MissingOwner");
            string missingDirectory = Path.Combine(missingRoot, "DevTools", "BridgeAdapters");
            Directory.CreateDirectory(missingDirectory);
            string missingAdapter = "MISSING_OWNER_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            WriteGeneration(missingDirectory, bytes, identity, hash, "1", "2026-07-01T00:00:00Z", missingAdapter,
                1, 10, adapterId: missingAdapter.ToLowerInvariant(), requiredPackageId: missingOwner);
            BridgeAdapterSourceRecord missingSource = new BridgeAdapterSourceRecord(
                BridgeAdapterSourceKind.OwnerMod, missingOwner, "1.0", missingRoot, "owner:" + missingOwner,
                2, Array.Empty<BridgeLoadedModuleRecord>());
            BridgeAdapterCatalog.IndexSynchronouslyForTests(Array.Empty<string>(), new[] { missingSource });
            Check(!BridgeAdapterCatalog.Commands.Any(item =>
                string.Equals(item.Name, missingAdapter, StringComparison.OrdinalIgnoreCase)),
                "unloaded owner adapter was accepted");
            BridgeResult missingHealth = BridgeAdapterCatalog.Health();
            Check(missingHealth.Lines.Any(value => value.Contains("missing package")) ||
                missingHealth.Warnings.Any(value => value.Contains("missing package")),
                "missing owner package was not diagnosed: " + string.Join(";", missingHealth.Lines));

            string unsafeAdapter = "UNSAFE_OWNER_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            WriteGeneration(ownerDirectory, bytes, identity, hash, "1", "2026-07-02T00:00:00Z", unsafeAdapter,
                1, 10, adapterId: unsafeAdapter.ToLowerInvariant(), requiredPackageId: ownerId);
            string unsafeManifest = Path.Combine(ownerDirectory, unsafeAdapter.ToLowerInvariant() + ".1.manifest.json");
            AdapterManifest unsafeValue = ReadManifest(unsafeManifest);
            unsafeValue.assemblyFile = "../outside.dll";
            WriteManifest(unsafeManifest, unsafeValue);
            BridgeAdapterCatalog.IndexSynchronouslyForTests(new[] { ownerId }, new[] { ownerSource });
            Check(!BridgeAdapterCatalog.Commands.Any(item =>
                string.Equals(item.Name, unsafeAdapter, StringComparison.OrdinalIgnoreCase)),
                "traversal adapter was accepted");
            Check(BridgeAdapterCatalog.Health().Warnings.Any(value => value.Contains(unsafeAdapter.ToLowerInvariant())),
                "traversal adapter was not diagnosed");

            string conflictAdapter = "CONFLICT_OWNER_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            WriteGeneration(ownerDirectory, bytes, identity, hash, "1", "2026-07-03T00:00:00Z", conflictAdapter,
                1, 10, adapterId: conflictAdapter.ToLowerInvariant(), providerType: "Owner.Provider",
                requiredPackageId: ownerId);
            WriteGeneration(secondDirectory, bytes, identity, hash, "1", "2026-07-03T00:00:00Z", conflictAdapter,
                1, 10, adapterId: conflictAdapter.ToLowerInvariant(), providerType: "Second.Provider",
                requiredPackageId: secondId);
            BridgeAdapterSourceRecord secondSource = new BridgeAdapterSourceRecord(
                BridgeAdapterSourceKind.OwnerMod, secondId, "1.0", secondOwnerRoot, "owner:" + secondId,
                3, Array.Empty<BridgeLoadedModuleRecord>());
            BridgeAdapterCatalog.IndexSynchronouslyForTests(new[] { ownerId, secondId },
                new[] { ownerSource, secondSource });
            Check(!BridgeAdapterCatalog.Commands.Any(item =>
                string.Equals(item.Name, conflictAdapter, StringComparison.OrdinalIgnoreCase)),
                "conflicting generation was selected");
            Check(BridgeAdapterCatalog.Health().Warnings.Any(value => value.Contains("conflicting immutable bindings")),
                "conflicting generation was not diagnosed");

            string collisionAdapterA = "COLLISION_A_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string collisionAdapterB = "COLLISION_B_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            WriteGeneration(ownerDirectory, bytes, identity, hash, "1", "2026-07-04T00:00:00Z", "OWNER_COLLISION",
                1, 10, adapterId: collisionAdapterA.ToLowerInvariant(), requiredPackageId: ownerId);
            WriteGeneration(secondDirectory, bytes, identity, hash, "1", "2026-07-04T00:00:00Z", "OWNER_COLLISION",
                1, 10, adapterId: collisionAdapterB.ToLowerInvariant(), requiredPackageId: secondId);
            BridgeAdapterCatalog.IndexSynchronouslyForTests(new[] { ownerId, secondId },
                new[] { ownerSource, secondSource });
            Check(BridgeAdapterCatalog.Health().Warnings.Any(value => value.Contains("command collision OWNER_COLLISION")),
                "owner command collision was not diagnosed");

            string raceOldRoot = Path.Combine(root, "RaceOldOwner");
            string raceNewRoot = Path.Combine(root, "RaceNewOwner");
            string raceOldDirectory = Path.Combine(raceOldRoot, "DevTools", "BridgeAdapters");
            string raceNewDirectory = Path.Combine(raceNewRoot, "DevTools", "BridgeAdapters");
            Directory.CreateDirectory(raceOldDirectory);
            Directory.CreateDirectory(raceNewDirectory);
            string oldCommand = "RACE_OLD_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string newCommand = "RACE_NEW_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string raceOldId = "race.old." + Guid.NewGuid().ToString("N");
            string raceNewId = "race.new." + Guid.NewGuid().ToString("N");
            WriteGeneration(raceOldDirectory, bytes, identity, hash, "1", "2026-07-05T00:00:00Z", oldCommand,
                1, 10, adapterId: "race-old-" + raceOldId, requiredPackageId: raceOldId);
            WriteGeneration(raceNewDirectory, bytes, identity, hash, "2", "2026-07-06T00:00:00Z", newCommand,
                1, 10, adapterId: "race-new-" + raceNewId, requiredPackageId: raceNewId);
            BridgeAdapterSourceRecord oldRaceSource = new BridgeAdapterSourceRecord(
                BridgeAdapterSourceKind.OwnerMod, raceOldId, "1.0", raceOldRoot, "owner:" + raceOldId,
                4, Array.Empty<BridgeLoadedModuleRecord>());
            BridgeAdapterSourceRecord newRaceSource = new BridgeAdapterSourceRecord(
                BridgeAdapterSourceKind.OwnerMod, raceNewId, "1.0", raceNewRoot, "owner:" + raceNewId,
                5, Array.Empty<BridgeLoadedModuleRecord>());
            BridgeAdapterCatalog.IndexAsynchronouslyForTests(new[] { raceOldId }, new[] { oldRaceSource }, 250);
            BridgeAdapterCatalog.IndexAsynchronouslyForTests(new[] { raceNewId }, new[] { newRaceSource }, 0);
            DateTime waitUntil = DateTime.UtcNow.AddSeconds(5);
            while (BridgeAdapterCatalog.Indexing && DateTime.UtcNow < waitUntil) Thread.Sleep(10);
            Check(BridgeAdapterCatalog.Commands.Any(item =>
                string.Equals(item.Name, newCommand, StringComparison.OrdinalIgnoreCase)),
                "new adapter index did not commit");
            Check(!BridgeAdapterCatalog.Commands.Any(item =>
                string.Equals(item.Name, oldCommand, StringComparison.OrdinalIgnoreCase)),
                "stale adapter index replaced the newer result");
        }
        finally
        {
            try { RestoreFixtureAdapterCatalog(); } catch { }
            try { Directory.Delete(root, true); } catch { }
        }
    }

    private static void OwnerPackagedAdapterIntegration(string encodedOwners)
    {
        List<BridgeAdapterSourceRecord> sources = new List<BridgeAdapterSourceRecord>();
        List<string> packages = new List<string>();
        string[] entries = encodedOwners.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        long sourceGeneration = 1;
        foreach (string entry in entries)
        {
            string[] parts = entry.Split('|');
            Check(parts.Length == 3, "owner integration entry must contain package, root, and adapter ID: " + entry);
            string packageId = parts[0];
            string root = Path.GetFullPath(parts[1]);
            string expectedAdapterId = parts[2];
            string directory = Path.Combine(root, "DevTools", "BridgeAdapters");
            string[] manifests = Directory.Exists(directory)
                ? Directory.GetFiles(directory, "*.manifest.json", SearchOption.TopDirectoryOnly)
                : Array.Empty<string>();
            Check(manifests.Length == 1, packageId + " must publish exactly one current manifest");
            AdapterManifest manifest = ReadManifest(manifests[0]);
            Equal(expectedAdapterId, manifest.adapterId, packageId + " adapter ID");
            Check(manifest.requiredPackageIds != null && manifest.requiredPackageIds.Contains(packageId),
                packageId + " owner package declaration");
            packages.Add(packageId);
            List<BridgeLoadedModuleRecord> modules = new List<BridgeLoadedModuleRecord>();
            if (string.Equals(manifest.assemblySource, "loaded", StringComparison.OrdinalIgnoreCase))
            {
                Equal(packageId, manifest.modulePackageId, packageId + " loaded module package");
                string relative = (manifest.moduleRelativePath ?? string.Empty).Replace('/', Path.DirectorySeparatorChar);
                string modulePath = Path.GetFullPath(Path.Combine(root, relative));
                Check(File.Exists(modulePath), packageId + " loaded module exists");
                AssemblyName assemblyName = AssemblyName.GetAssemblyName(modulePath);
                Guid mvid = Assembly.ReflectionOnlyLoadFrom(modulePath).ManifestModule.ModuleVersionId;
                string hash = Sha256(File.ReadAllBytes(modulePath));
                Equal(assemblyName.FullName, manifest.assemblyIdentity, packageId + " loaded module identity");
                Equal(mvid.ToString("D"), manifest.moduleMvid, packageId + " loaded module MVID");
                Equal(hash, manifest.contentHash, packageId + " loaded module hash");
                modules.Add(new BridgeLoadedModuleRecord(packageId, manifest.moduleRelativePath, modulePath,
                    assemblyName.FullName, mvid, new FileInfo(modulePath).Length));
            }
            sources.Add(new BridgeAdapterSourceRecord(BridgeAdapterSourceKind.OwnerMod, packageId,
                manifest.version, root, "owner:" + packageId, sourceGeneration++, modules));
        }

        try
        {
            BridgeAdapterCatalog.IndexSynchronouslyForTests(packages, sources);
            foreach (BridgeAdapterSourceRecord source in sources)
            {
                string manifestPath = Directory.GetFiles(source.DirectoryPath, "*.manifest.json",
                    SearchOption.TopDirectoryOnly).Single();
                AdapterManifest manifest = ReadManifest(manifestPath);
                Check(BridgeAdapterCatalog.Health().Lines.Any(line =>
                    line.Contains("sourcePackage:" + source.PackageId) &&
                    line.Contains("sourceKind:OwnerMod")),
                    source.PackageId + " provenance health");
                IEnumerable<AdapterCommandManifest> commands = manifest.commands ??
                    new List<AdapterCommandManifest>();
                foreach (AdapterCommandManifest command in commands)
                    Check(BridgeAdapterCatalog.Commands.Any(item =>
                        string.Equals(item.Name, command.name, StringComparison.OrdinalIgnoreCase)),
                        source.PackageId + " command " + command.name);
            }

            BridgeAdapterSourceRecord disabledSource = sources[0];
            string disabledManifestPath = Directory.GetFiles(disabledSource.DirectoryPath,
                "*.manifest.json", SearchOption.TopDirectoryOnly).Single();
            AdapterManifest disabledManifest = ReadManifest(disabledManifestPath);
            string disabledCommand = (disabledManifest.commands ?? new List<AdapterCommandManifest>())
                .Select(command => command.name).FirstOrDefault();
            List<BridgeAdapterSourceRecord> enabledAfterDisable = sources
                .Where(source => !string.Equals(source.PackageId, disabledSource.PackageId,
                    StringComparison.OrdinalIgnoreCase)).ToList();
            List<string> packagesAfterDisable = packages
                .Where(package => !string.Equals(package, disabledSource.PackageId,
                    StringComparison.OrdinalIgnoreCase)).ToList();
            BridgeAdapterCatalog.IndexSynchronouslyForTests(packagesAfterDisable, enabledAfterDisable);
            Check(!BridgeAdapterCatalog.Commands.Any(item =>
                string.Equals(item.Name, disabledCommand, StringComparison.OrdinalIgnoreCase)),
                disabledSource.PackageId + " disabled owner remained indexed");
        }
        finally
        {
            RestoreFixtureAdapterCatalog();
        }
    }

    private static void SlowLegacyAdapterCircuitBreaker()
    {
        string root = Path.Combine(Path.GetTempPath(), "RimWorldDevBridgeLegacy-" + Guid.NewGuid().ToString("N"));
        string adapters = Path.Combine(root, "DevTools", "HotAdapters");
        Directory.CreateDirectory(adapters);
        try
        {
            string built = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BridgeFixtureAdapter.dll");
            if (!File.Exists(built))
                built = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "..", "..", "..", "FixtureAdapter", "bin", "Release", "net472", "BridgeFixtureAdapter.dll"));
            byte[] bytes = File.ReadAllBytes(built);
            string identity = AssemblyName.GetAssemblyName(built).FullName;
            WriteGeneration(adapters, bytes, identity, Sha256(bytes), "legacy-slow", "2026-06-01T00:00:00Z",
                "LEGACY_SLOW", 1, 10, adapterId: "legacy-slow",
                providerType: "BridgeFixtureAdapter.LegacySlowProvider");
            BridgePaths.Initialize(root);
            BridgeAdapterCatalog.IndexSynchronouslyForTests(Array.Empty<string>());
            BridgeRequest request = Request("legacy-slow", "s");
            request.Command = "LEGACY_SLOW";
            Check(BridgeAdapterCatalog.Prepare(request) == null, "legacy slow prepare");
            BridgeResult first = BridgeAdapterCatalog.Execute(new BridgeExecutionContext(request, null, () => false));
            Check(first.NonCooperativeExecution, "legacy execution was not marked non-cooperative");
            Check(first.Warnings.Any(value => value.Contains("non-cooperative")), "legacy contract warning missing");
            Check(first.ExecutionMs >= 250d, "legacy elapsed time was not measured");

            BridgeRequest second = Request("legacy-slow-2", "s");
            second.Command = "LEGACY_SLOW";
            Equal(BridgeStatus.UNAVAILABLE,
                BridgeAdapterCatalog.Execute(new BridgeExecutionContext(second, null, () => false)).Status,
                "serious legacy overrun did not open the circuit");
        }
        finally
        {
            BridgePaths.Initialize(HarnessUserRoot);
            try { Directory.Delete(root, true); } catch { }
        }
    }

    private static void ManifestGenerationReuseRejected()
    {
        string root = Path.Combine(Path.GetTempPath(), "RimWorldDevBridgeReuse-" + Guid.NewGuid().ToString("N"));
        string adapters = Path.Combine(root, "DevTools", "HotAdapters");
        Directory.CreateDirectory(adapters);
        try
        {
            string built = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BridgeFixtureAdapter.dll");
            if (!File.Exists(built))
                built = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "..", "..", "..", "FixtureAdapter", "bin", "Release", "net472", "BridgeFixtureAdapter.dll"));
            byte[] bytes = File.ReadAllBytes(built);
            string identity = AssemblyName.GetAssemblyName(built).FullName;
            string hash = Sha256(bytes);
            WriteGeneration(adapters, bytes, identity, hash, "same", "2026-05-01T00:00:00Z", "FIXTURE_ECHO", 1, 10);
            BridgePaths.Initialize(root);
            BridgeAdapterCatalog.IndexSynchronouslyForTests(Array.Empty<string>());
            BridgeRequest initial = Request("fixture-initial", "s");
            initial.Command = "FIXTURE_ECHO";
            Check(BridgeAdapterCatalog.Prepare(initial) == null, "initial adapter prepare failed");
            Equal(BridgeStatus.OK,
                BridgeAdapterCatalog.Execute(new BridgeExecutionContext(initial, null, () => false)).Status,
                "initial provider did not execute");

            File.Delete(Path.Combine(adapters, "fixture.same.manifest.json"));
            WriteGeneration(adapters, bytes, identity, hash, "same", "2026-05-01T00:00:00Z", "FIXTURE_ECHO",
                1, 10, commandMode: "PersistentMutation");
            BridgeAdapterCatalog.IndexSynchronouslyForTests(Array.Empty<string>());
            Check(BridgeAdapterCatalog.Describe("FIXTURE_ECHO") == null,
                "changed same-generation command contract remained active");
            BridgeResult health = BridgeAdapterCatalog.Health();
            Check(health.Warnings.Any(item => item.Contains("publish a new generation")),
                "changed generation was not reported");
            Check(health.Lines.Any(item => item.Contains("changed without a new generation")),
                "loaded generation was not retained in health output");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    private static void MissingFeaturePrerequisiteBlocked()
    {
        string path = WritePendingSuite("missing-adapter", "<FeatureTestSuite id=\"missing-adapter\" " +
            "mod=\"Fixture\" feature=\"Blocked\" requiredAdapters=\"not-installed\">" +
            "<Test name=\"blocked\"><Action><Call id=\"action\" command=\"MISSING_COMMAND\" />" +
            "</Action></Test></FeatureTestSuite>");
        try
        {
            BridgeRequest request = Request("blocked", "s");
            request.Command = "RUN_FEATURE_TESTS";
            request.AllowExpensive = true;
            request.RuntimeProvenanceVerified = true;
            BridgeCommandDescriptor descriptor = BridgeFeatureTests.Describe(request);
            request.Mode = descriptor.Mode;
            request.Cost = descriptor.Cost;
            Check(BridgeFeatureTests.Prepare(request) == null, "blocked plan failed preparation");
            BridgeResult result = BridgeFeatureTests.Execute(new BridgeExecutionContext(request, null, () => false));
            Equal(BridgeStatus.BLOCKED, result.Status, "missing adapter status");
            Check(File.Exists(path), "blocked suite did not remain pending");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private static void TypedFeatureAssertions()
    {
        string path = WritePendingSuite("typed-assertions", "<FeatureTestSuite id=\"typed-assertions\" " +
            "mod=\"Fixture\" feature=\"Typed\"><Test name=\"typed\" mutation=\"read\">" +
            "<Action><Call id=\"action\" command=\"FIXTURE_ECHO\" argument=\"hello\" /></Action>" +
            "<Assertions><Status step=\"action\" value=\"OK\"/><Schema step=\"action\" value=\"fixture.echo\"/>" +
            "<SchemaVersion step=\"action\" value=\"1\"/><Exact step=\"action\" field=\"value\" value=\"hello\"/>" +
            "<Boolean step=\"action\" field=\"flag\" value=\"true\"/>" +
            "<Member step=\"action\" field=\"members\" value=\"beta\"/><NoException step=\"action\"/>" +
            "</Assertions></Test></FeatureTestSuite>");
        BridgeRequest request = Request("typed", "s");
        request.Command = "RUN_FEATURE_TESTS";
        request.AllowExpensive = true;
        request.RuntimeProvenanceVerified = true;
        BridgeCommandDescriptor descriptor = BridgeFeatureTests.Describe(request);
        request.Mode = descriptor.Mode;
        request.Cost = descriptor.Cost;
        Check(BridgeFeatureTests.Prepare(request) == null, "typed plan failed preparation");
        BridgeResult result = BridgeFeatureTests.Execute(new BridgeExecutionContext(request, null, () => false));
        Equal(BridgeStatus.OK, result.Status, "typed assertion run");
        Check(!File.Exists(path), "passing suite remained pending");
    }

    private static string WritePendingSuite(string name, string xml)
    {
        string directory = Path.Combine(HarnessUserRoot, "FeatureTests", "Pending");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, name + ".xml");
        File.WriteAllText(path, xml);
        return path;
    }

    private static void BatchDerivesWriteMode()
    {
        BridgeRequest request = Request("batch", "s");
        request.Command = "BATCH";
        request.Argument = "STATUS;SET_SPEED:1";
        BridgeCommandDescriptor descriptor = BridgeDispatch.Describe(request);
        Equal(BridgeCommandMode.Reversible, descriptor.Mode, "batch write hidden");
        Equal(BridgeCostClass.Trivial, descriptor.Cost, "batch cost");
        Check(BridgeDispatch.Prepare(request) == null, "batch prepare");
    }

    private static void MacroDerivesWriteMode()
    {
        string root = NewMacroRoot("<BridgeCommands version=\"2\">" +
            "<Command name=\"INNER\"><Call command=\"SET_SPEED\" argument=\"${speed}\" /></Command>" +
            "<Command name=\"OUTER\"><Call command=\"STATUS\" /><Call command=\"INNER\" /></Command>" +
            "<Command name=\"ASSERT_TYPED\"><Call command=\"FIXTURE_ECHO\" argument=\"ok\" />" +
            "<Assert step=\"0\" status=\"OK\" schema=\"fixture.echo\" field=\"value\" equals=\"ok\" />" +
            "</Command>" +
            "<Command name=\"ASSERT_OUTER\"><Call command=\"ASSERT_TYPED\" /></Command>" +
            "</BridgeCommands>");
        try
        {
            BridgeOrchestration.Reload();
            BridgeRequest request = Request("macro", "s");
            request.Command = "OUTER";
            request.Argument = "speed=1";
            BridgeCommandDescriptor descriptor = BridgeDispatch.Describe(request);
            Equal(BridgeCommandMode.Reversible, descriptor.Mode, "macro write hidden");
            Check(BridgeDispatch.Prepare(request) == null, "macro prepare");
            BridgeResult dry = BridgeOrchestration.Execute(new BridgeExecutionContext(new BridgeRequest
            {
                RequestId = "dry", SessionId = "s", Command = "MACRO_DRY_RUN", Argument = "name=OUTER&speed=2",
                EnqueuedUtc = DateTime.UtcNow, DeadlineUtc = DateTime.UtcNow.AddSeconds(5)
            }, null, () => false));
            Equal(BridgeStatus.OK, dry.Status, "dry run");
            Check(dry.Lines.Any(line => line.Contains("SET_SPEED") && line.Contains("argument:2")), "parameter expansion");
            BridgeRequest asserted = Request("assert", "s");
            asserted.Command = "ASSERT_OUTER";
            asserted.AllowExpensive = true;
            BridgeCommandDescriptor assertedDescriptor = BridgeDispatch.Describe(asserted);
            asserted.Mode = assertedDescriptor.Mode;
            asserted.Cost = assertedDescriptor.Cost;
            Check(BridgeDispatch.Prepare(asserted) == null, "assert macro prepare");
            BridgeResult assertedResult = BridgeOrchestration.Execute(new BridgeExecutionContext(asserted, null,
                () => false));
            Equal(BridgeStatus.OK, assertedResult.Status, "typed macro assertion");
            Check(assertedResult.Lines.Any(line => line.Contains("assertion=step:0 status:OK")),
                "typed macro assertion evidence");
        }
        finally { ResetMacroRoot(root); }
    }

    private static void MacroCycleQuarantined()
    {
        string root = NewMacroRoot("<BridgeCommands version=\"2\">" +
            "<Command name=\"A\"><Call command=\"B\" /></Command>" +
            "<Command name=\"B\"><Call command=\"A\" /></Command>" +
            "<Command name=\"VALID\"><Call command=\"STATUS\" /></Command></BridgeCommands>");
        try
        {
            BridgeOrchestration.Reload();
            Check(BridgeOrchestration.Describe("A", string.Empty) == null, "cycle stayed active");
            Check(BridgeOrchestration.Describe("VALID", string.Empty) != null, "valid macro was quarantined");
            BridgeResult status = BridgeOrchestration.Execute(new BridgeExecutionContext(new BridgeRequest
            {
                RequestId = "status", SessionId = "s", Command = "MACRO_STATUS", Argument = string.Empty,
                EnqueuedUtc = DateTime.UtcNow, DeadlineUtc = DateTime.UtcNow.AddSeconds(5)
            }, null, () => false));
            Check(status.Warnings.Any(value => value.Contains("cycle")), "cycle not reported");
        }
        finally { ResetMacroRoot(root); }
    }

    private static string NewMacroRoot(string xml)
    {
        string root = Path.Combine(Path.GetTempPath(), "RimWorldDevBridgeMacros-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        BridgePaths.SetUserRootForTests(root);
        File.WriteAllText(BridgePaths.MacroPath, xml);
        return root;
    }

    private static void ResetMacroRoot(string root)
    {
        BridgePaths.SetUserRootForTests(HarnessUserRoot);
        BridgeOrchestration.Reload();
        try { Directory.Delete(root, true); } catch { }
    }
    private static AdapterManifest ReadManifest(string path)
    {
        using (FileStream stream = File.OpenRead(path))
        {
            return (AdapterManifest)new DataContractJsonSerializer(typeof(AdapterManifest)).ReadObject(stream);
        }
    }

    private static void WriteManifest(string path, AdapterManifest manifest)
    {
        using (FileStream stream = File.Create(path))
        {
            new DataContractJsonSerializer(typeof(AdapterManifest)).WriteObject(stream, manifest);
        }
    }

    private static void RestoreFixtureAdapterCatalog()
    {
        string built = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BridgeFixtureAdapter.dll");
        if (!File.Exists(built))
            built = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "..", "..", "..", "FixtureAdapter", "bin", "Release", "net472", "BridgeFixtureAdapter.dll"));
        byte[] bytes = File.ReadAllBytes(built);
        string adapters = Path.Combine(HarnessUserRoot, "DevTools", "HotAdapters");
        Directory.CreateDirectory(adapters);
        foreach (string existing in Directory.GetFiles(adapters))
            File.Delete(existing);
        WriteGeneration(adapters, bytes, AssemblyName.GetAssemblyName(built).FullName, Sha256(bytes),
            "restore", "2026-01-01T00:00:00Z", "FIXTURE_ECHO", 1, 10);
        BridgePaths.Initialize(HarnessUserRoot);
        BridgeAdapterCatalog.IndexSynchronouslyForTests(Array.Empty<string>());
    }

    private static void WriteGeneration(string directory, byte[] bytes, string identity, string hash,
        string generation, string buildUtc, string command, int protocolMin, int protocolMax,
        string adapterId = "fixture", string providerType = "BridgeFixtureAdapter.FixtureProvider",
        string commandMode = "PureRead", string executionContract = null, string requiredPackageId = null)
    {
        string file = adapterId + "." + generation + ".dll";
        File.WriteAllBytes(Path.Combine(directory, file), bytes);
        AdapterManifest manifest = new AdapterManifest
        {
            manifestVersion = 1,
            adapterId = adapterId,
            displayName = "Fixture",
            version = "1.0.0",
            generation = generation,
            buildUtc = buildUtc,
            assemblyFile = file,
            assemblyIdentity = identity,
            assemblyBytes = bytes.Length,
            contentHash = hash,
            providerType = providerType,
            executionContract = executionContract,
            protocolMin = protocolMin,
            protocolMax = protocolMax,
            commands = new List<AdapterCommandManifest>
            {
                new AdapterCommandManifest
                {
                    name = command,
                    description = "fixture",
                    mode = commandMode,
                    cost = "Trivial",
                    requiresMap = false,
                    argumentSchema = "string",
                    resultSchema = "fixture.echo",
                    schemaVersion = 1,
                    minimumExecutionBudgetMs = 25
                }
            },
            requiredPackageIds = string.IsNullOrWhiteSpace(requiredPackageId)
                ? new List<string>() : new List<string> { requiredPackageId },
            optionalPackageIds = new List<string>(),
            changeSummary = "fixture"
        };
        string path = Path.Combine(directory, adapterId + "." + generation + ".manifest.json");
        using (FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            new DataContractJsonSerializer(typeof(AdapterManifest)).WriteObject(stream, manifest);
    }

    private static void LegacyValidMetric()
    {
        Equal(BridgeStatus.OK, BridgeResult.FromLegacy(new[] { "invalidObjects=0", "valid=True" }).Status,
            "metric misclassified");
    }

    private static string Sha256(byte[] bytes)
    {
        using (SHA256 algorithm = SHA256.Create())
            return string.Concat(algorithm.ComputeHash(bytes).Select(value => value.ToString("X2")));
    }

    private static BridgeQuerySnapshot CreateSnapshot(string session, string command, string scope, int mapId,
        params int[] ids) => CreateSnapshot(session, command, scope, mapId, Rows(ids));

    private static BridgeQuerySnapshot CreateSnapshot(string session, string command, string scope, int mapId,
        IEnumerable<BridgeQuerySnapshotRow> rows)
    {
        List<BridgeQuerySnapshotRow> materialized = rows.ToList();
        Check(BridgeQuerySnapshotStore.TryCreate(session, command, scope, "thingId:asc", mapId,
            materialized.Count, false, materialized, out BridgeQuerySnapshot snapshot,
            out BridgeResult failure), "create snapshot: " +
            (failure == null ? "unknown" : FieldValue(failure, "error")));
        return snapshot;
    }

    private static IEnumerable<BridgeQuerySnapshotRow> Rows(params int[] ids) =>
        (ids ?? new int[0]).Select(id => new BridgeQuerySnapshotRow(id, "id=" + id));

    private static void AssertContext(BridgeSessionContextSnapshot snapshot, string session, string context,
        bool representative, bool leaseActive, string leaseState)
    {
        Equal(session, snapshot.SessionId, "context session");
        Equal(context, snapshot.WriteContext, "context value");
        Equal(representative, snapshot.RepresentativePlayerBehavior, "representative behavior");
        Equal(leaseActive, snapshot.WriteLeaseActive, "lease active");
        Equal(leaseState, snapshot.LeaseState, "lease state");

        BridgeResult[] reports =
        {
            BridgeRuntime.AddSessionContext(BridgeResult.Ok("status"), snapshot),
            BridgeRuntime.AddSessionContext(BridgeResult.Ok("sync"), snapshot),
            BridgeRuntime.AddSessionContext(BridgeResult.Ok("session"), snapshot)
        };
        foreach (BridgeResult report in reports)
        {
            Equal(session, FieldValue(report, "session"), "reported session");
            Equal(context, FieldValue(report, "context"), "reported context");
            Equal(context, FieldValue(report, "writeContext"), "reported write context");
            Equal(representative.ToString().ToLowerInvariant(),
                FieldValue(report, "representativePlayerBehavior"), "reported representative behavior");
            Equal(leaseActive.ToString().ToLowerInvariant(), FieldValue(report, "writeLeaseActive"),
                "reported lease active");
            Equal(leaseState, FieldValue(report, "leaseState"), "reported lease state");
        }
    }

    private static void ExpireAllLeases(BridgeAuthorization authorization)
    {
        FieldInfo leasesField = typeof(BridgeAuthorization).GetField("leases",
            BindingFlags.Instance | BindingFlags.NonPublic);
        object leases = leasesField.GetValue(authorization);
        foreach (object entry in (System.Collections.IEnumerable)leases)
        {
            object lease = entry.GetType().GetProperty("Value").GetValue(entry, null);
            lease.GetType().GetField("ExpiresUtc", BindingFlags.Instance | BindingFlags.NonPublic |
                BindingFlags.Public).SetValue(lease, DateTime.UtcNow.AddSeconds(-1));
        }
    }

    private static void InvokeRotateSession(string prefix)
    {
        MethodInfo rotate = typeof(BridgeRuntime).GetMethod("RotateSession",
            BindingFlags.Static | BindingFlags.NonPublic);
        try { rotate.Invoke(null, new object[] { prefix }); }
        catch (TargetInvocationException exception) { throw exception.InnerException ?? exception; }
    }

    private static string FieldValue(BridgeResult result, string name)
    {
        return result.Data.Single(field => field.Name == name).Value;
    }

    private static string ResultDetails(BridgeResult result)
    {
        return string.Join(",", result.Data.Select(field => field.Name + "=" + field.Value));
    }

    private static BridgeRequest Request(string id, string session) => new BridgeRequest
    {
        RequestId = id,
        SessionId = session,
        Command = "STATUS",
        Argument = string.Empty,
        EnqueuedUtc = DateTime.UtcNow,
        DeadlineUtc = DateTime.UtcNow.AddSeconds(5)
    };

    private static void Run(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("PASS " + name); }
        catch (Exception exception) { failed++; Console.WriteLine("FAIL " + name + ": " + exception); }
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException(message + " expected=" + expected + " actual=" + actual);
    }

    private sealed class QueuedContext : SynchronizationContext
    {
        private readonly Queue<Action> calls = new Queue<Action>();
        public override void Post(SendOrPostCallback callback, object state) => calls.Enqueue(() => callback(state));
        internal void Drain() { while (calls.Count > 0) calls.Dequeue()(); }
    }
}
