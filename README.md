# RimWorld Dev Bridge

RimWorld Dev Bridge is an optional, loopback-only developer bridge for RimWorld 1.6. It provides
bounded diagnostics, read-only queries, owner-mod adapter discovery, cooperative main-thread
execution, and explicit development automation. It does not include RimWorld, Unity, Harmony, or
owner-mod assemblies.

## Installation

Extract the release ZIP into the RimWorld `Mods` directory. Keep `About/About.xml` and
`LoadFolders.xml` unchanged. Harmony is a separate dependency declared by `About.xml`; it is not
redistributed by this repository. The bridge remains usable without participating owner mods, and
owner mods remain usable without Dev Bridge.

## Security

The transport is loopback-only and dormant until an explicit wake event. The remote-mutation
setting is disabled by default. A client label such as `sandbox` is intent, not proof. Mutation
requires the setting, visible in-game confirmation for the current game/save, an agent-owned
short-lived lease, authentication, validation, deadline, and idempotency checks. Confirmation warns
that remote tools may modify or destroy game state and can be revoked in-game. Tokens and lease
secrets are redacted by default.

The server records `gameIdentity` and `saveIdentity` separately. The former identifies the current
in-memory game for this process. The latter is a versioned SHA-256 digest of the server-observed
loaded-save value and is `none` for new or unsaved games. Raw save names/paths and other sensitive
metadata are never exposed; these identities are process/session-scoped, not portable save IDs.

Every connected game is live and non-disposable by default. Use read-only commands first. Only the
human operator may explicitly identify the current game as a disposable sandbox; never infer this
from a client label, command, naming convention, dev mode, or bridge state. The external restart
 coordinator may close a process only after verifying the authorized installation path/hash and
 PID/start identity. Attached or live processes remain untrusted and unclaimable; an unverified or
 unrelated process requires a person or external orchestrator.

Stage 2 uses one coordinator per user, one managed runtime slot, one active mutating workflow, and
bounded concurrent pure-read diagnostics. Durable operations expose explicit pending, authorization,
capacity, running, recovery, terminal, timeout, and cleanup states through `CAPABILITIES` and JSON
responses. Incompatible work queues or returns structured busy capacity; parallel runtime orchestration
is not advertised. A manual or externally owned RimWorld process cannot establish managed ownership.

Stage 3 adds typed bounded diagnostics for capability discovery, screenshots, semantic state
capture/diff, paged logs, targeted Harmony inspection, feature-test discovery/execution, and
runtime/deployment/build/loaded-fingerprint status. Diagnostic output is persisted as opaque
evidence handles under the configured evidence root. Handles are atomic, hashed, redacted, bounded,
and bound to the originating operation and runtime identities; source paths and unrelated user data
are not returned. Feature-test execution remains serialized mutation work with its existing lease,
confirmation, and idempotency requirements.

## Stage 4 Artifact Lifecycle

Stage 4 adds trusted registered-project builds and validated prebuilt artifacts without exposing arbitrary shell execution. Build outputs are operation-isolated, content/provenance-bound, and rejected when source, dirty-source, toolchain, dependency, framework, slot, or output identities change. Deployment stages and verifies exact outputs before atomically publishing a slot-bound manifest, retains rollback metadata, and never overwrites an incompatible active deployment.

Adapter validation, publication, activation selection, reload, and rollback remain bounded operations on the single managed slot. Reuse requires exact profile, configuration, deployment, loaded-assembly, and slot identity. Unsupported reload selects managed replacement. Activation selection refuses to trust or reuse an attached process, while restart may drain and close a freshly verified matching installation process before launching a new provenance-bound instance. Build and deployment evidence reports hashes and stable diagnostics, not credentials or arbitrary paths.

## Stage 5 Registered Verification Workflow

The canonical client and MCP expose the fixed `build-to-verification-v1` workflow. A
single goal drives registered validation, trusted build or prebuilt verification,
serialized capacity, atomic deployment, managed activation, readiness proof, configured
save or registered `.rws` fixture loading, registered feature tests, opaque evidence,
cleanup, and one durable terminal report. Caller-defined workflows and shell commands
are not accepted.

The report distinguishes completed, skipped, denied, failed, and not-run phases. `test_ready`
requires exact process/start/session/lifecycle/slot and deployment/loaded identities,
fresh context, profile/configuration, playing game/map, no known blocking long event,
advancing ticks, and matching save/map identities. A missing fixture is a terminal
`workflow_fixture_not_found` result, never a false success. Capacity or authorization
waits retain no runtime or mutation lease, and reconnect/resume retries only outstanding
phases. The workflow preserves the declared keep-running policy and never claims an
attached process.

