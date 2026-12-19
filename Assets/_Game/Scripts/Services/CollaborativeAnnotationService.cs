using System;
using System.Collections.Generic;
using UnityEngine;
using VakaOdasi.Data;

namespace VakaOdasi.Services
{
    /// <summary>
    /// Aşama 2 ortak belge işaretleme ve kimlikli işlem günlüğü (OpLog) servisi.
    /// - Oturum (sessionId) izolasyonu (aynı dava başka odada açıldığında notlar taşınmaz)
    /// - Yazar bazlı silme ve Undo/Redo yetkisi
    /// - Yerel kalıcılık (PlayerPrefs JSON OpLog) + periyodik PNG snapshot kaydı
    /// - Bağlantı kaybında onay bekleyen (PendingAck) işlemlerin ayrımı ve
    ///   eski sahiplik döneminden (ownershipEpoch) gelen yazmaların sessizce uygulanmayıp açıkça reddedilmesi.
    /// </summary>
    public sealed class CollaborativeAnnotationService : IAnnotationStore
    {
        private readonly IEvidenceService evidenceService;
        private readonly Dictionary<string, AnnotationOperationLogEnvelope> logsByPageKey = new Dictionary<string, AnnotationOperationLogEnvelope>();
        private readonly Dictionary<string, Stack<AnnotationStrokeRecord>> redoStackByAuthorKey = new Dictionary<string, Stack<AnnotationStrokeRecord>>();
        private readonly Dictionary<string, PageSnapshotRecord> snapshotsByPageKey = new Dictionary<string, PageSnapshotRecord>();

        private string currentSessionId;
        private string currentCaseVersion = "stage2-proto-v1";
        private string localAuthorId = "local_detective_01";
        private bool hideOtherAuthorsNotes;
        private bool isAuthorityConnected = true;
        private long simulatedServerRevisionCounter;

        public bool IsEnabledInCurrentStage => true;
        public string DisabledReason => string.Empty;
        public string CurrentSessionId => currentSessionId;
        public string CurrentCaseVersion => currentCaseVersion;
        public string LocalAuthorId => localAuthorId;

        public bool HideOtherAuthorsNotes
        {
            get => hideOtherAuthorsNotes;
            set => hideOtherAuthorsNotes = value;
        }

        public bool IsAuthorityConnected
        {
            get => isAuthorityConnected;
            set
            {
                if (isAuthorityConnected == value) return;
                isAuthorityConnected = value;
                if (isAuthorityConnected)
                {
                    SyncAllPendingOperationsWithAuthority();
                }
            }
        }

        public event Action<string, string> OnPageAnnotationsChanged;
        public event Action<string> OnStaleOwnershipRejected;
        public event Action<string, AnnotationOperationRecord> OnLocalOperationRecorded;

        public CollaborativeAnnotationService(IEvidenceService evidence, string initialSessionId = null, string authorId = null)
        {
            evidenceService = evidence;
            StartNewSession(
                string.IsNullOrWhiteSpace(initialSessionId) ? $"session_{Guid.NewGuid():N}" : initialSessionId,
                string.IsNullOrWhiteSpace(authorId) ? "local_detective_01" : authorId);
        }

        public void StartNewSession(string sessionId, string authorId = null)
        {
            currentSessionId = string.IsNullOrWhiteSpace(sessionId) ? $"session_{Guid.NewGuid():N}" : sessionId.Trim();
            if (!string.IsNullOrWhiteSpace(authorId))
            {
                localAuthorId = authorId.Trim();
            }

            // Yeni oda oturumunda önceki oturumun bellek önbelleği temizlenir; notlar odalar arasında taşınmaz.
            logsByPageKey.Clear();
            redoStackByAuthorKey.Clear();
            snapshotsByPageKey.Clear();
        }

