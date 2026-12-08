using System;
using System.Collections.Generic;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    public sealed class EncounterSupportDirector : MonoBehaviour
    {
        private readonly List<GameObject> _spawnedSupport = new List<GameObject>(16);
        private readonly List<ISplitLinkTarget> _trackedTargets = new List<ISplitLinkTarget>(16);

        private bool _waveActive;
        private bool _waveComplete;
        private bool _miniBossTrickleMode;
        private int _encounterIndex;
        private WaveEncounterProfile _waveProfile;
        private int _waveKills;
        private float _waveElapsed;
        private float _spawnCooldown;
        private int _spawnSerial;
        private float _nextWaveIntensityMultiplier = 1f;
        private bool _hasNextWaveProfileOverride;
        private WaveEncounterProfile _nextWaveProfileOverride;
        private float _eventSpeedMultiplier = 1f;
        private Vector2 _eventWindVelocity;
        private float _loopHpMultiplier = 1f;
        private float _loopSpeedMultiplier = 1f;
        private int _loopExtraKills;
        private float _pactSpawnIntervalMultiplier = 1f;
        private Vector2 _encounterCenter;
        private Func<Vector2> _playerPositionProvider;
        private SplitLinkCombat _combat;
        private SplitLinkSystem _linkSystem;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private Collider2D _playableBounds;

        public event Action<bool> SupportEnemyDefeated;
        public event Action<PixelEnemyArchetype, int> ArchetypeEnemyDefeated;

        public bool IsWaveActive => _waveActive && !_waveComplete;
        public bool IsWaveComplete => _waveComplete;
        public bool IsMiniBossTrickleActive => _miniBossTrickleMode;
        public int WaveKills => _waveKills;
        public int WaveKillTarget => _waveProfile.KillTarget;
        public int MaxConcurrentAlive => _waveProfile.MaxConcurrentAlive;
        public float WaveElapsedSeconds => _waveElapsed;
        public float EventSpeedMultiplier => _eventSpeedMultiplier;
        public Vector2 EventWindVelocity => _eventWindVelocity;
        public float WaveProgress01 => _waveProfile.KillTarget > 0
            ? Mathf.Clamp01(Mathf.Max(
                _waveKills / (float)_waveProfile.KillTarget,
                _waveProfile.MaxDurationSeconds > 0.01f ? _waveElapsed / _waveProfile.MaxDurationSeconds : 0f))
            : 1f;

        public int ActiveAliveCount
        {
            get
            {
                PruneDefeatedEntries();
                return _trackedTargets.Count;
            }
        }

        public void SetNextWaveIntensityMultiplier(float multiplier)
        {
            _nextWaveIntensityMultiplier = Mathf.Clamp(multiplier, 1f, 1.6f);
        }

        public void SetLoopAndPactScaling(
            float hpMultiplier,
            float speedMultiplier,
            int extraKills,
            float spawnIntervalMultiplier)
        {
            _loopHpMultiplier = Mathf.Clamp(hpMultiplier, 1f, 8f);
            _loopSpeedMultiplier = Mathf.Clamp(speedMultiplier, 0.5f, 2.5f);
            _loopExtraKills = Mathf.Clamp(extraKills, 0, 20);
            _pactSpawnIntervalMultiplier = Mathf.Clamp(spawnIntervalMultiplier, 0.5f, 1.5f);
            ApplyEventModifiersToAllActive();
        }

        public void SetEventSpeedMultiplier(float multiplier)
        {
            _eventSpeedMultiplier = Mathf.Clamp(multiplier, 0.5f, 2.0f);
            ApplyEventModifiersToAllActive();
        }

        public void SetEventWindVelocity(Vector2 windVelocity)
        {
            _eventWindVelocity = windVelocity;
            ApplyEventModifiersToAllActive();
        }

        public void CopyActiveEnemyPositions(List<Vector2> destination)
        {
            if (destination == null)
                return;

            destination.Clear();
            PruneDefeatedEntries();
            for (int i = 0; i < _trackedTargets.Count; i++)
            {
                ISplitLinkTarget target = _trackedTargets[i];
                if (target != null && target.IsActiveTarget)
                    destination.Add(target.Position);
            }
        }

        private void ApplyEventModifiersToAllActive()
        {
            for (int i = 0; i < _spawnedSupport.Count; i++)
            {
                GameObject obj = _spawnedSupport[i];
                if (obj == null || !obj.activeInHierarchy)
                    continue;
                ApplyEventModifiersToEnemy(obj);
            }
        }

        private void ApplyEventModifiersToEnemy(GameObject obj)
        {
            if (obj == null)
                return;

            float combinedSpeed = _eventSpeedMultiplier * _loopSpeedMultiplier;
            SparkMite mite = obj.GetComponent<SparkMite>();
            if (mite != null)
            {
                mite.SetEventModifiers(combinedSpeed, _eventWindVelocity);
                return;
            }
            HeatDryer dryer = obj.GetComponent<HeatDryer>();
            if (dryer != null)
            {
                dryer.SetEventModifiers(combinedSpeed, _eventWindVelocity);
                return;
            }
            FrostShell frost = obj.GetComponent<FrostShell>();
            if (frost != null)
            {
                frost.SetEventModifiers(combinedSpeed, _eventWindVelocity);
                return;
            }
            PrismSniper sniper = obj.GetComponent<PrismSniper>();
            if (sniper != null)
            {
                sniper.SetEventModifiers(combinedSpeed, _eventWindVelocity);
                return;
            }
            SplitLeech leech = obj.GetComponent<SplitLeech>();
            if (leech != null)
                leech.SetEventModifiers(combinedSpeed, _eventWindVelocity);
        }

        private void OnDestroy()
        {
            ClearSupport(_combat);
        }

        /// <summary>
        /// Phase 1 standalone worlds: the next BeginWaveAssault uses this world/stage profile
        /// instead of the legacy per-encounter table (consumed once).
        /// </summary>
        public void SetNextWaveProfileOverride(WaveEncounterProfile profile)
        {
            _nextWaveProfileOverride = profile;
            _hasNextWaveProfileOverride = true;
        }

        public bool HasNextWaveProfileOverride => _hasNextWaveProfileOverride;

        public void BeginWaveAssault(
            int encounterIndex,
            Vector2 encounterCenter,
            Func<Vector2> playerPositionProvider,
            SplitLinkCombat combat,
            SplitLinkSystem linkSystem,
            WetnessField wetnessField,
            ContaminationSystem contamination,
            Collider2D playableBounds)
        {
            ClearSupport(combat);

            _encounterIndex = Mathf.Max(1, encounterIndex);
            WaveEncounterProfile baseProfile = _hasNextWaveProfileOverride
                ? _nextWaveProfileOverride
                : WaveEncounterRules.GetProfileForEncounter(_encounterIndex);
            _hasNextWaveProfileOverride = false;
            float intensity = Mathf.Clamp(_nextWaveIntensityMultiplier, 1f, 1.6f);
            _nextWaveIntensityMultiplier = 1f;
            if (intensity > 1.01f || _loopExtraKills > 0 || _pactSpawnIntervalMultiplier < 0.99f)
            {
                int scaledKills = intensity > 1.01f
                    ? Mathf.Max(baseProfile.KillTarget + 1, Mathf.RoundToInt(baseProfile.KillTarget * intensity))
                    : baseProfile.KillTarget;
                scaledKills += _loopExtraKills;
                float scaledInterval = intensity > 1.01f
                    ? baseProfile.SpawnIntervalSeconds / Mathf.Lerp(1f, intensity, 0.55f)
                    : baseProfile.SpawnIntervalSeconds;
                scaledInterval = Mathf.Max(0.45f, scaledInterval * _pactSpawnIntervalMultiplier);

                _waveProfile = new WaveEncounterProfile(
                    killTarget: scaledKills,
                    maxDurationSeconds: baseProfile.MaxDurationSeconds * (intensity > 1.01f ? Mathf.Lerp(1f, intensity, 0.35f) : 1f),
                    maxConcurrentAlive: intensity > 1.01f ? Mathf.Min(10, baseProfile.MaxConcurrentAlive + 1) : baseProfile.MaxConcurrentAlive,
                    initialBurstCount: intensity > 1.01f ? Mathf.Min(6, baseProfile.InitialBurstCount + 1) : baseProfile.InitialBurstCount,
                    spawnIntervalSeconds: scaledInterval,
                    dryerChance01: intensity > 1.01f ? Mathf.Clamp01(baseProfile.DryerChance01 + 0.06f) : baseProfile.DryerChance01,
                    dryerUnlockKillCount: baseProfile.DryerUnlockKillCount,
                    frostShellChance01: baseProfile.FrostShellChance01,
                    prismSniperChance01: baseProfile.PrismSniperChance01,
                    splitLeechChance01: baseProfile.SplitLeechChance01);
            }
            else
            {
                _waveProfile = baseProfile;
            }
            _encounterCenter = encounterCenter;
            _playerPositionProvider = playerPositionProvider;
            _combat = combat;
            _linkSystem = linkSystem;
            _wetnessField = wetnessField;
            _contamination = contamination;
            _playableBounds = playableBounds;

            _waveActive = true;
            _waveComplete = false;
            _miniBossTrickleMode = false;
            _waveKills = 0;
            _waveElapsed = 0f;
            _spawnCooldown = _waveProfile.SpawnIntervalSeconds * 0.65f;
            _spawnSerial = 0;

            if (_combat == null || _linkSystem == null)
                return;

            // Spawn opening pack immediately so wave action starts with zero dead air
            Vector2 playerPos = GetPlayerPosition();
            int openingCount = _waveProfile.InitialBurstCount;
            for (int i = 0; i < openingCount; i++)
            {
                PixelEnemyArchetype archetype = i == openingCount - 1
                    ? PickArchetypeForNextSpawn()
                    : PixelEnemyArchetype.SparkMite;
                SpawnSingleEnemy(archetype, playerPos, isOpeningPack: true, i, openingCount);
            }
        }

        public void SwitchToMiniBossTrickle()
        {
            _waveActive = false;
            _waveComplete = true;
            _miniBossTrickleMode = true;
            _spawnCooldown = WaveEncounterRules.MiniBossTrickleIntervalSeconds * 0.75f;
        }

        public void StepWaveForTest(float deltaSeconds)
        {
            StepSpawning(Mathf.Max(0f, deltaSeconds));
        }

        private void Update()
        {
            if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f)
                return;

            if (!_waveActive && !_miniBossTrickleMode)
                return;

            StepSpawning(Time.deltaTime);
        }

        private void StepSpawning(float dt)
        {
            if (_combat == null || _linkSystem == null)
                return;

            PruneDefeatedEntries();

            if (_waveActive && !_waveComplete)
            {
                _waveElapsed += dt;
                if (_waveKills >= _waveProfile.KillTarget || _waveElapsed >= _waveProfile.MaxDurationSeconds)
                {
                    _waveComplete = true;
                    _waveActive = false;
                    return;
                }

                _spawnCooldown -= dt;
                if (_spawnCooldown <= 0f)
                {
                    int alive = _trackedTargets.Count;
                    int remainingNeeded = Mathf.Max(0, _waveProfile.KillTarget - _waveKills);
                    if (alive < _waveProfile.MaxConcurrentAlive && remainingNeeded > 0)
                    {
                        int batch = (alive <= 1 && _waveProfile.MaxConcurrentAlive >= 4) ? 2 : 1;
                        batch = Mathf.Min(batch, _waveProfile.MaxConcurrentAlive - alive);
                        Vector2 playerPos = GetPlayerPosition();
                        for (int b = 0; b < batch; b++)
                        {
                            PixelEnemyArchetype archetype = PickArchetypeForNextSpawn();
                            SpawnSingleEnemy(archetype, playerPos, isOpeningPack: false, b, batch);
                        }
                    }

                    _spawnCooldown = _waveProfile.SpawnIntervalSeconds;
                }
            }
            else if (_miniBossTrickleMode)
            {
                _spawnCooldown -= dt;
                if (_spawnCooldown <= 0f)
                {
                    if (_trackedTargets.Count < WaveEncounterRules.MiniBossTrickleMaxAlive)
                    {
                        // Mini-Boss trickle stays strictly SparkMite-only so combat stays readable.
                        SpawnSingleEnemy(PixelEnemyArchetype.SparkMite, GetPlayerPosition(), isOpeningPack: false, 0, 1);
                    }
                    _spawnCooldown = WaveEncounterRules.MiniBossTrickleIntervalSeconds;
                }
            }
        }

        private PixelEnemyArchetype PickArchetypeForNextSpawn()
        {
            float roll01 = Mathf.Repeat((_spawnSerial + 1) * 0.61803398875f + _encounterIndex * 0.27182818f, 1f);
            PixelEnemyArchetype picked = WaveEncounterRules.PickWaveEnemyArchetype(
                _waveProfile,
                _waveKills,
                roll01);
            if (picked == PixelEnemyArchetype.HeatDryer && _wetnessField == null)
                return PixelEnemyArchetype.SparkMite;
            return picked;
        }

        private void SpawnSingleEnemy(
            PixelEnemyArchetype archetype,
            Vector2 playerPosition,
            bool isOpeningPack,
            int indexInBatch,
            int batchSize)
        {
            _spawnSerial++;

            WaveEncounterRules.GetCameraViewRect(
                playerPosition,
                out Vector2 viewCenter,
                out float viewHalfW,
                out float viewHalfH);

            bool isHeavy = archetype == PixelEnemyArchetype.HeatDryer ||
                           archetype == PixelEnemyArchetype.FrostShell ||
                           archetype == PixelEnemyArchetype.PrismSniper;

            float angle;
            float offScreenPad;
            if (isOpeningPack)
            {
                Vector2 away = _encounterCenter - playerPosition;
                float baseAngle = away.sqrMagnitude > 0.001f
                    ? Mathf.Atan2(away.y, away.x)
                    : (_spawnSerial * 1.17f);
                float step = batchSize > 0 ? (Mathf.PI * 2f) / batchSize : 0f;
                angle = baseAngle + indexInBatch * step;
                offScreenPad = isHeavy ? 1.55f : 1.25f;
            }
            else
            {
                // Golden-angle perimeter spread around the visible screen so enemies always enter from off-screen
                angle = (_spawnSerial * 2.39996f) + indexInBatch * 0.65f;
                offScreenPad = isHeavy
                    ? 1.85f
                    : 1.40f + ((_spawnSerial % 3) * 0.30f);
            }

            Vector2 spawnPos = WaveEncounterRules.ComputeOffScreenSpawnPositionWithBoundsPreference(
                viewCenter,
                viewHalfW,
                viewHalfH,
                angle,
                offScreenPad,
                _playableBounds);

            Color entrancePrimary = new Color(1.35f, 0.45f, 1.0f, 1f);
            GameObject spawnedObj;

            switch (archetype)
            {
                case PixelEnemyArchetype.HeatDryer when _wetnessField != null:
                {
                    spawnedObj = new GameObject($"HeatDryer_W{_encounterIndex}_{_spawnSerial}");
                    spawnedObj.transform.SetParent(transform, false);
                    spawnedObj.transform.position = spawnPos;

                    HeatDryer dryer = spawnedObj.AddComponent<HeatDryer>();
                    dryer.Configure(_linkSystem, _wetnessField, _playableBounds, _contamination);
                    if (_loopHpMultiplier > 1.001f)
                        dryer.ApplyHealthScale(_loopHpMultiplier);
                    dryer.SetEventModifiers(_eventSpeedMultiplier * _loopSpeedMultiplier, _eventWindVelocity);
                    dryer.Defeated += HandleHeatDryerDefeated;

                    _combat.RegisterTarget(dryer);
                    _spawnedSupport.Add(spawnedObj);
                    _trackedTargets.Add(dryer);
                    entrancePrimary = new Color(1.5f, 0.55f, 0.2f, 1f);
                    break;
                }

                case PixelEnemyArchetype.FrostShell:
                {
                    spawnedObj = new GameObject($"FrostShell_W{_encounterIndex}_{_spawnSerial}");
                    spawnedObj.transform.SetParent(transform, false);
                    spawnedObj.transform.position = spawnPos;

                    FrostShell frost = spawnedObj.AddComponent<FrostShell>();
                    frost.Configure(_linkSystem, _wetnessField, _contamination, _playableBounds);
                    if (_loopHpMultiplier > 1.001f)
                        frost.ApplyHealthScale(_loopHpMultiplier);
                    frost.SetEventModifiers(_eventSpeedMultiplier * _loopSpeedMultiplier, _eventWindVelocity);
                    frost.Defeated += HandleFrostShellDefeated;

                    _combat.RegisterTarget(frost);
                    _spawnedSupport.Add(spawnedObj);
                    _trackedTargets.Add(frost);
                    entrancePrimary = new Color(0.45f, 1.45f, 1.75f, 1f);
                    break;
                }

                case PixelEnemyArchetype.PrismSniper:
                {
                    spawnedObj = new GameObject($"PrismSniper_W{_encounterIndex}_{_spawnSerial}");
                    spawnedObj.transform.SetParent(transform, false);
                    spawnedObj.transform.position = spawnPos;

                    PrismSniper sniper = spawnedObj.AddComponent<PrismSniper>();
                    sniper.Configure(_linkSystem, _combat, _contamination, _playableBounds, _spawnSerial * 1.13f);
                    if (_loopHpMultiplier > 1.001f)
                        sniper.ApplyHealthScale(_loopHpMultiplier);
                    sniper.SetEventModifiers(_eventSpeedMultiplier * _loopSpeedMultiplier, _eventWindVelocity);
                    sniper.Defeated += HandlePrismSniperDefeated;

                    _combat.RegisterTarget(sniper);
                    _spawnedSupport.Add(spawnedObj);
                    _trackedTargets.Add(sniper);
                    entrancePrimary = new Color(1.65f, 0.42f, 1.35f, 1f);
                    break;
                }

                case PixelEnemyArchetype.SplitLeech:
                {
                    spawnedObj = new GameObject($"SplitLeech_W{_encounterIndex}_{_spawnSerial}");
                    spawnedObj.transform.SetParent(transform, false);
                    spawnedObj.transform.position = spawnPos;

                    SplitLeech leech = spawnedObj.AddComponent<SplitLeech>();
                    leech.Configure(_linkSystem, _contamination, _playableBounds, _spawnSerial * 1.49f, isSplitChild: false);
                    if (_loopHpMultiplier > 1.001f)
                        leech.ApplyHealthScale(_loopHpMultiplier);
                    leech.SetEventModifiers(_eventSpeedMultiplier * _loopSpeedMultiplier, _eventWindVelocity);
                    leech.SplitRequested += HandleSplitLeechSplitRequested;
                    leech.Defeated += HandleSplitLeechDefeated;

                    _combat.RegisterTarget(leech);
                    _spawnedSupport.Add(spawnedObj);
                    _trackedTargets.Add(leech);
                    entrancePrimary = new Color(0.38f, 1.58f, 1.05f, 1f);
                    break;
                }

                default:
                {
                    spawnedObj = new GameObject($"SparkMite_W{_encounterIndex}_{_spawnSerial}");
                    spawnedObj.transform.SetParent(transform, false);
                    spawnedObj.transform.position = spawnPos;

                    SparkMite mite = spawnedObj.AddComponent<SparkMite>();
                    mite.Configure(_linkSystem, _contamination, _playableBounds, _spawnSerial * 1.37f);
                    if (_loopHpMultiplier > 1.001f)
                        mite.ApplyHealthScale(_loopHpMultiplier);
                    mite.SetEventModifiers(_eventSpeedMultiplier * _loopSpeedMultiplier, _eventWindVelocity);
                    mite.Defeated += HandleSparkMiteDefeated;

                    _combat.RegisterTarget(mite);
                    _spawnedSupport.Add(spawnedObj);
                    _trackedTargets.Add(mite);
                    break;
                }
            }

            if (Application.isPlaying &&
                !WaveEncounterRules.IsOutsideViewRect(spawnPos, viewCenter, viewHalfW, viewHalfH))
            {
                CombatVfxDirector.GetOrCreate()?.PlayEntranceBuildUp(
                    spawnPos,
                    entrancePrimary,
                    new Color(0.55f, 1.55f, 1.70f, 1f),
                    0.35f);
            }
        }

        private void HandleSplitLeechSplitRequested(SplitLeech parent, Vector2 splitOrigin)
        {
            if (_combat == null || _linkSystem == null)
                return;

            PruneDefeatedEntries();
            int cap = _waveProfile.MaxConcurrentAlive > 0 ? _waveProfile.MaxConcurrentAlive : 6;
            int availableSlots = Mathf.Max(0, cap - _trackedTargets.Count);
            int spawnCount = Mathf.Min(2, availableSlots);
            if (spawnCount <= 0)
                return;

            for (int i = 0; i < spawnCount; i++)
            {
                float sign = i == 0 ? -1f : 1f;
                Vector2 offset = new Vector2(sign * 0.55f, (i == 0 ? 0.22f : -0.22f));
                Vector2 childPos = ConstrainSpawnPosition(splitOrigin + offset);
                RegisterSplitLeechChild(childPos, _spawnSerial + i + 1);
            }
        }

        public SplitLeech RegisterSplitLeechChild(Vector2 worldPosition, int seed)
        {
            if (_combat == null || _linkSystem == null)
                return null;

            PruneDefeatedEntries();
            int cap = _waveProfile.MaxConcurrentAlive > 0 ? _waveProfile.MaxConcurrentAlive : 6;
            if (_trackedTargets.Count >= cap)
                return null;

            _spawnSerial++;
            GameObject childObj = new GameObject($"SplitLeechChild_W{_encounterIndex}_{_spawnSerial}");
            childObj.transform.SetParent(transform, false);
            childObj.transform.position = ConstrainSpawnPosition(worldPosition);

            SplitLeech child = childObj.AddComponent<SplitLeech>();
            child.Configure(_linkSystem, _contamination, _playableBounds, seed * 1.73f, isSplitChild: true);
            if (_loopHpMultiplier > 1.001f)
                child.ApplyHealthScale(_loopHpMultiplier);
            child.SetEventModifiers(_eventSpeedMultiplier * _loopSpeedMultiplier, _eventWindVelocity);
            child.Defeated += HandleSplitLeechDefeated;

            _combat.RegisterTarget(child);
            _spawnedSupport.Add(childObj);
            _trackedTargets.Add(child);
            return child;
        }

        private Vector2 ConstrainSpawnPosition(Vector2 pos)
        {
            if (_playableBounds == null)
                return pos;

            Bounds b = _playableBounds.bounds;
            const float margin = 0.45f;
            return new Vector2(
                Mathf.Clamp(pos.x, b.min.x + margin, b.max.x - margin),
                Mathf.Clamp(pos.y, b.min.y + margin, b.max.y - margin));
        }

        private void RegisterWaveKill()
        {
            if (_waveActive && !_waveComplete)
            {
                _waveKills++;
                if (_waveKills >= _waveProfile.KillTarget)
                {
                    _waveComplete = true;
                    _waveActive = false;
                }
            }
        }

        private void HandleSparkMiteDefeated(SparkMite mite)
        {
            if (mite != null)
                mite.Defeated -= HandleSparkMiteDefeated;

            RegisterWaveKill();
            SupportEnemyDefeated?.Invoke(false);
            ArchetypeEnemyDefeated?.Invoke(PixelEnemyArchetype.SparkMite, 12);
        }

        private void HandleHeatDryerDefeated(HeatDryer dryer)
        {
            if (dryer != null)
                dryer.Defeated -= HandleHeatDryerDefeated;

            RegisterWaveKill();
            SupportEnemyDefeated?.Invoke(true);
            ArchetypeEnemyDefeated?.Invoke(PixelEnemyArchetype.HeatDryer, 28);
        }

        private void HandleFrostShellDefeated(FrostShell frost)
        {
            if (frost != null)
                frost.Defeated -= HandleFrostShellDefeated;

            RegisterWaveKill();
            SupportEnemyDefeated?.Invoke(true);
            ArchetypeEnemyDefeated?.Invoke(PixelEnemyArchetype.FrostShell, 30);
        }

        private void HandlePrismSniperDefeated(PrismSniper sniper)
        {
            if (sniper != null)
                sniper.Defeated -= HandlePrismSniperDefeated;

            RegisterWaveKill();
            SupportEnemyDefeated?.Invoke(true);
            ArchetypeEnemyDefeated?.Invoke(PixelEnemyArchetype.PrismSniper, 34);
        }

        private void HandleSplitLeechDefeated(SplitLeech leech, bool cleanBurstKill)
        {
            if (leech != null)
            {
                leech.Defeated -= HandleSplitLeechDefeated;
                leech.SplitRequested -= HandleSplitLeechSplitRequested;
            }

            // Children never inflate wave kills and grant 0 XP (preventing infinite XP/kill farming).
            if (leech != null && leech.IsSplitChild)
                return;

            RegisterWaveKill();
            SupportEnemyDefeated?.Invoke(false);
            int xp = cleanBurstKill ? 38 : 26;
            ArchetypeEnemyDefeated?.Invoke(PixelEnemyArchetype.SplitLeech, xp);
        }

        private void PruneDefeatedEntries()
        {
            for (int i = _trackedTargets.Count - 1; i >= 0; i--)
            {
                ISplitLinkTarget target = _trackedTargets[i];
                if (target == null || target.IsDefeated || !target.IsActiveTarget)
                    _trackedTargets.RemoveAt(i);
            }
        }

        private Vector2 GetPlayerPosition()
        {
            return _playerPositionProvider != null ? _playerPositionProvider() : _encounterCenter;
        }

        // Compatibility hook for legacy static support spawns
        public void SpawnSupportForEncounter(
            int encounterIndex,
            Vector2 encounterCenter,
            Vector2 playerPosition,
            SplitLinkCombat combat,
            SplitLinkSystem linkSystem,
            WetnessField wetnessField,
            ContaminationSystem contamination,
            Collider2D playableBounds)
        {
            ClearSupport(combat);

            if (combat == null || linkSystem == null)
                return;

            _encounterIndex = Mathf.Max(1, encounterIndex);
            _encounterCenter = encounterCenter;
            _combat = combat;
            _linkSystem = linkSystem;
            _wetnessField = wetnessField;
            _contamination = contamination;
            _playableBounds = playableBounds;
            _spawnSerial = 0;

            int miteCount = encounterIndex <= 1 ? 2
                : encounterIndex == 5 ? 2
                : encounterIndex == 6 ? 4
                : encounterIndex == 7 ? 3
                : encounterIndex == 8 ? 4
                : encounterIndex >= 9 ? 5
                : 3;
            int dryerCount = encounterIndex < 2 ? 0
                : encounterIndex == 5 || encounterIndex >= 7 ? 2
                : 1;

            for (int i = 0; i < miteCount; i++)
                SpawnSingleEnemy(PixelEnemyArchetype.SparkMite, playerPosition, isOpeningPack: true, i, miteCount);

            if (dryerCount > 0 && wetnessField != null)
            {
                for (int d = 0; d < dryerCount; d++)
                    SpawnSingleEnemy(PixelEnemyArchetype.HeatDryer, playerPosition, isOpeningPack: true, d, dryerCount);
            }
        }

        public void ClearSupport(SplitLinkCombat combat)
        {
            _waveActive = false;
            _waveComplete = false;
            _miniBossTrickleMode = false;
            _eventSpeedMultiplier = 1f;
            _eventWindVelocity = Vector2.zero;
            _trackedTargets.Clear();
            combat?.ClearExtraTargets();

            for (int i = 0; i < _spawnedSupport.Count; i++)
            {
                GameObject obj = _spawnedSupport[i];
                if (obj == null)
                    continue;

                SparkMite mite = obj.GetComponent<SparkMite>();
                if (mite != null)
                    mite.Defeated -= HandleSparkMiteDefeated;
                HeatDryer dryer = obj.GetComponent<HeatDryer>();
                if (dryer != null)
                    dryer.Defeated -= HandleHeatDryerDefeated;
                FrostShell frost = obj.GetComponent<FrostShell>();
                if (frost != null)
                    frost.Defeated -= HandleFrostShellDefeated;
                PrismSniper sniper = obj.GetComponent<PrismSniper>();
                if (sniper != null)
                    sniper.Defeated -= HandlePrismSniperDefeated;
                SplitLeech leech = obj.GetComponent<SplitLeech>();
                if (leech != null)
                {
                    leech.Defeated -= HandleSplitLeechDefeated;
                    leech.SplitRequested -= HandleSplitLeechSplitRequested;
                }

                if (Application.isPlaying)
                    Destroy(obj);
                else
                    DestroyImmediate(obj);
            }

            _spawnedSupport.Clear();
        }
    }
}
