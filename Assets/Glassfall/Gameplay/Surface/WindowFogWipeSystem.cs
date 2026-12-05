using System;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Gameplay.Surface
{
    /// <summary>
    /// Live window condensation fog layer that players physically wipe crystal-clear
    /// as their droplets, split mirror, or the mega wiper glide across the glass.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WindowFogWipeSystem : MonoBehaviour
    {
        private const string FogShaderName = "Glassfall/WindowCondensationFog";
        private const int GridW = 96;
        private const int GridH = 54;

        [Header("Condensation Tuning")]
        [Range(0.01f, 0.25f)] [SerializeField] private float recondenseRate = 0.032f;
        [Range(0.2f, 1.0f)] [SerializeField] private float maxFogDensity = 0.72f;
        [Min(0.4f)] [SerializeField] private float dropletWipeRadius = 1.15f;

        private MicroRunController _runController;
        private DropletSplitSystem _splitSystem;
        private Collider2D _playableBounds;

        private float[] _fogGrid;
        private Color32[] _pixelBuffer;
        private Texture2D _fogTexture;
        private Material _fogMaterial;
        private GameObject _fogQuad;
        private float _uploadCooldown;
        private bool _isNeonWorld;

        public event Action<float> FogWiped;

        public void Configure(
            MicroRunController run,
            DropletSplitSystem split,
            Collider2D bounds)
        {
            _runController = run;
            _splitSystem = split;
            _playableBounds = bounds;
            EnsureFogSurface();
            ResetFog(0.42f);
        }

        public void SetWorldStyle(bool isNeonWorld)
        {
            _isNeonWorld = isNeonWorld;
            if (_fogMaterial == null)
                return;

            if (isNeonWorld)
            {
                _fogMaterial.SetColor("_FogColor", new Color(0.22f, 0.34f, 0.56f, 0.28f));
                _fogMaterial.SetColor("_EdgeRimColor", new Color(0.32f, 0.94f, 1.0f, 0.34f));
                maxFogDensity = 0.58f;
                recondenseRate = 0.026f;
            }
            else
            {
                _fogMaterial.SetColor("_FogColor", new Color(0.76f, 0.87f, 0.96f, 0.38f));
                _fogMaterial.SetColor("_EdgeRimColor", new Color(0.84f, 0.98f, 1.0f, 0.30f));
                maxFogDensity = 0.74f;
                recondenseRate = 0.034f;
            }

            ResetFog(isNeonWorld ? 0.35f : 0.48f);
        }

        public void ResetFog(float initialDensity)
        {
            if (_fogGrid == null)
                return;

            float d = Mathf.Clamp(initialDensity, 0f, maxFogDensity);
            for (int i = 0; i < _fogGrid.Length; i++)
                _fogGrid[i] = d;
            UploadTexture();
        }

        /// <summary>
        /// Wipes a circular area of condensation fog clean and returns how much fog was removed.
        /// </summary>
        public float WipeWorldCircle(Vector2 worldPos, float worldRadius, float strength = 1f)
        {
            if (_fogGrid == null || _playableBounds == null || worldRadius <= 0.01f)
                return 0f;

            Bounds b = _playableBounds.bounds;
            float nx = Mathf.InverseLerp(b.min.x, b.max.x, worldPos.x);
            float ny = Mathf.InverseLerp(b.min.y, b.max.y, worldPos.y);
            if (nx < -0.1f || nx > 1.1f || ny < -0.1f || ny > 1.1f)
                return 0f;

            float rxCells = (worldRadius / Mathf.Max(0.1f, b.size.x)) * GridW;
            float ryCells = (worldRadius / Mathf.Max(0.1f, b.size.y)) * GridH;
            int cx = Mathf.RoundToInt(nx * (GridW - 1));
            int cy = Mathf.RoundToInt(ny * (GridH - 1));
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - rxCells));
            int maxX = Mathf.Min(GridW - 1, Mathf.CeilToInt(cx + rxCells));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - ryCells));
            int maxY = Mathf.Min(GridH - 1, Mathf.CeilToInt(cy + ryCells));

            float wipedTotal = 0f;
            for (int y = minY; y <= maxY; y++)
            {
                float dy = (y - cy) / Mathf.Max(0.5f, ryCells);
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x - cx) / Mathf.Max(0.5f, rxCells);
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= 1f)
                        continue;

                    float falloff = (1f - d2) * strength;
                    int idx = y * GridW + x;
                    float before = _fogGrid[idx];
                    float after = Mathf.Max(0f, before - falloff);
                    wipedTotal += before - after;
                    _fogGrid[idx] = after;
                }
            }

            if (wipedTotal > 0.02f)
                FogWiped?.Invoke(wipedTotal);

            return wipedTotal;
        }

        /// <summary>
        /// Wipes a full vertical strip clean (used by the Mega Wiper blade).
        /// </summary>
        public void WipeVerticalBand(float worldX, float halfWidth)
        {
            if (_fogGrid == null || _playableBounds == null)
                return;

            Bounds b = _playableBounds.bounds;
            float nx0 = Mathf.InverseLerp(b.min.x, b.max.x, worldX - halfWidth);
            float nx1 = Mathf.InverseLerp(b.min.x, b.max.x, worldX + halfWidth);
            int x0 = Mathf.Clamp(Mathf.FloorToInt(nx0 * (GridW - 1)), 0, GridW - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(nx1 * (GridW - 1)), 0, GridW - 1);

            for (int y = 0; y < GridH; y++)
            {
                int row = y * GridW;
                for (int x = x0; x <= x1; x++)
                {
                    _fogGrid[row + x] = 0f;
                }
            }
        }

        private void OnDestroy()
        {
            if (_fogQuad != null)
                Destroy(_fogQuad);
            if (_fogMaterial != null)
                Destroy(_fogMaterial);
            if (_fogTexture != null)
                Destroy(_fogTexture);
        }

        private void Update()
        {
            if (_fogGrid == null || _playableBounds == null || _runController == null)
                return;

            bool active = _runController.Phase != MicroRunPhase.ChooseBuild &&
                          _runController.Phase != MicroRunPhase.Failed &&
                          _runController.Phase != MicroRunPhase.Complete;
            if (_fogQuad != null)
                _fogQuad.SetActive(active);

            if (!active)
                return;

            float dt = Time.deltaTime;

            // Gentle organic re-condensation across the glass
            float add = recondenseRate * dt;
            for (int i = 0; i < _fogGrid.Length; i++)
            {
                if (_fogGrid[i] < maxFogDensity)
                    _fogGrid[i] = Mathf.Min(maxFogDensity, _fogGrid[i] + add);
            }

            // Player droplets wipe crystal-clear trails through the condensation
            if (_splitSystem != null)
            {
                WipeForDroplet(_splitSystem.PrimaryController);
                if (_splitSystem.IsSplit)
                    WipeForDroplet(_splitSystem.MirrorController);
            }

            _uploadCooldown -= dt;
            if (_uploadCooldown <= 0f)
            {
                UploadTexture();
                _uploadCooldown = 0.04f; // ~25 Hz smooth update
            }
        }

        private void WipeForDroplet(DropletController droplet)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;

            float radius = Mathf.Max(dropletWipeRadius, droplet.CurrentRadius * 2.15f);
            WipeWorldCircle(droplet.transform.position, radius, 0.92f);
        }

        private void EnsureFogSurface()
        {
            if (_fogQuad != null || _playableBounds == null)
                return;

            _fogGrid = new float[GridW * GridH];
            _pixelBuffer = new Color32[GridW * GridH];
            _fogTexture = new Texture2D(GridW, GridH, TextureFormat.RGBA32, false)
            {
                name = "Glassfall_WindowFogMask",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Shader shader = Shader.Find(FogShaderName);
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            _fogMaterial = new Material(shader)
            {
                name = "Glassfall_WindowFogMat",
                hideFlags = HideFlags.HideAndDontSave
            };
            _fogMaterial.SetTexture("_FogMask", _fogTexture);

            _fogQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _fogQuad.name = "WindowCondensationFogSurface";
            _fogQuad.transform.SetParent(transform, false);

            Collider col = _fogQuad.GetComponent<Collider>();
            if (col != null)
                Destroy(col);

            Bounds b = _playableBounds.bounds;
            _fogQuad.transform.position = new Vector3(b.center.x, b.center.y, -0.05f);
            _fogQuad.transform.localScale = new Vector3(b.size.x * 1.06f, b.size.y * 1.06f, 1f);

            MeshRenderer mr = _fogQuad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _fogMaterial;
            mr.sortingLayerName = "Default";
            mr.sortingOrder = 1;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            SetWorldStyle(_isNeonWorld);
        }

        private void UploadTexture()
        {
            if (_fogTexture == null || _fogGrid == null || _pixelBuffer == null)
                return;

            for (int i = 0; i < _fogGrid.Length; i++)
            {
                byte v = (byte)Mathf.Clamp(Mathf.RoundToInt(_fogGrid[i] * 255f), 0, 255);
                _pixelBuffer[i] = new Color32(v, v, v, 255);
            }

            _fogTexture.SetPixels32(_pixelBuffer);
            _fogTexture.Apply(false, false);
        }
    }
}