        public AnnotationStrokeRecord AddStroke(
            string evidenceId,
            string pageId,
            AnnotationToolKind tool,
            string colorHex,
            float normalizedWidth,
            IReadOnlyList<NormalizedPoint> normalizedPoints,
            string noteText,
            int ownershipEpoch,
            string customAuthorId = null,
            string customAuthorName = null)
        {
            if (string.IsNullOrWhiteSpace(evidenceId) || string.IsNullOrWhiteSpace(pageId))
            {
                return null;
            }

            string author = string.IsNullOrWhiteSpace(customAuthorId) ? localAuthorId : customAuthorId.Trim();
            var stroke = new AnnotationStrokeRecord
            {
                sessionId = currentSessionId,
                caseVersion = currentCaseVersion,
                evidenceId = evidenceId,
                pageId = pageId,
                strokeId = $"stk_{Guid.NewGuid():N}",
                authorId = author,
                authorName = string.IsNullOrWhiteSpace(customAuthorName) ? "Dedektif" : customAuthorName.Trim(),
                tool = tool,
                colorHex = string.IsNullOrWhiteSpace(colorHex) ? "#1F2426" : colorHex,
                width = Mathf.Clamp(normalizedWidth, 0.001f, 0.08f),
                noteText = noteText ?? string.Empty,
                ownershipEpoch = ownershipEpoch,
                revision = 0,
                syncState = AnnotationSyncState.PendingAck,
                points = new List<NormalizedPoint>(normalizedPoints != null ? normalizedPoints.Count : 0)
            };

            if (normalizedPoints != null)
            {
                for (int i = 0; i < normalizedPoints.Count; i++)
                {
                    stroke.points.Add(normalizedPoints[i]);
                }
            }

            var op = new AnnotationOperationRecord
            {
                operationId = $"op_{Guid.NewGuid():N}",
                opKind = AnnotationOperationKind.AddStroke,
                sessionId = currentSessionId,
                caseVersion = currentCaseVersion,
                evidenceId = evidenceId,
                pageId = pageId,
                targetStrokeId = stroke.strokeId,
                authorId = author,
                ownershipEpoch = ownershipEpoch,
                revision = 0,
                timestampUtcTicks = DateTime.UtcNow.Ticks,
                syncState = AnnotationSyncState.PendingAck,
                strokePayload = stroke
            };

            AnnotationOperationLogEnvelope env = GetOrLoadEnvelope(evidenceId, pageId);
            env.operations.Add(op);

            // Yeni çizim yapıldığında bu yazarın redo geçmişi temizlenir
            GetRedoStack(evidenceId, pageId, author).Clear();

            ProcessAuthorityAckIfConnected(env, op);
            PersistEnvelopeLocally(env);
            OnLocalOperationRecorded?.Invoke(evidenceId, op);
            OnPageAnnotationsChanged?.Invoke(evidenceId, pageId);
            return stroke;
        }

        public bool TryDeleteStroke(string evidenceId, string pageId, string strokeId, string requestingAuthorId, int ownershipEpoch)
        {
            if (string.IsNullOrWhiteSpace(strokeId) || string.IsNullOrWhiteSpace(requestingAuthorId))
            {
                return false;
            }

            AnnotationStrokeRecord target = FindActiveStroke(evidenceId, pageId, strokeId);
            if (target == null)
            {
                return false;
            }

            // Kural: Yalnızca yazarı kendi işaretini silebilir!
            if (!string.Equals(target.authorId, requestingAuthorId, StringComparison.Ordinal))
            {
                return false;
            }

            var deleteOp = new AnnotationOperationRecord
            {
                operationId = $"op_{Guid.NewGuid():N}",
                opKind = AnnotationOperationKind.DeleteStroke,
                sessionId = currentSessionId,
                caseVersion = currentCaseVersion,
                evidenceId = evidenceId,
                pageId = pageId,
                targetStrokeId = strokeId,
                authorId = requestingAuthorId,
                ownershipEpoch = ownershipEpoch,
                revision = 0,
                timestampUtcTicks = DateTime.UtcNow.Ticks,
                syncState = AnnotationSyncState.PendingAck,
                strokePayload = null
            };

            AnnotationOperationLogEnvelope env = GetOrLoadEnvelope(evidenceId, pageId);
            env.operations.Add(deleteOp);

            ProcessAuthorityAckIfConnected(env, deleteOp);
            PersistEnvelopeLocally(env);
            OnLocalOperationRecorded?.Invoke(evidenceId, deleteOp);
            OnPageAnnotationsChanged?.Invoke(evidenceId, pageId);
            return deleteOp.syncState != AnnotationSyncState.RejectedStaleOwnership;
        }

