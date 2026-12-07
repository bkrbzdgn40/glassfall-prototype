using Glassfall.Gameplay.Droplet;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NeutralDroplet))]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PickupPixelArtPresentation : MonoBehaviour
    {
        private const string WaterDropletShaderName = "Glassfall/WaterDroplet";
        private const string DropletsSortingLayerName = "Droplets";

        private static Material _sharedNeutralMaterial;
        private static Material _sharedRecoveryMaterial;

        [Header("Atmospheric Glass Visual")]
        [SerializeField] private bool useRefractionDropletVisual = true;

        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private Sprite neutralSprite;
        [SerializeField] private Sprite recoveryFragmentSprite;

        [Header("Recovery Fragment Readability")]
        [SerializeField] private Color recoverySpawnFlashColor =
            new Color(0.62f, 0.95f, 1f, 1f);

        [Min(0.01f)]
        [SerializeField] private float recoverySpawnFlashDuration = 0.22f;

        private Sprite _lastAppliedSprite;
        private bool _wasRecoveryFragment;
        private float _recoveryFlashRemaining;
        private bool _appliedRefractionMode;
        private bool _appliedRefractionRecovery;
        private RecoverableMassFragment _cachedRecoveryFragment;
        private bool _recoveryLookupChecked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            if (_sharedNeutralMaterial != null)
            {
                Object.DestroyImmediate(_sharedNeutralMaterial);
                _sharedNeutralMaterial = null;
            }
            if (_sharedRecoveryMaterial != null)
            {
                Object.DestroyImmediate(_sharedRecoveryMaterial);
                _sharedRecoveryMaterial = null;
            }
        }

        private void Awake()
        {
            CacheRenderer();
            RefreshNow();
        }

        private void LateUpdate()
        {
            RefreshNow();
            UpdateRecoverySpawnFeedback();
        }

        public void Configure(
            SpriteRenderer renderer,
            Sprite neutral,
            Sprite recoveryFragment)
        {
            targetRenderer = renderer;
            neutralSprite = neutral;
            recoveryFragmentSprite = recoveryFragment;
            _lastAppliedSprite = null;
            _appliedRefractionMode = false;
            _recoveryLookupChecked = false;
            RefreshNow();
        }

        public void ConfigureRecoveryFeedback(
            Color flashColor,
            float flashDuration = 0.22f)
        {
            recoverySpawnFlashColor = flashColor;
            recoverySpawnFlashDuration = Mathf.Max(0.01f, flashDuration);
        }

        public void RefreshNow()
        {
            CacheRenderer();
            if (targetRenderer == null)
                return;

            if (!_recoveryLookupChecked || _cachedRecoveryFragment == null)
            {
                _cachedRecoveryFragment = GetComponent<RecoverableMassFragment>();
                _recoveryLookupChecked = true;
            }
            bool isRecoveryFragment = _cachedRecoveryFragment != null;
            if (isRecoveryFragment && !_wasRecoveryFragment)
                _recoveryFlashRemaining = recoverySpawnFlashDuration;
            _wasRecoveryFragment = isRecoveryFragment;

            if (useRefractionDropletVisual && TryApplyRefractionVisual(isRecoveryFragment))
                return;

            _appliedRefractionMode = false;
            Sprite desired = isRecoveryFragment
                ? recoveryFragmentSprite
                : neutralSprite;

            if (desired == null || desired == _lastAppliedSprite)
                return;

            targetRenderer.sprite = desired;
            targetRenderer.color = Color.white;
            _lastAppliedSprite = desired;
        }

        private bool TryApplyRefractionVisual(bool isRecoveryFragment)
        {
            Material mat = GetOrCreateSharedPickupMaterial(isRecoveryFragment);
            if (mat == null)
                return false;

            if (!_appliedRefractionMode || _appliedRefractionRecovery != isRecoveryFragment)
            {
                Sprite quad = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
                targetRenderer.sprite = quad;
                targetRenderer.sharedMaterial = mat;
                if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
                    targetRenderer.sortingLayerName = DropletsSortingLayerName;
                targetRenderer.color = Color.white;
                _appliedRefractionMode = true;
                _appliedRefractionRecovery = isRecoveryFragment;
            }

            return true;
        }

        private static Material GetOrCreateSharedPickupMaterial(bool isRecovery)
        {
            if (isRecovery && _sharedRecoveryMaterial != null)
                return _sharedRecoveryMaterial;
            if (!isRecovery && _sharedNeutralMaterial != null)
                return _sharedNeutralMaterial;

            Shader shader = Shader.Find(WaterDropletShaderName);
            if (shader == null)
                return null;

            Material mat = new Material(shader)
            {
                name = isRecovery
                    ? "Glassfall_SharedRecoveryDropletMat"
                    : "Glassfall_SharedNeutralDropletMat",
                hideFlags = HideFlags.HideAndDontSave
            };

            mat.SetFloat("_RefractionStrength", 0.018f);
            mat.SetFloat("_ChromaticSpread", 0.002f);
            mat.SetFloat("_BodyOpacity", isRecovery ? 0.28f : 0.16f);
            mat.SetFloat("_SpecularIntensity", isRecovery ? 1.55f : 1.15f);
            mat.SetFloat("_CausticIntensity", isRecovery ? 0.85f : 0.45f);
            mat.SetFloat("_WobbleAmplitude", isRecovery ? 0.022f : 0.008f);
            mat.SetFloat("_ShadowOpacity", 0.26f);
            mat.SetColor(
                "_MergedRimColor",
                isRecovery
                    ? new Color(0.75f, 1.45f, 1.65f, 1f)
                    : new Color(0.55f, 1.05f, 1.25f, 1f));

            if (isRecovery)
                _sharedRecoveryMaterial = mat;
            else
                _sharedNeutralMaterial = mat;

            return mat;
        }

        private void UpdateRecoverySpawnFeedback()
        {
            if (targetRenderer == null || _recoveryFlashRemaining <= 0f)
                return;

            _recoveryFlashRemaining = Mathf.Max(
                0f,
                _recoveryFlashRemaining - Time.deltaTime);
            float normalized = 1f -
                _recoveryFlashRemaining /
                Mathf.Max(recoverySpawnFlashDuration, 0.01f);
            float envelope = Mathf.Sin(Mathf.Clamp01(normalized) * Mathf.PI);
            targetRenderer.color = Color.Lerp(
                Color.white,
                recoverySpawnFlashColor,
                envelope);

            if (_recoveryFlashRemaining <= 0f)
                targetRenderer.color = Color.white;
        }

        private void OnDisable()
        {
            if (targetRenderer != null)
                targetRenderer.color = Color.white;
        }

        private void OnValidate()
        {
            recoverySpawnFlashDuration = Mathf.Max(
                0.01f,
                recoverySpawnFlashDuration);
        }

        private void CacheRenderer()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<SpriteRenderer>();
        }
    }
}
