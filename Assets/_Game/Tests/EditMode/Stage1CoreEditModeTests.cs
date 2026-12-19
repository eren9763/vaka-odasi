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
        public void EvidenceService_AllowsOnlyOneHeldDocumentAtATime()
        {
            var service = new LocalEvidenceService();
            Assert.IsFalse(service.IsHoldingDocument);

            Assert.IsTrue(service.TryPickUp("test_doc_a"));
            Assert.AreEqual("test_doc_a", service.HeldDocumentId);

            // İkinci belge birincisi bırakılmadan alınamaz
            Assert.IsFalse(service.TryPickUp("test_doc_b"));
            Assert.AreEqual("test_doc_a", service.HeldDocumentId);

            Assert.IsFalse(service.TryRelease("test_doc_b"));
            Assert.IsTrue(service.TryRelease("test_doc_a"));
            Assert.IsFalse(service.IsHoldingDocument);

            Assert.IsTrue(service.TryPickUp("test_doc_b"));
            Assert.AreEqual("test_doc_b", service.HeldDocumentId);
        }

        [Test]
        public void SettingsStore_PersistsAndClampsLocalSettings()
        {
            string testKey = "VakaOdasi_TestSettings_Unit";
            PlayerPrefs.DeleteKey(testKey);

            var store = new PlayerPrefsSettingsStore(testKey);
            store.Save(new UserSettingsData
            {
                Nickname = "  TestDedektif  ",
                SelectedCharacterId = "det_m04",
                ReduceMotion = true,
                DisableCameraBob = true,
                LookSensitivity = 5.0f,
                MasterVolume = 0.65f,
                AmbientVolume = 0.45f,
                TextScale = 1.2f,
                QualityTier = GraphicsQualityTier.High
            });

            var reloaded = new PlayerPrefsSettingsStore(testKey);
            reloaded.Load();

            Assert.AreEqual("TestDedektif", reloaded.Current.Nickname);
            Assert.AreEqual("det_m04", reloaded.Current.SelectedCharacterId);
            Assert.IsTrue(reloaded.Current.ReduceMotion);
            Assert.IsTrue(reloaded.Current.DisableCameraBob);
            Assert.AreEqual(2.5f, reloaded.Current.LookSensitivity, 0.001f);
            Assert.AreEqual(0.65f, reloaded.Current.MasterVolume, 0.001f);
            Assert.AreEqual(0.45f, reloaded.Current.AmbientVolume, 0.001f);
            Assert.AreEqual(GraphicsQualityTier.High, reloaded.Current.QualityTier);

            PlayerPrefs.DeleteKey(testKey);
        }

        [Test]
        public void JoinCodeValidator_DetectsEmptyInvalidAndValidCodes()
        {
            JoinValidationResult empty = JoinCodeValidator.Validate("", "");
            Assert.IsFalse(empty.IsValid);
            Assert.AreEqual(JoinCodePreviewState.EmptyField, empty.ErrorState);

            JoinValidationResult invalid = JoinCodeValidator.Validate("12-AB", "");
            Assert.IsFalse(invalid.IsValid);
            Assert.AreEqual(JoinCodePreviewState.InvalidFormat, invalid.ErrorState);

            JoinValidationResult valid = JoinCodeValidator.Validate("vk4829", "");
            Assert.IsTrue(valid.IsValid);
            Assert.AreEqual(JoinCodePreviewState.None, valid.ErrorState);
        }

        [Test]
        public void TurkishGlyphSet_ContainsAllMandatoryCharacters()
        {
            Assert.IsTrue(TurkishTextUtility.ContainsAllRequiredGlyphs(TurkishTextUtility.RequiredTurkishGlyphs));
            Assert.IsFalse(TurkishTextUtility.ContainsAllRequiredGlyphs("ABC abc"));
        }

        [Test]
        public void OfflineServices_DoNotExposeFakeOnlineFeatures()
        {
            var room = new LocalOfflineRoomService();
            var comm = new OfflineCommunicationService();
            var entitlement = new LocalNoCatalogEntitlementService();
            var clock = new FreeExplorationClock();

            Assert.IsFalse(room.IsOnlineAvailable);
            Assert.IsFalse(room.CanCreateLiveRoom);
            Assert.AreEqual(0, room.GetPublicRooms().Count);
            Assert.IsFalse(comm.IsOnline);
            Assert.IsFalse(comm.IsMicrophonePermissionRequested);
            Assert.AreEqual("Çevrim dışı", comm.StatusLabel);
            Assert.IsFalse(entitlement.HasPublishedCases);
            Assert.AreEqual("Henüz yayımlanmış dava yok", entitlement.EmptyCatalogMessage);
            Assert.AreEqual("Serbest keşif", clock.DisplayLabel);
        }
    }
}
