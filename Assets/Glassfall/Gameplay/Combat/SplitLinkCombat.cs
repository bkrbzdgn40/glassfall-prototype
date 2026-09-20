using Glassfall.Gameplay.Link;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    public sealed class SplitLinkCombat : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SplitLinkSystem linkSystem;
        [SerializeField] private ArcHunter target;

        [Header("Link Damage")]
        [Min(0f)]
        [SerializeField] private float endpointInset = 0.45f;

        [Min(0f)]
        [SerializeField] private float hitPadding = 0.08f;

        [Min(0f)]
        [SerializeField] private float damagePerSecond = 7f;

        public void Configure(
            SplitLinkSystem source,
            ArcHunter hunter)
        {
            linkSystem = source;
            target = hunter;
        }

        private void Awake()
        {
            if (linkSystem == null)
                linkSystem = GetComponent<SplitLinkSystem>();
            if (linkSystem == null)
                linkSystem = FindFirstObjectByType<SplitLinkSystem>();
            if (target == null)
                target = FindFirstObjectByType<ArcHunter>();
        }

        private void OnDisable()
        {
            target?.SetTakingLinkDamage(false);
        }

        private void FixedUpdate()
        {
            if (target == null || target.IsDefeated || linkSystem == null)
            {
                target?.SetTakingLinkDamage(false);
                return;
            }

            if (!linkSystem.TryGetTrimmedSegment(
                    endpointInset,
                    out Vector2 start,
                    out Vector2 end))
            {
                target.SetTakingLinkDamage(false);
                return;
            }

            bool hit = SplitLinkGeometry.IsCircleTouchingSegment(
                target.transform.position,
                target.InteractionRadius + hitPadding,
                start,
                end);

            target.SetTakingLinkDamage(hit);
            if (hit)
                target.ApplyLinkDamage(damagePerSecond * Time.fixedDeltaTime);
        }

        private void OnValidate()
        {
            endpointInset = Mathf.Max(0f, endpointInset);
            hitPadding = Mathf.Max(0f, hitPadding);
            damagePerSecond = Mathf.Max(0f, damagePerSecond);
        }
    }
}
