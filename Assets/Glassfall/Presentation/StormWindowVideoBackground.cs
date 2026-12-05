using Glassfall.Gameplay.Run;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Renders the seamless pixel-art StormWindowWorldLoop video behind the playable arena
    /// whenever the run enters World 3 (STORM_WINDOW).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(VideoPlayer))]
    public sealed class StormWindowVideoBackground : MonoBehaviour
    {
        private const string StormWorldId = "STORM_WINDOW";
        private const string BlurShaderName = "Glassfall/VideoBackgroundBlur";

        [Header("References")]
        [SerializeField] private VideoClip stormClip;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Collider2D worldBounds;
        [SerializeField] private MicroRunController runController;

        [Header("Presentation")]
        [SerializeField] private int sortingOrder = -1085;
        [SerializeField] private float worldZ = 5.8f;
        [SerializeField] private float boundsCoverage = 1.05f;
        [SerializeField] private Color stormTint = new Color(0.76f, 0.84f, 0.96f, 1f);
        [Range(0f, 12f)] [SerializeField] private float blurRadiusPixels = 3.6f;
        [Range(0f, 1f)] [SerializeField] private float blurMix = 0.72f;
        [Range(0.5f, 1.1f)] [SerializeField] private float brightness = 0.84f;
        [Range(0f, 1.2f)] [SerializeField] private float saturation = 0.88f;

        private VideoPlayer _videoPlayer;
        private GameObject _surfaceObj;
        private MeshRenderer _renderer;
        private Material _material;
        private bool _isPlayingStorm;

        public void Configure(
            VideoClip clip,
            Camera cam,
            Collider2D bounds,
            MicroRunController run)
        {
            stormClip = clip;
            targetCamera = cam;
            worldBounds = bounds;
            runController = run;
        }

        private void Awake()
        {
            _videoPlayer = GetComponent<VideoPlayer>();
            if (targetCamera == null)
                targetCamera = Camera.main;
            if (runController == null)
                runController = FindAnyObjectByType<MicroRunController>();

            ConfigureVideoPlayer();
            EnsureSurface();
            SetSurfaceActive(false);
        }

        private void OnDestroy()
        {
            if (_material != null)
                Destroy(_material);
            if (_surfaceObj != null)
                Destroy(_surfaceObj);
        }

        private void Update()
        {
            bool shouldBeActive = runController != null &&
                                  stormClip != null &&
                                  string.Equals(runController.CurrentWorldId, StormWorldId, System.StringComparison.Ordinal);

            if (shouldBeActive && !_isPlayingStorm)
            {
                _isPlayingStorm = true;
                if (_videoPlayer != null)
                {
                    _videoPlayer.clip = stormClip;
                    _videoPlayer.Play();
                }
                SetSurfaceActive(true);
            }
            else if (!shouldBeActive && _isPlayingStorm)
            {
                _isPlayingStorm = false;
                if (_videoPlayer != null && _videoPlayer.isPlaying)
                    _videoPlayer.Stop();
                SetSurfaceActive(false);
            }

            if (_isPlayingStorm && _videoPlayer != null && _material != null && _videoPlayer.texture != null)
            {
                _material.mainTexture = _videoPlayer.texture;
                ApplyBlurMaterialProperties();
                FitSurfaceToBounds();
            }
        }

        private void ConfigureVideoPlayer()
        {
            if (_videoPlayer == null)
                return;

            _videoPlayer.playOnAwake = false;
            _videoPlayer.isLooping = true;
            _videoPlayer.renderMode = VideoRenderMode.APIOnly;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            _videoPlayer.skipOnDrop = true;
        }

        private void EnsureSurface()
        {
            if (_surfaceObj != null)
                return;

            _surfaceObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _surfaceObj.name = "StormWindowVideoSurface";
            _surfaceObj.transform.SetParent(transform, false);

            Collider col = _surfaceObj.GetComponent<Collider>();
            if (col != null)
                Destroy(col);

            Shader shader = Shader.Find(BlurShaderName);
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            _material = new Material(shader)
            {
                name = "Glassfall_StormWindowVideoMat",
                color = stormTint,
                hideFlags = HideFlags.HideAndDontSave
            };
            ApplyBlurMaterialProperties();

            _renderer = _surfaceObj.GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.sortingLayerName = "Default";
            _renderer.sortingOrder = sortingOrder;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;

            FitSurfaceToBounds();
        }

        private void ApplyBlurMaterialProperties()
        {
            if (_material == null || _material.shader == null)
                return;

            if (_material.shader.name == BlurShaderName)
            {
                _material.SetColor("_Tint", stormTint);
                _material.SetFloat("_Opacity", 0.96f);
                _material.SetFloat("_Brightness", brightness);
                _material.SetFloat("_Saturation", saturation);
                _material.SetFloat("_BlurRadius", blurRadiusPixels);
                _material.SetFloat("_BlurMix", blurMix);
                _material.SetFloat("_TargetAspect", targetCamera != null ? Mathf.Max(0.01f, targetCamera.aspect) : 16f / 9f);
            }
            else
            {
                _material.color = stormTint;
            }
        }

        private void FitSurfaceToBounds()
        {
            if (_surfaceObj == null)
                return;

            if (worldBounds != null)
            {
                Bounds b = worldBounds.bounds;
                _surfaceObj.transform.position = new Vector3(b.center.x, b.center.y, worldZ);
                _surfaceObj.transform.localScale = new Vector3(b.size.x * boundsCoverage, b.size.y * boundsCoverage, 1f);
            }
            else if (targetCamera != null)
            {
                float h = targetCamera.orthographicSize * 2f * boundsCoverage;
                float w = h * targetCamera.aspect;
                Vector3 c = targetCamera.transform.position;
                _surfaceObj.transform.position = new Vector3(c.x, c.y, worldZ);
                _surfaceObj.transform.localScale = new Vector3(w, h, 1f);
            }
        }

        private void SetSurfaceActive(bool active)
        {
            if (_surfaceObj != null && _surfaceObj.activeSelf != active)
                _surfaceObj.SetActive(active);
        }
    }
}
