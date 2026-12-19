using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VakaOdasi.Core;
using VakaOdasi.Data;
using VakaOdasi.Interaction;
using VakaOdasi.Player;
using VakaOdasi.Room;

namespace VakaOdasi.Tests.PlayMode
{
    public sealed class Stage1RoomPlayModeTests
    {
        [UnityTest]
        public IEnumerator InteractionScanner_BlocksDocumentBehindWall()
        {
            GameObject camGo = new GameObject("TestCam");
            Camera cam = camGo.AddComponent<Camera>();
            camGo.transform.position = Vector3.zero;
            camGo.transform.rotation = Quaternion.identity;

            InteractionScanner scanner = camGo.AddComponent<InteractionScanner>();
            scanner.ConfigureCamera(cam);

            GameObject docGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            docGo.transform.position = new Vector3(0f, 0f, 1.8f);
            InspectableDocument doc = docGo.AddComponent<InspectableDocument>();

            yield return null;
            Assert.AreEqual(doc, scanner.FindBestTarget(camGo.transform.position, camGo.transform.forward));

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0f, 0f, 0.9f);
            wall.transform.localScale = new Vector3(2f, 2f, 0.2f);

            yield return null;
            Assert.IsNull(scanner.FindBestTarget(camGo.transform.position, camGo.transform.forward));

            Object.Destroy(wall);
            Object.Destroy(docGo);
            Object.Destroy(camGo);
        }

        [UnityTest]
        public IEnumerator AllTwelveCharacters_BuildRigAndShowHeldPaperOnRead()
        {
            var roster = CharacterCatalog.CreateDefaultRoster();
            Assert.AreEqual(12, roster.Count);

            GameObject holder = new GameObject("RigHolder");
            DetectiveHumanoidRig rig = DetectiveHumanoidRig.BuildCharacter(holder.transform, roster[0]);
            yield return null;

            Assert.IsFalse(rig.IsPaperVisible);
            rig.SetHeldDocument("TEST BELGESİ A", reading: true);
            Assert.AreEqual(DetectiveAnimState.Read, rig.CurrentState);
            Assert.IsTrue(rig.IsPaperVisible);

            // Diğer 11 karaktere de sorunsuz yeniden inşa edilebildiğini doğrula
            for (int i = 1; i < roster.Count; i++)
            {
                rig.RebuildWithDefinition(roster[i]);
                Assert.AreEqual(roster[i].CharacterId, rig.CharacterId);
            }

            Object.Destroy(holder);
        }

        [UnityTest]
        public IEnumerator CompositionRoot_EnsuresSingleActiveAudioListener()
        {
            GameObject l1 = new GameObject("L1", typeof(AudioListener));
            GameObject l2 = new GameObject("L2", typeof(AudioListener));
            yield return null;

            AppCompositionRoot.EnsureSingleAudioListener();

#if UNITY_6000_5_OR_NEWER
            AudioListener[] all = Object.FindObjectsByType<AudioListener>();
#else
            AudioListener[] all = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
#endif
            int enabledCount = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].enabled) enabledCount++;
            }

            Assert.AreEqual(1, enabledCount);

            Object.Destroy(l1);
            Object.Destroy(l2);
        }
    }
}
