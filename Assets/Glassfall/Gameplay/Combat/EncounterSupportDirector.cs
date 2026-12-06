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
            _waveProfile = WaveEncounterRules.GetProfileForEncounter(_encounterIndex);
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

            float angle;
            float dist;
            if (isOpeningPack)
            {
                Vector2 away = _encounterCenter - playerPosition;
                float baseAngle = away.sqrMagnitude > 0.001f
                    ? Mathf.Atan2(away.y, away.x)
                    : (_spawnSerial * 1.17f);
                float spread = batchSize > 1
                    ? Mathf.Lerp(-1.35f, 1.35f, indexInBatch / (float)(batchSize - 1))
                    : 0f;
                angle = baseAngle + spread;
                dist = spawnDryer ? 4.4f : 3.8f;
            }
            else
            {
                // Golden-angle perimeter spread around player so waves feel dynamic and fair
                angle = (_spawnSerial * 2.39996f) + indexInBatch * 0.65f;
                dist = 5.4f + ((_spawnSerial % 3) * 0.75f);
            }

            Vector2 origin = isOpeningPack ? _encounterCenter : playerPosition;
            Vector2 rawPos = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
            float margin = spawnDryer ? 0.70f : 0.55f;
            float minSafeDist = spawnDryer ? 4.4f : 3.7f;
            Vector2 spawnPos = EnsureSafeDistanceFromPlayer(
                ClampToBounds(rawPos, _playableBounds, margin),
                playerPosition,
                minSafeDist,
                _playableBounds,
                margin);

            if (spawnDryer && _wetnessField != null)
            {
                GameObject dryerObj = new GameObject($"HeatDryer_W{_encounterIndex}_{_spawnSerial}");
                dryerObj.transform.SetParent(transform, false);
                dryerObj.transform.position = spawnPos;

                HeatDryer dryer = dryerObj.AddComponent<HeatDryer>();
                dryer.Configure(_linkSystem, _wetnessField, _playableBounds);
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

            if (Application.isPlaying)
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

        private static Vector2 EnsureSafeDistanceFromPlayer(
            Vector2 candidate,
            Vector2 playerPosition,
            float minimumDistance,
            Collider2D bounds,
            float margin)
        {
            Vector2 delta = candidate - playerPosition;
            float dist = delta.magnitude;
            if (dist >= minimumDistance)
                return candidate;

            Vector2 dir = dist > 0.001f ? delta / dist : Vector2.right;
            Vector2 pushed = playerPosition + dir * minimumDistance;
            return ClampToBounds(pushed, bounds, margin);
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

        private static Vector2 ClampToBounds(Vector2 pos, Collider2D bounds, float margin)
        {
            if (bounds == null)
                return pos;

            Bounds b = bounds.bounds;
            return new Vector2(
                Mathf.Clamp(pos.x, b.min.x + margin, b.max.x - margin),
                Mathf.Clamp(pos.y, b.min.y + margin, b.max.y - margin));
        }
    }
}
