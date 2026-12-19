using UnityEngine;
using VakaOdasi.Data;
using VakaOdasi.Interaction;
using VakaOdasi.Player;

namespace VakaOdasi.Room
{
    /// <summary>
    /// Aşama 2 doğrulaması için sahnede bulunan yerel dış görünüm test dedektifi.
    /// 12 karakterin tamamının rig'ini, yürüme, bekleme, belge alma, tutma, okuma ve bırakma
    /// pozlarını ve eldeki belge kâğıdı görünümünü dışarıdan 360 derece doğrulamayı sağlar.
    /// </summary>
    public sealed class RemoteDetectiveTestActor : MonoBehaviour, IInteractable
    {
        [SerializeField] private CharacterCatalog catalog;
        [SerializeField] private int currentCharacterIndex = 6; // Varsayılan: Hakan Öztürk
        [SerializeField] private Vector3 patrolPointA = new Vector3(-2.15f, 0f, -1.25f);
        [SerializeField] private Vector3 patrolPointB = new Vector3(-2.15f, 0f, 1.45f);
        [SerializeField] private float walkSpeed = 1.15f;

        private DetectiveHumanoidRig activeRig;
        private bool isPatrolWalking;
        private bool movingToB = true;
        private int demoStepIndex;

        public string InteractableId => "remote_test_detective";
        public float MaxInteractDistance => 3.2f;
        public int FocusPriority => 1;
        public Transform FocusPoint => transform;
        public bool CanInteract => true;
        public DetectiveHumanoidRig ActiveRig => activeRig;
        public int CurrentCharacterIndex => currentCharacterIndex;

        public string ActionPrompt => $"Test Dedektifi: Poz Değiştir ({GetCurrentStateLabel()})";

        public void Configure(CharacterCatalog characterCatalog, Vector3 pointA, Vector3 pointB)
        {
            catalog = characterCatalog;
            patrolPointA = pointA;
            patrolPointB = pointB;
        }

        private void Start()
        {
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CharacterCatalog>();
                catalog.PopulateDefaultRoster();
            }
            SpawnOrUpdateCharacter(currentCharacterIndex);
        }

        private void Update()
        {
            if (!isPatrolWalking || activeRig == null)
            {
                return;
            }

            Vector3 target = movingToB ? patrolPointB : patrolPointA;
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;

            if (toTarget.magnitude < 0.08f)
            {
                movingToB = !movingToB;
                return;
            }

            Vector3 dir = toTarget.normalized;
            transform.position += dir * (walkSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Time.deltaTime * 7f);
        }

        public void SpawnOrUpdateCharacter(int index)
        {
            if (catalog == null || catalog.Characters == null || catalog.Characters.Count == 0) return;
            currentCharacterIndex = ((index % catalog.Characters.Count) + catalog.Characters.Count) % catalog.Characters.Count;
            DetectiveCharacterDefinition def = catalog.Characters[currentCharacterIndex];

            if (activeRig == null)
            {
                activeRig = DetectiveHumanoidRig.BuildCharacter(transform, def);
            }
            else
            {
                activeRig.RebuildWithDefinition(def);
            }

            ApplyDemoStep(demoStepIndex);
        }

        public void NextCharacter()
        {
            SpawnOrUpdateCharacter(currentCharacterIndex + 1);
        }

        public void CycleDemoPose()
        {
            demoStepIndex = (demoStepIndex + 1) % 6;
            ApplyDemoStep(demoStepIndex);
        }

        public void ApplyDemoStep(int step)
        {
            demoStepIndex = step;
            if (activeRig == null) return;

            isPatrolWalking = false;
            switch (step)
            {
                case 0:
                    activeRig.SetHeldDocument(string.Empty, false);
                    activeRig.SetAnimState(DetectiveAnimState.Idle);
                    break;
                case 1:
                    isPatrolWalking = true;
                    activeRig.SetHeldDocument(string.Empty, false);
                    activeRig.SetAnimState(DetectiveAnimState.Walk);
                    break;
                case 2:
                    activeRig.PlayPickUp("TEST BELGESİ A", DetectiveAnimState.Hold);
                    break;
                case 3:
                    activeRig.SetHeldDocument("TEST BELGESİ A", false);
                    break;
                case 4:
                    activeRig.SetHeldDocument("TEST BELGESİ B", true);
                    break;
                case 5:
                    activeRig.PlayRelease();
                    break;
            }
        }

        public string GetCurrentCharacterLabel()
        {
            if (catalog == null || catalog.Characters.Count == 0) return "Dedektif";
            return catalog.Characters[currentCharacterIndex].DisplayName;
        }

        public string GetCurrentStateLabel()
        {
            if (activeRig == null) return "Bekleme";
            switch (activeRig.CurrentState)
            {
                case DetectiveAnimState.Walk: return "Yürüme";
                case DetectiveAnimState.PickUp: return "Belge Alma";
                case DetectiveAnimState.Hold: return "Belge Tutma";
                case DetectiveAnimState.Read: return "Belge Okuma";
                case DetectiveAnimState.Release: return "Belge Bırakma";
                case DetectiveAnimState.Seated: return "Oturma";
                default: return "Bekleme";
            }
        }

        public void SetHighlighted(bool highlighted)
        {
        }

        public void Interact()
        {
            CycleDemoPose();
        }
    }
}