## License

Dev Bridge-owned source is released under the MIT License in `LICENSE`. The notice is included in
source distributions and the release package. This license applies only to Dev Bridge-owned work;
it does not grant rights to RimWorld, Unity, Harmony, or participating owner-mod content. Those
dependencies and integrations remain separately owned and subject to their own terms.

## Canonical Client

Run the client from this repository or from the packaged ZIP:

```powershell
pwsh -File .\DevTools\devbridge.ps1 help --json
pwsh -File .\DevTools\devbridge.ps1 discover --json
pwsh -File .\DevTools\devbridge.ps1 wake --json
pwsh -File .\DevTools\devbridge.ps1 context --package-id Lan.RimWorldDevBridge --json
pwsh -File .\DevTools\devbridge.ps1 describe --package-id Lan.RimWorldDevBridge --json
pwsh -File .\DevTools\devbridge.ps1 read --command STATUS --json
pwsh -File .\DevTools\devbridge.ps1 call SYNC --json
pwsh -File .\DevTools\devbridge.ps1 validate --layout auto --json
pwsh -File .\DevTools\devbridge.ps1 restart authorize-sandbox --game-path <path> --user-data-root <existing-root> --mod-configuration managed-test --confirm-disposable-sandbox --json
pwsh -File .\DevTools\devbridge.ps1 restart ensure --readiness bridge --save-policy none --keep-running --json
```

Path resolution priority is explicit argument, documented environment variable, local user
configuration, then bounded platform discovery. Use `--bridge-root` or
`RIMWORLD_DEVBRIDGE_BRIDGE_ROOT` when discovery is insufficient. Use `--agent-id` only when an
explicit identity override is required; otherwise the client persists an opaque identity under
the bridge user-data directory, never in the repository.

The client writes JSON to stdout and diagnostics to stderr. Typical exit codes are 0 for success,
2 for invalid request/client errors, 3 for path/configuration errors, 4 for unavailable or stale
bridge state, and 5 for failed post-restart context handshakes. `Send-RimWorldBridge.ps1` remains a
temporary compatibility wrapper and delegates to `devbridge.ps1`.

`restart ensure` is for explicitly configured, coordinator-owned managed-test processes. It validates
the executable, working directory, existing user-data root, arguments, and `managed-test` mod
configuration, persists the launch profile, and returns a structured ticket/readiness handshake. Run
`restart authorize-sandbox --confirm-disposable-sandbox` once after a human operator has identified that
managed-test profile as disposable. The authorization is stored under the user root and is bound to the
validated executable hash and launch profile; future agents can launch or restart that coordinator-owned
profile without another prompt. Use `restart revoke-sandbox` to remove it. Authorization does not grant
mutation authority or acquire a write lease. Attached or live RimWorld processes are never claimed or
trusted. A freshly verified matching installation may be drained and stopped before replacement; an
unverified or unrelated process returns `attached_live_process_requires_operator` without being touched.

Lease and mutation examples:

```powershell
pwsh -File .\DevTools\devbridge.ps1 lease acquire --context=sandbox --json
pwsh -File .\DevTools\devbridge.ps1 lease inspect --json
pwsh -File .\DevTools\devbridge.ps1 lease renew --lease-token=<token> --json
pwsh -File .\DevTools\devbridge.ps1 lease release --lease-token=<token> --json
pwsh -File .\DevTools\devbridge.ps1 mutate --command=SET_SPEED --idempotency-key=<key> --json
pwsh -File .\DevTools\devbridge.ps1 cancel --request-id=<request-id> --json
```

Mutation commands generate and return an idempotency key when one is omitted. Supply the same key
only for an intentional retry after a fresh context and newly acquired authority.

## Adapters

Owner mods own adapter source, projects, manifests, generation-specific DLLs, tests, and package
validation. They publish current pairs under their own `DevTools/BridgeAdapters` directory. Dev
Bridge discovers those directories only for loaded owner mods, validates metadata off-thread, and
loads code lazily. `DevTools/HotAdapters` is a development/legacy override and is not in the
public package. Adapter-only changes can be published and reloaded; gameplay assemblies, defs,
Harmony patches, serialized types, and core changes require a full restart.

## Build and Test

Portable checks require only PowerShell, Bash, Git, and the checked-in source:

