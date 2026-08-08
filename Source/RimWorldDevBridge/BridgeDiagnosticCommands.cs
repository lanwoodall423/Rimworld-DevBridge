namespace RimWorldDevBridge
{
    // Keeps the stable command table and dispatch contract separate from query implementations.
    internal static class BridgeDiagnosticCommands
    {
        internal static void Register(BridgeDiagnostics.RegisterCommand register)
        {
            register("PAWNS", "Stable paged pawn summaries.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, true, "filter,limit,cursor,fields");
            register("PAWN", "Inspect one session/map-scoped pawn reference.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, true, "[session:map:]thingId");
            register("THINGS", "Stable paged thing summaries.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, true, "filter,limit,cursor,fields");
            register("THING", "Inspect one session/map-scoped thing reference.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, true, "[session:map:]thingId");
            register("DEFS", "Stable paged definition summaries.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, false, "kind,filter,limit,cursor,fields");
            register("COMPONENTS", "Stable paged map, game, and world component types.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, false, "scope,filter,limit,cursor");
            register("COMPONENT", "Inspect bounded primitive fields on one component.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, false, "scope:index|type-filter");
            register("JOBS", "Stable paged active pawn jobs.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, true, "filter,limit,cursor");
            register("DESIGNATIONS", "Stable paged map designations.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, true, "filter,limit,cursor");
            register("SELECTED", "Inspect current selection without generic reflection.", BridgeCommandMode.PureRead,
                BridgeCostClass.Trivial, false, "none");
            register("UI_STATE", "Current windows, rectangles, resolution, scale, and clipping flags.",
                BridgeCommandMode.PureRead, BridgeCostClass.Normal, false, "limit,cursor");
            register("SELECT", "Select and focus one thing by scoped reference.", BridgeCommandMode.UiOnly,
                BridgeCostClass.Trivial, true, "[session:map:]thingId");
            register("JUMP", "Jump to a bounded current-map cell.", BridgeCommandMode.UiOnly,
                BridgeCostClass.Trivial, true, "x,z");
            register("SCREENSHOT", "Write a full-screen PNG under bridge user data.", BridgeCommandMode.PureRead,
                BridgeCostClass.Expensive, false, "name");
            register("SCREENSHOT_REGION", "Write a bounded screen region PNG under bridge user data.",
                BridgeCommandMode.PureRead, BridgeCostClass.Expensive, false,
                "x=<px>&y=<bottom-px>&width=<px>&height=<px>&name=<name>");
            register("REFRESH_CELL", "Mark one map cell mesh dirty for a narrow visual refresh.",
                BridgeCommandMode.Reversible, BridgeCostClass.Trivial, true, "x,z");
            register("LOG_DELTA", "Stable paged RimWorld log messages.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, false, "filter,limit,cursor");
            register("DEF_ERRORS", "Definition/configuration errors from the bounded log queue.",
                BridgeCommandMode.PureRead, BridgeCostClass.Normal, false, "filter,limit,cursor");
            register("PATCH_ERRORS", "Harmony/patch errors from the bounded log queue.", BridgeCommandMode.PureRead,
                BridgeCostClass.Normal, false, "filter,limit,cursor");
            register("HARMONY_PATCHES", "Paged Harmony ownership for filtered patched methods.",
                BridgeCommandMode.PureRead, BridgeCostClass.Expensive, false, "filter,limit,cursor");
            register("COMPATIBILITY_REPORT", "Loaded packages, bridge protocol, adapters, and error counts.",
                BridgeCommandMode.PureRead, BridgeCostClass.Normal, false, "none");
            register("CAPTURE_STATE", "Write a bounded semantic game-state capture outside live memory.",
                BridgeCommandMode.PureRead, BridgeCostClass.Expensive, false, "name");
            register("DIFF_STATE", "Compare two stored semantic captures.", BridgeCommandMode.PureRead,
                BridgeCostClass.Expensive, false, "before=<name>&after=<name>&limit=<n>");
            register("EVENTS", "Paged bridge lifecycle and command events.", BridgeCommandMode.PureRead,
                BridgeCostClass.Trivial, false, "filter,limit,cursor");
            register("PERFORMANCE", "On-demand process, GC, scheduler, and bridge-resource metrics.",
                BridgeCommandMode.PureRead, BridgeCostClass.Trivial, false, "none");
            register("BENCHMARK", "Bounded repeated current-map summary benchmark.", BridgeCommandMode.PureRead,
                BridgeCostClass.Expensive, true, "iterations=1..100");
            register("SAVE_GAME", "Save the current game to an explicit development copy.",
                BridgeCommandMode.PersistentMutation, BridgeCostClass.Expensive, false, "name");
            register("LOAD_GAME", "Load an explicit development save and rotate the bridge session.",
                BridgeCommandMode.PotentiallyDestructive, BridgeCostClass.Simulation, false, "name");
        }

        internal static BridgeResult Execute(BridgeExecutionContext context)
        {
            BridgeResult result;
            switch (context.Request.Command)
            {
                case "PAWNS": result = BridgeDiagnostics.Pawns(context); break;
                case "PAWN": result = BridgeDiagnostics.Pawn(context); break;
                case "THINGS": result = BridgeDiagnostics.Things(context); break;
                case "THING": result = BridgeDiagnostics.Thing(context); break;
                case "DEFS": result = BridgeDiagnostics.Defs(context); break;
                case "COMPONENTS": result = BridgeDiagnostics.Components(context); break;
                case "COMPONENT": result = BridgeDiagnostics.Component(context); break;
                case "JOBS": result = BridgeDiagnostics.Jobs(context); break;
                case "DESIGNATIONS": result = BridgeDiagnostics.Designations(context); break;
                case "SELECTED": result = BridgeDiagnostics.Selected(); break;
                case "UI_STATE": result = BridgeDiagnostics.UiState(context); break;
                case "SELECT": result = BridgeDiagnostics.Select(context); break;
                case "JUMP": result = BridgeDiagnostics.Jump(context); break;
                case "SCREENSHOT": result = BridgeDiagnostics.Screenshot(context); break;
                case "SCREENSHOT_REGION": result = BridgeDiagnostics.ScreenshotRegion(context); break;
                case "REFRESH_CELL": result = BridgeDiagnostics.RefreshCell(context); break;
                case "LOG_DELTA": result = BridgeDiagnostics.Logs(context, null); break;
                case "DEF_ERRORS": result = BridgeDiagnostics.Logs(context, "def"); break;
                case "PATCH_ERRORS": result = BridgeDiagnostics.Logs(context, "patch"); break;
                case "HARMONY_PATCHES": result = BridgeDiagnostics.HarmonyPatches(context); break;
                case "COMPATIBILITY_REPORT": result = BridgeDiagnostics.CompatibilityReport(); break;
                case "CAPTURE_STATE": result = BridgeDiagnostics.CaptureState(context); break;
                case "DIFF_STATE": result = context.Request.PreparedPayload as BridgeResult ??
                    BridgeDiagnostics.DiffState(context.Request);
                    break;
                case "EVENTS": result = BridgeEventJournal.Report(context.Request); break;
                case "PERFORMANCE": result = BridgeDiagnostics.Performance(); break;
                case "BENCHMARK": result = BridgeDiagnostics.Benchmark(context); break;
                case "SAVE_GAME": result = BridgeDiagnostics.SaveGame(context.Request.Argument); break;
                case "LOAD_GAME": result = BridgeDiagnostics.LoadGame(context.Request.Argument); break;
                default: return null;
            }
            return BridgeEvidenceIntegration.Attach(context, result);
        }

        internal static BridgeResult Prepare(BridgeRequest request)
        {
            if (request?.Command != "DIFF_STATE") return null;
            BridgeResult result = BridgeDiagnostics.DiffState(request);
            if (!result.IsSuccess) return result;
            request.PreparedPayload = result;
            return null;
        }
    }
}
