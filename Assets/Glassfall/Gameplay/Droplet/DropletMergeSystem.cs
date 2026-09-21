using System;
using UnityEngine;

namespace Glassfall.Gameplay.Droplet
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DropletController))]
    public sealed class DropletMergeSystem : MonoBehaviour
    {
        [Header("Neutral Collection")]
        [Min(0f)]
        [SerializeField] private float mergedCollectionMultiplier =
            NeutralCollectionRules.DefaultMergedMultiplier;

        [Min(0f)]
        [SerializeField] private float splitCollectionMultiplier =
            NeutralCollectionRules.DefaultSplitMultiplier;

        public event Action<DropletMergeResult> DropletMerged;

        public int MergeCount { get; private set; }

        private DropletController _controller;

        private void Awake()
        {
            _controller = GetComponent<DropletController>();
        }

        public void ConfigureNeutralCollection(
            float mergedMultiplier = NeutralCollectionRules.DefaultMergedMultiplier,
            float splitMultiplier = NeutralCollectionRules.DefaultSplitMultiplier)
        {
            mergedCollectionMultiplier = Mathf.Max(0f, mergedMultiplier);
            splitCollectionMultiplier = Mathf.Max(0f, splitMultiplier);
        }

        private void OnValidate()
        {
            mergedCollectionMultiplier = Mathf.Max(
                0f,
                mergedCollectionMultiplier);
            splitCollectionMultiplier = Mathf.Max(
                0f,
                splitCollectionMultiplier);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            NeutralDroplet neutralDroplet =
                other.GetComponentInParent<NeutralDroplet>();

            if (neutralDroplet == null ||
                !neutralDroplet.TryConsume(out float sourceMass))
            {
                return;
            }

            bool isSplitCollection =
                _controller != null && _controller.IsSplitForm;
            float collectionMultiplier = isSplitCollection
                ? splitCollectionMultiplier
                : mergedCollectionMultiplier;
            float gainedMass = NeutralCollectionRules.CalculateMassGain(
                sourceMass,
                isSplitCollection,
                mergedCollectionMultiplier,
                splitCollectionMultiplier);

            float previousMass = _controller.CurrentMass;
            float newMass = previousMass + gainedMass;

            _controller.SetMass(newMass);
            MergeCount++;

            Destroy(neutralDroplet.gameObject);

            DropletMerged?.Invoke(
                new DropletMergeResult(
                    previousMass,
                    gainedMass,
                    newMass,
                    sourceMass,
                    collectionMultiplier,
                    isSplitCollection));
        }
    }

    public readonly struct DropletMergeResult
    {
        public DropletMergeResult(
            float previousMass,
            float consumedMass,
            float newMass,
            float sourceMass,
            float collectionMultiplier,
            bool isSplitCollection)
        {
            PreviousMass = previousMass;
            ConsumedMass = consumedMass;
            NewMass = newMass;
            SourceMass = sourceMass;
            CollectionMultiplier = collectionMultiplier;
            IsSplitCollection = isSplitCollection;
        }

        public float PreviousMass { get; }
        public float ConsumedMass { get; }
        public float NewMass { get; }
        public float SourceMass { get; }
        public float CollectionMultiplier { get; }
        public bool IsSplitCollection { get; }
    }
}