        public bool TryEraseNearestOwnedAt(string evidenceId, string pageId, NormalizedPoint point, float radiusNormalized, string requestingAuthorId, int ownershipEpoch)
        {
            IReadOnlyList<AnnotationStrokeRecord> active = RebuildActiveStrokes(evidenceId, pageId, includeAllAuthors: true);
            string bestStrokeId = null;
            float bestDistSq = radiusNormalized * radiusNormalized;
            Vector2 p = point.ToVector2();

            for (int i = active.Count - 1; i >= 0; i--)
            {
                AnnotationStrokeRecord s = active[i];
                // Başkasının çizimine dokunulursa silinmez (yalnızca kendi çizimi hedef alınır)
                if (!string.Equals(s.authorId, requestingAuthorId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (s.points == null || s.points.Count == 0) continue;

                for (int j = 0; j < s.points.Count; j++)
                {
                    Vector2 sp = s.points[j].ToVector2();
                    float dSq = (sp - p).sqrMagnitude;
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestStrokeId = s.strokeId;
                    }

                    if (j > 0)
                    {
                        float segSq = DistanceToSegmentSquared(p, s.points[j - 1].ToVector2(), sp);
                        if (segSq <= bestDistSq)
                        {
                            bestDistSq = segSq;
                            bestStrokeId = s.strokeId;
                        }
                    }
                }
            }

            if (string.IsNullOrEmpty(bestStrokeId))
            {
                return false;
            }

            return TryDeleteStroke(evidenceId, pageId, bestStrokeId, requestingAuthorId, ownershipEpoch);
        }

        public bool CanUndo(string evidenceId, string pageId, string requestingAuthorId)
        {
            IReadOnlyList<AnnotationStrokeRecord> active = RebuildActiveStrokes(evidenceId, pageId, includeAllAuthors: true);
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (string.Equals(active[i].authorId, requestingAuthorId, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public bool CanRedo(string evidenceId, string pageId, string requestingAuthorId)
        {
            return GetRedoStack(evidenceId, pageId, requestingAuthorId).Count > 0;
        }

        public bool TryUndo(string evidenceId, string pageId, string requestingAuthorId, int ownershipEpoch)
        {
            IReadOnlyList<AnnotationStrokeRecord> active = RebuildActiveStrokes(evidenceId, pageId, includeAllAuthors: true);
            AnnotationStrokeRecord lastOwned = null;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (string.Equals(active[i].authorId, requestingAuthorId, StringComparison.Ordinal))
                {
                    lastOwned = active[i];
                    break;
                }
            }

            if (lastOwned == null)
            {
                return false;
            }

            AnnotationStrokeRecord snapshotForRedo = lastOwned.Clone();
            bool deleted = TryDeleteStroke(evidenceId, pageId, lastOwned.strokeId, requestingAuthorId, ownershipEpoch);
            if (deleted)
            {
                GetRedoStack(evidenceId, pageId, requestingAuthorId).Push(snapshotForRedo);
            }
            return deleted;
        }

        public bool TryRedo(string evidenceId, string pageId, string requestingAuthorId, int ownershipEpoch)
        {
            Stack<AnnotationStrokeRecord> stack = GetRedoStack(evidenceId, pageId, requestingAuthorId);
            if (stack.Count == 0)
            {
                return false;
            }

            AnnotationStrokeRecord popped = stack.Pop();
            // Redo yeni bir kimlikli ekleme işlemi üretir, fakat kalan redo elemanlarını korur
            Stack<AnnotationStrokeRecord> backup = new Stack<AnnotationStrokeRecord>(stack);
            AnnotationStrokeRecord restored = AddStroke(
                evidenceId,
                pageId,
                popped.tool,
                popped.colorHex,
                popped.width,
                popped.points,
                popped.noteText,
                ownershipEpoch,
                requestingAuthorId,
                popped.authorName);

            stack.Clear();
            foreach (AnnotationStrokeRecord item in backup)
            {
                stack.Push(item);
            }

            return restored != null && restored.syncState != AnnotationSyncState.RejectedStaleOwnership;
        }

        public IReadOnlyList<AnnotationStrokeRecord> GetVisibleStrokes(string evidenceId, string pageId)
        {
            return RebuildActiveStrokes(evidenceId, pageId, includeAllAuthors: !hideOtherAuthorsNotes);
        }

        public IReadOnlyList<AnnotationOperationRecord> GetOperationLog(string evidenceId, string pageId)
        {
            return GetOrLoadEnvelope(evidenceId, pageId).operations;
        }

        public int GetPendingAckCount(string evidenceId, string pageId)
        {
            AnnotationOperationLogEnvelope env = GetOrLoadEnvelope(evidenceId, pageId);
            int count = 0;
            for (int i = 0; i < env.operations.Count; i++)
            {
                if (env.operations[i].syncState == AnnotationSyncState.PendingAck)
                {
                    count++;
                }
            }
            return count;
        }

        public int GetRejectedStaleCount(string evidenceId, string pageId)
        {
            AnnotationOperationLogEnvelope env = GetOrLoadEnvelope(evidenceId, pageId);
            int count = 0;
            for (int i = 0; i < env.operations.Count; i++)
            {
                if (env.operations[i].syncState == AnnotationSyncState.RejectedStaleOwnership)
                {
                    count++;
                }
            }
            return count;
        }

        public void SavePageSnapshot(string evidenceId, string pageId, byte[] pngBytes)
        {
            if (pngBytes == null || pngBytes.Length == 0) return;
            AnnotationOperationLogEnvelope env = GetOrLoadEnvelope(evidenceId, pageId);
            string key = BuildPageKey(currentSessionId, evidenceId, pageId);
            snapshotsByPageKey[key] = new PageSnapshotRecord
            {
                sessionId = currentSessionId,
                evidenceId = evidenceId,
                pageId = pageId,
                capturedRevision = env.latestConfirmedRevision,
                pngBytes = pngBytes,
                capturedUtcTicks = DateTime.UtcNow.Ticks
            };
        }

        public PageSnapshotRecord GetLatestSnapshot(string evidenceId, string pageId)
        {
            string key = BuildPageKey(currentSessionId, evidenceId, pageId);
            return snapshotsByPageKey.TryGetValue(key, out PageSnapshotRecord rec) ? rec : null;
        }

        public void FlushBeforeRelease(string evidenceId, string pageId, byte[] finalSnapshotPng = null)
        {
            if (string.IsNullOrWhiteSpace(evidenceId) || string.IsNullOrWhiteSpace(pageId)) return;
            AnnotationOperationLogEnvelope env = GetOrLoadEnvelope(evidenceId, pageId);
            if (isAuthorityConnected)
            {
                for (int i = 0; i < env.operations.Count; i++)
                {
                    if (env.operations[i].syncState == AnnotationSyncState.PendingAck)
                    {
                        ProcessAuthorityAckIfConnected(env, env.operations[i]);
                    }
                }
            }
            PersistEnvelopeLocally(env);
            if (finalSnapshotPng != null && finalSnapshotPng.Length > 0)
            {
                SavePageSnapshot(evidenceId, pageId, finalSnapshotPng);
            }
        }

        public void ImportServerOperationHistory(string sessionId, string evidenceId, IReadOnlyList<Networking.NetAnnotationOpDto> serverOps)
        {
            if (string.IsNullOrWhiteSpace(evidenceId) || serverOps == null) return;
            if (!string.IsNullOrWhiteSpace(sessionId) && sessionId != currentSessionId)
            {
                StartNewSession(sessionId, localAuthorId);
            }

            const string pageId = "page_01";
            AnnotationOperationLogEnvelope env = GetOrLoadEnvelope(evidenceId, pageId);
            env.operations.Clear();

            for (int i = 0; i < serverOps.Count; i++)
            {
                Networking.NetAnnotationOpDto netOp = serverOps[i];
                if (netOp == null) continue;

                AnnotationStrokeRecord stroke = null;
                if (netOp.opKind == 0)
                {
                    stroke = new AnnotationStrokeRecord
                    {
                        sessionId = currentSessionId,
                        caseVersion = netOp.caseVersion ?? currentCaseVersion,
                        evidenceId = evidenceId,
                        pageId = string.IsNullOrEmpty(netOp.pageId) ? pageId : netOp.pageId,
                        strokeId = netOp.targetStrokeId,
                        authorId = netOp.authorId,
                        authorName = netOp.authorName,
                        tool = (AnnotationToolKind)netOp.tool,
                        colorHex = netOp.colorHex,
                        width = netOp.width,
                        noteText = netOp.noteText,
                        revision = netOp.revision,
                        syncState = AnnotationSyncState.ServerConfirmed
                    };
                    if (netOp.points != null)
                    {
                        for (int p = 0; p < netOp.points.Count; p++)
                        {
                            stroke.points.Add(new NormalizedPoint(netOp.points[p].x, netOp.points[p].y));
                        }
                    }
                }

                env.operations.Add(new AnnotationOperationRecord
                {
                    operationId = netOp.operationId,
                    opKind = (AnnotationOperationKind)netOp.opKind,
                    sessionId = currentSessionId,
                    caseVersion = netOp.caseVersion ?? currentCaseVersion,
                    evidenceId = evidenceId,
                    pageId = string.IsNullOrEmpty(netOp.pageId) ? pageId : netOp.pageId,
                    targetStrokeId = netOp.targetStrokeId,
                    authorId = netOp.authorId,
                    revision = netOp.revision,
                    syncState = AnnotationSyncState.ServerConfirmed,
                    strokePayload = stroke
                });
                if (netOp.revision > env.latestConfirmedRevision)
                {
                    env.latestConfirmedRevision = netOp.revision;
                }
            }

            PersistEnvelopeLocally(env);
            OnPageAnnotationsChanged?.Invoke(evidenceId, pageId);
        }

        public void ClearAll()
        {
            logsByPageKey.Clear();
            redoStackByAuthorKey.Clear();
            snapshotsByPageKey.Clear();
        }

        private void ProcessAuthorityAckIfConnected(AnnotationOperationLogEnvelope env, AnnotationOperationRecord op)
        {
            if (!isAuthorityConnected || op == null)
            {
                return;
            }

            int authoritativeEpoch = evidenceService != null ? evidenceService.GetOwnershipEpoch(op.evidenceId) : op.ownershipEpoch;
            // Kural: Eski sahiplik döneminden gelen yazmayı sessizce uygulama; açıkça reddet!
            if (op.ownershipEpoch < authoritativeEpoch)
            {
                op.syncState = AnnotationSyncState.RejectedStaleOwnership;
                if (op.strokePayload != null)
                {
                    op.strokePayload.syncState = AnnotationSyncState.RejectedStaleOwnership;
                }
                OnStaleOwnershipRejected?.Invoke($"Eski belge sahipliğinden (dönem #{op.ownershipEpoch} < güncel #{authoritativeEpoch}) gelen işlem reddedildi.");
                return;
            }

            simulatedServerRevisionCounter++;
            op.revision = simulatedServerRevisionCounter;
            op.syncState = AnnotationSyncState.ServerConfirmed;
            if (op.strokePayload != null)
            {
                op.strokePayload.revision = op.revision;
                op.strokePayload.syncState = AnnotationSyncState.ServerConfirmed;
            }
            env.latestConfirmedRevision = op.revision;
        }

        private void SyncAllPendingOperationsWithAuthority()
        {
            foreach (var kv in logsByPageKey)
            {
                AnnotationOperationLogEnvelope env = kv.Value;
                bool anyChanged = false;
                for (int i = 0; i < env.operations.Count; i++)
                {
                    AnnotationOperationRecord op = env.operations[i];
                    if (op.syncState == AnnotationSyncState.PendingAck)
                    {
                        ProcessAuthorityAckIfConnected(env, op);
                        anyChanged = true;
                    }
                }

                if (anyChanged)
                {
                    PersistEnvelopeLocally(env);
                    OnPageAnnotationsChanged?.Invoke(env.evidenceId, env.pageId);
                }
            }
        }

        private List<AnnotationStrokeRecord> RebuildActiveStrokes(string evidenceId, string pageId, bool includeAllAuthors)
        {
            AnnotationOperationLogEnvelope env = GetOrLoadEnvelope(evidenceId, pageId);
            var ordered = new List<AnnotationStrokeRecord>();
            var indexById = new Dictionary<string, int>();
            var deletedIds = new HashSet<string>();

            for (int i = 0; i < env.operations.Count; i++)
            {
                AnnotationOperationRecord op = env.operations[i];
                // Eski sahiplikten reddedilmiş işlemler asla aktif katmana uygulanmaz!
                if (op.syncState == AnnotationSyncState.RejectedStaleOwnership)
                {
                    continue;
                }

                if (op.opKind == AnnotationOperationKind.DeleteStroke && !string.IsNullOrEmpty(op.targetStrokeId))
                {
                    deletedIds.Add(op.targetStrokeId);
                }
                else if (op.opKind == AnnotationOperationKind.AddStroke && op.strokePayload != null)
                {
                    op.strokePayload.syncState = op.syncState;
                    op.strokePayload.revision = op.revision;
                    if (!indexById.ContainsKey(op.strokePayload.strokeId))
                    {
                        indexById[op.strokePayload.strokeId] = ordered.Count;
                        ordered.Add(op.strokePayload);
                    }
                }
            }

            var visible = new List<AnnotationStrokeRecord>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
            {
                AnnotationStrokeRecord s = ordered[i];
                if (deletedIds.Contains(s.strokeId)) continue;
                if (!includeAllAuthors && !string.Equals(s.authorId, localAuthorId, StringComparison.Ordinal))
                {
                    continue;
                }
                visible.Add(s);
            }

            return visible;
        }

        private AnnotationStrokeRecord FindActiveStroke(string evidenceId, string pageId, string strokeId)
        {
            List<AnnotationStrokeRecord> all = RebuildActiveStrokes(evidenceId, pageId, includeAllAuthors: true);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].strokeId == strokeId) return all[i];
            }
            return null;
        }

