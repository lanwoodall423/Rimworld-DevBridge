using System;

namespace RimWorldDevBridge
{
    public enum BridgeManagedShutdownPhase
    {
        Idle,
        Draining,
        GracefulShutdown,
        ForcedShutdown,
        Complete,
        InfrastructureFailure
    }

    public sealed class BridgeManagedProcessTarget
    {
        public int Pid;
        public string ProcessStartIdentity;
        public string ExecutablePath;
        public string ExecutableFingerprint;

        public string StableValue
        {
            get
            {
                return string.Join("|", Pid.ToString(), ProcessStartIdentity ?? string.Empty,
                    ExecutablePath ?? string.Empty, ExecutableFingerprint ?? string.Empty);
            }
        }

        public static bool MatchesInstallation(BridgeManagedProcessTarget target,
            string executablePath, string executableFingerprint)
        {
            return target != null && target.Pid > 0 && !string.IsNullOrWhiteSpace(target.ProcessStartIdentity) &&
                string.Equals(NormalizePath(target.ExecutablePath), NormalizePath(executablePath),
                    StringComparison.OrdinalIgnoreCase) &&
                string.Equals(target.ExecutableFingerprint ?? string.Empty, executableFingerprint ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase);
        }

        public static bool SameProcess(BridgeManagedProcessTarget first, BridgeManagedProcessTarget second)
        {
            return first != null && second != null && first.Pid == second.Pid &&
                string.Equals(first.ProcessStartIdentity, second.ProcessStartIdentity, StringComparison.Ordinal) &&
                string.Equals(NormalizePath(first.ExecutablePath), NormalizePath(second.ExecutablePath),
                    StringComparison.OrdinalIgnoreCase) &&
                string.Equals(first.ExecutableFingerprint ?? string.Empty, second.ExecutableFingerprint ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizePath(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            try { return System.IO.Path.GetFullPath(value).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar); }
            catch { return string.Empty; }
        }
    }

    public sealed class BridgeManagedShutdownStateMachine
    {
        public BridgeManagedShutdownPhase Phase { get; private set; }
        public DateTime DrainDeadlineUtc { get; private set; }
        public DateTime GracefulDeadlineUtc { get; private set; }
        public int GracefulTimeoutMs { get; private set; }
        public bool AllowsNewTests { get { return Phase == BridgeManagedShutdownPhase.Idle; } }

        public BridgeManagedShutdownStateMachine()
        {
            Phase = BridgeManagedShutdownPhase.Idle;
        }

        public void Begin(DateTime nowUtc, int drainTimeoutMs, int gracefulTimeoutMs)
        {
            DrainDeadlineUtc = nowUtc.AddMilliseconds(Math.Max(1, drainTimeoutMs));
            GracefulTimeoutMs = Math.Max(1, gracefulTimeoutMs);
            GracefulDeadlineUtc = default(DateTime);
            Phase = BridgeManagedShutdownPhase.Draining;
        }

        public BridgeManagedShutdownPhase Observe(DateTime nowUtc, bool authoritativeTestsActive,
            bool matchingProcessesRemain, bool gracefulShutdownComplete, bool forceShutdownComplete)
        {
            if (Phase == BridgeManagedShutdownPhase.Complete ||
                Phase == BridgeManagedShutdownPhase.InfrastructureFailure) return Phase;
            if (!matchingProcessesRemain)
            {
                Phase = BridgeManagedShutdownPhase.Complete;
                return Phase;
            }
            if (Phase == BridgeManagedShutdownPhase.Draining)
            {
                if (authoritativeTestsActive && nowUtc < DrainDeadlineUtc) return Phase;
                GracefulDeadlineUtc = nowUtc.AddMilliseconds(GracefulTimeoutMs);
                Phase = BridgeManagedShutdownPhase.GracefulShutdown;
                return Phase;
            }
            if (Phase == BridgeManagedShutdownPhase.GracefulShutdown)
            {
                if (gracefulShutdownComplete)
                {
                    Phase = BridgeManagedShutdownPhase.Complete;
                    return Phase;
                }
                if (nowUtc < GracefulDeadlineUtc) return Phase;
                Phase = BridgeManagedShutdownPhase.ForcedShutdown;
                return Phase;
            }
            if (Phase == BridgeManagedShutdownPhase.ForcedShutdown)
            {
                Phase = forceShutdownComplete ? BridgeManagedShutdownPhase.Complete :
                    BridgeManagedShutdownPhase.InfrastructureFailure;
            }
            return Phase;
        }
    }
}
