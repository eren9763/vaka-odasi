using System;
using UnityEngine;

namespace VakaOdasi.Interaction
{
    public sealed class InteractionScanner : MonoBehaviour
    {
        [SerializeField] private Camera scanCamera;
        [SerializeField] private float maxScanDistance = 3.5f;
        [SerializeField] private float sphereCastRadius = 0.18f;
        [SerializeField] private LayerMask interactableMask = ~0;
        [SerializeField] private LayerMask occlusionMask = ~0;
        [SerializeField] private float stickyHoldSeconds = 0.32f;

        private readonly RaycastHit[] hitBuffer = new RaycastHit[24];
        private IInteractable currentTarget;
        private float loseTargetTimer;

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
                ForceSetCurrentTarget(null);
                return;
            }

            Vector3 origin = scanCamera.transform.position;
            Vector3 forward = scanCamera.transform.forward;

            IInteractable best = FindBestTarget(origin, forward);

            if (best != null)
            {
                loseTargetTimer = stickyHoldSeconds;
                ForceSetCurrentTarget(best);
                return;
            }

            // Hedef titremesini (butonun kaybolup geri gelmesini) önleyen histerezis koruması
            if (currentTarget != null && currentTarget.CanInteract)
            {
                Transform fp = currentTarget.FocusPoint;
                if (fp != null)
                {
                    float dist = Vector3.Distance(origin, fp.position);
                    float align = Vector3.Dot(forward.normalized, (fp.position - origin).normalized);
                    if (dist <= currentTarget.MaxInteractDistance + 0.35f && align >= 0.48f && loseTargetTimer > 0f)
                    {
                        loseTargetTimer -= Time.unscaledDeltaTime;
                        return;
                    }
                }
            }

            ForceSetCurrentTarget(null);
        }

        public IInteractable FindBestTarget(Vector3 origin, Vector3 forward)
        {
            Vector3 fwd = forward.normalized;

            // 1. Önce tam merkezden ince ışın (doğrudan bakılan nesneye yüksek öncelik)
            IInteractable directCenter = null;
            if (Physics.Raycast(origin, fwd, out RaycastHit centerHit, maxScanDistance, interactableMask, QueryTriggerInteraction.Collide))
            {
                IInteractable cand = centerHit.collider != null ? centerHit.collider.GetComponentInParent<IInteractable>() : null;
                if (cand != null && cand.CanInteract && centerHit.distance <= cand.MaxInteractDistance)
                {
                    directCenter = cand;
                }
            }

            // 2. Küçük objeler ve sandalye sırtlıkları/kolçakları için geniş SphereCast taraması
            int hitCount = Physics.SphereCastNonAlloc(
                origin,
                sphereCastRadius,
                fwd,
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
                // Çarpma noktası (hit.point) sıfır ise (başlangıçta içindeyse) focusPoint kullan
                Vector3 samplePoint = hit.distance > 0.001f ? hit.point : focusPoint.position;

                float distance = Mathf.Min(Vector3.Distance(origin, samplePoint), Vector3.Distance(origin, focusPoint.position));
                if (distance > candidate.MaxInteractDistance) continue;

                // Hem çarpılan yüzey noktasından hem odak noktasından görüş hattı kontrolü (masa altı sandalye minderinin masaya takılmasını önler)
                bool losClear = HasClearLineOfSight(origin, samplePoint, hit.collider) ||
                                HasClearLineOfSight(origin, focusPoint.position, hit.collider);
                if (!losClear)
                {
                    continue;
                }

                float alignHit = Vector3.Dot(fwd, (samplePoint - origin).normalized);
                float alignFocus = Vector3.Dot(fwd, (focusPoint.position - origin).normalized);
                float alignment = Mathf.Max(alignHit, alignFocus);

                float minAlign = ReferenceEquals(candidate, currentTarget) ? 0.52f : 0.64f;
                if (alignment < minAlign) continue;

                float centerBonus = ReferenceEquals(candidate, directCenter) ? 12f : 0f;
                float stickyBonus = ReferenceEquals(candidate, currentTarget) ? 2.5f : 0f;
                float score = candidate.FocusPriority * 10f + centerBonus + stickyBonus + alignment * 6f - distance;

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
            Vector3 dir = targetPoint - origin;
            float dist = dir.magnitude;
            if (dist <= 0.05f) return true;

            // Hedef yüzeyin 2 cm önüne kadar kontrol et ki yüzeyin kendisi engel sayılmasın
            if (Physics.Raycast(origin, dir / dist, out RaycastHit blockHit, Mathf.Max(0.02f, dist - 0.02f), occlusionMask, QueryTriggerInteraction.Ignore))
            {
                if (blockHit.collider == targetCollider)
                {
                    return true;
                }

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

        private void ForceSetCurrentTarget(IInteractable next)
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
                loseTargetTimer = stickyHoldSeconds;
            }

            OnTargetChanged?.Invoke(currentTarget);
        }
    }
}
