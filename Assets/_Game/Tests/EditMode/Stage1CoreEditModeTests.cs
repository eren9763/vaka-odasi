using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VakaOdasi.Core;
using VakaOdasi.Data;
using VakaOdasi.Services;

namespace VakaOdasi.Tests.EditMode
{
    public sealed class Stage1CoreEditModeTests
    {
        [Test]
        public void BrandConfig_UsesWorkingTitleAndSupportsSingleSettingRename()
        {
            ProjectBrandConfig brand = ScriptableObject.CreateInstance<ProjectBrandConfig>();
            Assert.AreEqual("Vaka Odası", brand.GameTitle);

            brand.SetGameTitle("Yeni Dosya Odası");
            Assert.AreEqual("Yeni Dosya Odası", brand.GameTitle);

            brand.SetGameTitle("   ");
            Assert.AreEqual("Yeni Dosya Odası", brand.GameTitle);
            Object.DestroyImmediate(brand);
        }

        [Test]
        public void CharacterCatalog_HasSixFemaleAndSixMaleUniqueDetectives()
        {
            CharacterCatalog catalog = ScriptableObject.CreateInstance<CharacterCatalog>();
            catalog.PopulateDefaultRoster();

            Assert.AreEqual(12, catalog.Characters.Count);

            int femaleCount = 0;
            int maleCount = 0;
            var uniqueIds = new HashSet<string>();

            foreach (DetectiveCharacterDefinition def in catalog.Characters)
            {
                Assert.IsTrue(uniqueIds.Add(def.CharacterId), $"Duplicate id: {def.CharacterId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.DisplayName));
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.PortraitResourceName));
                if (def.Gender == DetectiveGender.Female) femaleCount++;
                else maleCount++;
            }

            Assert.AreEqual(6, femaleCount);
            Assert.AreEqual(6, maleCount);
            Object.DestroyImmediate(catalog);
        }

        [Test]
        public void EvidenceService_AllowsOnlyOneHeldDocumentAndTracksEpoch()
        {
            var service = new LocalEvidenceService();
            Assert.IsFalse(service.IsHoldingDocument);

            int initialEpoch = service.GetOwnershipEpoch("test_doc_a");
            Assert.IsTrue(service.TryPickUp("test_doc_a"));
            Assert.Greater(service.GetOwnershipEpoch("test_doc_a"), initialEpoch);

            Assert.IsFalse(service.TryPickUp("test_doc_b"));
            Assert.IsTrue(service.TryRelease("test_doc_a"));
            Assert.IsTrue(service.TryPickUp("test_doc_b"));
        }

        [Test]
        public void AnnotationService_EnforcesAuthorOnlyDelete_UndoRedo_AndSessionIsolation()
        {
            var evidence = new LocalEvidenceService();
            var store = new CollaborativeAnnotationService(evidence, "session_room_1", "author_alice");

            var strokeAlice = store.AddStroke(
                "test_doc_a",
                "page_01",
                AnnotationToolKind.Pen,
                "#1E2428",
                0.008f,
                new[] { new NormalizedPoint(0.2f, 0.3f), new NormalizedPoint(0.6f, 0.5f) },
                string.Empty,
                evidence.GetOwnershipEpoch("test_doc_a"),
                "author_alice",
                "Alice");

            var strokeBob = store.AddStroke(
                "test_doc_a",
                "page_01",
                AnnotationToolKind.Highlighter,
                "#D4A13E",
                0.015f,
                new[] { new NormalizedPoint(0.1f, 0.8f), new NormalizedPoint(0.7f, 0.8f) },
                string.Empty,
                evidence.GetOwnershipEpoch("test_doc_a"),
                "author_bob",
                "Bob");

            Assert.AreEqual(2, store.GetVisibleStrokes("test_doc_a", "page_01").Count);

            // Alice, Bob'un işaretini silemez!
            Assert.IsFalse(store.TryDeleteStroke("test_doc_a", "page_01", strokeBob.strokeId, "author_alice", evidence.GetOwnershipEpoch("test_doc_a")));
            Assert.AreEqual(2, store.GetVisibleStrokes("test_doc_a", "page_01").Count);

            // Başkasının notunu gizleme yalnızca yerel görünüm filtresidir
            store.HideOtherAuthorsNotes = true;
            Assert.AreEqual(1, store.GetVisibleStrokes("test_doc_a", "page_01").Count);
            store.HideOtherAuthorsNotes = false;
            Assert.AreEqual(2, store.GetVisibleStrokes("test_doc_a", "page_01").Count);

            // Alice kendi işaretini Undo/Redo yapabilir ve silme kimlikli işlem olarak günlüğe yazılır
            Assert.IsTrue(store.TryUndo("test_doc_a", "page_01", "author_alice", evidence.GetOwnershipEpoch("test_doc_a")));
            Assert.AreEqual(1, store.GetVisibleStrokes("test_doc_a", "page_01").Count);
            Assert.AreEqual(3, store.GetOperationLog("test_doc_a", "page_01").Count); // 2 Add + 1 Delete

            Assert.IsTrue(store.TryRedo("test_doc_a", "page_01", "author_alice", evidence.GetOwnershipEpoch("test_doc_a")));
            Assert.AreEqual(2, store.GetVisibleStrokes("test_doc_a", "page_01").Count);

            // Aynı dava başka odada (yeni sessionId) açıldığında notlar taşınmaz!
            store.StartNewSession("session_room_2", "author_alice");
            Assert.AreEqual(0, store.GetVisibleStrokes("test_doc_a", "page_01").Count);
        }

        [Test]
        public void AnnotationService_TracksOfflinePendingAck_AndRejectsStaleOwnership()
        {
            var evidence = new LocalEvidenceService();
            var store = new CollaborativeAnnotationService(evidence, $"session_stale_{System.Guid.NewGuid():N}", "author_local");

            int oldEpoch = evidence.GetOwnershipEpoch("test_doc_a");
            store.IsAuthorityConnected = false;

            store.AddStroke(
                "test_doc_a",
                "page_01",
                AnnotationToolKind.Strikeout,
                "#963F39",
                0.008f,
                new[] { new NormalizedPoint(0.15f, 0.4f), new NormalizedPoint(0.85f, 0.4f) },
                string.Empty,
                oldEpoch);

            // Bağlantı kopukken PendingAck olarak ayrı izlenir
            Assert.AreEqual(1, store.GetPendingAckCount("test_doc_a", "page_01"));
            Assert.AreEqual(1, store.GetVisibleStrokes("test_doc_a", "page_01").Count);

            // Belge başkasına geçer (sahiplik dönemi ilerler)
            evidence.AdvanceOwnershipEpoch("test_doc_a");

            bool rejectionEventFired = false;
            store.OnStaleOwnershipRejected += _ => rejectionEventFired = true;

            // Bağlantı geri geldiğinde eski sahiplikten gelen yazma sessizce uygulanmaz; reddedilir!
            store.IsAuthorityConnected = true;
            Assert.IsTrue(rejectionEventFired);
            Assert.AreEqual(0, store.GetPendingAckCount("test_doc_a", "page_01"));
            Assert.AreEqual(1, store.GetRejectedStaleCount("test_doc_a", "page_01"));
            Assert.AreEqual(0, store.GetVisibleStrokes("test_doc_a", "page_01").Count);
        }

        [Test]
        public void TurkishGlyphSet_ContainsAllMandatoryCharacters()
        {
            Assert.IsTrue(TurkishTextUtility.ContainsAllRequiredGlyphs(TurkishTextUtility.RequiredTurkishGlyphs));
        }
    }
}