        private AnnotationOperationLogEnvelope GetOrLoadEnvelope(string evidenceId, string pageId)
        {
            string key = BuildPageKey(currentSessionId, evidenceId, pageId);
            if (logsByPageKey.TryGetValue(key, out AnnotationOperationLogEnvelope existing))
            {
                return existing;
            }

            string prefsKey = BuildPrefsKey(key);
            if (PlayerPrefs.HasKey(prefsKey))
            {
                string json = PlayerPrefs.GetString(prefsKey, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    try
                    {
                        AnnotationOperationLogEnvelope loaded = JsonUtility.FromJson<AnnotationOperationLogEnvelope>(json);
                        if (loaded != null && loaded.sessionId == currentSessionId)
                        {
                            if (loaded.operations == null) loaded.operations = new List<AnnotationOperationRecord>();
                            logsByPageKey[key] = loaded;
                            return loaded;
                        }
                    }
                    catch
                    {
                        // Bozuk veri durumunda temiz günlük başlat
                    }
                }
            }

            var created = new AnnotationOperationLogEnvelope
            {
                sessionId = currentSessionId,
                caseVersion = currentCaseVersion,
                evidenceId = evidenceId,
                pageId = pageId,
                latestConfirmedRevision = 0,
                operations = new List<AnnotationOperationRecord>()
            };
            logsByPageKey[key] = created;
            return created;
        }

        private static void PersistEnvelopeLocally(AnnotationOperationLogEnvelope env)
        {
            if (env == null) return;
            string key = BuildPageKey(env.sessionId, env.evidenceId, env.pageId);
            string json = JsonUtility.ToJson(env);
            PlayerPrefs.SetString(BuildPrefsKey(key), json);
            PlayerPrefs.Save();
        }

        private Stack<AnnotationStrokeRecord> GetRedoStack(string evidenceId, string pageId, string authorId)
        {
            string k = $"{currentSessionId}|{evidenceId}|{pageId}|{authorId}";
            if (!redoStackByAuthorKey.TryGetValue(k, out Stack<AnnotationStrokeRecord> stack))
            {
                stack = new Stack<AnnotationStrokeRecord>();
                redoStackByAuthorKey[k] = stack;
            }
            return stack;
        }

        private static string BuildPageKey(string sessionId, string evidenceId, string pageId) => $"{sessionId}::{evidenceId}::{pageId}";
        private static string BuildPrefsKey(string pageKey) => $"VakaOdasi_OpLog_{pageKey}";

        private static float DistanceToSegmentSquared(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0000001f) return (p - a).sqrMagnitude;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + ab * t;
            return (p - proj).sqrMagnitude;
        }
    }
}
