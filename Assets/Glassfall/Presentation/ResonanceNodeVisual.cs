using Glassfall.Gameplay.Encounter;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LineRenderer))]
    [RequireComponent(typeof(ResonanceNode))]
    public sealed class ResonanceNodeVisual : MonoBehaviour
    {
        private const string EntityCoreShaderName = "Glassfall/GlassEntityCore";
        private const string DropletsSortingLayerName = "Droplets";

        private static readonly int EntityModeId = Shader.PropertyToID("_EntityMode");
        private static readonly int PrimaryColorId = Shader.PropertyToID("_PrimaryColor");
        private static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        private static readonly int Health01Id = Shader.PropertyToID("_Health01");
        private static readonly int Completed01Id = Shader.PropertyToID("_Completed01");

        [Header("Atmospheric Glass Visual")]
        [SerializeField] private bool useGlassLightVisual = true;

        [SerializeField] private SpriteRenderer authoredSprite;

        [Range(12, 96)]
        [SerializeField] private int segments = 40;

        [Min(0.01f)]
        [SerializeField] private float ringWidth = 0.08f;

        [SerializeField] private Color idleColor =
            new Color(0.25f, 0.70f, 0.95f, 0.70f);

        [SerializeField] private Color chargingColor =
            new Color(0.45f, 1f, 0.88f, 0.95f);

        [SerializeField] private Color completedColor =
            new Color(0.95f, 1f, 1f, 0.35f);

        [Header("World Object Readability")]
        [Range(0f, 1f)]
        [SerializeField] private float ringAlphaMultiplier = 0.62f;

        [SerializeField] private int ringSortingOrder = 3;
        [SerializeField] private int spriteSortingOrder = 4;

        private ResonanceNode _node;
        private LineRenderer _line;
        private Material _runtimeMaterial;
        private Material _coreMaterial;
        private bool _wasCompleted;

        public void ConfigureWorldObjectReadability(
            SpriteRenderer sprite,
            float newRingWidth = 0.055f,
            float newRingAlphaMultiplier = 0.62f,
            int newRingSortingOrder = 3,
            int newSpriteSortingOrder = 4)
        {
            authoredSprite = sprite;
            ringWidth = Mathf.Max(0.01f, newRingWidth);
            ringAlphaMultiplier = Mathf.Clamp01(newRingAlphaMultiplier);
            ringSortingOrder = newRingSortingOrder;
            spriteSortingOrder = newSpriteSortingOrder;
            ApplyLayering();
        }

        private void Awake()
        {
            _node = GetComponent<ResonanceNode>();
            _line = GetComponent<LineRenderer>();
            CacheAuthoredSprite();
            ConfigureRenderer();
            EnsureGlassCoreVisual();
            RebuildCircle();
        }

        private void Update()
        {
            if (_node == null || _line == null)
                return;

            float pulse = 1f;
            Color color = idleColor;

            if (_node.IsCompleted)
            {
                if (!_wasCompleted)
                {
                    _wasCompleted = true;
                    CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
                    vfx?.PlayResonanceCompleteWave(transform.position);
                    Glassfall.Gameplay.Droplet.DropletSplitSystem playerSplit =
                        FindAnyObjectByType<Glassfall.Gameplay.Droplet.DropletSplitSystem>();
                    if (playerSplit != null && playerSplit.PrimaryTransform != null)
                        vfx?.PlayMassOrbsToTarget(transform.position, playerSplit.PrimaryTransform, 5);
                }

                color = completedColor;
                pulse = 1.10f;
            }
            else if (_node.IsLinkAligned)
            {
                _wasCompleted = false;
                color = Color.Lerp(
                    chargingColor,
                    Color.white,
                    _node.Charge01 * 0.35f);
                pulse = 1f + Mathf.Sin(Time.time * 14f) * 0.05f;
            }
            else
            {
                _wasCompleted = false;
            }

            color.a *= ringAlphaMultiplier;
            _line.startColor = color;
            _line.endColor = color;
            transform.localScale = Vector3.one * pulse;

            if (_coreMaterial != null)
            {
                _coreMaterial.SetFloat(Health01Id, _node.Charge01);
                _coreMaterial.SetFloat(Completed01Id, _node.IsCompleted ? 1f : 0f);
            }
        }

        private void EnsureGlassCoreVisual()
        {
            if (!useGlassLightVisual || authoredSprite == null)
                return;

            Shader shader = Shader.Find(EntityCoreShaderName);
            if (shader == null)
                return;

            if (_coreMaterial == null)
            {
                _coreMaterial = new Material(shader)
                {
                    name = "ResonanceNode_GlassCoreMat"
                };
                _coreMaterial.SetFloat(EntityModeId, 1f);
                _coreMaterial.SetColor(PrimaryColorId, new Color(0.32f, 0.85f, 1.35f, 1f));
                _coreMaterial.SetColor(SecondaryColorId, new Color(0.45f, 1.50f, 1.25f, 1f));
            }

            authoredSprite.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
            authoredSprite.sharedMaterial = _coreMaterial;
            authoredSprite.color = Color.white;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                authoredSprite.sortingLayerName = DropletsSortingLayerName;
                authoredSprite.sortingOrder = 0;
            }
        }

        private void ConfigureRenderer()
        {
            _line.useWorldSpace = false;
            _line.loop = true;
            _line.startWidth = ringWidth;
            _line.endWidth = ringWidth;
            _line.numCornerVertices = 2;
            _line.numCapVertices = 2;
            _line.sortingOrder = ringSortingOrder;

            Shader shader = Shader.Find(
                "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                _runtimeMaterial = new Material(shader)
                {
                    name = "ResonanceNodeVisual_Runtime"
                };
                _line.material = _runtimeMaterial;
            }

            ApplyLayering();
        }

        private void CacheAuthoredSprite()
        {
            if (authoredSprite != null)
                return;

            Transform child = transform.Find("PixelSprite");
            if (child != null)
                authoredSprite = child.GetComponent<SpriteRenderer>();
        }

        private void ApplyLayering()
        {
            if (_line == null)
                _line = GetComponent<LineRenderer>();
            if (_line != null)
                _line.sortingOrder = ringSortingOrder;

            CacheAuthoredSprite();
            if (authoredSprite != null)
                authoredSprite.sortingOrder = spriteSortingOrder;
        }

        private void RebuildCircle()
        {
            int count = Mathf.Max(12, segments);
            _line.positionCount = count;
            float radius = _node != null ? _node.InteractionRadius : 0.65f;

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
            if (_coreMaterial != null)
                Destroy(_coreMaterial);
        }

        private void OnValidate()
        {
            segments = Mathf.Clamp(segments, 12, 96);
            ringWidth = Mathf.Max(0.01f, ringWidth);
            ringAlphaMultiplier = Mathf.Clamp01(ringAlphaMultiplier);
            ApplyLayering();
        }
    }
}
