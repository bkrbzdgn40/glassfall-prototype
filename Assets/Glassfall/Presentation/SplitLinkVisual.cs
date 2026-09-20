using Glassfall.Gameplay.Link;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LineRenderer))]
    public sealed class SplitLinkVisual : MonoBehaviour
    {
        [SerializeField] private SplitLinkSystem linkSystem;

        [Min(0.01f)]
        [SerializeField] private float width = 0.08f;

        [SerializeField] private Color linkColor =
            new Color(0.32f, 0.88f, 1f, 0.85f);

        private LineRenderer _line;
        private Material _runtimeMaterial;

        public void Configure(SplitLinkSystem source)
        {
            linkSystem = source;
        }

        private void Awake()
        {
            _line = GetComponent<LineRenderer>();
            if (linkSystem == null)
                linkSystem = GetComponent<SplitLinkSystem>();
            ConfigureRenderer();
        }

        private void LateUpdate()
        {
            if (_line == null)
                return;

            if (linkSystem == null ||
                !linkSystem.TryGetFullSegment(
                    out Vector2 start,
                    out Vector2 end))
            {
                _line.enabled = false;
                return;
            }

            _line.enabled = true;
            _line.SetPosition(0, start);
            _line.SetPosition(1, end);
        }

        private void ConfigureRenderer()
        {
            _line.useWorldSpace = true;
            _line.positionCount = 2;
            _line.startWidth = width;
            _line.endWidth = width;
            _line.startColor = linkColor;
            _line.endColor = linkColor;
            _line.numCapVertices = 4;
            _line.sortingOrder = 6;

            Shader shader = Shader.Find(
                "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                _runtimeMaterial = new Material(shader)
                {
                    name = "SplitLinkVisual_Runtime"
                };
                _line.material = _runtimeMaterial;
            }

            _line.enabled = false;
        }

        private void OnDestroy()
        {
            if (_runtimeMaterial != null)
                Destroy(_runtimeMaterial);
        }

        private void OnValidate()
        {
            width = Mathf.Max(0.01f, width);
            if (_line == null)
                _line = GetComponent<LineRenderer>();

            if (_line != null)
            {
                _line.startWidth = width;
                _line.endWidth = width;
                _line.startColor = linkColor;
                _line.endColor = linkColor;
            }
        }
    }
}
