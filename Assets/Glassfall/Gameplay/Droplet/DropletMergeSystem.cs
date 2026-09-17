using System;
using UnityEngine;

namespace Glassfall.Gameplay.Droplet
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DropletController))]
    public sealed class DropletMergeSystem : MonoBehaviour
    {
        public event Action<DropletMergeResult> DropletMerged;

        public int MergeCount { get; private set; }

        private DropletController _controller;

        private void Awake()
        {
            _controller = GetComponent<DropletController>();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            NeutralDroplet neutralDroplet =
                other.GetComponentInParent<NeutralDroplet>();

            if (neutralDroplet == null ||
                !neutralDroplet.TryConsume(out float consumedMass))
            {
                return;
            }

            float previousMass = _controller.CurrentMass;
            float newMass = previousMass + consumedMass;

            _controller.SetMass(newMass);
            MergeCount++;

            Destroy(neutralDroplet.gameObject);

            DropletMerged?.Invoke(
                new DropletMergeResult(
                    previousMass,
                    consumedMass,
                    newMass));
        }
    }

    public readonly struct DropletMergeResult
    {
        public DropletMergeResult(
            float previousMass,
            float consumedMass,
            float newMass)
        {
            PreviousMass = previousMass;
            ConsumedMass = consumedMass;
            NewMass = newMass;
        }

        public float PreviousMass { get; }
        public float ConsumedMass { get; }
        public float NewMass { get; }
    }
}
