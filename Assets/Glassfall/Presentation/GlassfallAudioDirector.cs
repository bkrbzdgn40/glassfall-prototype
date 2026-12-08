using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Run;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Centralized runtime audio director for Glassfall.
    /// Automatically loads GlassfallAudioBank from Resources, runs the rain-on-glass ambient loop,
    /// crossfades Main Menu, World 1-3 gameplay, and Boss music tracks, and plays pitch-varied one-shot SFX.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GlassfallAudioDirector : MonoBehaviour
    {
        private const string AudioBankResourcePath = "GlassfallAudioBank";
        private const string PrefMasterVol = "Glassfall_MasterVol";
        private const string PrefMusicVol = "Glassfall_MusicVol";
        private const string PrefRainVol = "Glassfall_RainVol";
        private const string PrefSfxVol = "Glassfall_SfxVol";

        private static GlassfallAudioDirector _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        [Header("Volumes")]
        [Range(0f, 1f)] [SerializeField] private float masterVolume = 0.90f;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.58f;
        [Range(0f, 1f)] [SerializeField] private float rainLoopVolume = 0.28f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;

        public static float MasterVolume
        {
            get
            {
                GlassfallAudioDirector dir = GetOrCreate();
                return dir != null ? dir.masterVolume : 0.90f;
            }
            set
            {
                GlassfallAudioDirector dir = GetOrCreate();
                if (dir == null) return;
                dir.masterVolume = Mathf.Clamp01(value);
                AudioListener.volume = dir.masterVolume;
                PlayerPrefs.SetFloat(PrefMasterVol, dir.masterVolume);
            }
        }

        public static float MusicVolume
        {
            get
            {
                GlassfallAudioDirector dir = GetOrCreate();
                return dir != null ? dir.musicVolume : 0.58f;
            }
            set
            {
                GlassfallAudioDirector dir = GetOrCreate();
                if (dir == null) return;
                dir.musicVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefMusicVol, dir.musicVolume);
            }
        }

        public static float RainVolume
        {
            get
            {
                GlassfallAudioDirector dir = GetOrCreate();
                return dir != null ? dir.rainLoopVolume : 0.28f;
            }
            set
            {
                GlassfallAudioDirector dir = GetOrCreate();
                if (dir == null) return;
                dir.rainLoopVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefRainVol, dir.rainLoopVolume);
            }
        }

        public static float SfxVolume
        {
            get
            {
                GlassfallAudioDirector dir = GetOrCreate();
                return dir != null ? dir.sfxVolume : 0.85f;
            }
            set
            {
                GlassfallAudioDirector dir = GetOrCreate();
                if (dir == null) return;
                dir.sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefSfxVol, dir.sfxVolume);
            }
        }

        private GlassfallAudioBank _bank;
        private AudioSource _rainSource;
        private AudioSource _bgmSourceA;
        private AudioSource _bgmSourceB;
        private AudioSource _activeBgmSource;
        private AudioClip _currentBgmClip;
        private MicroRunController _cachedRunController;
        private float _nextRunLookupTime;
        private AudioSource[] _sfxPool;
        private int _sfxPoolCursor;
        private AudioSource _bossRumbleSource;
        private AudioSource _bossBarrierSource;
        private AudioSource _bossMusicSource;
        private AudioSource[] _bossSfxPool;
        private int _bossSfxPoolCursor;
        private float _bossRumbleTargetIntensity;
        private float _bossBarrierTargetIntensity;
        private bool _bossMusicActive;
        private bool _bossMusicEnraged;
        private float _bossMusicFadeRate = 1.6f;
        private int _bossMusicWorldIndex = -1;
        private float _rainDuckMultiplier = 1f;
        private float _lastHoverAt = -10f;
        private float _lastPopAt = -10f;
        private float _lastPlipAt = -10f;
        private float _lastHeatSizzleAt = -10f;
        private float _lastFrostDeflectAt = -10f;
        private float _lastTriCageAt = -10f;
        private float _lastOrbitSpinAt = -10f;
        private float _lastEnemyShatterAt = -10f;
        private int _lastPlipIndex = -1;
        private int _lastBubblePopIndex = -1;

        public static GlassfallAudioBank ActiveBank => GetOrCreate()?._bank;

        public static LiquidFormId ResolveActiveLiquidFormId()
        {
            GlassfallAudioDirector dir = _instance;
            if (dir != null && dir._cachedRunController == null && Time.unscaledTime >= dir._nextRunLookupTime)
            {
                dir._cachedRunController = FindAnyObjectByType<MicroRunController>();
                dir._nextRunLookupTime = Time.unscaledTime + 0.5f;
            }

            if (dir != null && dir._cachedRunController != null && dir._cachedRunController.HasAppliedRunMetaModifiers)
                return dir._cachedRunController.ActiveRunLiquidForm;

            return MetaProgressionStore.SelectedLiquidForm;
        }

        public static AudioClip GetActiveConductionLoopClip()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return null;

            LiquidFormId activeForm = ResolveActiveLiquidFormId();
            if (activeForm != LiquidFormId.PureWater)
            {
                LiquidFormAudioSet skin = dir._bank.GetSkinAudioSet(activeForm);
                if (skin.conductionLoop != null)
                    return skin.conductionLoop;
            }

            return dir._bank.linkConductionLoop;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapOnSceneLoad()
        {
            if (Application.isBatchMode)
                return;

            GetOrCreate();
        }

        public static GlassfallAudioDirector GetOrCreate()
        {
            if (!Application.isPlaying)
                return null;

            if (_instance != null)
                return _instance;

            _instance = FindAnyObjectByType<GlassfallAudioDirector>();
            if (_instance != null)
                return _instance;

            GameObject go = new GameObject("GlassfallAudioDirector");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GlassfallAudioDirector>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);

            masterVolume = PlayerPrefs.GetFloat(PrefMasterVol, masterVolume);
            musicVolume = PlayerPrefs.GetFloat(PrefMusicVol, musicVolume);
            rainLoopVolume = PlayerPrefs.GetFloat(PrefRainVol, rainLoopVolume);
            sfxVolume = PlayerPrefs.GetFloat(PrefSfxVol, sfxVolume);
            AudioListener.volume = masterVolume;

            _bank = Resources.Load<GlassfallAudioBank>(AudioBankResourcePath);

            _rainSource = gameObject.AddComponent<AudioSource>();
            _rainSource.loop = true;
            _rainSource.playOnAwake = false;
            _rainSource.spatialBlend = 0f;

            _bgmSourceA = gameObject.AddComponent<AudioSource>();
            _bgmSourceA.loop = true;
            _bgmSourceA.playOnAwake = false;
            _bgmSourceA.spatialBlend = 0f;
            _bgmSourceA.volume = 0f;

            _bgmSourceB = gameObject.AddComponent<AudioSource>();
            _bgmSourceB.loop = true;
            _bgmSourceB.playOnAwake = false;
            _bgmSourceB.spatialBlend = 0f;
            _bgmSourceB.volume = 0f;
            _activeBgmSource = _bgmSourceA;

            _sfxPool = new AudioSource[12];
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.loop = false;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sfxPool[i] = src;
            }

            _bossRumbleSource = gameObject.AddComponent<AudioSource>();
            _bossRumbleSource.loop = true;
            _bossRumbleSource.playOnAwake = false;
            _bossRumbleSource.spatialBlend = 0f;
            _bossRumbleSource.volume = 0f;

            _bossBarrierSource = gameObject.AddComponent<AudioSource>();
            _bossBarrierSource.loop = true;
            _bossBarrierSource.playOnAwake = false;
            _bossBarrierSource.spatialBlend = 0f;
            _bossBarrierSource.volume = 0f;

            _bossMusicSource = gameObject.AddComponent<AudioSource>();
            _bossMusicSource.loop = true;
            _bossMusicSource.playOnAwake = false;
            _bossMusicSource.spatialBlend = 0f;
            _bossMusicSource.volume = 0f;

            _bossSfxPool = new AudioSource[10];
            for (int i = 0; i < _bossSfxPool.Length; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.loop = false;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _bossSfxPool[i] = src;
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
            StartRainLoopIfAvailable();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _cachedRunController = null;
            _nextRunLookupTime = 0f;
            _bossMusicActive = false;
            _bossMusicEnraged = false;
            _bossRumbleTargetIntensity = 0f;
            _bossBarrierTargetIntensity = 0f;
            if (_bossRumbleSource != null && _bossRumbleSource.isPlaying)
                _bossRumbleSource.Stop();
            if (_bossBarrierSource != null && _bossBarrierSource.isPlaying)
                _bossBarrierSource.Stop();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool paused = PauseMenuOverlay.IsPaused;

            bool musicPlaying = _bossMusicActive || (_activeBgmSource != null && _activeBgmSource.isPlaying && _activeBgmSource.volume > 0.02f);
            float desiredDuck = _bossRumbleTargetIntensity > 0.05f
                ? 0.25f
                : _bossMusicActive
                    ? 0.50f
                    : musicPlaying
                        ? 0.78f
                        : 1f;
            _rainDuckMultiplier = Mathf.MoveTowards(_rainDuckMultiplier, desiredDuck, dt * 1.8f);

            if (_rainSource != null && _rainSource.isPlaying)
            {
                // AudioListener.volume already applies masterVolume globally (avoid double masterVolume^2 attenuation).
                float targetVol = rainLoopVolume * _rainDuckMultiplier * (paused ? 0.45f : 1f);
                _rainSource.volume = Mathf.MoveTowards(_rainSource.volume, targetVol, dt * 2.5f);
            }

            UpdateAdaptiveBackgroundMusic(dt, paused);

            if (_bossRumbleSource != null)
            {
                float targetRumble = paused ? 0f : _bossRumbleTargetIntensity * 0.52f * sfxVolume;
                _bossRumbleSource.volume = Mathf.MoveTowards(_bossRumbleSource.volume, targetRumble, dt * (paused ? 8f : 2.4f));
                if (_bossRumbleTargetIntensity <= 0.001f && _bossRumbleSource.volume <= 0.002f && _bossRumbleSource.isPlaying)
                    _bossRumbleSource.Stop();
            }

            if (_bossBarrierSource != null)
            {
                float targetBarrier = paused ? 0f : _bossBarrierTargetIntensity * 0.26f * sfxVolume;
                _bossBarrierSource.volume = Mathf.MoveTowards(_bossBarrierSource.volume, targetBarrier, dt * (paused ? 8f : 1.9f));
                float targetBarrierPitch = _bossMusicEnraged ? 1.12f : 1.0f;
                _bossBarrierSource.pitch = Mathf.MoveTowards(_bossBarrierSource.pitch, targetBarrierPitch, dt * 0.45f);
                if (_bossBarrierTargetIntensity <= 0.001f && _bossBarrierSource.volume <= 0.002f && _bossBarrierSource.isPlaying)
                    _bossBarrierSource.Stop();
            }

            if (_bossMusicSource != null)
            {
                float baseBossMusicVol = _bossMusicEnraged ? 0.68f : 0.58f;
                float targetMusic = _bossMusicActive
                    ? baseBossMusicVol * musicVolume * (paused ? 0.30f : 1f)
                    : 0f;
                _bossMusicSource.volume = Mathf.MoveTowards(_bossMusicSource.volume, targetMusic, dt * _bossMusicFadeRate);
                float targetPitch = _bossMusicEnraged ? 1.05f : 1.0f;
                _bossMusicSource.pitch = Mathf.MoveTowards(_bossMusicSource.pitch, targetPitch, dt * 0.25f);
                if (!_bossMusicActive && _bossMusicSource.volume <= 0.002f && _bossMusicSource.isPlaying)
                    _bossMusicSource.Stop();
            }
        }

        private void UpdateAdaptiveBackgroundMusic(float dt, bool paused)
        {
            if (_bank == null || _bgmSourceA == null || _bgmSourceB == null)
                return;

            AudioClip desiredClip = ResolveDesiredBackgroundMusic(out float trackGain);

            if (desiredClip != _currentBgmClip)
            {
                _currentBgmClip = desiredClip;
                if (desiredClip != null)
                {
                    AudioSource nextSource = _activeBgmSource == _bgmSourceA ? _bgmSourceB : _bgmSourceA;
                    if (nextSource.clip != desiredClip)
                    {
                        nextSource.clip = desiredClip;
                        nextSource.time = 0f;
                    }
                    if (!nextSource.isPlaying)
                        nextSource.Play();
                    _activeBgmSource = nextSource;
                }
            }

            AudioSource inactiveSource = _activeBgmSource == _bgmSourceA ? _bgmSourceB : _bgmSourceA;
            float fadeSpeed = 0.85f;

            if (_activeBgmSource != null)
            {
                float targetVol = _currentBgmClip != null
                    ? trackGain * musicVolume * (paused ? 0.32f : 1f)
                    : 0f;
                _activeBgmSource.volume = Mathf.MoveTowards(_activeBgmSource.volume, targetVol, dt * fadeSpeed);
                if (_currentBgmClip == null && _activeBgmSource.volume <= 0.002f && _activeBgmSource.isPlaying)
                    _activeBgmSource.Stop();
            }

            if (inactiveSource != null && inactiveSource.isPlaying)
            {
                inactiveSource.volume = Mathf.MoveTowards(inactiveSource.volume, 0f, dt * (fadeSpeed * 1.35f));
                if (inactiveSource.volume <= 0.002f)
                    inactiveSource.Stop();
            }
        }

        private AudioClip ResolveDesiredBackgroundMusic(out float trackGain)
        {
            trackGain = 0.56f;

            bool inMainMenu = MainMenuCanvasController.IsMenuOpen || MainMenuOverlay.IsMenuOpen;
            if (inMainMenu)
            {
                trackGain = 0.58f;
                return _bank.mainMenuMusic;
            }

            // Silence background gameplay music during Boss Intro, Boss Fight, or Run Summary/Defeat
            if (_bossMusicActive || BossEncounterDirector.IsBossIntroActive || RunSummaryOverlay.IsSummaryOpen)
                return null;

            if (_cachedRunController == null && Time.unscaledTime >= _nextRunLookupTime)
            {
                _cachedRunController = FindAnyObjectByType<MicroRunController>();
                _nextRunLookupTime = Time.unscaledTime + 0.5f;
            }

            if (_cachedRunController != null &&
                (_cachedRunController.Phase == MicroRunPhase.Failed || _cachedRunController.Phase == MicroRunPhase.Complete))
            {
                return null;
            }

            int worldIdx = _cachedRunController != null
                ? Mathf.Clamp(_cachedRunController.CurrentWorldSegmentIndex, 0, 2)
                : 0;

            if (_bank.worldGameplayMusic != null &&
                worldIdx < _bank.worldGameplayMusic.Length &&
                _bank.worldGameplayMusic[worldIdx] != null)
            {
                trackGain = worldIdx == 2 ? 0.52f : 0.50f;
                return _bank.worldGameplayMusic[worldIdx];
            }

            return _bank.mainMenuMusic;
        }

        private void StartRainLoopIfAvailable()
        {
            if (_bank == null || _bank.rainOnGlassLoop == null || _rainSource == null)
                return;

            _rainSource.clip = _bank.rainOnGlassLoop;
            _rainSource.volume = rainLoopVolume;
            _rainSource.Play();
        }

        private static AudioSource PickPoolSource(AudioSource[] pool, ref int cursor)
        {
            if (pool == null || pool.Length == 0)
                return null;

            // Prefer an idle AudioSource so changing src.pitch never bends an already-playing voice tail.
            for (int i = 0; i < pool.Length; i++)
            {
                int idx = (cursor + i) % pool.Length;
                AudioSource candidate = pool[idx];
                if (candidate != null && !candidate.isPlaying)
                {
                    cursor = (idx + 1) % pool.Length;
                    return candidate;
                }
            }

            AudioSource fallback = pool[cursor % pool.Length];
            cursor = (cursor + 1) % pool.Length;
            return fallback;
        }

        private void PlayOneShotClip(AudioClip clip, float volumeScale, float pitchMin, float pitchMax)
        {
            if (clip == null || _sfxPool == null || _sfxPool.Length == 0 || Application.isBatchMode)
                return;

            AudioSource src = PickPoolSource(_sfxPool, ref _sfxPoolCursor);
            if (src == null)
                return;

            src.pitch = Random.Range(pitchMin, pitchMax);
            src.PlayOneShot(clip, Mathf.Clamp01(volumeScale * sfxVolume));
        }

        public static bool PlayCollectPlip(float basePitch = 1f, float volumeScale = 0.62f)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return false;

            if (Time.unscaledTime - dir._lastPlipAt < 0.035f)
                return true;

            LiquidFormId activeForm = ResolveActiveLiquidFormId();
            if (activeForm != LiquidFormId.PureWater)
            {
                LiquidFormAudioSet skin = dir._bank.GetSkinAudioSet(activeForm);
                if (skin.collect != null)
                {
                    dir._lastPlipAt = Time.unscaledTime;
                    float sp = Mathf.Clamp(basePitch, 0.84f, 1.24f);
                    dir.PlayOneShotClip(skin.collect, volumeScale * 1.08f, sp * 0.93f, sp * 1.07f);
                    return true;
                }
            }

            if (dir._bank.collectPlips == null)
                return false;

            int validCount = 0;
            for (int i = 0; i < dir._bank.collectPlips.Length; i++)
            {
                if (dir._bank.collectPlips[i] != null)
                    validCount++;
            }
            if (validCount == 0)
                return false;

            dir._lastPlipAt = Time.unscaledTime;

            // Non-repeating random variation across the 3 collect plips
            int chosen = -1;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                int idx = Random.Range(0, dir._bank.collectPlips.Length);
                if (dir._bank.collectPlips[idx] == null)
                    continue;
                if (validCount > 1 && idx == dir._lastPlipIndex)
                    continue;
                chosen = idx;
                break;
            }
            if (chosen < 0)
            {
                for (int i = 0; i < dir._bank.collectPlips.Length; i++)
                {
                    if (dir._bank.collectPlips[i] != null)
                    {
                        chosen = i;
                        break;
                    }
                }
            }

            dir._lastPlipIndex = chosen;
            float p = Mathf.Clamp(basePitch, 0.80f, 1.25f);
            dir.PlayOneShotClip(dir._bank.collectPlips[chosen], volumeScale, p * 0.95f, p * 1.05f);
            return true;
        }

        public static bool PlayRemergeBlob(float volumeScale = 0.72f)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return false;

            LiquidFormId activeForm = ResolveActiveLiquidFormId();
            if (activeForm != LiquidFormId.PureWater)
            {
                LiquidFormAudioSet skin = dir._bank.GetSkinAudioSet(activeForm);
                if (skin.remerge != null)
                {
                    dir.PlayOneShotClip(skin.remerge, volumeScale * 1.08f, 0.95f, 1.05f);
                    return true;
                }
            }

            if (dir._bank.remergeBlob == null)
                return false;

            dir.PlayOneShotClip(dir._bank.remergeBlob, volumeScale, 0.95f, 1.05f);
            return true;
        }

        public static void PlayDropletPop(float volumeScale = 0.78f, float basePitch = 1f)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;
            if (Time.unscaledTime - dir._lastPopAt < 0.045f)
                return;

            dir._lastPopAt = Time.unscaledTime;
            // Always play pure crisp water bubble/droplet pop (never hijacked by non-water skins in menus/UI!)
            AudioClip popClip = dir.PickMenuBubblePopClip() ?? dir._bank.dropletPop;
            if (popClip != null)
                dir.PlayOneShotClip(popClip, volumeScale, basePitch * 0.94f, basePitch * 1.08f);
        }

        public static void PlayMenuBubblePop(float radiusNormalized01 = 0.5f, float volumeScale = 0.86f)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;
            if (Time.unscaledTime - dir._lastPopAt < 0.035f)
                return;

            dir._lastPopAt = Time.unscaledTime;
            AudioClip clip = dir.PickMenuBubblePopClip() ?? dir._bank.dropletPop;
            if (clip == null)
                return;

            // Larger glass bubbles sound slightly warmer/deeper; smaller bubbles pop brighter/higher!
            float sizePitch = Mathf.Lerp(1.16f, 0.88f, Mathf.Clamp01(radiusNormalized01));
            dir.PlayOneShotClip(clip, volumeScale, sizePitch * 0.95f, sizePitch * 1.05f);
        }

        public static void PlayMenuGlassRipple(float volumeScale = 0.52f)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.menuGlassRipple != null
                ? dir._bank.menuGlassRipple
                : (dir.PickMenuBubblePopClip() ?? dir._bank.dropletPop);
            if (clip != null)
                dir.PlayOneShotClip(clip, volumeScale, 0.94f, 1.08f);
        }

        public static void PlayMenuUiClick(float volumeScale = 0.76f)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.menuUiWaterClick != null
                ? dir._bank.menuUiWaterClick
                : dir._bank.cardSelect;
            if (clip != null)
                dir.PlayOneShotClip(clip, volumeScale, 0.96f, 1.04f);
        }

        private AudioClip PickMenuBubblePopClip()
        {
            if (_bank == null || _bank.menuBubblePops == null || _bank.menuBubblePops.Length == 0)
                return null;

            int validCount = 0;
            for (int i = 0; i < _bank.menuBubblePops.Length; i++)
            {
                if (_bank.menuBubblePops[i] != null)
                    validCount++;
            }
            if (validCount == 0)
                return null;

            int chosen = -1;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                int idx = Random.Range(0, _bank.menuBubblePops.Length);
                if (_bank.menuBubblePops[idx] == null)
                    continue;
                if (validCount > 1 && idx == _lastBubblePopIndex)
                    continue;
                chosen = idx;
                break;
            }
            if (chosen < 0)
            {
                for (int i = 0; i < _bank.menuBubblePops.Length; i++)
                {
                    if (_bank.menuBubblePops[i] != null)
                    {
                        chosen = i;
                        break;
                    }
                }
            }

            _lastBubblePopIndex = chosen;
            return _bank.menuBubblePops[chosen];
        }

        public static bool PlaySplitZap()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return false;

            LiquidFormId activeForm = ResolveActiveLiquidFormId();
            if (activeForm != LiquidFormId.PureWater)
            {
                LiquidFormAudioSet skin = dir._bank.GetSkinAudioSet(activeForm);
                if (skin.split != null)
                {
                    dir.PlayOneShotClip(skin.split, 0.88f, 0.95f, 1.06f);
                    return true;
                }
            }

            if (dir._bank.splitZap == null)
                return false;

            dir.PlayOneShotClip(dir._bank.splitZap, 0.85f, 0.95f, 1.07f);
            return true;
        }

        public static void PlaySnapMergeBoom()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            LiquidFormId activeForm = ResolveActiveLiquidFormId();
            if (activeForm != LiquidFormId.PureWater)
            {
                LiquidFormAudioSet skin = dir._bank.GetSkinAudioSet(activeForm);
                if (skin.snapMergeBoom != null)
                {
                    dir.PlayOneShotClip(skin.snapMergeBoom, 0.96f, 0.95f, 1.05f);
                    return;
                }
            }

            dir.PlayOneShotClip(dir._bank.snapMergeBoom, 0.92f, 0.94f, 1.05f);
        }

        public static void PlayLiquidFormPreview(LiquidFormId formId)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            if (formId != LiquidFormId.PureWater)
            {
                LiquidFormAudioSet skin = dir._bank.GetSkinAudioSet(formId);
                AudioClip preview = skin.remerge != null ? skin.remerge : skin.collect;
                if (preview != null)
                {
                    dir.PlayOneShotClip(preview, 0.92f, 0.98f, 1.02f);
                    return;
                }
            }

            if (dir._bank.remergeBlob != null)
                dir.PlayOneShotClip(dir._bank.remergeBlob, 0.86f, 0.98f, 1.02f);
            else
                PlayCardSelect();
        }

        public static void PlayHeatDryerCharge()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.heatDryerCharge != null
                ? dir._bank.heatDryerCharge
                : dir._bank.hunterTelegraph;
            dir.PlayOneShotClip(clip, 0.78f, 0.96f, 1.06f);
        }

        public static void PlayHeatDryerSizzle()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;
            if (Time.unscaledTime - dir._lastHeatSizzleAt < 0.22f)
                return;

            dir._lastHeatSizzleAt = Time.unscaledTime;
            AudioClip clip = dir._bank.heatDryerSizzle != null
                ? dir._bank.heatDryerSizzle
                : dir._bank.contaminationHit;
            dir.PlayOneShotClip(clip, 0.72f, 0.92f, 1.08f);
        }

        public static void PlayHeatDryerPulse()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.heatDryerPulse != null
                ? dir._bank.heatDryerPulse
                : dir._bank.snapMergeBoom;
            dir.PlayOneShotClip(clip, 0.90f, 0.94f, 1.06f);
        }

        public static void PlayFrostShellDeflect()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;
            if (Time.unscaledTime - dir._lastFrostDeflectAt < 0.24f)
                return;

            dir._lastFrostDeflectAt = Time.unscaledTime;
            AudioClip clip = dir._bank.frostShellDeflect != null
                ? dir._bank.frostShellDeflect
                : dir._bank.bossBarrierBounce;
            dir.PlayOneShotClip(clip, 0.68f, 0.94f, 1.10f);
        }

        public static void PlayFrostShellCrack()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.frostShellCrack != null
                ? dir._bank.frostShellCrack
                : dir._bank.enemyShatter;
            dir.PlayOneShotClip(clip, 0.92f, 0.95f, 1.06f);
        }

        public static void PlayPrismSniperCharge()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.prismSniperCharge != null
                ? dir._bank.prismSniperCharge
                : dir._bank.hunterTelegraph;
            dir.PlayOneShotClip(clip, 0.78f, 0.96f, 1.06f);
        }

        public static void PlayPrismSniperFire()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.prismSniperFire != null
                ? dir._bank.prismSniperFire
                : dir._bank.prismBeamRefract;
            dir.PlayOneShotClip(clip, 0.92f, 0.96f, 1.05f);
        }

        public static void PlaySplitLeechDivide()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.splitLeechDivide != null
                ? dir._bank.splitLeechDivide
                : dir._bank.splitZap;
            dir.PlayOneShotClip(clip, 0.84f, 0.94f, 1.08f);
        }

        public static void PlaySplitLeechVaporize()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.splitLeechVaporize != null
                ? dir._bank.splitLeechVaporize
                : dir._bank.cleanseResonance;
            dir.PlayOneShotClip(clip, 0.90f, 0.96f, 1.06f);
        }

        public static void PlayEventGoldenDownpour()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.eventGoldenDownpour != null
                ? dir._bank.eventGoldenDownpour
                : dir._bank.cleanseResonance;
            dir.PlayOneShotClip(clip, 0.88f, 0.98f, 1.03f);
        }

        public static void PlayEventPressureFracture()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.eventPressureFracture != null
                ? dir._bank.eventPressureFracture
                : dir._bank.snapMergeBoom;
            dir.PlayOneShotClip(clip, 0.92f, 0.96f, 1.04f);
        }

        public static void PlayEventGridSurge()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.eventGridSurge != null
                ? dir._bank.eventGridSurge
                : dir._bank.lightningStrike;
            dir.PlayOneShotClip(clip, 0.88f, 0.96f, 1.04f);
        }

        public static void PlayEventCryoGale()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.eventCryoGale != null
                ? dir._bank.eventCryoGale
                : dir._bank.wiperThunkSweep;
            dir.PlayOneShotClip(clip, 0.88f, 0.96f, 1.04f);
        }

        public static void PlayMorphTriCageHum()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;
            if (Time.unscaledTime - dir._lastTriCageAt < 0.25f)
                return;

            dir._lastTriCageAt = Time.unscaledTime;
            AudioClip clip = dir._bank.morphTriCageHum != null
                ? dir._bank.morphTriCageHum
                : dir._bank.prismBeamRefract;
            dir.PlayOneShotClip(clip, 0.78f, 0.96f, 1.06f);
        }

        public static void PlayMorphVolatileIgnite()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.morphVolatileIgnite != null
                ? dir._bank.morphVolatileIgnite
                : dir._bank.lightningStrike;
            dir.PlayOneShotClip(clip, 0.88f, 0.94f, 1.08f);
        }

        public static void PlayMorphSlingshotLaunch()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.morphSlingshotLaunch != null
                ? dir._bank.morphSlingshotLaunch
                : dir._bank.avalancheRush;
            dir.PlayOneShotClip(clip, 0.92f, 0.96f, 1.06f);
        }

        public static void PlayMorphOrbitSpin()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;
            if (Time.unscaledTime - dir._lastOrbitSpinAt < 0.45f)
                return;

            dir._lastOrbitSpinAt = Time.unscaledTime;
            AudioClip clip = dir._bank.morphOrbitSpin != null
                ? dir._bank.morphOrbitSpin
                : dir._bank.wiperThunkSweep;
            dir.PlayOneShotClip(clip, 0.65f, 0.96f, 1.08f);
        }

        public static void PlaySynergyEvolutionUnlock()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.synergyEvolutionUnlock != null
                ? dir._bank.synergyEvolutionUnlock
                : dir._bank.windowStabilized;
            dir.PlayOneShotClip(clip, 0.96f, 0.99f, 1.02f);
        }

        public static void PlayEndlessLoopShatter()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.endlessLoopShatter != null
                ? dir._bank.endlessLoopShatter
                : dir._bank.bossBarrierShatter;
            dir.PlayOneShotClip(clip, 0.98f, 0.97f, 1.03f);
        }

        public static void PlayWorldIntroSlide()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.worldIntroSlide != null
                ? dir._bank.worldIntroSlide
                : dir._bank.cardHover;
            dir.PlayOneShotClip(clip, 0.82f, 0.98f, 1.02f);
        }

        public static void PlayWorldIntroAwaken()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.worldIntroAwaken != null
                ? dir._bank.worldIntroAwaken
                : dir._bank.windowStabilized;
            dir.PlayOneShotClip(clip, 0.92f, 0.99f, 1.01f);
        }

        public static void PlaySymbolicKeyUnlock()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.symbolicKeyUnlock != null
                ? dir._bank.symbolicKeyUnlock
                : dir._bank.synergyEvolutionUnlock;
            dir.PlayOneShotClip(clip, 1.0f, 0.99f, 1.01f);
        }

        public static void PlayEnemyShatterByArchetype(PixelEnemyArchetype archetype, bool isBoss = false)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            if (isBoss)
            {
                PlayEnemyShatter(isBoss: true);
                return;
            }

            if (Time.unscaledTime - dir._lastEnemyShatterAt < 0.055f)
                return;
            dir._lastEnemyShatterAt = Time.unscaledTime;

            AudioClip clip = dir._bank.enemyShatter;
            float vol = 0.74f;
            float pMin = 0.95f;
            float pMax = 1.12f;

            switch (archetype)
            {
                case PixelEnemyArchetype.SparkMite:
                    if (dir._bank.enemyShatterSpark != null)
                        clip = dir._bank.enemyShatterSpark;
                    vol = 0.76f;
                    pMin = 0.96f;
                    pMax = 1.14f;
                    break;
                case PixelEnemyArchetype.HeatDryer:
                    if (dir._bank.enemyShatterHeat != null)
                        clip = dir._bank.enemyShatterHeat;
                    vol = 0.84f;
                    pMin = 0.93f;
                    pMax = 1.06f;
                    break;
                case PixelEnemyArchetype.FrostShell:
                    if (dir._bank.frostShellCrack != null)
                        clip = dir._bank.frostShellCrack;
                    vol = 0.84f;
                    pMin = 0.92f;
                    pMax = 1.05f;
                    break;
                case PixelEnemyArchetype.PrismSniper:
                    if (dir._bank.prismSniperFire != null)
                        clip = dir._bank.prismSniperFire;
                    vol = 0.78f;
                    pMin = 1.02f;
                    pMax = 1.15f;
                    break;
                case PixelEnemyArchetype.SplitLeech:
                    if (dir._bank.splitLeechVaporize != null)
                        clip = dir._bank.splitLeechVaporize;
                    vol = 0.78f;
                    pMin = 0.96f;
                    pMax = 1.10f;
                    break;
            }

            dir.PlayOneShotClip(clip, vol, pMin, pMax);
        }

        public static void PlayBossArenaSealForWorld(int worldIndex)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            int idx = Mathf.Clamp(worldIndex, 0, 2);
            AudioClip worldClip = (dir._bank.bossSealWorldClips != null && idx < dir._bank.bossSealWorldClips.Length)
                ? dir._bank.bossSealWorldClips[idx]
                : null;
            if (worldClip != null)
                PlayBossOneShot(worldClip, 0.96f, 0.97f, 1.03f);
            else
                PlayBossOneShot(BossAudioSynthesizer.GetSealSlamClip(), 0.92f, 0.98f, 1.02f);
        }

        public static void StartBossBarrierLoop(float intensity01 = 0.75f)
        {
            if (Application.isBatchMode)
                return;

            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null || dir._bossBarrierSource == null || dir._bank.bossBarrierLoop == null)
                return;

            if (dir._bossBarrierSource.clip != dir._bank.bossBarrierLoop)
                dir._bossBarrierSource.clip = dir._bank.bossBarrierLoop;
            dir._bossBarrierTargetIntensity = Mathf.Clamp01(intensity01);
            if (!dir._bossBarrierSource.isPlaying)
                dir._bossBarrierSource.Play();
        }

        public static void StopBossBarrierLoop()
        {
            GlassfallAudioDirector dir = _instance;
            if (dir == null)
                return;

            dir._bossBarrierTargetIntensity = 0f;
        }

        public static void PlayBossBarrierBounce()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.bossBarrierBounce != null
                ? dir._bank.bossBarrierBounce
                : BossAudioSynthesizer.GetSealSlamClip();
            PlayBossOneShot(clip, 0.72f, 0.94f, 1.08f);
        }

        public static void PlayBossBarrierShatter()
        {
            StopBossBarrierLoop();
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.bossBarrierShatter != null
                ? dir._bank.bossBarrierShatter
                : dir._bank.bossPhaseCrack;
            if (clip != null)
                PlayBossOneShot(clip, 0.95f, 0.97f, 1.03f);
        }

        public static void PlayAvalancheRush()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            dir.PlayOneShotClip(dir._bank.avalancheRush, 0.96f, 0.97f, 1.03f);
        }

        public static void PlayWiperThunkSweep()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            dir.PlayOneShotClip(dir._bank.wiperThunkSweep, 0.82f, 0.96f, 1.04f);
        }

        public static void PlayPrismBeamRefract()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            dir.PlayOneShotClip(dir._bank.prismBeamRefract, 0.95f, 0.97f, 1.05f);
        }

        public static void PlayEnemyShatter(bool isBoss = false)
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            if (!isBoss)
            {
                if (Time.unscaledTime - dir._lastEnemyShatterAt < 0.055f)
                    return;
                dir._lastEnemyShatterAt = Time.unscaledTime;
            }

            float vol = isBoss ? 1.0f : 0.72f;
            float pMin = isBoss ? 0.82f : 0.96f;
            float pMax = isBoss ? 0.92f : 1.12f;
            dir.PlayOneShotClip(dir._bank.enemyShatter, vol, pMin, pMax);
        }

        public static void PlayCardHover()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;
            if (Time.unscaledTime - dir._lastHoverAt < 0.08f)
                return;

            dir._lastHoverAt = Time.unscaledTime;
            AudioClip clip = dir._bank.menuUiWaterHover != null
                ? dir._bank.menuUiWaterHover
                : dir._bank.cardHover;
            dir.PlayOneShotClip(clip, 0.50f, 0.96f, 1.06f);
        }

        public static void PlayCardSelect()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            dir.PlayOneShotClip(dir._bank.cardSelect, 0.88f, 0.98f, 1.04f);
        }

        public static void PlayLightningTelegraph()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null || dir._bank.lightningTelegraph == null)
                return;

            dir.PlayOneShotClip(dir._bank.lightningTelegraph, 0.72f, 0.96f, 1.06f);
        }

        public static void PlayLightningStrike()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            AudioClip clip = dir._bank.lightningStrike != null
                ? dir._bank.lightningStrike
                : dir._bank.splitZap;
            dir.PlayOneShotClip(clip, 0.96f, 0.95f, 1.05f);
        }

        public static void PlayDefeat()
        {
            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bank == null)
                return;

            StopBossMusic(0.55f);
            StopBossRumble();
            StopBossBarrierLoop();

            if (dir._bank.defeatSting != null)
            {
                dir.PlayOneShotClip(dir._bank.defeatSting, 0.96f, 0.99f, 1.01f);
                return;
            }

            if (dir._bank.contaminationHit != null)
                dir.PlayOneShotClip(dir._bank.contaminationHit, 1.0f, 0.62f, 0.68f);
            if (dir._bank.enemyShatter != null)
                dir.PlayOneShotClip(dir._bank.enemyShatter, 0.82f, 0.52f, 0.58f);
        }

        public static void StartBossRumble(float intensity01 = 0.35f)
        {
            if (Application.isBatchMode)
                return;

            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bossRumbleSource == null)
                return;

            AudioClip clip = BossAudioSynthesizer.GetRumbleLoopClip();
            if (clip == null)
                return;

            if (dir._bossRumbleSource.clip != clip)
                dir._bossRumbleSource.clip = clip;
            dir._bossRumbleTargetIntensity = Mathf.Clamp01(intensity01);
            if (!dir._bossRumbleSource.isPlaying)
                dir._bossRumbleSource.Play();
        }

        public static void SetBossRumbleIntensity(float intensity01)
        {
            GlassfallAudioDirector dir = _instance;
            if (dir == null)
                return;

            dir._bossRumbleTargetIntensity = Mathf.Clamp01(intensity01);
        }

        public static void StopBossRumble()
        {
            GlassfallAudioDirector dir = _instance;
            if (dir == null)
                return;

            dir._bossRumbleTargetIntensity = 0f;
        }

        public static void StartBossMusic(int worldIndex)
        {
            if (Application.isBatchMode)
                return;

            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bossMusicSource == null)
                return;

            AudioClip clip = BossAudioSynthesizer.GetBossMusicLoopClip(worldIndex);
            if (clip == null)
                return;

            bool restart = !dir._bossMusicActive || dir._bossMusicWorldIndex != worldIndex || !dir._bossMusicSource.isPlaying;
            dir._bossMusicWorldIndex = worldIndex;
            dir._bossMusicActive = true;
            dir._bossMusicEnraged = false;
            dir._bossMusicFadeRate = 1.65f;
            if (dir._bossMusicSource.clip != clip)
                dir._bossMusicSource.clip = clip;
            if (restart)
            {
                dir._bossMusicSource.time = 0f;
                dir._bossMusicSource.pitch = 1f;
                dir._bossMusicSource.volume = Mathf.Clamp01(0.28f * dir.musicVolume);
                dir._bossMusicSource.Play();
            }
        }

        public static void SetBossMusicEnraged(bool enraged)
        {
            GlassfallAudioDirector dir = _instance;
            if (dir == null)
                return;

            dir._bossMusicEnraged = enraged;
        }

        public static void StopBossMusic(float fadeSeconds = 1.1f)
        {
            GlassfallAudioDirector dir = _instance;
            if (dir == null)
                return;

            dir._bossMusicActive = false;
            dir._bossMusicEnraged = false;
            dir._bossMusicFadeRate = 1f / Mathf.Max(0.1f, fadeSeconds);
        }

        public static void PlayBossOneShot(
            AudioClip clip,
            float volumeScale = 0.92f,
            float pitchMin = 0.97f,
            float pitchMax = 1.03f)
        {
            if (clip == null || Application.isBatchMode)
                return;

            GlassfallAudioDirector dir = GetOrCreate();
            if (dir == null || dir._bossSfxPool == null || dir._bossSfxPool.Length == 0)
                return;

            AudioSource src = PickPoolSource(dir._bossSfxPool, ref dir._bossSfxPoolCursor);
            if (src == null)
                return;

            src.pitch = Random.Range(pitchMin, pitchMax);
            src.PlayOneShot(
                clip,
                Mathf.Clamp01(volumeScale * dir.sfxVolume));
        }
    }
}
