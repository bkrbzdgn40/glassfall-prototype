using System.Collections.Generic;
using Glassfall.Gameplay.Combat;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class SnapMergeShockwaveVisual : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const int RingSegments = 40;

        [SerializeField] private SnapMergeBurstSystem burstSystem;
        [SerializeField] private Color snapMergeColor = new Color(0.55f, 1.55f, 1.75f, 1f);
        [SerializeField] private Color tidalRecoilColor = new Color(0.75f, 1.15f, 1.65f, 1f);
        [Min(0.05f)]
        [SerializeField] private float ringDurationSeconds = 0.30f;

        private readonly List<ActiveRing> _rings = new List<ActiveRing>(4);
        private Material _sharedMaterial;

        private sealed class ActiveRing
        {
            public LineRenderer Line;
            public Vector2 Center;
            public float TargetRadius;
            public float Elapsed;
            public float Duration;
            public Color BaseColor;
        }

        public void Configure(SnapMergeBurstSystem source)
        {
            Unsubscribe();
            burstSystem = source;
            Subscribe();
        }

        private void OnEnable()
        {
            if (burstSystem == null)
                burstSystem = GetComponent<SnapMergeBurstSystem>();
            if (burstSystem == null)
                burstSystem = FindAnyObjectByType<SnapMergeBurstSystem>();

            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            ClearRings();
        }

        private void OnDestroy()
        {
            ClearRings();
            if (_sharedMaterial != null)
            {
                Destroy(_sharedMaterial);
                _sharedMaterial = null;
            }
        }

        private void Update()
        {
            if (_rings.Count == 0)
                return;

            float dt = Time.deltaTime;
            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                ActiveRing ring = _rings[i];
                ring.Elapsed += dt;
                float t = Mathf.Clamp01(ring.Elapsed / Mathf.Max(ring.Duration, 0.01f));
                if (t >= 1f || ring.Line == null)
                {
                    if (ring.Line != null)
                        Destroy(ring.Line.gameObject);
                    _rings.RemoveAt(i);
                    continue;
                }

                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float currentRadius = Mathf.Lerp(ring.TargetRadius * 0.18f, ring.TargetRadius, eased);
                float alpha = (1f - t) * (1f - t);
                float width = Mathf.Lerp(0.16f, 0.025f, t);

                Color c = ring.BaseColor;
                c.a = alpha;
                ring.Line.startColor = c;
                ring.Line.endColor = c;
                ring.Line.startWidth = width;
                ring.Line.endWidth = width;

                for (int s = 0; s < RingSegments; s++)
                {
                    float angle = s * Mathf.PI * 2f / RingSegments;
                    ring.Line.SetPosition(
                        s,
                        new Vector3(
                            ring.Center.x + Mathf.Cos(angle) * currentRadius,
                            ring.Center.y + Mathf.Sin(angle) * currentRadius,
                            0f));
                }
            }
        }

        private void Subscribe()
        {
            if (burstSystem == null)
                return;

            burstSystem.BurstTriggered -= HandleBurst;
            burstSystem.BurstTriggered += HandleBurst;
        }

        private void Unsubscribe()
        {
            if (burstSystem == null)
                return;

            burstSystem.BurstTriggered -= HandleBurst;
        }

        private void HandleBurst(SnapMergeBurstEvent evt)
        {
            GlassfallAudioDirector.PlaySnapMergeBoom();
            EnsureMaterial();
            GameObject ringObj = new GameObject("SnapMergeShockwaveRing");
            ringObj.transform.SetParent(transform, false);
            LineRenderer line = ringObj.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = RingSegments;
            line.numCornerVertices = 2;
            if (_sharedMaterial != null)
                line.sharedMaterial = _sharedMaterial;

            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                line.sortingLayerName = DropletsSortingLayerName;
                line.sortingOrder = 2;
            }
            else
            {
                line.sortingOrder = 7;
            }

            Color color = evt.IsTidalRecoil ? tidalRecoilColor : snapMergeColor;
            if (evt.HitCount > 0)
                color *= 1.25f;

            _rings.Add(new ActiveRing
            {
                Line = line,
                Center = evt.Position,
                TargetRadius = Mathf.Max(0.4f, evt.Radius),
                Elapsed = 0f,
                Duration = ringDurationSeconds * Mathf.Lerp(0.85f, 1.15f, evt.Intensity01),
                BaseColor = color
            });
        }

        private void EnsureMaterial()
        {
            if (_sharedMaterial != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _sharedMaterial = new Material(shader)
                {
                    name = "SnapMergeShockwave_Shared"
                };
            }
        }

        private void ClearRings()
        {
            for (int i = 0; i < _rings.Count; i++)
            {
                if (_rings[i].Line != null)
                    Destroy(_rings[i].Line.gameObject);
            }
            _rings.Clear();
        }
    }
}
