using Glassfall.Gameplay.Meta;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Water-constellation permanent Meta Skill Tree modal ("YETENEK AĞACI").
    /// Radial branching liquid-glass node web radiating from a central Origin Droplet,
    /// with pan & zoom navigation, glowing animated water conduits, circular medallions
    /// + starburst Keystones, prerequisite path highlighting, and floating frosted tooltips.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MetaSkillTreeOverlay : MonoBehaviour
    {
        private readonly struct DecorativeSpur
        {
            public readonly Vector2 From;
            public readonly Vector2 To;
            public readonly float BeadRadius;

            public DecorativeSpur(Vector2 from, Vector2 to, float beadRadius)
            {
                From = from;
                To = to;
                BeadRadius = beadRadius;
            }
        }

        private static MetaSkillTreeOverlay _instance;
        private static int _closedFrame = -1;

        public static bool IsOpen { get; private set; }
        public static bool WasClosedThisFrame => _closedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            IsOpen = false;
            _closedFrame = -1;
        }

        // Virtual constellation coordinates centered around Origin Droplet (0, 0)
        // Designed to fit comfortably inside 1280x720 AND 1920x1080 without forced panning.
        private static readonly Vector2[] NodePositions =
        {
            // Branch 0: Flow & Mass (Upper-Left sweeping water stream)
            new Vector2(-158f, -44f),   // 0: StartingMass (T1)
            new Vector2(-286f, -118f),  // 1: SurfaceSpeed (T2)
            new Vector2(-412f, -44f),   // 2: PurifiedMembrane (T3)
            new Vector2(-504f, -156f),  // 3: AvalancheStart (T4 Keystone)

            // Branch 1: Arc & Resonance (Upper-Right electric conduit arm)
            new Vector2(158f, -44f),    // 4: KeenLink (T1)
            new Vector2(286f, -118f),   // 5: EfficientCell (T2)
            new Vector2(412f, -44f),    // 6: CoreBreaker (T3)
            new Vector2(504f, -156f),   // 7: ShockwaveMaster (T4 Keystone)

            // Branch 2: Glass Mastery (Lower sweeping prism crescent)
            new Vector2(-44f, 112f),    // 8: WisdomDew (T1)
            new Vector2(-178f, 198f),   // 9: WideAttraction (T2)
            new Vector2(12f, 232f),     // 10: DoubleChance (T3)
            new Vector2(198f, 186f)     // 11: LiquidAlchemy (T4 Keystone)
        };

        // Faint atmospheric dormant capillary branches behind the main constellation (visual depth only)
        private static readonly DecorativeSpur[] AmbientCapillaries =
        {
            new DecorativeSpur(new Vector2(-158f, -44f), new Vector2(-218f, 44f), 7f),
            new DecorativeSpur(new Vector2(-286f, -118f), new Vector2(-264f, -214f), 8f),
            new DecorativeSpur(new Vector2(-264f, -214f), new Vector2(-348f, -242f), 6f),
            new DecorativeSpur(new Vector2(-412f, -44f), new Vector2(-498f, 28f), 8f),
            new DecorativeSpur(new Vector2(-498f, 28f), new Vector2(-565f, -12f), 6f),
            new DecorativeSpur(new Vector2(-412f, -44f), new Vector2(-384f, 64f), 7f),

            new DecorativeSpur(new Vector2(158f, -44f), new Vector2(218f, 44f), 7f),
            new DecorativeSpur(new Vector2(286f, -118f), new Vector2(264f, -214f), 8f),
            new DecorativeSpur(new Vector2(264f, -214f), new Vector2(348f, -242f), 6f),
            new DecorativeSpur(new Vector2(412f, -44f), new Vector2(498f, 28f), 8f),
            new DecorativeSpur(new Vector2(498f, 28f), new Vector2(565f, -12f), 6f),
            new DecorativeSpur(new Vector2(412f, -44f), new Vector2(384f, 64f), 7f),

            new DecorativeSpur(new Vector2(0f, 0f), new Vector2(0f, -148f), 8f),
            new DecorativeSpur(new Vector2(0f, -148f), new Vector2(-84f, -212f), 6f),
            new DecorativeSpur(new Vector2(0f, -148f), new Vector2(84f, -212f), 6f),

            new DecorativeSpur(new Vector2(-178f, 198f), new Vector2(-292f, 224f), 8f),
            new DecorativeSpur(new Vector2(-292f, 224f), new Vector2(-356f, 162f), 6f),
            new DecorativeSpur(new Vector2(12f, 232f), new Vector2(-44f, 304f), 6f),
            new DecorativeSpur(new Vector2(198f, 186f), new Vector2(316f, 212f), 8f),
            new DecorativeSpur(new Vector2(316f, 212f), new Vector2(374f, 146f), 6f)
        };

        private static readonly string[,] RankStrings =
        {
            { "0/1", "1/1", "1/1", "1/1" },
            { "0/2", "1/2", "2/2", "2/2" },
            { "0/3", "1/3", "2/3", "3/3" }
        };

        private bool _isOpen;
        private bool _readOnly;
        private bool _showNextRunNotice;
        private float _fade;
        private int _hoveredNodeIndex = -1;

        // Smooth pan & zoom state
        private Vector2 _panOffset;
        private float _zoom = 1f;
        private bool _isDragging;
        private Vector2 _dragLastMouse;

        // Cached strings to avoid per-Repaint GC allocations
        private int _cachedTotalXp = -1;
        private int _cachedSpentPoints = -1;
        private int _cachedLevel = -1;
        private string _cachedLevelLabel = string.Empty;
        private string _cachedXpLabel = string.Empty;
        private string _cachedPointsLabel = string.Empty;
        private float _cachedXpProgress01;
        private MetaSkillNodeSpec[] _specs;
        private readonly bool[] _hoveredPathFlags = new bool[MetaSkillTreeRules.NodeCount];
        private int _lastHoverPathIdx = -2;

        // Styles
        private GUIStyle _overlineStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _pillLabelStyle;
        private GUIStyle _xpLabelStyle;
        private GUIStyle _branchWatermarkStyle;
        private GUIStyle _nodeRankStyle;
        private GUIStyle _nodeCaptionStyle;
        private GUIStyle _originLabelStyle;
        private GUIStyle _tooltipTagStyle;
        private GUIStyle _tooltipTitleStyle;
        private GUIStyle _tooltipEffectStyle;
        private GUIStyle _tooltipDetailStyle;
        private GUIStyle _tooltipActionStyle;
        private GUIStyle _noticeStyle;
        private GUIStyle _buttonStyle;

        public static MetaSkillTreeOverlay EnsureInstalled()
        {
            if (_instance != null)
                return _instance;

            _instance = FindAnyObjectByType<MetaSkillTreeOverlay>();
            if (_instance != null)
                return _instance;

            GameObject host = new GameObject("GlassfallSkillTreeOverlay");
            _instance = host.AddComponent<MetaSkillTreeOverlay>();
            return _instance;
        }

        public static void Open(bool readOnly, bool showNextRunNotice = false)
        {
            MetaSkillTreeOverlay overlay = EnsureInstalled();
            overlay._readOnly = readOnly;
            overlay._showNextRunNotice = showNextRunNotice;
            overlay._isOpen = true;
            overlay._hoveredNodeIndex = -1;
            overlay._panOffset = Vector2.zero;
            overlay._zoom = 1f;
            overlay._isDragging = false;
            IsOpen = true;
        }

        public static void Close()
        {
            if (!IsOpen && (_instance == null || !_instance._isOpen))
                return;

            _closedFrame = Time.frameCount;
            IsOpen = false;
            if (_instance != null)
            {
                _instance._isOpen = false;
                _instance._hoveredNodeIndex = -1;
                _instance._isDragging = false;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
        }

        private void OnDisable()
        {
            if (_instance == this && _isOpen)
            {
                _isOpen = false;
                IsOpen = false;
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                IsOpen = false;
            }
        }

        private void Update()
        {
            if (_isOpen)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 1.0f);
                    Close();
                }

                if (Mouse.current != null)
                {
                    float scrollY = Mouse.current.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                    {
                        float step = scrollY > 0f ? 0.08f : -0.08f;
                        _zoom = Mathf.Clamp(_zoom + step, 0.78f, 1.45f);
                    }
                }
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _fade = Mathf.MoveTowards(_fade, _isOpen ? 1f : 0f, dt * 10f);
        }

        private void OnGUI()
        {
            if (!_isOpen && _fade <= 0.01f)
                return;

            EnsureStyles();
            RefreshCachedProfileStrings();

            float ease = _fade * _fade * (3f - 2f * _fade);
            float sw = Screen.width;
            float sh = Screen.height;

            GUI.depth = -250;
            Color prev = GUI.color;

            // Compute responsive constellation scale so all 12 nodes fit on 1280x720 and 1920x1080
            float baseScale = Mathf.Min(sw / 1240f, sh / 690f) * _zoom;
            Vector2 canvasCenter = new Vector2(sw * 0.5f, sh * 0.515f) + _panOffset;

            HandlePanInput(sw, sh);

            MetaProgressionProfile profile = MetaProgressionStore.Current;
            MetaSkillNodeSpec[] specs = _specs ?? (_specs = MetaSkillTreeRules.GetAllNodeSpecs());

            // 1. Deep nocturnal rain-glass backdrop + water-ripple constellation aura
            DrawConstellationBackdrop(sw, sh, canvasCenter, baseScale, ease);

            // 2. Faint dormant capillary web for rich constellation depth
            DrawAmbientCapillaryWeb(canvasCenter, baseScale, ease);

            // 3. Branch atmospheric labels floating organically near each arm
            DrawBranchWatermarks(canvasCenter, baseScale, ease);

            // 4. Primary glowing liquid conduits between Origin & all 12 nodes
            UpdateHoveredPathFlags(specs);
            DrawConstellationConduits(profile, specs, canvasCenter, baseScale, ease);

            // 5. Central Origin Droplet mandala + all 12 interactive constellation nodes
            DrawOriginCore(profile, canvasCenter, baseScale, ease);
            DrawInteractiveNodes(profile, specs, canvasCenter, baseScale, ease);

            // 6. Floating frosted tooltip card for hovered node
            if (_isOpen && _hoveredNodeIndex >= 0 && _hoveredNodeIndex < specs.Length)
                DrawFloatingNodeTooltip(profile, specs, _hoveredNodeIndex, canvasCenter, baseScale, sw, sh, ease);

            // 7. Sleek top/bottom HUD frame (Level, XP, Points, Respec, Recenter, Close)
            DrawHudBar(profile, sw, sh, ease);

            GUI.color = prev;
        }

        private void HandlePanInput(float sw, float sh)
        {
            if (!_isOpen || Event.current == null)
                return;

            Event e = Event.current;
            // Ignore drags starting inside the top HUD bar
            if (e.type == EventType.MouseDown && (e.button == 0 || e.button == 1 || e.button == 2))
            {
                if (e.mousePosition.y > 82f && e.mousePosition.y < sh - 52f && _hoveredNodeIndex < 0)
                {
                    _isDragging = true;
                    _dragLastMouse = e.mousePosition;
                }
            }
            else if (e.type == EventType.MouseDrag && _isDragging)
            {
                Vector2 delta = e.mousePosition - _dragLastMouse;
                _dragLastMouse = e.mousePosition;
                _panOffset += delta;
                float maxX = sw * 0.36f * _zoom;
                float maxY = sh * 0.36f * _zoom;
                _panOffset.x = Mathf.Clamp(_panOffset.x, -maxX, maxX);
                _panOffset.y = Mathf.Clamp(_panOffset.y, -maxY, maxY);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _isDragging)
            {
                _isDragging = false;
            }
        }

        private void DrawConstellationBackdrop(float sw, float sh, Vector2 center, float scale, float alpha)
        {
            // Deep abyssal rain-glass dark backdrop
            GUI.color = new Color(0.014f, 0.032f, 0.062f, 0.94f * alpha);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            Texture2D glow = MetaSkillTreeTextures.SoftGlow;

            // Soft oceanic nebula blooms tinting each branch region
            DrawSoftGlow(center + new Vector2(-320f, -85f) * scale, 560f * scale, new Color(0.08f, 0.72f, 0.78f, 0.14f * alpha), glow);
            DrawSoftGlow(center + new Vector2(320f, -85f) * scale, 560f * scale, new Color(0.95f, 0.48f, 0.14f, 0.12f * alpha), glow);
            DrawSoftGlow(center + new Vector2(0f, 195f) * scale, 540f * scale, new Color(0.16f, 0.56f, 0.98f, 0.14f * alpha), glow);
            DrawSoftGlow(center, 340f * scale, new Color(0.22f, 0.92f, 0.98f, 0.13f * alpha), glow);

            // Subtle concentric water-ripple rings expanding softly across the dark glass
            Texture2D ring = MetaSkillTreeTextures.NodeRing;
            float t = Time.unscaledTime;
            for (int r = 0; r < 3; r++)
            {
                float radius = (175f + r * 170f + Mathf.Sin(t * 0.45f + r * 1.4f) * 6f) * scale;
                float ringAlpha = (0.08f - r * 0.018f) * alpha;
                GUI.color = new Color(0.32f, 0.84f, 0.98f, ringAlpha);
                GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), ring);
            }

            // Delicate floating raindrop motes on the dark glass (zero GC deterministic positions)
            Texture2D bead = MetaSkillTreeTextures.DropletBead;
            for (int i = 0; i < 24; i++)
            {
                float hx = Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);
                float hy = Mathf.Repeat(Mathf.Sin(i * 78.233f) * 24634.6345f, 1f);
                float driftY = Mathf.Repeat(hy + t * (0.012f + (i % 4) * 0.004f), 1f);
                float px = hx * sw;
                float py = driftY * sh;
                float sz = (4f + (i % 4) * 2.2f);
                float twinkle = 0.10f + 0.10f * Mathf.Sin(t * 1.8f + i * 2.1f);
                GUI.color = new Color(0.55f, 0.88f, 1f, twinkle * alpha);
                GUI.DrawTexture(new Rect(px - sz * 0.5f, py - sz * 0.5f, sz, sz), bead);
            }
        }

        private void DrawAmbientCapillaryWeb(Vector2 center, float scale, float alpha)
        {
            Texture2D bead = MetaSkillTreeTextures.DropletBead;
            Color lineCol = new Color(0.24f, 0.44f, 0.58f, 0.16f * alpha);
            Color beadCol = new Color(0.32f, 0.56f, 0.72f, 0.24f * alpha);

            for (int i = 0; i < AmbientCapillaries.Length; i++)
            {
                DecorativeSpur spur = AmbientCapillaries[i];
                Vector2 a = center + spur.From * scale;
                Vector2 b = center + spur.To * scale;
                DrawConduitLine(a, b, 3.2f * scale, lineCol);

                float r = spur.BeadRadius * scale;
                Vector2 mid = Vector2.Lerp(a, b, 0.5f);
                GUI.color = beadCol;
                GUI.DrawTexture(new Rect(mid.x - r * 0.55f, mid.y - r * 0.55f, r * 1.1f, r * 1.1f), bead);
                GUI.DrawTexture(new Rect(b.x - r, b.y - r, r * 2f, r * 2f), bead);
            }
        }

        private void DrawBranchWatermarks(Vector2 center, float scale, float alpha)
        {
            DrawBranchLabel(center + new Vector2(-330f, -218f) * scale, "AKIŞ & KÜTLE", GetBranchColor(MetaSkillBranch.FlowAndMass), alpha);
            DrawBranchLabel(center + new Vector2(330f, -218f) * scale, "ARK & REZONANS", GetBranchColor(MetaSkillBranch.ArcAndResonance), alpha);
            DrawBranchLabel(center + new Vector2(0f, 304f) * scale, "CAM HAKİMİYETİ", GetBranchColor(MetaSkillBranch.GlassMastery), alpha);
        }

        private void DrawBranchLabel(Vector2 screenPos, string title, Color col, float alpha)
        {
            const float w = 220f;
            const float h = 24f;
            GUI.color = new Color(col.r, col.g, col.b, 0.52f * alpha);
            GUI.Label(new Rect(screenPos.x - w * 0.5f, screenPos.y - h * 0.5f, w, h), title, _branchWatermarkStyle);
        }

        private void DrawConstellationConduits(
            MetaProgressionProfile profile,
            MetaSkillNodeSpec[] specs,
            Vector2 center,
            float scale,
            float alpha)
        {
            float t = Time.unscaledTime;
            Texture2D bead = MetaSkillTreeTextures.DropletBead;

            for (int i = 0; i < specs.Length; i++)
            {
                MetaSkillNodeSpec spec = specs[i];
                Vector2 fromPos = spec.Prerequisite.HasValue
                    ? center + NodePositions[(int)spec.Prerequisite.Value] * scale
                    : center;
                Vector2 toPos = center + NodePositions[i] * scale;

                int rank = profile.GetRank(spec.Id);
                bool prereqMet = !spec.Prerequisite.HasValue || profile.GetRank(spec.Prerequisite.Value) >= 1;
                bool isMaxed = rank >= spec.MaxRank;
                bool onHoverPath = _hoveredPathFlags[i];
                Color branchCol = GetBranchColor(spec.Branch);

                Color conduitCol;
                float thickness;
                if (isMaxed)
                {
                    conduitCol = new Color(1f, 0.84f, 0.30f, 0.92f * alpha);
                    thickness = 9.5f * scale;
                }
                else if (rank > 0)
                {
                    conduitCol = new Color(branchCol.r, branchCol.g, branchCol.b, 0.88f * alpha);
                    thickness = 8.5f * scale;
                }
                else if (prereqMet)
                {
                    float pulse = 0.45f + 0.25f * Mathf.Sin(t * 4f + i);
                    conduitCol = new Color(branchCol.r, branchCol.g, branchCol.b, (onHoverPath ? 0.78f : pulse) * alpha);
                    thickness = (onHoverPath ? 7.5f : 6.0f) * scale;
                }
                else
                {
                    conduitCol = onHoverPath
                        ? new Color(branchCol.r * 0.7f, branchCol.g * 0.7f, branchCol.b * 0.7f, 0.52f * alpha)
                        : new Color(0.28f, 0.42f, 0.54f, 0.34f * alpha);
                    thickness = (onHoverPath ? 6.0f : 4.8f) * scale;
                }

                // Draw outer dark-channel track + luminous liquid conduit core
                DrawConduitLine(fromPos, toPos, thickness + 4f * scale, new Color(0.02f, 0.06f, 0.12f, 0.75f * alpha));
                DrawConduitLine(fromPos, toPos, thickness, conduitCol);

                // Beaded water-constellation chain pips along each conduit (t = 0.33 & 0.67)
                float pipRadius = (rank > 0 ? 5.2f : 4.2f) * scale;
                Color pipRimCol = isMaxed
                    ? new Color(1f, 0.88f, 0.36f, 0.94f * alpha)
                    : rank > 0
                        ? new Color(branchCol.r, branchCol.g, branchCol.b, 0.90f * alpha)
                        : prereqMet
                            ? new Color(branchCol.r, branchCol.g, branchCol.b, 0.56f * alpha)
                            : new Color(0.28f, 0.40f, 0.52f, 0.42f * alpha);
                for (int k = 1; k <= 2; k++)
                {
                    Vector2 pipPos = Vector2.Lerp(fromPos, toPos, k / 3f);
                    GUI.color = new Color(0.03f, 0.08f, 0.14f, 0.90f * alpha);
                    GUI.DrawTexture(new Rect(pipPos.x - pipRadius * 1.25f, pipPos.y - pipRadius * 1.25f, pipRadius * 2.5f, pipRadius * 2.5f), bead);
                    GUI.color = pipRimCol;
                    GUI.DrawTexture(new Rect(pipPos.x - pipRadius, pipPos.y - pipRadius, pipRadius * 2f, pipRadius * 2f), bead);
                }

                // Animated flowing luminous water-bead traveling from prerequisite to invested/available node!
                if (rank > 0 || (prereqMet && !_readOnly && profile.AvailableSkillPoints > 0))
                {
                    float flow = Mathf.Repeat(t * (rank > 0 ? 0.65f : 0.42f) + i * 0.23f, 1f);
                    Vector2 beadPos = Vector2.Lerp(fromPos, toPos, flow);
                    float beadSize = (rank > 0 ? 11f : 8f) * scale;
                    Color bCol = isMaxed ? new Color(1f, 0.96f, 0.72f, 0.92f * alpha) : new Color(0.88f, 1f, 1f, 0.84f * alpha);
                    GUI.color = bCol;
                    GUI.DrawTexture(new Rect(beadPos.x - beadSize * 0.5f, beadPos.y - beadSize * 0.5f, beadSize, beadSize), bead);
                }
            }
        }

        private void DrawOriginCore(MetaProgressionProfile profile, Vector2 center, float scale, float alpha)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.6f);
            float coreRadius = 48f * scale;
            Color aqua = new Color(0.28f, 0.95f, 1f, 1f);

            DrawSoftGlow(center, coreRadius * (3.6f + pulse * 0.35f), new Color(aqua.r, aqua.g, aqua.b, (0.28f + pulse * 0.10f) * alpha), MetaSkillTreeTextures.SoftGlow);

            // Dark liquid medallion base
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(center.x - coreRadius, center.y - coreRadius, coreRadius * 2f, coreRadius * 2f), MetaSkillTreeTextures.NodeFill);

            // Rotating subtle ornate liquid mandala ring
            Matrix4x4 prevMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Time.unscaledTime * 8f, center);
            GUI.color = new Color(0.62f, 0.96f, 1f, 0.92f * alpha);
            GUI.DrawTexture(new Rect(center.x - coreRadius * 1.15f, center.y - coreRadius * 1.15f, coreRadius * 2.3f, coreRadius * 2.3f), MetaSkillTreeTextures.OriginMandala);
            GUI.matrix = prevMatrix;

            // Level badge directly under the Origin Droplet
            Rect labelRect = new Rect(center.x - 74f, center.y + coreRadius + 4f * scale, 148f, 20f);
            GUI.color = new Color(0.82f, 0.97f, 1f, 0.92f * alpha);
            GUI.Label(labelRect, _cachedLevelLabel, _originLabelStyle);
        }

        private void DrawInteractiveNodes(
            MetaProgressionProfile profile,
            MetaSkillNodeSpec[] specs,
            Vector2 center,
            float scale,
            float alpha)
        {
            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            int newHover = -1;
            float t = Time.unscaledTime;

            Texture2D fillTex = MetaSkillTreeTextures.NodeFill;
            Texture2D ringTex = MetaSkillTreeTextures.NodeRing;
            Texture2D keystoneTex = MetaSkillTreeTextures.KeystoneFrame;
            Texture2D glowTex = MetaSkillTreeTextures.SoftGlow;

            for (int i = 0; i < specs.Length; i++)
            {
                MetaSkillNodeSpec spec = specs[i];
                bool isKeystone = spec.Tier == 4;
                Vector2 pos = center + NodePositions[i] * scale;
                float radius = (isKeystone ? 39f : 31f) * scale;

                int rank = profile.GetRank(spec.Id);
                bool isMaxed = rank >= spec.MaxRank;
                bool prereqMet = !spec.Prerequisite.HasValue || profile.GetRank(spec.Prerequisite.Value) >= 1;
                bool canInvest = !_readOnly && MetaSkillTreeRules.CanInvestPoint(profile, spec.Id);
                bool isHovered = Vector2.Distance(mousePos, pos) <= radius * 1.12f;
                if (isHovered)
                    newHover = i;

                Color branchCol = GetBranchColor(spec.Branch);
                Color frameCol;
                Color iconCol;
                float glowAlpha;

                if (isMaxed)
                {
                    frameCol = new Color(1f, 0.84f, 0.28f, 1f);
                    iconCol = new Color(1f, 0.97f, 0.84f, 1f);
                    glowAlpha = isHovered ? 0.52f : 0.34f;
                }
                else if (rank > 0)
                {
                    frameCol = Color.Lerp(branchCol, new Color(0.45f, 1f, 0.88f, 1f), 0.35f);
                    iconCol = new Color(0.95f, 1f, 1f, 1f);
                    glowAlpha = isHovered ? 0.48f : 0.28f;
                }
                else if (canInvest)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5.2f + i * 0.9f);
                    frameCol = Color.Lerp(branchCol, Color.white, isHovered ? 0.40f : pulse * 0.22f);
                    iconCol = new Color(0.90f, 0.98f, 1f, 0.96f);
                    glowAlpha = isHovered ? 0.45f : (0.18f + pulse * 0.14f);
                }
                else if (prereqMet)
                {
                    frameCol = new Color(branchCol.r * 0.65f, branchCol.g * 0.65f, branchCol.b * 0.65f, 0.82f);
                    iconCol = new Color(0.76f, 0.86f, 0.94f, 0.80f);
                    glowAlpha = isHovered ? 0.20f : 0.08f;
                }
                else
                {
                    frameCol = new Color(0.32f, 0.42f, 0.52f, 0.68f);
                    iconCol = new Color(0.45f, 0.56f, 0.66f, 0.52f);
                    glowAlpha = isHovered ? 0.14f : 0f;
                }

                float hoverScale = isHovered ? 1.09f : 1f;
                float rDraw = radius * hoverScale;

                // Soft luminous radial aura
                if (glowAlpha > 0.01f)
                    DrawSoftGlow(pos, rDraw * (isKeystone ? 3.4f : 2.9f), new Color(frameCol.r, frameCol.g, frameCol.b, glowAlpha * alpha), glowTex);

                // Dark liquid socket fill
                GUI.color = new Color(1f, 1f, 1f, (prereqMet ? 0.98f : 0.84f) * alpha);
                GUI.DrawTexture(new Rect(pos.x - rDraw, pos.y - rDraw, rDraw * 2f, rDraw * 2f), fillTex);

                // Ornate Keystone Starburst OR Circular Medallion Ring
                if (isKeystone)
                {
                    float starR = rDraw * 1.24f;
                    Matrix4x4 prevM = GUI.matrix;
                    if (isMaxed || canInvest)
                        GUIUtility.RotateAroundPivot(Mathf.Sin(t * 0.8f + i) * 6f, pos);
                    GUI.color = new Color(frameCol.r, frameCol.g, frameCol.b, alpha);
                    GUI.DrawTexture(new Rect(pos.x - starR, pos.y - starR, starR * 2f, starR * 2f), keystoneTex);
                    GUI.matrix = prevM;
                }
                else
                {
                    GUI.color = new Color(frameCol.r, frameCol.g, frameCol.b, alpha);
                    GUI.DrawTexture(new Rect(pos.x - rDraw * 1.06f, pos.y - rDraw * 1.06f, rDraw * 2.12f, rDraw * 2.12f), ringTex);
                }

                // Crisp bespoke water/glass icon centered inside medallion
                float iconSize = rDraw * (isKeystone ? 1.02f : 1.08f);
                GUI.color = new Color(iconCol.r, iconCol.g, iconCol.b, iconCol.a * alpha);
                GUI.DrawTexture(
                    new Rect(pos.x - iconSize * 0.5f, pos.y - iconSize * 0.5f, iconSize, iconSize),
                    MetaSkillTreeTextures.GetNodeIcon(spec.Id));

                // Compact rank badge tucked at bottom-right of medallion (e.g. "2/3" or "★")
                float badgeW = 34f * Mathf.Max(0.85f, scale);
                float badgeH = 16f * Mathf.Max(0.85f, scale);
                Rect badgeRect = new Rect(pos.x + rDraw * 0.22f, pos.y + rDraw * 0.42f, badgeW, badgeH);
                GlassUiTheme.DrawGlassPill(badgeRect, frameCol, alpha * (prereqMet ? 0.96f : 0.72f), isMaxed ? 0.42f : 0.22f);
                GUI.color = isMaxed
                    ? new Color(1f, 0.97f, 0.82f, alpha)
                    : new Color(0.94f, 0.98f, 1f, (prereqMet ? 0.96f : 0.68f) * alpha);
                GUI.Label(badgeRect, GetRankString(rank, spec.MaxRank), _nodeRankStyle);

                // Subtle short node caption underneath the medallion
                float capW = 136f * Mathf.Max(0.85f, scale);
                Rect capRect = new Rect(pos.x - capW * 0.5f, pos.y + rDraw + 4f * scale, capW, 18f);
                GUI.color = isHovered || rank > 0
                    ? new Color(0.96f, 0.99f, 1f, 0.95f * alpha)
                    : prereqMet
                        ? new Color(0.76f, 0.88f, 0.96f, 0.82f * alpha)
                        : new Color(0.52f, 0.64f, 0.74f, 0.56f * alpha);
                GUI.Label(capRect, spec.DisplayNameTr, _nodeCaptionStyle);

                // Click hit area (guarded by _isOpen to prevent clicks during close fade)
                Rect hitRect = new Rect(pos.x - rDraw, pos.y - rDraw, rDraw * 2f, rDraw * 2f);
                if (_isOpen && GUI.Button(hitRect, GUIContent.none, GUIStyle.none))
                {
                    if (canInvest && MetaProgressionStore.TryInvestPoint(spec.Id))
                    {
                        GlassfallAudioDirector.PlayCardSelect();
                        RefreshCachedProfileStrings();
                    }
                    else
                    {
                        GlassfallAudioDirector.PlayDropletPop(0.55f, 0.78f);
                    }
                }
            }

            if (Event.current == null || Event.current.type == EventType.Repaint || Event.current.type == EventType.Layout)
                _hoveredNodeIndex = newHover;
        }

        private void DrawFloatingNodeTooltip(
            MetaProgressionProfile profile,
            MetaSkillNodeSpec[] specs,
            int index,
            Vector2 center,
            float scale,
            float sw,
            float sh,
            float alpha)
        {
            MetaSkillNodeSpec spec = specs[index];
            Vector2 nodePos = center + NodePositions[index] * scale;
            Color branchCol = GetBranchColor(spec.Branch);
            int rank = profile.GetRank(spec.Id);
            bool isMaxed = rank >= spec.MaxRank;
            bool prereqMet = !spec.Prerequisite.HasValue || profile.GetRank(spec.Prerequisite.Value) >= 1;
            bool canInvest = !_readOnly && MetaSkillTreeRules.CanInvestPoint(profile, spec.Id);

            const float tipW = 304f;
            const float tipH = 148f;
            float offsetX = nodePos.x > sw * 0.55f ? -(tipW + 52f * scale) : (52f * scale);
            float tx = Mathf.Clamp(nodePos.x + offsetX, 18f, sw - tipW - 18f);
            float ty = Mathf.Clamp(nodePos.y - tipH * 0.5f, 84f, sh - tipH - 58f);
            Rect tip = new Rect(tx, ty, tipW, tipH);

            Color accent = isMaxed ? new Color(1f, 0.84f, 0.28f, 1f) : branchCol;
            GUI.color = new Color(1f, 1f, 1f, 0.98f * alpha);
            GlassUiTheme.DrawGlassPanel(tip, accent, topAccent: true);

            float pad = 14f;
            float innerW = tip.width - pad * 2f;

            // Top row: Branch / Tier tag + Rank pill
            string tag = spec.Tier == 4 ? "★ ZİRVE DÜĞÜMÜ" : $"KADEME {spec.Tier}  ·  {GetBranchTitle(spec.Branch)}";
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.95f * alpha);
            GUI.Label(new Rect(tip.x + pad, tip.y + 10f, innerW - 56f, 16f), tag, _tooltipTagStyle);

            Rect rankPill = new Rect(tip.xMax - pad - 48f, tip.y + 9f, 48f, 18f);
            GlassUiTheme.DrawGlassPill(rankPill, accent, alpha, isMaxed ? 0.36f : 0.18f);
            GUI.color = Color.white;
            GUI.Label(rankPill, GetRankString(rank, spec.MaxRank), _nodeRankStyle);

            // Title
            GUI.color = new Color(0.97f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(tip.x + pad, tip.y + 28f, innerW, 24f), spec.DisplayNameTr, _tooltipTitleStyle);

            // Effect summary
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.98f * alpha);
            GUI.Label(new Rect(tip.x + pad, tip.y + 52f, innerW, 20f), spec.EffectSummaryTr, _tooltipEffectStyle);

            // Detail copy
            GUI.color = new Color(0.78f, 0.90f, 0.98f, 0.92f * alpha);
            GUI.Label(new Rect(tip.x + pad, tip.y + 74f, innerW, 44f), spec.DetailTr, _tooltipDetailStyle);

            // Action status line at bottom of tooltip
            string actionLine;
            Color actionCol;
            if (isMaxed)
            {
                actionLine = "✓ MAKSİMUM SEVİYEDE";
                actionCol = new Color(1f, 0.90f, 0.42f, alpha);
            }
            else if (_readOnly)
            {
                actionLine = "Salt Okunur (Ana Menü / Koşu Sonunda Harca)";
                actionCol = new Color(0.74f, 0.84f, 0.94f, 0.88f * alpha);
            }
            else if (canInvest)
            {
                actionLine = "▸ TIKLA: +1 YETENEK PUANI YATIR";
                actionCol = new Color(0.32f, 0.98f, 0.86f, alpha);
            }
            else if (!prereqMet)
            {
                string reqName = MetaSkillTreeRules.GetNodeSpec(spec.Prerequisite.Value).DisplayNameTr;
                actionLine = $"🔒 ÖNCE AÇILMALI: {reqName}";
                actionCol = new Color(1f, 0.58f, 0.42f, 0.94f * alpha);
            }
            else
            {
                actionLine = "Yeterli yetenek puanı yok (XP kazanarak seviye atla)";
                actionCol = new Color(0.70f, 0.80f, 0.90f, 0.82f * alpha);
            }

            GUI.color = actionCol;
            GUI.Label(new Rect(tip.x + pad, tip.yMax - 25f, innerW, 18f), actionLine, _tooltipActionStyle);
        }

        private void DrawHudBar(MetaProgressionProfile profile, float sw, float sh, float alpha)
        {
            const float top = 16f;
            const float pad = 22f;

            // Top-left title + XP bar panel
            Rect leftHud = new Rect(pad, top, Mathf.Min(350f, sw * 0.32f), 58f);
            GlassUiTheme.DrawGlassPanel(leftHud, new Color(0.28f, 0.90f, 1f, 0.80f), topAccent: true);

            GUI.color = new Color(0.36f, 0.92f, 1f, 0.90f * alpha);
            GUI.Label(new Rect(leftHud.x + 14f, leftHud.y + 6f, leftHud.width - 28f, 14f), "KALICI SU TAKIMYILDIZI", _overlineStyle);

            GUI.color = new Color(0.96f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(leftHud.x + 14f, leftHud.y + 18f, 165f, 22f), "YETENEK AĞACI", _titleStyle);

            Rect xpBarRect = new Rect(leftHud.x + 14f, leftHud.y + 44f, leftHud.width - 28f, 7f);
            Color xpCol = profile.Level >= MetaSkillTreeRules.MaxLevel
                ? new Color(1f, 0.86f, 0.30f, alpha)
                : new Color(0.28f, 0.94f, 0.88f, alpha);
            GlassUiTheme.DrawGlassBar(xpBarRect, _cachedXpProgress01, xpCol);

            GUI.color = new Color(0.76f, 0.90f, 0.98f, 0.90f * alpha);
            GUI.Label(new Rect(leftHud.x + 168f, leftHud.y + 21f, leftHud.width - 182f, 18f), _cachedXpLabel, _xpLabelStyle);

            // Top-right action strip: Available Points + Recenter (when panned/zoomed) + Respec + Close
            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            float cursorX = sw - pad;
            const float btnH = 38f;
            float btnY = top + 10f;

            const float closeW = 136f;
            cursorX -= closeW;
            Rect closeRect = new Rect(cursorX, btnY, closeW, btnH);
            bool closeHover = closeRect.Contains(mousePos);
            GlassUiTheme.DrawGlassPill(closeRect, new Color(0.24f, 0.94f, 0.88f, 1f), alpha, closeHover ? 0.36f : 0.18f);
            GUI.color = new Color(0.95f, 1f, 0.99f, alpha);
            if (_isOpen && GUI.Button(closeRect, "KAPAT  [ESC]", _buttonStyle))
            {
                GlassfallAudioDirector.PlayDropletPop(0.75f, 1.0f);
                Close();
            }

            if (!_readOnly && profile.SpentSkillPoints > 0)
            {
                const float respecW = 166f;
                cursorX -= (respecW + 10f);
                Rect respecRect = new Rect(cursorX, btnY, respecW, btnH);
                bool hover = respecRect.Contains(mousePos);
                GlassUiTheme.DrawGlassPill(respecRect, new Color(1f, 0.56f, 0.36f, 1f), alpha, hover ? 0.34f : 0.16f);
                GUI.color = new Color(1f, 0.92f, 0.88f, alpha);
                if (_isOpen && GUI.Button(respecRect, "↺ SIFIRLA", _buttonStyle))
                {
                    MetaProgressionStore.RespecAll();
                    GlassfallAudioDirector.PlayDropletPop(0.82f, 0.90f);
                    RefreshCachedProfileStrings();
                }
            }

            if (_panOffset.sqrMagnitude > 4f || Mathf.Abs(_zoom - 1f) > 0.02f)
            {
                const float resetW = 112f;
                cursorX -= (resetW + 10f);
                Rect resetRect = new Rect(cursorX, btnY, resetW, btnH);
                bool rHover = resetRect.Contains(mousePos);
                GlassUiTheme.DrawGlassPill(resetRect, new Color(0.42f, 0.82f, 1f, 1f), alpha, rHover ? 0.32f : 0.15f);
                GUI.color = new Color(0.92f, 0.98f, 1f, alpha);
                if (_isOpen && GUI.Button(resetRect, "⌖ MERKEZLE", _buttonStyle))
                {
                    _panOffset = Vector2.zero;
                    _zoom = 1f;
                }
            }

            const float ptsW = 204f;
            cursorX -= (ptsW + 10f);
            Rect ptsRect = new Rect(cursorX, btnY, ptsW, btnH);
            bool hasPoints = profile.AvailableSkillPoints > 0;
            Color ptsAccent = hasPoints ? new Color(1f, 0.84f, 0.28f, 1f) : new Color(0.45f, 0.62f, 0.76f, 0.85f);
            GlassUiTheme.DrawGlassPill(ptsRect, ptsAccent, alpha, hasPoints ? 0.32f : 0.14f);
            GUI.color = hasPoints ? new Color(1f, 0.96f, 0.82f, alpha) : new Color(0.78f, 0.88f, 0.96f, 0.86f * alpha);
            GUI.Label(ptsRect, _cachedPointsLabel, _pillLabelStyle);

            // Bottom subtle contextual hint / notice pill
            string noticeText = _readOnly
                ? "Salt Okunur Görünüm  ·  Yetenek puanları Ana Menü veya Koşu Sonunda harcanır"
                : _showNextRunNotice
                    ? "Değişiklikler bir sonraki yeni koşuda geçerli olur (Boss kontrol noktası mevcut yapıyı korur)"
                    : "Düğümlere tıklayarak puan yatır  ·  Sürükle: Kaydır  ·  Tekerlek: Yakınlaştır  ·  Sıfırlama ücretsiz";
            Color noticeCol = _showNextRunNotice
                ? new Color(1f, 0.88f, 0.42f, 0.94f * alpha)
                : new Color(0.70f, 0.86f, 0.96f, 0.78f * alpha);

            GUI.color = noticeCol;
            GUI.Label(new Rect(pad, sh - 34f, sw - pad * 2f, 22f), noticeText, _noticeStyle);
        }

        private void UpdateHoveredPathFlags(MetaSkillNodeSpec[] specs)
        {
            if (_lastHoverPathIdx == _hoveredNodeIndex)
                return;

            _lastHoverPathIdx = _hoveredNodeIndex;
            for (int i = 0; i < _hoveredPathFlags.Length; i++)
                _hoveredPathFlags[i] = false;

            int cur = _hoveredNodeIndex;
            int guard = 0;
            while (cur >= 0 && cur < specs.Length && guard < 8)
            {
                _hoveredPathFlags[cur] = true;
                cur = specs[cur].Prerequisite.HasValue ? (int)specs[cur].Prerequisite.Value : -1;
                guard++;
            }
        }

        private static void DrawConduitLine(Vector2 a, Vector2 b, float thickness, Color color)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 1f)
                return;

            float angleDeg = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            Matrix4x4 prevMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angleDeg, a);
            GUI.color = color;
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, len, thickness), MetaSkillTreeTextures.Conduit);
            GUI.matrix = prevMatrix;
        }

        private static void DrawSoftGlow(Vector2 center, float diameter, Color color, Texture2D glowTex)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - diameter * 0.5f, center.y - diameter * 0.5f, diameter, diameter), glowTex);
        }

        private void RefreshCachedProfileStrings()
        {
            MetaProgressionProfile profile = MetaProgressionStore.Current;
            int spent = profile.SpentSkillPoints;
            if (profile.TotalXp == _cachedTotalXp &&
                spent == _cachedSpentPoints &&
                profile.Level == _cachedLevel)
            {
                return;
            }

            _cachedTotalXp = profile.TotalXp;
            _cachedSpentPoints = spent;
            _cachedLevel = profile.Level;

            if (profile.Level >= MetaSkillTreeRules.MaxLevel)
            {
                _cachedLevelLabel = $"★ SEVİYE {MetaSkillTreeRules.MaxLevel} (MAKS)";
                _cachedXpLabel = "MAKSİMUM SEVİYE";
                _cachedXpProgress01 = 1f;
            }
            else
            {
                MetaSkillTreeRules.ComputeLevelFromTotalXp(profile.TotalXp, out int xpInto, out int xpNeeded);
                _cachedLevelLabel = $"SEVİYE {profile.Level}";
                _cachedXpLabel = $"{xpInto} / {xpNeeded} XP";
                _cachedXpProgress01 = xpNeeded > 0 ? Mathf.Clamp01(xpInto / (float)xpNeeded) : 1f;
            }

            _cachedPointsLabel = $"★ PUAN: {profile.AvailableSkillPoints}";
        }

        private static string GetRankString(int rank, int maxRank)
        {
            int row = Mathf.Clamp(maxRank - 1, 0, 2);
            int col = Mathf.Clamp(rank, 0, 3);
            return RankStrings[row, col];
        }

        private static Color GetBranchColor(MetaSkillBranch branch)
        {
            switch (branch)
            {
                case MetaSkillBranch.FlowAndMass:
                    return new Color(0.20f, 0.94f, 0.86f, 1f);
                case MetaSkillBranch.ArcAndResonance:
                    return new Color(1f, 0.64f, 0.24f, 1f);
                default:
                    return new Color(0.36f, 0.78f, 1f, 1f);
            }
        }

        private static string GetBranchTitle(MetaSkillBranch branch)
        {
            switch (branch)
            {
                case MetaSkillBranch.FlowAndMass:
                    return "AKIŞ & KÜTLE";
                case MetaSkillBranch.ArcAndResonance:
                    return "ARK & REZONANS";
                default:
                    return "CAM HAKİMİYETİ";
            }
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _overlineStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _overlineStyle.normal.textColor = Color.white;

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _titleStyle.normal.textColor = Color.white;

            _pillLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _pillLabelStyle.normal.textColor = Color.white;

            _xpLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _xpLabelStyle.normal.textColor = Color.white;

            _branchWatermarkStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _branchWatermarkStyle.normal.textColor = Color.white;

            _nodeRankStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _nodeRankStyle.normal.textColor = Color.white;

            _nodeCaptionStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _nodeCaptionStyle.normal.textColor = Color.white;

            _originLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _originLabelStyle.normal.textColor = Color.white;

            _tooltipTagStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _tooltipTagStyle.normal.textColor = Color.white;

            _tooltipTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _tooltipTitleStyle.normal.textColor = Color.white;

            _tooltipEffectStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _tooltipEffectStyle.normal.textColor = Color.white;

            _tooltipDetailStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _tooltipDetailStyle.normal.textColor = Color.white;

            _tooltipActionStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _tooltipActionStyle.normal.textColor = Color.white;

            _noticeStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _noticeStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _buttonStyle.normal.textColor = Color.white;
        }
    }
}
