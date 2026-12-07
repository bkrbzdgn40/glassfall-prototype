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
        private float _dryerChanceAccum;
        private float _nextWaveIntensityMultiplier = 1f;
        private Vector2 _encounterCenter;
        private Func<Vector2> _playerPositionProvider;
        private SplitLinkCombat _combat;
        private SplitLinkSystem _linkSystem;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private Collider2D _playableBounds;

        public event Action<bool> SupportEnemyDefeated;

        public bool IsWaveActive => _waveActive && !_waveComplete;
        public bool IsWaveComplete => _waveComplete;
        public bool IsMiniBossTrickleActive => _miniBossTrickleMode;
        public int WaveKills => _waveKills;
        public int WaveKillTarget => _waveProfile.KillTarget;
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

        private void OnDestroy()
        {
            ClearSupport(_combat);
        }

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
            WaveEncounterProfile baseProfile = WaveEncounterRules.GetProfileForEncounter(_encounterIndex);
            float intensity = Mathf.Clamp(_nextWaveIntensityMultiplier, 1f, 1.6f);
            _nextWaveIntensityMultiplier = 1f;
            if (intensity > 1.01f)
            {
                _waveProfile = new WaveEncounterProfile(
                    killTarget: Mathf.Max(baseProfile.KillTarget + 1, Mathf.RoundToInt(baseProfile.KillTarget * intensity)),
                    maxDurationSeconds: baseProfile.MaxDurationSeconds * Mathf.Lerp(1f, intensity, 0.35f),
                    maxConcurrentAlive: Mathf.Min(9, baseProfile.MaxConcurrentAlive + 1),
                    initialBurstCount: Mathf.Min(6, baseProfile.InitialBurstCount + 1),
                    spawnIntervalSeconds: Mathf.Max(0.55f, baseProfile.SpawnIntervalSeconds / Mathf.Lerp(1f, intensity, 0.55f)),
                    dryerChance01: Mathf.Clamp01(baseProfile.DryerChance01 + 0.08f),
                    dryerUnlockKillCount: baseProfile.DryerUnlockKillCount);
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
            _dryerChanceAccum = 0f;

            if (_combat == null || _linkSystem == null)
                return;

            // Spawn opening pack immediately so wave action starts with zero dead air
            Vector2 playerPos = GetPlayerPosition();
            int openingCount = _waveProfile.InitialBurstCount;
            for (int i = 0; i < openingCount; i++)
            {
                bool spawnDryer = i == openingCount - 1 &&
                                  _wetnessField != null &&
                                  _waveProfile.DryerUnlockKillCount == 0 &&
                                  _waveProfile.DryerChance01 >= 0.25f;
                SpawnSingleEnemy(spawnDryer, playerPos, isOpeningPack: true, i, openingCount);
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
                            bool canDryer = _wetnessField != null && _waveKills >= _waveProfile.DryerUnlockKillCount;
                            bool spawnDryer = false;
                            if (canDryer && _waveProfile.DryerChance01 > 0f)
                            {
                                _dryerChanceAccum += _waveProfile.DryerChance01;
                                if (_dryerChanceAccum >= 1f)
                                {
                                    _dryerChanceAccum -= 1f;
                                    spawnDryer = true;
                                }
                            }
                            SpawnSingleEnemy(spawnDryer, playerPos, isOpeningPack: false, b, batch);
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
                        SpawnSingleEnemy(spawnDryer: false, GetPlayerPosition(), isOpeningPack: false, 0, 1);
                    }
                    _spawnCooldown = WaveEncounterRules.MiniBossTrickleIntervalSeconds;
                }
            }
        }

        private void SpawnSingleEnemy(
            bool spawnDryer,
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
                offScreenPad = spawnDryer ? 1.55f : 1.25f;
            }
            else
            {
                // Golden-angle perimeter spread around the visible screen so enemies always enter from off-screen
                angle = (_spawnSerial * 2.39996f) + indexInBatch * 0.65f;
                offScreenPad = spawnDryer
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

            if (spawnDryer && _wetnessField != null)
            {
                GameObject dryerObj = new GameObject($"HeatDryer_W{_encounterIndex}_{_spawnSerial}");
                dryerObj.transform.SetParent(transform, false);
                dryerObj.transform.position = spawnPos;

                HeatDryer dryer = dryerObj.AddComponent<HeatDryer>();
                dryer.Configure(_linkSystem, _wetnessField, _playableBounds, _contamination);
                dryer.Defeated += HandleHeatDryerDefeated;

                _combat.RegisterTarget(dryer);
                _spawnedSupport.Add(dryerObj);
                _trackedTargets.Add(dryer);
            }
            else
            {
                GameObject miteObj = new GameObject($"SparkMite_W{_encounterIndex}_{_spawnSerial}");
                miteObj.transform.SetParent(transform, false);
                miteObj.transform.position = spawnPos;

                SparkMite mite = miteObj.AddComponent<SparkMite>();
                mite.Configure(_linkSystem, _contamination, _playableBounds, _spawnSerial * 1.37f);
                mite.Defeated += HandleSparkMiteDefeated;

                _combat.RegisterTarget(mite);
                _spawnedSupport.Add(miteObj);
                _trackedTargets.Add(mite);
            }

            if (Application.isPlaying &&
                !WaveEncounterRules.IsOutsideViewRect(spawnPos, viewCenter, viewHalfW, viewHalfH))
            {
                CombatVfxDirector.GetOrCreate()?.PlayEntranceBuildUp(
                    spawnPos,
                    spawnDryer ? new Color(1.5f, 0.55f, 0.2f, 1f) : new Color(1.35f, 0.45f, 1.0f, 1f),
                    new Color(0.55f, 1.55f, 1.70f, 1f),
                    0.35f);
            }
        }

        private void HandleSparkMiteDefeated(SparkMite mite)
        {
            if (mite != null)
                mite.Defeated -= HandleSparkMiteDefeated;

            if (_waveActive && !_waveComplete)
            {
                _waveKills++;
                if (_waveKills >= _waveProfile.KillTarget)
                {
                    _waveComplete = true;
                    _waveActive = false;
                }
            }

            SupportEnemyDefeated?.Invoke(false);
        }

        private void HandleHeatDryerDefeated(HeatDryer dryer)
        {
            if (dryer != null)
                dryer.Defeated -= HandleHeatDryerDefeated;

            if (_waveActive && !_waveComplete)
            {
                _waveKills++;
                if (_waveKills >= _waveProfile.KillTarget)
                {
                    _waveComplete = true;
                    _waveActive = false;
                }
            }

            SupportEnemyDefeated?.Invoke(true);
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
                SpawnSingleEnemy(false, playerPosition, isOpeningPack: true, i, miteCount);

            if (dryerCount > 0 && wetnessField != null)
            {
                for (int d = 0; d < dryerCount; d++)
                    SpawnSingleEnemy(true, playerPosition, isOpeningPack: true, d, dryerCount);
            }
        }

        public void ClearSupport(SplitLinkCombat combat)
        {
            _waveActive = false;
            _waveComplete = false;
            _miniBossTrickleMode = false;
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

                if (Application.isPlaying)
                    Destroy(obj);
                else
                    DestroyImmediate(obj);
            }

            _spawnedSupport.Clear();
        }
    }
}