```powershell
pwsh -File .\DevTools\Build-RimWorldDevBridge.ps1 -PortableOnly
```

The full private build requires a local RimWorld 1.6 Managed directory and a compatible
`0Harmony.dll`. Configure them without committing paths:

```powershell
Copy-Item .\Build\devbridge.build.json.example .\Build\devbridge.build.json
pwsh -File .\DevTools\Build-RimWorldDevBridge.ps1
```

Edit only the untracked local configuration, or pass private paths directly. For example, the
configuration values are `rimWorldManagedDir` and `harmonyPath`; they must point to the local
`RimWorldWin64_Data/Managed` directory and `0Harmony.dll` without being committed.

Equivalent environment variables are `RIMWORLD_MANAGED_DIR` and `RIMWORLD_HARMONY_PATH`. The
entrypoint validates Assembly-CSharp, UnityEngine.CoreModule, and 0Harmony identities before
building. It then builds the core, coordinator, and harness, runs the harness, source invariants, and
the coordinator-owned launch/ensure safety test, creates the release package, and runs package smoke
validation.

The private build never downloads or uploads proprietary dependencies. Portable CI runs
`DevTools/Test-Portable.ps1` and Bash syntax checks; a self-hosted/private runner with locally
supplied paths is required for the full mod build.

## Packaging

```powershell
pwsh -File .\DevTools\Package-RimWorldDevBridge.ps1 -Build -OutputDirectory .\Release
pwsh -File .\DevTools\Test-RimWorldDevBridgePackageSmoke.ps1 `
  -ArtifactPath .\Release\RimWorldDevBridge-2.2.0.zip
```

The package verifier checks exact declared entries, raw ZIP paths, core identity and hash,
forbidden artifacts, manifest declarations, and absence of external adapters. Generated output is
ignored and must not be committed.

## Optional Codex MCP Adapter

The repository includes an optional external local MCP server for Codex. It is not
embedded in RimWorld and does not replace the canonical client or coordinator:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\DevTools\Build-RimWorldDevBridgeMcpServer.ps1 `
  -OutputDirectory .\McpServerArtifact -RuntimeIdentifier win-x64
