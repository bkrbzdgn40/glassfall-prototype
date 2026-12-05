using Glassfall.Gameplay.Droplet;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class WorldCameraFollow : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private DropletSplitSystem splitSystem;
        [SerializeField] private Collider2D worldBounds;
        [SerializeField] private Vector2 focusOffset;

        [Min(0.01f)]
        [SerializeField] private float followSharpness = 7f;

        [Min(0f)]
        [SerializeField] private float splitMidpointBias = 1f;

        private float _baseOrthoSize = -1f;
        private bool _bossCinematicActive;
        private Vector2 _bossCinematicTarget;
        private float _bossCinematicOrthoSize;
        private float _bossCinematicSharpness = 6f;
        private bool _bossCinematicClampToBounds = true;

        private bool _bossCombatFramingActive;
        private Vector2 _bossCombatTargetPos;
        private float _bossCombatLowBiasY = -0.60f;
        private float _bossCombatExtraOrthoSize = 0.55f;

        public float BaseOrthoSize => _baseOrthoSize > 0f
            ? _baseOrthoSize
            : (targetCamera != null ? targetCamera.orthographicSize : 5.4f);

        public bool IsBossCinematicActive => _bossCinematicActive;

        public void SetBossCinematicOverride(
            Vector2 targetWorldPos,
            float targetOrthoSize,
            float sharpness = 6f,
            bool clampToBounds = true)
        {
            CacheDependencies();
            CaptureBaseOrthoSize();
            _bossCinematicActive = true;
            _bossCinematicTarget = targetWorldPos;
            _bossCinematicOrthoSize = Mathf.Max(2.2f, targetOrthoSize);
            _bossCinematicSharpness = Mathf.Max(0.5f, sharpness);
            _bossCinematicClampToBounds = clampToBounds;
        }

        public void ClearBossCinematicOverride()
        {
            _bossCinematicActive = false;
        }

        public void SetBossCombatFraming(
            bool active,
            Vector2 bossWorldPos,
            float lowBiasY = -0.60f,
            float extraOrthoSize = 0.55f)
        {
            CacheDependencies();
            CaptureBaseOrthoSize();
            _bossCombatFramingActive = active;
            _bossCombatTargetPos = bossWorldPos;
            _bossCombatLowBiasY = lowBiasY;
            _bossCombatExtraOrthoSize = Mathf.Max(0f, extraOrthoSize);
        }

        public void Configure(
            DropletSplitSystem playerSplitSystem,
            Collider2D bounds,
            float sharpness = 7f,
            Vector2? offset = null,
            float midpointBias = 1f)
        {
            splitSystem = playerSplitSystem;
            worldBounds = bounds;
            followSharpness = Mathf.Max(0.01f, sharpness);
            focusOffset = offset ?? Vector2.zero;
            splitMidpointBias = Mathf.Max(0f, midpointBias);

            CacheDependencies();
            SnapToTarget();
        }

        private void Awake()
        {
            CacheDependencies();
            SnapToTarget();
        }

        private void OnEnable()
        {
            CacheDependencies();
            SnapToTarget();
        }

        private void LateUpdate()
        {
            CacheDependencies();
            if (targetCamera == null)
                return;

            CaptureBaseOrthoSize();
            float dt = Mathf.Max(0f, Time.unscaledDeltaTime);

            if (targetCamera.orthographic && _baseOrthoSize > 0f)
            {
                float desiredOrtho = _bossCinematicActive
                    ? _bossCinematicOrthoSize
                    : _bossCombatFramingActive
                        ? _baseOrthoSize + _bossCombatExtraOrthoSize
                        : _baseOrthoSize;
                float orthoSharpness = _bossCinematicActive ? _bossCinematicSharpness : 3.8f;
                float orthoBlend = 1f - Mathf.Exp(-orthoSharpness * dt);
                targetCamera.orthographicSize = Mathf.Lerp(
                    targetCamera.orthographicSize,
                    desiredOrtho,
                    orthoBlend);
            }

            Vector3 desired = ResolveDesiredPosition();
            float activeSharpness = _bossCinematicActive
                ? _bossCinematicSharpness
                : followSharpness;
            float blend = 1f - Mathf.Exp(-activeSharpness * dt);
            Vector3 current = transform.position;
            transform.position = Vector3.Lerp(current, desired, blend);
        }

        private void CaptureBaseOrthoSize()
        {
            if (_baseOrthoSize <= 0f && targetCamera != null && targetCamera.orthographic)
                _baseOrthoSize = targetCamera.orthographicSize;
        }

        private void CacheDependencies()
        {
            if (targetCamera == null)
                targetCamera = GetComponent<Camera>();

            if (splitSystem == null)
                splitSystem = FindAnyObjectByType<DropletSplitSystem>();

            if (worldBounds == null)
            {
                GameObject area = GameObject.Find("NeurtalSpawnArea");
                if (area == null)
                    area = GameObject.Find("NeutralSpawnArea");
                if (area != null)
                    worldBounds = area.GetComponent<Collider2D>();
            }
        }

        private void SnapToTarget()
        {
            if (targetCamera == null)
                return;

            transform.position = ResolveDesiredPosition();
        }

        private Vector3 ResolveDesiredPosition()
        {
            Vector3 current = transform.position;
            if (_bossCinematicActive)
            {
                Vector3 cineDesired = new Vector3(
                    _bossCinematicTarget.x,
                    _bossCinematicTarget.y,
                    current.z);
                return _bossCinematicClampToBounds
                    ? ClampToWorldBounds(cineDesired)
                    : cineDesired;
            }

            Vector2 focus = ResolveFocusPoint();
            if (_bossCombatFramingActive)
            {
                // Stage 7 (SCALE): subtly frame both player and looming boss, keeping camera slightly low
                // so the boss towers above the player droplet.
                Vector2 framed = Vector2.Lerp(focus, _bossCombatTargetPos, 0.24f);
                framed.y += _bossCombatLowBiasY;
                focus = framed;
            }

            Vector3 desired = new Vector3(
                focus.x + focusOffset.x,
                focus.y + focusOffset.y,
                current.z);
            return ClampToWorldBounds(desired);
        }

        private Vector2 ResolveFocusPoint()
        {
            if (splitSystem == null || splitSystem.PrimaryController == null)
                return transform.position;

            Vector2 primary = splitSystem.PrimaryController.transform.position;
            if (!splitSystem.IsSplit || splitSystem.MirrorController == null)
                return primary;

            Vector2 mirror = splitSystem.MirrorController.transform.position;
            Vector2 midpoint = (primary + mirror) * 0.5f;
            float bias = Mathf.Clamp01(splitMidpointBias);
            return Vector2.Lerp(primary, midpoint, bias);
        }

        private Vector3 ClampToWorldBounds(Vector3 desired)
        {
            if (worldBounds == null || targetCamera == null || !targetCamera.orthographic)
                return desired;

            Bounds bounds = worldBounds.bounds;
            float halfHeight = targetCamera.orthographicSize;
            float halfWidth = halfHeight * targetCamera.aspect;

            float minX = bounds.min.x + halfWidth;
            float maxX = bounds.max.x - halfWidth;
            float minY = bounds.min.y + halfHeight;
            float maxY = bounds.max.y - halfHeight;

            if (minX > maxX)
                desired.x = bounds.center.x;
            else
                desired.x = Mathf.Clamp(desired.x, minX, maxX);

            if (minY > maxY)
                desired.y = bounds.center.y;
            else
                desired.y = Mathf.Clamp(desired.y, minY, maxY);

            return desired;
        }

        private void OnValidate()
        {
            followSharpness = Mathf.Max(0.01f, followSharpness);
            splitMidpointBias = Mathf.Max(0f, splitMidpointBias);
        }
    }
}
