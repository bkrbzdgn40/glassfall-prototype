using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Combat;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LineRenderer))]
    [RequireComponent(typeof(ArcHunter))]
    public sealed class ArcHunterVisual : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MicroBuildChoiceController buildController;
        [SerializeField] private SplitLinkCombat combat;

        [Range(12, 64)]
        [SerializeField] private int segments = 28;

        [Min(0.01f)]
        [SerializeField] private float ringWidth = 0.10f;

        [SerializeField] private Color idleColor =
            new Color(1f, 0.44f, 0.35f, 0.95f);

        [SerializeField] private Color conductiveColor =
            new Color(0.25f, 0.95f, 1f, 1f);

        [SerializeField] private Color hitColor =
            new Color(0.45f, 0.95f, 1f, 1f);

        [SerializeField] private Color conductiveHitColor =
            new Color(0.92f, 1f, 1f, 1f);

        [SerializeField] private Color capacitorHitColor =
            new Color(1f, 0.84f, 0.30f, 1f);

        [SerializeField] private Color defeatedColor =
            new Color(0.5f, 0.75f, 0.85f, 0.22f);

        private ArcHunter _hunter;
        private LineRenderer _line;
        private Material _runtimeMaterial;

        public void ConfigureReadability(
            MicroBuildChoiceController controller,
            SplitLinkCombat combatSource)
        {
            buildController = controller;
            combat = combatSource;
        }

        private void Awake()
        {
            _hunter = GetComponent<ArcHunter>();
            _line = GetComponent<LineRenderer>();

            if (buildController == null)
                buildController = FindFirstObjectByType<MicroBuildChoiceController>();
            if (combat == null)
                combat = FindFirstObjectByType<SplitLinkCombat>();

            ConfigureRenderer();
            RebuildCircle();
        }

        private void Update()
        {
            if (_hunter == null || _line == null)
                return;

            if (_hunter.IsDefeated)
            {
                _line.startColor = defeatedColor;
                _line.endColor = defeatedColor;
                _line.startWidth = ringWidth;
                _line.endWidth = ringWidth;
                transform.localScale = Vector3.one * 0.75f;
                return;
            }

            float conductivity = _hunter.Conductivity01;
            MicroBuildChoice selectedBuild =
                buildController != null
                    ? buildController.SelectedBuild
                    : MicroBuildChoice.None;

            Color idleStateColor = Color.Lerp(
                idleColor,
                conductiveColor,
                conductivity);

            Color hitStateColor = Color.Lerp(
                hitColor,
                conductiveHitColor,
                conductivity);

            float readabilityWidthMultiplier = 1f;

            if (selectedBuild == MicroBuildChoice.ConductiveFocus)
            {
                float emphasis = Mathf.Clamp01(conductivity);
                idleStateColor = Color.Lerp(
                    idleStateColor,
                    conductiveHitColor,
                    emphasis * 0.35f);
                hitStateColor = Color.Lerp(
                    hitStateColor,
                    Color.white,
                    emphasis * 0.25f);
                readabilityWidthMultiplier += emphasis * 0.30f;
            }
            else if (selectedBuild == MicroBuildChoice.Capacitor &&
                     _hunter.IsTakingLinkDamage)
            {
                float charge =
                    combat != null ? combat.CapacitorCharge01 : 0f;
                hitStateColor = Color.Lerp(
                    hitStateColor,
                    capacitorHitColor,
                    charge);
                readabilityWidthMultiplier += charge * 0.20f;
            }

            Color color = _hunter.IsTakingLinkDamage
                ? hitStateColor
                : idleStateColor;

            _line.startColor = color;
            _line.endColor = color;
            _line.startWidth = ringWidth * readabilityWidthMultiplier;
            _line.endWidth = ringWidth * readabilityWidthMultiplier;

            float conductivePulse = 1f +
                Mathf.Sin(Time.time * 10f) *
                0.025f *
                conductivity;

            if (selectedBuild == MicroBuildChoice.ConductiveFocus)
            {
                conductivePulse +=
                    Mathf.Sin(Time.time * 15f) *
                    0.018f *
                    conductivity;
            }

            float hitPulse = _hunter.IsTakingLinkDamage
                ? 1f + Mathf.Sin(Time.time * 24f) * 0.06f
                : 1f;

            transform.localScale =
                Vector3.one * conductivePulse * hitPulse;
        }

        private void ConfigureRenderer()
        {
            _line.useWorldSpace = false;
            _line.loop = true;
            _line.startWidth = ringWidth;
            _line.endWidth = ringWidth;
            _line.numCornerVertices = 2;
            _line.sortingOrder = 5;

            Shader shader = Shader.Find(
                "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                _runtimeMaterial = new Material(shader)
                {
                    name = "ArcHunterVisual_Runtime"
                };
                _line.material = _runtimeMaterial;
            }
        }

        private void RebuildCircle()
        {
            int count = Mathf.Max(12, segments);
            _line.positionCount = count;
            float radius = _hunter != null ? _hunter.InteractionRadius : 0.32f;

            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                _line.SetPosition(
                    i,
                    new Vector3(
                        Mathf.Cos(angle) * radius,
                        Mathf.Sin(angle) * radius,
                        0f));
            }
        }

        private void OnDestroy()
        {
            if (_runtimeMaterial != null)
                Destroy(_runtimeMaterial);
        }

        private void OnValidate()
        {
            segments = Mathf.Clamp(segments, 12, 64);
            ringWidth = Mathf.Max(0.01f, ringWidth);
        }
    }
}
