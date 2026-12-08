using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>Result of a World Boss Symbolic Key drop (pure, decided up-front).</summary>
    public readonly struct SymbolicKeyCeremonyOutcome
    {
        public SymbolicKeyCeremonyOutcome(
            SymbolicKeyId key,
            bool newlyGranted,
            bool unlockedNewWorld,
            WorldCampaignId unlockedWorld,
            int bonusXp)
        {
            Key = key;
            NewlyGranted = newlyGranted;
            UnlockedNewWorld = unlockedNewWorld;
            UnlockedWorld = unlockedWorld;
            BonusXp = bonusXp;
        }

        public SymbolicKeyId Key { get; }
        public bool NewlyGranted { get; }
        public bool UnlockedNewWorld { get; }
        public WorldCampaignId UnlockedWorld { get; }
        public int BonusXp { get; }
    }

    /// <summary>
    /// Phase 1 Symbolic Key ceremony after a Loop-1 World Boss: a prismatic key silhouette
    /// drops from the boss, is magnetically pulled into the droplet (absorbed within 1.25u
    /// or after 3.2s), then shows "YENİ DÜNYA AÇILDI + CAM ANISI" on first grant, or a short
    /// "KALINTI REZONANSI · +150 BONUS XP" otherwise. While <see cref="IsCeremonyActive"/>
    /// MicroRunController holds the Complete transition. Resolves instantly in batch/EditMode.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SymbolicKeyDropDirector : MonoBehaviour
    {
        public const float AbsorbDistance = 1.25f;
        public const float AutoAbsorbSeconds = 3.2f;
        public const float UnlockCardSeconds = 4.2f;
        public const float ResonanceCardSeconds = 1.5f;
        private const float DropSeconds = 0.7f;
        private const int KeySegments = 7;

        private enum CeremonyStage { Idle, Dropping, Pulling, Card }

        private static SymbolicKeyDropDirector _instance;
        private static bool _ceremonyActive;

        public static bool IsCeremonyActive => _ceremonyActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _ceremonyActive = false;
        }

        private CeremonyStage _stage;
        private float _stageTime;
        private float _totalTime;
        private WorldCampaignSpec _spec;
        private SymbolicKeyCeremonyOutcome _outcome;
        private DropletSplitSystem _split;
        private Vector2 _dropOrigin;
        private Vector2 _keyPos;
        private Vector2 _keyVelocity;
        private bool _resolved;

        private GameObject _keyRoot;
        private LineRenderer[] _keyLines;
        private Material _lineMat;

        private GUIStyle _headlineStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;

        /// <summary>
        /// Pure outcome rule. hadKeyBefore MUST be sampled before RecordWorldBossDefeated.
        /// </summary>
        public static SymbolicKeyCeremonyOutcome ResolveCeremonyOutcome(WorldCampaignSpec spec, bool hadKeyBefore)
        {
            SymbolicKeyId key = spec.DroppedSymbolicKey;
            if (key == SymbolicKeyId.None)
                return new SymbolicKeyCeremonyOutcome(SymbolicKeyId.None, false, false, spec.Id, 0);

            if (hadKeyBefore)
                return new SymbolicKeyCeremonyOutcome(key, false, false, spec.Id, WorldCampaignRules.KeyResonanceBonusXp);

            bool unlocksWorld = WorldCampaignRules.TryGetWorldUnlockedByKey(key, out WorldCampaignId unlocked);
            return new SymbolicKeyCeremonyOutcome(key, true, unlocksWorld, unlocksWorld ? unlocked : spec.Id, 0);
        }

        /// <summary>Applies the permanent side effect (key grant or bonus XP). Idempotent per key.</summary>
        public static void ApplyOutcomeRewards(SymbolicKeyCeremonyOutcome outcome)
        {
            if (outcome.NewlyGranted)
                MetaProgressionStore.GrantSymbolicKey(outcome.Key);
            else if (outcome.BonusXp > 0)
                MetaProgressionStore.AwardXp(outcome.BonusXp);
        }

        public static SymbolicKeyCeremonyOutcome BeginCeremony(
            MicroRunController run,
            WorldCampaignSpec spec,
            Vector2 bossPosition,
            bool hadKeyBefore,
            DropletSplitSystem splitSystem)
        {
            SymbolicKeyCeremonyOutcome outcome = ResolveCeremonyOutcome(spec, hadKeyBefore);
            if (outcome.Key == SymbolicKeyId.None)
                return outcome;

            if (!Application.isPlaying || Application.isBatchMode)
            {
                ApplyOutcomeRewards(outcome);
                return outcome;
            }

            if (_instance == null)
            {
                _instance = FindAnyObjectByType<SymbolicKeyDropDirector>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("GlassfallSymbolicKeyCeremony");
                    _instance = go.AddComponent<SymbolicKeyDropDirector>();
                }
            }

            _instance.Begin(spec, outcome, bossPosition, splitSystem);
            return outcome;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
                return;
            }

            _instance = this;
        }

        private void Begin(WorldCampaignSpec spec, SymbolicKeyCeremonyOutcome outcome, Vector2 bossPosition, DropletSplitSystem split)
        {
            if (_ceremonyActive && !_resolved)
                ApplyOutcomeRewards(_outcome);

            _spec = spec;
            _outcome = outcome;
            _split = split != null ? split : FindAnyObjectByType<DropletSplitSystem>();
            _dropOrigin = bossPosition;
            _keyPos = bossPosition;
            _keyVelocity = Vector2.zero;
            _resolved = false;
            _stage = CeremonyStage.Dropping;
            _stageTime = 0f;
            _totalTime = 0f;
            _ceremonyActive = true;
            EnsureKeyVisual();
            _keyRoot.SetActive(true);
            UpdateKeyVisual(0f);
            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            if (vfx != null)
                vfx.PlayHitSparks(bossPosition, spec.AccentColor, 8, 1.1f);
        }

        private Vector2 GetDropletPosition()
        {
            if (_split != null)
            {
                Transform t = _split.PrimaryTransform;
                if (t != null)
                    return t.position;
            }

            return _keyPos;
        }

        private void Update()
        {
            if (!_ceremonyActive)
                return;
            if (PauseMenuOverlay.IsPaused)
                return;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _stageTime += dt;
            _totalTime += dt;

            switch (_stage)
            {
                case CeremonyStage.Dropping:
                {
                    float t = Mathf.Clamp01(_stageTime / DropSeconds);
                    float bounce = Mathf.Sin(t * Mathf.PI) * 0.9f;
                    _keyPos = _dropOrigin + new Vector2(0f, bounce - t * 0.35f);
                    if (t >= 1f)
                        SetStage(CeremonyStage.Pulling);
                    break;
                }
                case CeremonyStage.Pulling:
                {
                    Vector2 target = GetDropletPosition();
                    Vector2 toTarget = target - _keyPos;
                    float dist = toTarget.magnitude;
                    if (dist <= AbsorbDistance || _totalTime >= AutoAbsorbSeconds)
                    {
                        Absorb(target);
                        break;
                    }

                    float pull = Mathf.Lerp(3f, 22f, Mathf.Clamp01(_stageTime / 1.6f));
                    _keyVelocity += toTarget.normalized * pull * dt;
                    _keyVelocity *= Mathf.Exp(-2.2f * dt);
                    _keyPos += _keyVelocity * dt;
                    break;
                }
                case CeremonyStage.Card:
                {
                    float duration = _outcome.NewlyGranted ? UnlockCardSeconds : ResonanceCardSeconds;
                    if (_stageTime >= duration)
                        EndCeremony();
                    break;
                }
            }

            UpdateKeyVisual(_totalTime);
        }

        private void SetStage(CeremonyStage stage)
        {
            _stage = stage;
            _stageTime = 0f;
        }

        private void Absorb(Vector2 at)
        {
            if (!_resolved)
            {
                _resolved = true;
                ApplyOutcomeRewards(_outcome);
            }

            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            if (vfx != null)
            {
                vfx.PlayHitSparks(at, _spec.AccentColor, 10, 1.2f);
                vfx.PlayHitSparks(at, _spec.SecondaryColor, 6, 0.8f);
                vfx.PlayResonanceCompleteWave(at);
            }

            if (_outcome.NewlyGranted)
                GlassfallAudioDirector.PlaySymbolicKeyUnlock();
            else
                GlassfallAudioDirector.PlayWorldIntroAwaken();

            if (_keyRoot != null)
                _keyRoot.SetActive(false);
            SetStage(CeremonyStage.Card);
        }

        private void EndCeremony()
        {
            if (!_resolved)
            {
                _resolved = true;
                ApplyOutcomeRewards(_outcome);
            }

            _ceremonyActive = false;
            _stage = CeremonyStage.Idle;
            if (_keyRoot != null)
                _keyRoot.SetActive(false);
        }

        private void EnsureKeyVisual()
        {
            if (_lineMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null)
                    shader = Shader.Find("Sprites/Default");
                if (shader != null)
                    _lineMat = new Material(shader);
            }

            if (_keyRoot != null)
                return;

            _keyRoot = new GameObject("SymbolicKeySilhouette");
            _keyRoot.transform.SetParent(transform, false);
            _keyLines = new LineRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                GameObject go = new GameObject(i == 0 ? "KeyPrismOuter" : "KeyPrismInner");
                go.transform.SetParent(_keyRoot.transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.loop = true;
                lr.positionCount = KeySegments;
                lr.numCornerVertices = 1;
                if (_lineMat != null)
                    lr.sharedMaterial = _lineMat;
                if (SortingLayer.NameToID("Droplets") != 0)
                {
                    lr.sortingLayerName = "Droplets";
                    lr.sortingOrder = 45 + i;
                }
                else
                {
                    lr.sortingOrder = 105 + i;
                }

                _keyLines[i] = lr;
            }
        }

        private void UpdateKeyVisual(float time)
        {
            if (_keyLines == null || _keyRoot == null || !_keyRoot.activeSelf)
                return;

            float spin = time * 2.4f;
            float pulse = 1f + Mathf.Sin(time * 11f) * 0.08f;
            for (int i = 0; i < _keyLines.Length; i++)
            {
                LineRenderer lr = _keyLines[i];
                float size = (i == 0 ? 0.55f : 0.32f) * pulse;
                float dir = i == 0 ? 1f : -1.4f;
                Color c = Color.Lerp(i == 0 ? _spec.AccentColor : _spec.SecondaryColor, Color.white, 0.25f);
                c.a = 0.95f;
                lr.startColor = c;
                lr.endColor = Color.Lerp(c, Color.white, 0.4f);
                lr.widthMultiplier = i == 0 ? 0.06f : 0.04f;
                for (int p = 0; p < KeySegments; p++)
                {
                    // Prismatic diamond-star silhouette: alternating long/short vertices.
                    float a = spin * dir + p / (float)KeySegments * Mathf.PI * 2f;
                    float r = size * (p % 2 == 0 ? 1f : 0.55f);
                    lr.SetPosition(p, new Vector3(_keyPos.x + Mathf.Cos(a) * r, _keyPos.y + Mathf.Sin(a) * r * 1.25f, 0f));
                }
            }
        }

        private void EnsureStyles()
        {
            if (_headlineStyle != null)
                return;

            _headlineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _headlineStyle.normal.textColor = GlassUiTheme.IvoryText;

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.UpperCenter,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = new Color(0.88f, 0.94f, 1f, 1f);

            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _smallStyle.normal.textColor = GlassUiTheme.ChampagneGold;
        }

        private void OnGUI()
        {
            if (!_ceremonyActive || _stage != CeremonyStage.Card)
                return;

            EnsureStyles();
            GUI.depth = -150;
            float duration = _outcome.NewlyGranted ? UnlockCardSeconds : ResonanceCardSeconds;
            float alpha = Mathf.Clamp01(_stageTime / 0.25f) * Mathf.Clamp01((duration - _stageTime) / 0.35f);
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            if (_outcome.NewlyGranted)
                DrawUnlockCard(alpha);
            else
                DrawResonanceBanner();

            GUI.color = prev;
        }

        private void DrawUnlockCard(float alpha)
        {
            float w = Mathf.Min(620f, Screen.width - 40f);
            float h = 250f;
            Rect panel = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.18f, w, h);
            GlassUiTheme.DrawGlassPanel(panel, _spec.AccentColor, true);

            string keyName = WorldCampaignRules.GetKeyDisplayNameTr(_outcome.Key).ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            string headline = $"{_spec.KeySymbolGlyph} {keyName} ALINDI";
            if (_outcome.UnlockedNewWorld)
            {
                WorldCampaignSpec next = WorldCampaignRules.GetSpec(_outcome.UnlockedWorld);
                headline += $" · {next.DisplayNameTr} AÇILDI!";
            }

            GUI.Label(new Rect(panel.x + 20f, panel.y + 18f, panel.width - 40f, 64f), headline, _headlineStyle);
            GUI.Label(new Rect(panel.x, panel.y + 84f, panel.width, 22f),
                _outcome.UnlockedNewWorld ? "✦ YENİ DÜNYA AÇILDI + CAM ANISI ✦" : "✦ CAM ANISI ÇÖZÜLDÜ ✦",
                _smallStyle);
            GlassUiTheme.DrawPrismDivider(new Rect(panel.x + panel.width * 0.2f, panel.y + 110f, panel.width * 0.6f, 8f), _spec.AccentColor, alpha);
            GUI.Label(new Rect(panel.x + 28f, panel.y + 124f, panel.width - 56f, 22f), _spec.GlassMemoryTitleTr, _smallStyle);
            GUI.Label(new Rect(panel.x + 28f, panel.y + 150f, panel.width - 56f, 90f), _spec.GlassMemoryBodyTr, _bodyStyle);
        }

        private void DrawResonanceBanner()
        {
            float w = Mathf.Min(460f, Screen.width - 40f);
            Rect pill = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.22f, w, 46f);
            GlassUiTheme.DrawGlassPill(pill, _spec.AccentColor, GUI.color.a, 0.22f, Mathf.Repeat(_stageTime, 1f));
            GUI.Label(pill, $"{_spec.KeySymbolGlyph} KALINTI REZONANSI · +{_outcome.BonusXp} BONUS XP", _smallStyle);
        }

        private void OnDestroy()
        {
            if (_ceremonyActive)
            {
                if (!_resolved)
                    ApplyOutcomeRewards(_outcome);
                _ceremonyActive = false;
            }

            if (_instance == this)
                _instance = null;

            if (_lineMat != null)
            {
                if (Application.isPlaying) Destroy(_lineMat); else DestroyImmediate(_lineMat);
                _lineMat = null;
            }
        }
    }
}
