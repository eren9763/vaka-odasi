using System;
using UnityEngine;

namespace VakaOdasi.Interaction
{
    public sealed class InteractionScanner : MonoBehaviour
    {
        [SerializeField] private Camera scanCamera;
        [SerializeField] private float maxScanDistance = 3.2f;
        [SerializeField] private float sphereCastRadius = 0.14f;
        [SerializeField] private LayerMask interactableMask = ~0;
        [SerializeField] private LayerMask occlusionMask = ~0;

        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
        private IInteractable currentTarget;

        public IInteractable CurrentTarget => currentTarget;
        public bool IsScanningEnabled { get; set; } = true;
        public event Action<IInteractable> OnTargetChanged;

        public void ConfigureCamera(Camera cam)
        {
            scanCamera = cam;
        }

        private void Update()
        {
            if (!IsScanningEnabled || scanCamera == null)
            {
                SetCurrentTarget(null);
                return;
            }

            IInteractable best = FindBestTarget(scanCamera.transform.position, scanCamera.transform.forward);
            SetCurrentTarget(best);
        }

        public IInteractable FindBestTarget(Vector3 origin, Vector3 forward)
        {
            int hitCount = Physics.SphereCastNonAlloc(
                origin,
                sphereCastRadius,
                forward,
                hitBuffer,
                maxScanDistance,
                interactableMask,
                QueryTriggerInteraction.Collide);

            IInteractable best = null;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (hit.collider == null) continue;

                IInteractable candidate = hit.collider.GetComponentInParent<IInteractable>();
                if (candidate == null || !candidate.CanInteract) continue;

                Transform focusPoint = candidate.FocusPoint != null ? candidate.FocusPoint : hit.collider.transform;
                float distance = Vector3.Distance(origin, focusPoint.position);
                if (distance > candidate.MaxInteractDistance) continue;

                if (!HasClearLineOfSight(origin, focusPoint.position, hit.collider))
                {
                    continue;
                }

                Vector3 dirToTarget = (focusPoint.position - origin).normalized;
                float alignment = Vector3.Dot(forward.normalized, dirToTarget);
                if (alignment < 0.72f) continue;

                float score = candidate.FocusPriority * 10f + alignment * 5f - distance;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        public bool HasClearLineOfSight(Vector3 origin, Vector3 targetPoint, Collider targetCollider)
        {
            if (Physics.Linecast(origin, targetPoint, out RaycastHit blockHit, occlusionMask, QueryTriggerInteraction.Ignore))
            {
                if (blockHit.collider == targetCollider)
                {
                    return true;
                }

                // Aynı interactable hiyerarşisindeki bir collider ise engel sayma
                IInteractable hitInteractable = blockHit.collider.GetComponentInParent<IInteractable>();
                IInteractable targetInteractable = targetCollider != null ? targetCollider.GetComponentInParent<IInteractable>() : null;
                if (hitInteractable != null && hitInteractable == targetInteractable)
                {
                    return true;
                }

                return false;
            }

            return true;
        }

        public void TriggerInteract()
        {
            if (currentTarget != null && currentTarget.CanInteract)
            {
                currentTarget.Interact();
            }
        }

        private void SetCurrentTarget(IInteractable next)
        {
            if (ReferenceEquals(currentTarget, next))
            {
                return;
            }

            if (currentTarget != null)
            {
                currentTarget.SetHighlighted(false);
            }

            currentTarget = next;

            if (currentTarget != null)
            {
                currentTarget.SetHighlighted(true);
            }

            OnTargetChanged?.Invoke(currentTarget);
        }
    }
}
