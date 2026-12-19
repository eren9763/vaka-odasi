using System;
using System.Collections.Generic;
using UnityEngine;

namespace VakaOdasi.Data
{
    public enum AnnotationToolKind
    {
        PanZoom = 0,
        Pen = 1,
        Highlighter = 2,
        Strikeout = 3,
        TextNote = 4,
        Eraser = 5
    }

    public enum AnnotationOperationKind
    {
        AddStroke = 0,
        DeleteStroke = 1
    }

    public enum AnnotationSyncState
    {
        PendingAck = 0,
        ServerConfirmed = 1,
        RejectedStaleOwnership = 2
    }

    [Serializable]
    public struct NormalizedPoint
    {
        public float x;
        public float y;

        public NormalizedPoint(float nx, float ny)
        {
            x = Mathf.Clamp01(nx);
            y = Mathf.Clamp01(ny);
        }

        public Vector2 ToVector2() => new Vector2(x, y);
    }

    [Serializable]
    public sealed class AnnotationStrokeRecord
    {
        public string sessionId;
        public string caseVersion;
        public string evidenceId;
        public string pageId;
        public string strokeId;
        public string authorId;
        public string authorName;
        public AnnotationToolKind tool;
        public string colorHex;
        public float width;
        public List<NormalizedPoint> points = new List<NormalizedPoint>();
        public string noteText;
        public long revision;
        public int ownershipEpoch;
        public AnnotationSyncState syncState;

        public AnnotationStrokeRecord Clone()
        {
            var copy = new AnnotationStrokeRecord
            {
                sessionId = sessionId,
                caseVersion = caseVersion,
                evidenceId = evidenceId,
                pageId = pageId,
                strokeId = strokeId,
                authorId = authorId,
                authorName = authorName,
                tool = tool,
                colorHex = colorHex,
                width = width,
                noteText = noteText,
                revision = revision,
                ownershipEpoch = ownershipEpoch,
                syncState = syncState,
                points = new List<NormalizedPoint>(points != null ? points.Count : 0)
            };

            if (points != null)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    copy.points.Add(points[i]);
                }
            }
            return copy;
        }
    }

    [Serializable]
    public sealed class AnnotationOperationRecord
    {
        public string operationId;
        public AnnotationOperationKind opKind;
        public string sessionId;
        public string caseVersion;
        public string evidenceId;
        public string pageId;
        public string targetStrokeId;
        public string authorId;
        public int ownershipEpoch;
        public long revision;
        public long timestampUtcTicks;
        public AnnotationSyncState syncState;
        public AnnotationStrokeRecord strokePayload;
    }

    [Serializable]
    public sealed class AnnotationOperationLogEnvelope
    {
        public string sessionId;
        public string caseVersion;
        public string evidenceId;
        public string pageId;
        public long latestConfirmedRevision;
        public List<AnnotationOperationRecord> operations = new List<AnnotationOperationRecord>();
    }

    public sealed class PageSnapshotRecord
    {
        public string sessionId;
        public string evidenceId;
        public string pageId;
        public long capturedRevision;
        public byte[] pngBytes;
        public long capturedUtcTicks;
    }
}
