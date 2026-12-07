using System.Collections.Generic;
using UnityEngine;

namespace Glassfall.Presentation
{
    public enum PixelEnemyArchetype
    {
        GlassStalker = 0,
        SparkMite = 1,
        HeatDryer = 2,
        FrostShell = 3,
        PrismSniper = 4,
        SplitLeech = 5
    }

    /// <summary>
    /// Reusable animated 32-bit pixel-art renderer for all regular enemies
    /// (Glass Stalker, Spark Mite, Heat Dryer). Always loads via Texture2D to prevent
    /// accidental multi-slice import mismatches and normalizes world scale accurately.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PixelEnemySpriteVisual : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>(8);
        private static readonly Dictionary<Sprite, Sprite[]> ChunkCache = new Dictionary<Sprite, Sprite[]>(8);
        private static Material _sharedUnlitMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            SpriteCache.Clear();
            ChunkCache.Clear();
            if (_sharedUnlitMat != null)
            {
                Object.DestroyImmediate(_sharedUnlitMat);
                _sharedUnlitMat = null;
            }
        }

        private PixelEnemyArchetype _archetype;
        private float _worldSize = 1.0f;
        private float _worldSizeMultiplier = 1.0f;
        private GameObject _visualChild;
        private SpriteRenderer _renderer;
        private Sprite _frame0;
        private Sprite _frame1;

        private Vector3 _lastPosition;
        private float _facingAngle;
        private float _animTime;
        private float _hitFlash;
        private bool _isHidden;

        public float EffectiveWorldSize => _worldSize * _worldSizeMultiplier;
        public PixelEnemyArchetype Archetype => _archetype;
        public Sprite CurrentSprite => _renderer != null && _renderer.sprite != null ? _renderer.sprite : _frame0;
        public float CurrentFacingAngle => _facingAngle;

        public static Sprite[] GetShatterChunkSprites(Sprite source)
        {
            if (source == null || source.texture == null)
                return null;

            if (ChunkCache.TryGetValue(source, out Sprite[] cached) &&
                cached != null &&
                cached.Length == 4 &&
                cached[0] != null)
            {
                return cached;
            }

            Texture2D tex = source.texture;
            Rect r = source.rect;
            float halfW = r.width * 0.5f;
            float halfH = r.height * 0.5f;
            float ppu = Mathf.Max(1f, source.pixelsPerUnit);

            Sprite[] chunks = new Sprite[4];
            chunks[0] = Sprite.Create(tex, new Rect(r.x, r.y + halfH, halfW, halfH), new Vector2(0.5f, 0.5f), ppu);
            chunks[1] = Sprite.Create(tex, new Rect(r.x + halfW, r.y + halfH, halfW, halfH), new Vector2(0.5f, 0.5f), ppu);
            chunks[2] = Sprite.Create(tex, new Rect(r.x, r.y, halfW, halfH), new Vector2(0.5f, 0.5f), ppu);
            chunks[3] = Sprite.Create(tex, new Rect(r.x + halfW, r.y, halfW, halfH), new Vector2(0.5f, 0.5f), ppu);

            ChunkCache[source] = chunks;
            return chunks;
        }

        public void Configure(PixelEnemyArchetype archetype, float desiredWorldSize)
        {
            _archetype = archetype;
            _worldSize = Mathf.Max(0.25f, desiredWorldSize);
            _worldSizeMultiplier = 1f;
            _lastPosition = transform.position;
            EnsureVisual();
            LoadFrames();
        }

        public void SetWorldSizeMultiplier(float multiplier)
        {
            _worldSizeMultiplier = Mathf.Max(0.25f, multiplier);
        }

        public void SetHidden(bool hidden)
        {
            _isHidden = hidden;
            if (_visualChild != null && _visualChild.activeSelf == hidden)
                _visualChild.SetActive(!hidden);
        }

        public void TriggerHitFlash()
        {
            _hitFlash = 0.12f;
        }

        public void SetCombatEmphasis(bool telegraphing, bool takingDamage)
        {
            if (_renderer == null)
                return;

            Color c = Color.white;
            if (telegraphing)
                c = new Color(1.25f, 0.92f, 0.65f, 1f);
            else if (takingDamage)
                c = new Color(0.80f, 1.15f, 1.30f, 1f);

            if (_hitFlash > 0f)
                c = Color.Lerp(c, new Color(1.6f, 1.6f, 1.6f, 1f), _hitFlash / 0.12f);

            _renderer.color = c;
        }

        private static Material GetSharedUnlitMaterial()
        {
            if (_sharedUnlitMat != null)
                return _sharedUnlitMat;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _sharedUnlitMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return _sharedUnlitMat;
        }

        private void LateUpdate()
        {
            if (_isHidden || _visualChild == null || _renderer == null)
                return;

            float dt = Time.deltaTime;
            _animTime += dt;
            if (_hitFlash > 0f)
                _hitFlash = Mathf.Max(0f, _hitFlash - dt);

            Vector3 delta = transform.position - _lastPosition;
            _lastPosition = transform.position;

            float parentScale = Mathf.Max(0.2f, transform.localScale.x);
            float baseScale = EffectiveWorldSize / parentScale;

            switch (_archetype)
            {
                case PixelEnemyArchetype.GlassStalker:
                {
                    // Sleek winged wasp: faces velocity smoothly + wing-buzz squash-stretch
                    if (delta.sqrMagnitude > 0.00008f)
                    {
                        float targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg + 90f;
                        _facingAngle = Mathf.LerpAngle(_facingAngle, targetAngle, Mathf.Clamp01(dt * 10f));
                    }
                    float buzz = Mathf.Sin(_animTime * 22f) * 0.06f;
                    _visualChild.transform.localRotation = Quaternion.Euler(0f, 0f, _facingAngle);
                    _visualChild.transform.localScale = new Vector3(baseScale * (1f + buzz), baseScale * (1f - buzz * 0.7f), 1f);
                    break;
                }

                case PixelEnemyArchetype.SparkMite:
                {
                    // Zippy crystal electric beetle: faces travel direction + rapid scuttle wobble
                    if (delta.sqrMagnitude > 0.00005f)
                    {
                        float targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 90f;
                        _facingAngle = Mathf.LerpAngle(_facingAngle, targetAngle, Mathf.Clamp01(dt * 12f));
                    }
                    float scuttle = Mathf.Sin(_animTime * 18f) * 8f;
                    float pulse = 1f + Mathf.Sin(_animTime * 12f) * 0.06f;
                    _visualChild.transform.localRotation = Quaternion.Euler(0f, 0f, _facingAngle + scuttle);
                    _visualChild.transform.localScale = new Vector3(baseScale * pulse, baseScale / pulse, 1f);
                    break;
                }

                case PixelEnemyArchetype.HeatDryer:
                {
                    // Thermal brass furnace coil: slow menacing rotation + 2-frame white-hot pulse!
                    _facingAngle += dt * 28f;
                    float pulse = 1f + Mathf.Sin(_animTime * 5.5f) * 0.055f;
                    _visualChild.transform.localRotation = Quaternion.Euler(0f, 0f, _facingAngle);
                    _visualChild.transform.localScale = new Vector3(baseScale * pulse, baseScale * pulse, 1f);
                    if (_frame0 != null && _frame1 != null)
                    {
                        bool hotFrame = Mathf.Sin(_animTime * 4.5f) > 0.15f;
                        _renderer.sprite = hotFrame ? _frame1 : _frame0;
                    }
                    break;
                }

                case PixelEnemyArchetype.FrostShell:
                {
                    // Armored hexagonal glacial carapace: slow heavy rotation + icy breathing pulse
                    _facingAngle += dt * 16f;
                    float breath = 1f + Mathf.Sin(_animTime * 4.2f) * 0.045f;
                    _visualChild.transform.localRotation = Quaternion.Euler(0f, 0f, _facingAngle);
                    _visualChild.transform.localScale = new Vector3(baseScale * breath, baseScale * breath, 1f);
                    break;
                }

                case PixelEnemyArchetype.PrismSniper:
                {
                    // Sleek crystal sniper drone: tracks movement smoothly (barrel faces up) + poised hover hum
                    if (delta.sqrMagnitude > 0.00004f)
                    {
                        float targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 90f;
                        _facingAngle = Mathf.LerpAngle(_facingAngle, targetAngle, Mathf.Clamp01(dt * 11f));
                    }
                    float hover = 1f + Mathf.Sin(_animTime * 11f) * 0.04f;
                    _visualChild.transform.localRotation = Quaternion.Euler(0f, 0f, _facingAngle);
                    _visualChild.transform.localScale = new Vector3(baseScale * hover, baseScale / hover, 1f);
                    break;
                }

                case PixelEnemyArchetype.SplitLeech:
                {
                    // Twin-lobed liquid mercury parasite: faces travel direction + pulsing split-lobe throb
                    if (delta.sqrMagnitude > 0.00005f)
                    {
                        float targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 90f;
                        _facingAngle = Mathf.LerpAngle(_facingAngle, targetAngle, Mathf.Clamp01(dt * 12f));
                    }
                    float throb = Mathf.Sin(_animTime * 14f) * 0.085f;
                    _visualChild.transform.localRotation = Quaternion.Euler(0f, 0f, _facingAngle);
                    _visualChild.transform.localScale = new Vector3(baseScale * (1f + throb), baseScale * (1f - throb * 0.65f), 1f);
                    break;
                }
            }
        }

        private void EnsureVisual()
        {
            if (_visualChild != null)
                return;

            _visualChild = new GameObject("PixelEnemySprite");
            _visualChild.transform.SetParent(transform, false);
            _visualChild.transform.localPosition = new Vector3(0f, 0f, -0.04f);

            _renderer = _visualChild.AddComponent<SpriteRenderer>();
            Material sharedMat = GetSharedUnlitMaterial();
            if (sharedMat != null)
                _renderer.sharedMaterial = sharedMat;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                _renderer.sortingLayerName = DropletsSortingLayerName;
                _renderer.sortingOrder = 4;
            }
            else
            {
                _renderer.sortingOrder = 8;
            }
        }

        private void LoadFrames()
        {
            switch (_archetype)
            {
                case PixelEnemyArchetype.GlassStalker:
                    _frame0 = LoadNormalizedSprite("Enemies/Enemy_GlassStalker");
                    _frame1 = null;
                    break;
                case PixelEnemyArchetype.SparkMite:
                    _frame0 = LoadNormalizedSprite("Enemies/Enemy_SparkMite");
                    _frame1 = null;
                    break;
                case PixelEnemyArchetype.HeatDryer:
                    _frame0 = LoadNormalizedSprite("Enemies/Enemy_HeatDryer");
                    _frame1 = LoadNormalizedSprite("Enemies/Enemy_HeatDryer_Hot");
                    break;
                case PixelEnemyArchetype.FrostShell:
                    _frame0 = LoadNormalizedSprite("Enemies/Enemy_FrostShell");
                    _frame1 = null;
                    break;
                case PixelEnemyArchetype.PrismSniper:
                    _frame0 = LoadNormalizedSprite("Enemies/Enemy_PrismSniper");
                    _frame1 = null;
                    break;
                case PixelEnemyArchetype.SplitLeech:
                    _frame0 = LoadNormalizedSprite("Enemies/Enemy_SplitLeech");
                    _frame1 = null;
                    break;
            }

            if (_renderer != null && _frame0 != null)
                _renderer.sprite = _frame0;
        }

        public static Sprite LoadNormalizedSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
                return null;
            if (SpriteCache.TryGetValue(resourcePath, out Sprite cached) && cached != null)
                return cached;

            // ALWAYS load full Texture2D (never Resources.Load<Sprite>, which can grab slice 0 if Multiple!)
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
                return null;

            tex.filterMode = FilterMode.Bilinear;
            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                Mathf.Max(tex.width, tex.height));
            SpriteCache[resourcePath] = sprite;
            return sprite;
        }
    }
}
