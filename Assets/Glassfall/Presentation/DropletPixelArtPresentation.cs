using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DropletController))]
    public sealed class DropletPixelArtPresentation : MonoBehaviour
    {
        private const string WaterDropletShaderName = "Glassfall/WaterDroplet";
        private const string DropletsSortingLayerName = "Droplets";

        private static readonly int FormStateId = Shader.PropertyToID("_FormState");
        private static readonly int LiquidStyleId = Shader.PropertyToID("_LiquidStyle");
        private static readonly int BaseTintId = Shader.PropertyToID("_BaseTint");
        private static readonly int PrimaryRimColorId = Shader.PropertyToID("_PrimaryRimColor");
        private static readonly int MirrorRimColorId = Shader.PropertyToID("_MirrorRimColor");
        private static readonly int MergedRimColorId = Shader.PropertyToID("_MergedRimColor");
        private static readonly int RefractionStrengthId = Shader.PropertyToID("_RefractionStrength");
        private static readonly int ChromaticSpreadId = Shader.PropertyToID("_ChromaticSpread");
        private static readonly int BodyOpacityId = Shader.PropertyToID("_BodyOpacity");
        private static readonly int SpecularIntensityId = Shader.PropertyToID("_SpecularIntensity");
        private static readonly int WobbleAmplitudeId = Shader.PropertyToID("_WobbleAmplitude");
        private static readonly int Speed01Id = Shader.PropertyToID("_Speed01");
        private static readonly int Contamination01Id = Shader.PropertyToID("_Contamination01");
        private static readonly int HitFlash01Id = Shader.PropertyToID("_HitFlash01");
        private static readonly int CleansePulse01Id = Shader.PropertyToID("_CleansePulse01");

        private static Sprite _sharedQuadSprite;

        [Header("Atmospheric Glass Visual")]
        [SerializeField] private bool useRefractionDropletVisual = true;
        [SerializeField] private Shader dropletShader;

        [SerializeField] private DropletController controller;
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private Sprite mergedSprite;
        [SerializeField] private Sprite splitPrimarySprite;
        [SerializeField] private Sprite splitMirrorSprite;
        [SerializeField] private ContaminationSystem contaminationSystem;

        [Header("Contamination Readability")]
        [SerializeField] private Color contaminationTint =
            new Color(1f, 0.42f, 0.18f, 1f);

        [Range(0f, 1f)]
        [SerializeField] private float taintedTintStrength = 0.22f;

        [Range(0f, 1f)]
        [SerializeField] private float corruptedTintStrength = 0.48f;

        [Range(0f, 1f)]
        [SerializeField] private float criticalTintStrength = 0.72f;

        private Sprite _lastAppliedSprite;
        private Material _runtimeDropletMaterial;
        private bool _refractionActive;
        private float _nextContaminationLookupTime;
        private MicroRunController _runController;
        private LiquidFormId _appliedLiquidForm = (LiquidFormId)(-1);

        public bool IsRefractionVisualActive => _refractionActive;
        public LiquidFormId AppliedLiquidForm => _appliedLiquidForm;

        private void Awake()
        {
            CacheDependencies();
            DropletSurfaceFeedback.EnsureInstalled(gameObject);
            RefreshNow();
        }

        private void LateUpdate()
        {
            RefreshNow();
        }

        private void OnDestroy()
        {
            if (_runtimeDropletMaterial != null)
            {
                if (Application.isPlaying)
                    Destroy(_runtimeDropletMaterial);
                else
                    DestroyImmediate(_runtimeDropletMaterial);
                _runtimeDropletMaterial = null;
            }
        }

        public void Configure(
            SpriteRenderer renderer,
            Sprite merged,
            Sprite splitPrimary,
            Sprite splitMirror)
        {
            controller = GetComponent<DropletController>();
            targetRenderer = renderer;
            mergedSprite = merged;
            splitPrimarySprite = splitPrimary;
            splitMirrorSprite = splitMirror;
            _lastAppliedSprite = null;
            RefreshNow();
        }

        public void ConfigureContamination(
            ContaminationSystem source,
            float taintedStrength = 0.22f,
            float corruptedStrength = 0.48f,
            float criticalStrength = 0.72f)
        {
            contaminationSystem = source;
            taintedTintStrength = Mathf.Clamp01(taintedStrength);
            corruptedTintStrength = Mathf.Clamp01(corruptedStrength);
            criticalTintStrength = Mathf.Clamp01(criticalStrength);
            ApplyContaminationVisual();
        }

        public void RefreshNow()
        {
            CacheDependencies();
            if (controller == null || targetRenderer == null)
                return;

            if (useRefractionDropletVisual && TryApplyRefractionVisual())
                return;

            _refractionActive = false;
            Sprite desired = ResolveSprite();
            if (desired != null && desired != _lastAppliedSprite)
            {
                targetRenderer.sprite = desired;
                _lastAppliedSprite = desired;
            }

            ApplyContaminationVisual();
        }

        private bool TryApplyRefractionVisual()
        {
            if (_runtimeDropletMaterial == null)
            {
                Shader shader = dropletShader != null
                    ? dropletShader
                    : Shader.Find(WaterDropletShaderName);
                if (shader == null)
                    return false;

                _runtimeDropletMaterial = new Material(shader)
                {
                    name = $"{name}_WaterDropletMaterial"
                };
                if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
                    targetRenderer.sortingLayerName = DropletsSortingLayerName;
            }

            Sprite quad = GetOrCreateSharedQuadSprite();
            if (targetRenderer.sprite != quad)
                targetRenderer.sprite = quad;
            if (targetRenderer.sharedMaterial != _runtimeDropletMaterial)
                targetRenderer.sharedMaterial = _runtimeDropletMaterial;

            targetRenderer.color = Color.white;
            _refractionActive = true;

            float formState = 0f;
            if (controller.IsSplitForm)
                formState = controller.MovementInputPolarity < 0f ? 2f : 1f;

            float maxSpeed = Mathf.Max(controller.MaxSpeed, 0.001f);
            float speed01 = Mathf.Clamp01(controller.CurrentSpeed / maxSpeed);

            if (contaminationSystem == null && Time.unscaledTime >= _nextContaminationLookupTime)
            {
                _nextContaminationLookupTime = Time.unscaledTime + 0.5f;
                contaminationSystem = FindAnyObjectByType<ContaminationSystem>();
                if (_runController == null)
                    _runController = FindAnyObjectByType<MicroRunController>();
            }

            ApplyActiveLiquidFormMaterial();

            float contam01 = contaminationSystem != null
                ? contaminationSystem.Value01
                : 0f;
            float hitFlash01 = contaminationSystem != null
                ? contaminationSystem.HitFlash01
                : 0f;
            float cleanse01 = contaminationSystem != null
                ? contaminationSystem.CleansePulse01
                : 0f;

            _runtimeDropletMaterial.SetFloat(FormStateId, formState);
            _runtimeDropletMaterial.SetFloat(Speed01Id, speed01);
            _runtimeDropletMaterial.SetFloat(Contamination01Id, contam01);
            _runtimeDropletMaterial.SetFloat(HitFlash01Id, hitFlash01);
            _runtimeDropletMaterial.SetFloat(CleansePulse01Id, cleanse01);
            return true;
        }

        private void ApplyActiveLiquidFormMaterial()
        {
            if (_runtimeDropletMaterial == null)
                return;

            LiquidFormId desiredForm = (_runController != null && _runController.HasAppliedRunMetaModifiers)
                ? _runController.ActiveRunLiquidForm
                : MetaProgressionStore.SelectedLiquidForm;

            if (desiredForm == _appliedLiquidForm)
                return;

            _appliedLiquidForm = desiredForm;
            LiquidFormSpec spec = LiquidFormRules.GetSpec(desiredForm);
            _runtimeDropletMaterial.SetFloat(LiquidStyleId, spec.ShaderStyleIndex);
            _runtimeDropletMaterial.SetColor(BaseTintId, spec.BaseTint);
            _runtimeDropletMaterial.SetColor(PrimaryRimColorId, spec.PrimaryRimColor);
            _runtimeDropletMaterial.SetColor(MirrorRimColorId, spec.MirrorRimColor);
            _runtimeDropletMaterial.SetColor(MergedRimColorId, spec.MergedRimColor);
            _runtimeDropletMaterial.SetFloat(RefractionStrengthId, spec.RefractionStrength);
            _runtimeDropletMaterial.SetFloat(ChromaticSpreadId, spec.ChromaticSpread);
            _runtimeDropletMaterial.SetFloat(BodyOpacityId, spec.BodyOpacity);
            _runtimeDropletMaterial.SetFloat(SpecularIntensityId, spec.SpecularIntensity);
            _runtimeDropletMaterial.SetFloat(WobbleAmplitudeId, spec.WobbleAmplitude);
        }

        internal static Sprite GetOrCreateSharedQuadSprite()
        {
            if (_sharedQuadSprite != null)
                return _sharedQuadSprite;

            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                name = "Glassfall_SharedDropletQuadTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply(false, true);

            _sharedQuadSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f,
                0,
                SpriteMeshType.FullRect);
            _sharedQuadSprite.name = "Glassfall_SharedDropletQuadSprite";
            _sharedQuadSprite.hideFlags = HideFlags.HideAndDontSave;
            return _sharedQuadSprite;
        }

        private Sprite ResolveSprite()
        {
            if (!controller.IsSplitForm)
                return mergedSprite;

            return controller.MovementInputPolarity < 0f
                ? splitMirrorSprite
                : splitPrimarySprite;
        }

        private void CacheDependencies()
        {
            if (controller == null)
                controller = GetComponent<DropletController>();
            if (_runController == null && Time.unscaledTime >= _nextContaminationLookupTime)
            {
                _runController = FindAnyObjectByType<MicroRunController>();
                if (contaminationSystem == null)
                    contaminationSystem = FindAnyObjectByType<ContaminationSystem>();
                _nextContaminationLookupTime = Time.unscaledTime + 0.5f;
            }

            if (targetRenderer != null)
                return;

            Transform visualRoot = transform.Find("VisualRoot");
            if (visualRoot != null)
                targetRenderer = visualRoot.GetComponent<SpriteRenderer>();
        }

        private void ApplyContaminationVisual()
        {
            if (targetRenderer == null)
                return;

            if (contaminationSystem == null && Time.unscaledTime >= _nextContaminationLookupTime)
            {
                _nextContaminationLookupTime = Time.unscaledTime + 0.5f;
                contaminationSystem = FindAnyObjectByType<ContaminationSystem>();
                if (_runController == null)
                    _runController = FindAnyObjectByType<MicroRunController>();
            }

            ApplyActiveLiquidFormMaterial();

            if (contaminationSystem == null)
            {
                targetRenderer.color = Color.white;
                return;
            }

            float strength = contaminationSystem.State switch
            {
                ContaminationState.Tainted => taintedTintStrength,
                ContaminationState.Corrupted => corruptedTintStrength,
                ContaminationState.Critical => criticalTintStrength,
                ContaminationState.Contaminated =>
                    Mathf.Min(0.88f, criticalTintStrength + 0.12f),
                _ => 0f
            };

            if (contaminationSystem.State == ContaminationState.Corrupted)
            {
                strength += Mathf.Sin(Time.unscaledTime * 10f) * 0.025f;
            }
            else if (contaminationSystem.State == ContaminationState.Critical)
            {
                strength += Mathf.Sin(Time.unscaledTime * 18f) * 0.065f;
            }

            Color stateColor = Color.Lerp(
                Color.white,
                contaminationTint,
                Mathf.Clamp01(strength));
            float hitFlash = contaminationSystem.HitFlash01;
            if (hitFlash > 0f)
            {
                stateColor = Color.Lerp(
                    stateColor,
                    new Color(1f, 0.52f, 0.20f, 1f),
                    0.58f * hitFlash);
            }

            float cleansePulse = contaminationSystem.CleansePulse01;
            if (cleansePulse > 0f)
            {
                float pulseStrength = Mathf.SmoothStep(
                    0f,
                    1f,
                    cleansePulse);
                stateColor = Color.Lerp(
                    stateColor,
                    new Color(0.68f, 1f, 1f, 1f),
                    0.72f * pulseStrength);
            }

            targetRenderer.color = stateColor;
        }

        private void OnValidate()
        {
            taintedTintStrength = Mathf.Clamp01(taintedTintStrength);
            corruptedTintStrength = Mathf.Clamp01(corruptedTintStrength);
            criticalTintStrength = Mathf.Clamp01(criticalTintStrength);
        }
    }
}
