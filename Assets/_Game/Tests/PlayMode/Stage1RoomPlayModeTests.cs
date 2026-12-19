using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VakaOdasi.Core;
using VakaOdasi.Interaction;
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

            // Araya duvar koy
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
        public IEnumerator DrawerAndTv_ToggleStateCorrectly()
        {
            GameObject drawerGo = new GameObject("Drawer");
            DeskDrawerInteractable drawer = drawerGo.AddComponent<DeskDrawerInteractable>();
            yield return null;

            Assert.IsFalse(drawer.IsOpen);
            drawer.Interact();
            Assert.IsTrue(drawer.IsOpen);
            drawer.Interact();
            Assert.IsFalse(drawer.IsOpen);

            GameObject tvGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            OfficeTvInteractable tv = tvGo.AddComponent<OfficeTvInteractable>();
            tv.Configure(tvGo.GetComponent<Renderer>(), null);
            yield return null;

            Assert.IsFalse(tv.IsPoweredOn);
            tv.TogglePower();
            Assert.IsTrue(tv.IsPoweredOn);
            tv.TogglePower();
            Assert.IsFalse(tv.IsPoweredOn);

            Object.Destroy(drawerGo);
            Object.Destroy(tvGo);
        }

        [UnityTest]
        public IEnumerator CompositionRoot_EnsuresSingleActiveAudioListener()
        {
            GameObject l1 = new GameObject("L1", typeof(AudioListener));
            GameObject l2 = new GameObject("L2", typeof(AudioListener));
            yield return null;

            AppCompositionRoot.EnsureSingleAudioListener();

            AudioListener[] all = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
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
