using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RimWorldDevBridge
{
    [DataContract]
    public sealed class BridgeEvidenceHandle
    {
        [DataMember(Order = 1)] public string EvidenceId { get; set; }
        [DataMember(Order = 2)] public string EvidenceKind { get; set; }
        [DataMember(Order = 3)] public string OperationId { get; set; }
        [DataMember(Order = 4)] public string RuntimeSlotId { get; set; }
        [DataMember(Order = 5)] public int ProcessId { get; set; }
        [DataMember(Order = 6)] public string ProcessStartIdentity { get; set; }
        [DataMember(Order = 7)] public string SessionId { get; set; }
        [DataMember(Order = 8)] public long LifecycleGeneration { get; set; }
        [DataMember(Order = 9)] public string DeploymentId { get; set; }
        [DataMember(Order = 10)] public string ArtifactFingerprint { get; set; }
        [DataMember(Order = 11)] public string LoadedAssemblyFingerprint { get; set; }
        [DataMember(Order = 12)] public string AuthorizationReference { get; set; }
        [DataMember(Order = 13)] public string Sha256 { get; set; }
        [DataMember(Order = 14)] public long SizeBytes { get; set; }
        [DataMember(Order = 15)] public int ItemCount { get; set; }
        [DataMember(Order = 16)] public bool Redacted { get; set; }
        [DataMember(Order = 17)] public DateTime CreatedAtUtc { get; set; }
        [DataMember(Order = 18)] public bool RuntimeProvenanceVerified { get; set; }

        internal BridgeEvidenceHandle Clone()
        {
            return (BridgeEvidenceHandle)MemberwiseClone();
        }
    }

    [DataContract]
    internal sealed class BridgeEvidenceRecord
    {
        [DataMember(Order = 1)] public BridgeEvidenceHandle Handle { get; set; }
        [DataMember(Order = 2)] public string RelativeFile { get; set; }
    }

    [DataContract]
    internal sealed class BridgeEvidenceIndex
    {
        [DataMember(Order = 1)] public int Schema { get; set; } = 1;
        [DataMember(Order = 2)] public long Sequence { get; set; }
        [DataMember(Order = 3)] public List<BridgeEvidenceRecord> Records { get; set; } =
            new List<BridgeEvidenceRecord>();
    }

    internal sealed class BridgeEvidenceStore
    {
        internal const int MaximumArtifactBytes = 8 * 1024 * 1024;
        internal const int MaximumItems = 5000;
        private const int MaximumRecords = 256;
        private readonly object gate = new object();
        private readonly string root;
        private readonly string indexPath;

        internal BridgeEvidenceStore(string root)
        {
            this.root = Path.GetFullPath(root ?? throw new ArgumentNullException(nameof(root)));
            indexPath = Path.Combine(this.root, "index.json");
            Directory.CreateDirectory(this.root);
            RejectReparsePoints(this.root, BridgePaths.UserRoot);
        }

        internal static void WriteAtomicFile(string path, byte[] bytes)
        {
            if (string.IsNullOrWhiteSpace(path) || bytes == null) throw new InvalidOperationException("evidence_output_invalid");
            string temporary = path + ".tmp." + Guid.NewGuid().ToString("N");
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            try
            {
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    stream.Write(bytes, 0, bytes.Length);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        internal BridgeEvidenceHandle RegisterFile(BridgeRequest request, string kind, string sourcePath,
            int itemCount = 1)
        {
            if (string.IsNullOrWhiteSpace(sourcePath)) throw new InvalidOperationException("evidence_source_missing");
            string source = ValidateSource(sourcePath);
            if (itemCount < 0 || itemCount > MaximumItems) throw new InvalidOperationException("evidence_item_limit");
            FileInfo info = new FileInfo(source);
            if (!info.Exists) throw new FileNotFoundException("evidence_source_missing", source);
            if (info.Length > MaximumArtifactBytes) throw new InvalidOperationException("evidence_size_limit");
            return RegisterBytes(request, kind, ReadBytes(source, info.Length), itemCount, false,
                Path.GetFileName(source));
        }

        internal BridgeEvidenceHandle RegisterText(BridgeRequest request, string kind, string text,
            int itemCount = 1)
        {
            string redacted = RedactText(text ?? string.Empty);
            byte[] bytes = Encoding.UTF8.GetBytes(redacted);
            if (bytes.Length > MaximumArtifactBytes) throw new InvalidOperationException("evidence_size_limit");
            return RegisterBytes(request, kind, bytes, itemCount, true, kind + ".txt");
        }

        internal BridgeEvidenceHandle Find(BridgeRequest request, string evidenceId)
        {
            if (!IsSafeId(evidenceId)) throw new InvalidOperationException("evidence_handle_invalid");
            lock (gate)
            using (BridgeDurableJson.AcquireStateLock(indexPath))
            {
                BridgeEvidenceIndex index = BridgeDurableJson.Read<BridgeEvidenceIndex>(indexPath) ??
                    new BridgeEvidenceIndex();
                BridgeEvidenceRecord record = (index.Records ?? new List<BridgeEvidenceRecord>()).FirstOrDefault(
                    item => item?.Handle != null && string.Equals(item.Handle.EvidenceId, evidenceId,
                        StringComparison.Ordinal));
                if (record == null) throw new InvalidOperationException("evidence_not_found");
                ValidateIdentity(request, record.Handle);
                return record.Handle.Clone();
            }
        }

        internal string ReadText(BridgeRequest request, string evidenceId)
        {
            BridgeEvidenceHandle handle = Find(request, evidenceId);
            string path;
            lock (gate)
            using (BridgeDurableJson.AcquireStateLock(indexPath))
            {
                BridgeEvidenceIndex index = BridgeDurableJson.Read<BridgeEvidenceIndex>(indexPath) ??
                    new BridgeEvidenceIndex();
                BridgeEvidenceRecord record = (index.Records ?? new List<BridgeEvidenceRecord>()).FirstOrDefault(
                    item => item?.Handle != null && item.Handle.EvidenceId == handle.EvidenceId);
                if (record == null || !IsSafeRelativeFile(record.RelativeFile))
                    throw new InvalidOperationException("evidence_not_found");
                path = Path.Combine(root, record.RelativeFile);
            }
            if (!File.Exists(path)) throw new InvalidOperationException("evidence_not_found");
            FileInfo info = new FileInfo(path);
            if (info.Length > MaximumArtifactBytes)
                throw new InvalidOperationException("evidence_size_limit");
            if (info.Length != handle.SizeBytes)
                throw new InvalidOperationException("evidence_integrity_mismatch");
            byte[] bytes = ReadBytes(path, info.Length);
            if (!string.Equals(Sha256Bytes(bytes), handle.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("evidence_integrity_mismatch");
            return Encoding.UTF8.GetString(bytes);
        }

        private BridgeEvidenceHandle RegisterBytes(BridgeRequest request, string kind, byte[] bytes, int itemCount,
            bool redacted, string sourceName)
        {
            if (bytes == null || bytes.Length > MaximumArtifactBytes)
                throw new InvalidOperationException("evidence_size_limit");
            if (itemCount < 0 || itemCount > MaximumItems)
                throw new InvalidOperationException("evidence_item_limit");
            lock (gate)
            using (BridgeDurableJson.AcquireStateLock(indexPath))
            {
                BridgeEvidenceIndex index = BridgeDurableJson.Read<BridgeEvidenceIndex>(indexPath) ??
                    new BridgeEvidenceIndex();
                if (index.Records == null) index.Records = new List<BridgeEvidenceRecord>();
                string id = "evidence-" + (++index.Sequence).ToString("X16");
                string file = id + ".bin";
                string destination = Path.Combine(root, file);
                RejectReparsePoints(root, root);
                WriteAtomicFile(destination, bytes);
                BridgeEvidenceHandle handle = CreateHandle(request, kind, id, bytes, itemCount, redacted);
                index.Records.Add(new BridgeEvidenceRecord { Handle = handle, RelativeFile = file });
                while (index.Records.Count > MaximumRecords)
                {
                    BridgeEvidenceRecord expired = index.Records[0];
                    index.Records.RemoveAt(0);
                    if (expired != null && !string.IsNullOrWhiteSpace(expired.RelativeFile))
                    {
                        string expiredPath = Path.GetFullPath(Path.Combine(root, expired.RelativeFile));
                        if (IsUnder(expiredPath, root) && File.Exists(expiredPath)) File.Delete(expiredPath);
                    }
                }
                BridgeDurableJson.WriteAtomic(indexPath, index);
                return handle.Clone();
            }
        }

        private BridgeEvidenceHandle CreateHandle(BridgeRequest request, string kind, string id, byte[] bytes,
            int itemCount, bool redacted)
        {
            return new BridgeEvidenceHandle
            {
                EvidenceId = id,
                EvidenceKind = Bound(kind, 64),
                OperationId = Bound(EffectiveOperationId(request), 256),
                RuntimeSlotId = Bound(request?.RuntimeSlotId, 128),
                ProcessId = request?.ExpectedProcessId ?? 0,
                ProcessStartIdentity = Bound(request?.ExpectedProcessStartIdentity, 256),
                SessionId = Bound(request?.ConnectionSessionId ?? request?.SessionId, 256),
                LifecycleGeneration = request?.ExpectedProcessLifecycleGeneration ?? request?.LifecycleGeneration ?? 0,
                DeploymentId = Bound(request?.DeploymentId, 256),
                ArtifactFingerprint = Bound(request?.ArtifactFingerprint, 256),
                LoadedAssemblyFingerprint = Bound(request?.ExpectedLoadedAssemblyFingerprint, 256),
                AuthorizationReference = Bound(request?.AuthorizationReference, 256),
                Sha256 = Sha256Bytes(bytes),
                SizeBytes = bytes.Length,
                ItemCount = itemCount,
                Redacted = redacted,
                RuntimeProvenanceVerified = request != null && request.RuntimeProvenanceVerified,
                CreatedAtUtc = DateTime.UtcNow
            };
        }

        private void ValidateIdentity(BridgeRequest request, BridgeEvidenceHandle handle)
        {
            if (handle == null || !string.Equals(handle.OperationId, EffectiveOperationId(request),
                StringComparison.Ordinal)) throw new InvalidOperationException("evidence_operation_mismatch");
            if (!handle.RuntimeProvenanceVerified || request == null || !request.RuntimeProvenanceVerified)
                throw new InvalidOperationException("evidence_managed_provenance_required");
            if (!MatchesOptional(handle.RuntimeSlotId, request?.RuntimeSlotId) ||
                !MatchesOptional(handle.SessionId, request?.ConnectionSessionId ?? request?.SessionId) ||
                !MatchesOptional(handle.DeploymentId, request?.DeploymentId) ||
                !MatchesOptional(handle.ArtifactFingerprint, request?.ArtifactFingerprint) ||
                !MatchesOptional(handle.LoadedAssemblyFingerprint, request?.ExpectedLoadedAssemblyFingerprint))
                throw new InvalidOperationException("evidence_identity_mismatch");
            if (handle.ProcessId > 0 && request?.ExpectedProcessId > 0 && handle.ProcessId != request.ExpectedProcessId)
                throw new InvalidOperationException("evidence_process_mismatch");
            if (!MatchesOptional(handle.ProcessStartIdentity, request?.ExpectedProcessStartIdentity))
                throw new InvalidOperationException("evidence_process_mismatch");
            if (handle.LifecycleGeneration != 0 && request != null && request.LifecycleGeneration != 0 &&
                handle.LifecycleGeneration != request.LifecycleGeneration)
                throw new InvalidOperationException("evidence_lifecycle_mismatch");
            if (!MatchesOptional(handle.AuthorizationReference, request?.AuthorizationReference))
                throw new InvalidOperationException("evidence_authorization_mismatch");
        }

        private string ValidateSource(string sourcePath)
        {
            string source = Path.GetFullPath(sourcePath);
            List<string> roots = new List<string>();
            string captureRoot = TryBridgePath(() => BridgePaths.CapturePath);
            string featureTestRoot = TryBridgePath(() => BridgePaths.FeatureTestPath);
            string userRoot = TryBridgePath(() => BridgePaths.UserRoot);
            if (!string.IsNullOrWhiteSpace(captureRoot)) roots.Add(captureRoot);
            if (!string.IsNullOrWhiteSpace(featureTestRoot)) roots.Add(featureTestRoot);
            if (!string.IsNullOrWhiteSpace(userRoot)) roots.Add(Path.Combine(userRoot, "Coordination"));
            string allowedRoot = roots.FirstOrDefault(item => IsUnder(source, item));
            string manifestPath = TryBridgePath(() => BridgePaths.ManifestPath);
            if (allowedRoot == null && !string.IsNullOrWhiteSpace(manifestPath) &&
                string.Equals(source, Path.GetFullPath(manifestPath), StringComparison.OrdinalIgnoreCase))
                allowedRoot = Path.GetDirectoryName(source);
            if (allowedRoot == null) throw new InvalidOperationException("evidence_source_forbidden");
            RejectReparsePoints(Path.GetDirectoryName(source), allowedRoot);
            if (File.GetAttributes(source).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidOperationException("evidence_reparse_point");
            return source;
        }

        private static string TryBridgePath(Func<string> pathFactory)
        {
            try { return pathFactory(); }
            catch (Exception) { return null; }
        }

        private static byte[] ReadBytes(string path, long length)
        {
            byte[] bytes = new byte[(int)length];
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int read = stream.Read(bytes, offset, bytes.Length - offset);
                    if (read <= 0) throw new EndOfStreamException("evidence_source_read_failed");
                    offset += read;
                }
            }
            return bytes;
        }


        private static void RejectReparsePoints(string path, string root)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
            string current = Path.GetFullPath(path);
            string boundary = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            while (current.StartsWith(boundary, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(current, Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase))
            {
                if (File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidOperationException("evidence_reparse_point");
                DirectoryInfo parent = Directory.GetParent(current);
                if (parent == null) break;
                current = parent.FullName;
                if (string.Equals(current, Path.GetPathRoot(current), StringComparison.OrdinalIgnoreCase)) break;
            }
        }

        private static bool IsUnder(string path, string root)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(root)) return false;
            string fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            return string.Equals(fullPath, fullRoot, StringComparison.OrdinalIgnoreCase) ||
                fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesOptional(string expected, string actual)
        {
            return string.IsNullOrWhiteSpace(expected) || string.Equals(expected, actual,
                StringComparison.Ordinal);
        }

        private static string EffectiveOperationId(BridgeRequest request)
        {
            return !string.IsNullOrWhiteSpace(request?.OperationId) ? request.OperationId :
                request?.RequestId ?? "request-unknown";
        }

        private static bool IsSafeId(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.Length <= 64 &&
                value.StartsWith("evidence-", StringComparison.Ordinal) &&
                value.Skip("evidence-".Length).All(char.IsLetterOrDigit);
        }

        private static bool IsSafeRelativeFile(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                value == Path.GetFileName(value) && value.IndexOf("..", StringComparison.Ordinal) < 0;
        }

        private static string Bound(string value, int length)
        {
            return string.IsNullOrWhiteSpace(value) ? null : BridgeText.Bound(value, length);
        }

        private static string RedactText(string value)
        {
            string result = BridgeText.Bound(value, MaximumArtifactBytes / 2);
            result = result.Replace(BridgePaths.UserRoot, "<user-root>");
            if (!string.IsNullOrWhiteSpace(BridgePaths.ModRoot))
                result = result.Replace(BridgePaths.ModRoot, "<mod-root>");
            return Regex.Replace(result, "(?i)(token|credential|lease|auth)\\s*[=:]\\s*[^\\s,;]+",
                "$1=<redacted>");
        }

        private static string Sha256Bytes(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(bytes ?? new byte[0]).Select(item =>
                    item.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    internal static class BridgeEvidenceIntegration
    {
        private static readonly HashSet<string> FileFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "path", "capturePath", "latestPath", "artifactPath", "manifestPath"
        };

        internal static BridgeResult Attach(BridgeExecutionContext context, BridgeResult result)
        {
            if (context?.Request == null || result == null || !IsEvidenceCommand(context.Request.Command)) return result;
            try
            {
                if (!result.RuntimeProvenanceVerified && !context.Request.RuntimeProvenanceVerified)
                {
                    result.Data.RemoveAll(field => field != null && FileFields.Contains(field.Name));
                    throw new InvalidOperationException("evidence_managed_provenance_required");
                }
                BridgeEvidenceStore store = new BridgeEvidenceStore(Path.Combine(BridgePaths.UserRoot, "Evidence"));
                BridgeRequest binding = Bind(context.Request, result);
                List<BridgeField> paths = result.Data.Where(field => field != null &&
                    FileFields.Contains(field.Name) && !string.IsNullOrWhiteSpace(field.Value)).ToList();
                foreach (BridgeField field in paths)
                {
                    try
                    {
                        BridgeEvidenceHandle handle = store.RegisterFile(binding, Kind(context.Request.Command),
                            field.Value);
                        result.Evidence.Add(handle);
                    }
                    finally
                    {
                        result.Data.Remove(field);
                    }
                }
                if (paths.Count == 0 && (context.Request.Command == "LOG_DELTA" ||
                    context.Request.Command == "DEF_ERRORS" || context.Request.Command == "PATCH_ERRORS" ||
                    context.Request.Command == "HARMONY_PATCHES" || context.Request.Command == "DIFF_STATE" ||
                    context.Request.Command.StartsWith("FEATURE_TEST", StringComparison.Ordinal)))
                {
                    StringBuilder text = new StringBuilder();
                    foreach (BridgeField field in result.Data) text.Append(field.Name).Append('=').AppendLine(field.Value);
                    foreach (string line in result.Lines) text.AppendLine(line);
                    if (text.Length > 0)
                        result.Evidence.Add(store.RegisterText(binding, Kind(context.Request.Command), text.ToString(),
                            result.Lines.Count));
                }
                result.EnforceBounds();
            }
            catch (InvalidOperationException exception)
            {
                result.Status = exception.Message == "evidence_source_forbidden" ||
                    exception.Message == "evidence_reparse_point" ||
                    exception.Message == "evidence_managed_provenance_required" ? BridgeStatus.FORBIDDEN : BridgeStatus.ERROR;
                result.Data.Add(new BridgeField("error", exception.Message));
                result.Data.Add(new BridgeField("evidenceError", exception.Message));
            }
            catch (Exception)
            {
                result.Status = BridgeStatus.ERROR;
                result.Data.Add(new BridgeField("error", "evidence_publication_failed"));
                result.Data.Add(new BridgeField("evidenceError", "evidence_publication_failed"));
            }
            return result;
        }

        private static BridgeRequest Bind(BridgeRequest request, BridgeResult result)
        {
            return new BridgeRequest
            {
                RequestId = request.RequestId,
                OperationId = string.IsNullOrWhiteSpace(result.OperationId) ? request.OperationId : result.OperationId,
                RuntimeSlotId = string.IsNullOrWhiteSpace(result.RuntimeSlotId) ? request.RuntimeSlotId : result.RuntimeSlotId,
                DeploymentId = string.IsNullOrWhiteSpace(result.DeploymentId) ? request.DeploymentId : result.DeploymentId,
                ArtifactFingerprint = string.IsNullOrWhiteSpace(result.ArtifactFingerprint) ? request.ArtifactFingerprint : result.ArtifactFingerprint,
                ExpectedLoadedAssemblyFingerprint = string.IsNullOrWhiteSpace(result.LoadedAssemblyFingerprint) ?
                    request.ExpectedLoadedAssemblyFingerprint : result.LoadedAssemblyFingerprint,
                ExpectedProcessId = result.ProcessId > 0 ? result.ProcessId : request.ExpectedProcessId,
                ExpectedProcessStartIdentity = string.IsNullOrWhiteSpace(result.ProcessStartIdentity) ?
                    request.ExpectedProcessStartIdentity : result.ProcessStartIdentity,
                ExpectedProcessLifecycleGeneration = result.LifecycleGeneration > 0 ? result.LifecycleGeneration :
                    request.ExpectedProcessLifecycleGeneration,
                RuntimeProvenanceVerified = result.RuntimeProvenanceVerified || request.RuntimeProvenanceVerified,
                LifecycleGeneration = result.LifecycleGeneration > 0 ? result.LifecycleGeneration : request.LifecycleGeneration,
                ConnectionSessionId = string.IsNullOrWhiteSpace(result.ConnectionSessionId) ? request.ConnectionSessionId : result.ConnectionSessionId,
                SessionId = string.IsNullOrWhiteSpace(result.SessionId) ? request.SessionId : result.SessionId,
                AuthorizationReference = string.IsNullOrWhiteSpace(result.AuthorizationReference) ?
                    request.AuthorizationReference : result.AuthorizationReference
            };
        }

        private static bool IsEvidenceCommand(string command)
        {
            return command == "SCREENSHOT" || command == "SCREENSHOT_REGION" || command == "CAPTURE_STATE" ||
                command == "DIFF_STATE" || command == "LOG_DELTA" || command == "DEF_ERRORS" ||
                command == "PATCH_ERRORS" || command == "HARMONY_PATCHES" || command.StartsWith("FEATURE_TEST",
                    StringComparison.Ordinal) || command == "RUN_FEATURE_TESTS";
        }

        private static string Kind(string command)
        {
            return (command ?? "diagnostic").ToLowerInvariant().Replace('_', '-');
        }
    }
}