```

Use `DevTools/MCP_SERVER.md` for verified `codex mcp add`, `codex mcp list`, `/mcp`,
project `.codex/config.toml`, enable/disable/remove, and per-tool approval examples.
The optional server uses local STDIO only, requires no public endpoint or API key, and
invokes only `DevTools/devbridge.ps1`. It exposes status, context, pure reads, managed
restart, owner validation, and human-review tools; it intentionally exposes no gameplay
mutation. MCP stdout is protocol-only and stderr is sanitized diagnostics. A real Codex
or MCP Inspector test is unrun unless those tools and a managed instance are available.

## Troubleshooting

`status_unavailable` or `bridge_not_active` means the process is absent, dormant, stale, or the
bridge root/user root is wrong. It is recoverable for an authorized managed-test profile: the
client wakes first, then uses bounded coordinator-owned replacement attempts and refreshes context
before retrying a safe read. A dead coordinator-owned PID is stale ownership, never `USER_RESTART_REQUIRED`.
`restart_coordinator_stale` means a coordinator built from a different validated binary owns the
configured coordinator root; the client replaces only that coordinator process, never an attached game.
`USER_RESTART_REQUIRED` is a legacy compatibility value, not a policy block for a verified matching installation. The coordinator enters a persisted drain, graceful-shutdown, and forced-shutdown sequence for verified matching processes; only genuine OS or infrastructure failure blocks replacement. Managed launch failures report bounded states such as
`managed_process_exited_before_ready`, `managed_launch_retrying`, `managed_launch_failed`,
`bridge_handshake_timeout`, and `launch_profile_invalid`. `restart ensure` requires an existing user-data
root and an explicit game path; it does not scan arbitrary installations.
Runtime responses use `activationState=inactive|activation_in_progress|ready|failed` and
`waitFor=none|bridge|game|map`, together with `recoverable`, `requiredAction`, `keepRunning`,
`retrySafe`, `operatorActionRequired`, and `nextAction`. The canonical attached reason is
`attached_live_process_requires_operator`; the canonical successful activation reason is
`bridge_ready` with phase `READY`. Legacy attached and `BRIDGE_READY` spellings are aliases only.
Automatic activation is restricted to unambiguously read-only operations: `discover`, `context`,
`describe`, `read`, `repo context`, and `lease inspect`. Generic `call`, `mutate`, `cancel`, lease
acquire/renew/release, and adapter reload return actionable state without automatic activation or
stale-lease reuse.
Lifecycle callbacks are bounded/coalesced to the newest sequence and expose
`lifecyclePending`, `lifecycleCoalesced`, and `lifecycleDroppedStale` in scheduler metrics. Compatible
pure reads may run concurrently; restart, save/load, adapter reload, stateful setup, mutation, and
lease writes use a fair serialized runtime lane.
Restart coalescing is postcondition-aware: readiness, save policy, requested assembly/build identity,
restart reason, PID/session/lifecycle generation, and progress deadlines are checked. Requests that
require a new process or assembly cannot complete with the prior PID/session. A stale
`WAITING_FOR_GAME` cycle is watchdogged, safely superseded when authorized, and its waiters follow the
replacement cycle.

For work that genuinely needs a person, use the durable queue:
`review request|list|get|resolve|cancel|wait|checkpoint|resume`. Tickets are redacted and atomically
persisted under the user root, deduplicated, and retain exact resume operations. After the default
60-second response window, the client checkpoints as `READY_AWAITING_HUMAN`, releases resources, and
ends successfully awaiting input. Review and approval never authorize mutation, attached-process
control, or a write lease.

## Durable Runtime Goals

State a runtime objective once and let the canonical client drive safe authorized work:

```powershell
& ".\DevTools\devbridge.ps1" goal ensure --goal-id wildlife-map --desired-state map --timeout-ms 300000 --json
& ".\DevTools\devbridge.ps1" goal wait --goal-id wildlife-map --timeout-ms 120000 --json
```

Supported postconditions are `bridge`, `map`, and `test_ready`. Goal files are atomically persisted
under the existing user root and include progress, PID/session/lifecycle/build identity, context
freshness, retry safety, and resource-release state. Concurrent callers follow one goal operation;
stale progress is bounded and resumable. `goal checkpoint` and `goal cancel` release client resources,
and `goal resume` does not repeat completed work. Goals never authorize mutation, confirm an in-game
warning, acquire a write lease, or claim an attached process.
`RimWorldManagedDir is not configured` or a missing assembly error means the private dependency
inputs are absent; do not copy those files into this repository. A fingerprint, boot, session, or
transport mismatch requires discarding cached context, leases, cursors, and handles.

## Limitations

RimWorld/Unity work remains serialized on RimWorld's main thread. Legacy synchronous adapters cannot
be preempted and are measured and circuit-broken after serious overruns. A component inside RimWorld
cannot survive process exit; restart coordination is external and cannot revive an ended Codex run.

See `BRIDGE_HANDOFF.md`, `AGENTS.md`, and `DevTools/DEVBRIDGE_AGENT.md` for the operational workflow.

## Multi-Agent Runtime Isolation

The bridge distinguishes logical agents, stable client instances, connection sessions,
request correlations, and shared-operation participants. Generated client-instance IDs
are persisted outside the RimWorld user root for reconnect and quota accounting. These
identities are sanitized metadata only and never bypass authentication, confirmation,
leases, coordinator ownership, or quotas.

Durable activation/restart/readiness/save-load/reload/deployment/verification operations
coalesce compatible participants using a canonical compatibility key. Different goal or
correlation IDs can join; different profiles, builds, mod/load orders, configuration,
save/map targets, lifecycle or replacement requirements cannot. Results expose operation,
slot, deployment, artifact, loaded assembly, process, lifecycle, progress, capacity, and
keep-running fields. Detach and cancellation affect only the caller's participation.

Managed slots isolate profile, user/config/mod, save, log, IPC, coordinator, evidence,
resource, and deployment paths. Compatible work shares a slot and incompatible work is
queued fairly or isolated under a global process cap. Attached/manual processes are never claimed, reused, mutated through, or accepted as evidence; a verified matching installation process may be drained and terminated without managed-launch provenance. Deployments are atomic and fingerprint-bound; wrong-agent provenance,
modified outputs, stale ownership, PID reuse, and loaded-assembly mismatches are rejected.

For recovery, preserve `operationId`, `compatibilityKey`, `participantId`,
`runtimeSlotId`, process start identity, session, lifecycle generation, and progress
sequence. `capacityState`, `recoverable`, `retrySafe`, `nextAction`, and `keepRunning`
are authoritative guidance. Do not relaunch on a stale observation or treat
`attached_live_process_requires_operator` as an automatic-retry state.
