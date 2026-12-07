using System;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Surface;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Gameplay.Relics
{
    /// <summary>
    /// Manages the player's 2-slot Active Relic Satchel ([Q] and [E]) during a run,
    /// including Standard Relics and exclusive World Boss Core Relics.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActiveRelicController : MonoBehaviour
    {
        private readonly RelicId[] _slots = new RelicId[RelicRules.SlotCount];
        private readonly float[] _cooldowns = new float[RelicRules.SlotCount];

        private MicroRunController _runController;
        private DropletSplitSystem _splitSystem;
        private SplitLinkCombat _combat;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private AvalancheRushSystem _avalancheRush;

        public event Action<int, RelicId> RelicEquipped;
        public event Action<int, RelicId> RelicActivated;

        public bool HasAnyRelic => _slots[0] != RelicId.None || _slots[1] != RelicId.None;

        public static ActiveRelicController EnsureInstalled(MicroRunController run)
        {
            ActiveRelicController existing = run != null
                ? run.GetComponent<ActiveRelicController>()
                : FindAnyObjectByType<ActiveRelicController>();
            if (existing != null)
                return existing;

            GameObject host = run != null ? run.gameObject : new GameObject("GlassfallActiveRelics");
            return host.AddComponent<ActiveRelicController>();
        }

        public void Configure(
            MicroRunController run,
            DropletSplitSystem split,
            SplitLinkCombat combat,
            WetnessField wetness,
            ContaminationSystem contamination,
            AvalancheRushSystem avalanche)
        {
            _runController = run;
            _splitSystem = split;
            _combat = combat;
            _wetnessField = wetness;
            _contamination = contamination;
            _avalancheRush = avalanche;
        }

        public void ResetForNewRun()
        {
            for (int i = 0; i < RelicRules.SlotCount; i++)
            {
                _slots[i] = RelicId.None;
                _cooldowns[i] = 0f;
            }
        }

        public RelicId GetSlotRelic(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < RelicRules.SlotCount
                ? _slots[slotIndex]
                : RelicId.None;
        }

        public float GetCooldownRemaining(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < RelicRules.SlotCount
                ? Mathf.Max(0f, _cooldowns[slotIndex])
                : 0f;
        }

        public float GetCooldown01(int slotIndex)
        {
            RelicId id = GetSlotRelic(slotIndex);
            if (id == RelicId.None)
                return 0f;

            float cd = RelicRules.GetSpec(id).CooldownSeconds;
            return cd > 0.01f ? Mathf.Clamp01(GetCooldownRemaining(slotIndex) / cd) : 0f;
        }

        public bool IsSlotReady(int slotIndex)
        {
            return GetSlotRelic(slotIndex) != RelicId.None && GetCooldownRemaining(slotIndex) <= 0.001f;
        }

        public bool HasRelic(RelicId id)
        {
            if (id == RelicId.None)
                return false;

            for (int i = 0; i < RelicRules.SlotCount; i++)
            {
                if (_slots[i] == id)
                    return true;
            }
            return false;
        }

        public bool TryEquipRelic(RelicId id, int preferredSlot = -1)
        {
            if (id == RelicId.None)
                return false;

            if (HasRelic(id))
                return false;

            int targetSlot = -1;
            if (preferredSlot >= 0 && preferredSlot < RelicRules.SlotCount)
            {
                targetSlot = preferredSlot;
            }
            else
            {
                for (int i = 0; i < RelicRules.SlotCount; i++)
                {
                    if (_slots[i] == RelicId.None)
                    {
                        targetSlot = i;
                        break;
                    }
                }

                // If both slots are full, prefer replacing a non-Boss-Core slot first, else slot 1
                if (targetSlot < 0)
                {
                    targetSlot = !RelicRules.GetSpec(_slots[0]).IsBossCore ? 0 : 1;
                }
            }

            _slots[targetSlot] = id;
            _cooldowns[targetSlot] = 0f;
            RelicEquipped?.Invoke(targetSlot, id);
            return true;
        }

        public void StepCooldownsForTest(float deltaSeconds)
        {
            float dt = Mathf.Max(0f, deltaSeconds);
            for (int i = 0; i < RelicRules.SlotCount; i++)
            {
                if (_cooldowns[i] > 0f)
                    _cooldowns[i] = Mathf.Max(0f, _cooldowns[i] - dt);
            }
        }

        private void Update()
        {
            if (PauseMenuOverlay.IsPaused ||
                Time.timeScale <= 0.001f ||
                RunSummaryOverlay.IsSummaryOpen ||
                MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen ||
                MetaSkillTreeOverlay.IsOpen ||
                LiquidFormOverlay.IsOpen ||
                BossEncounterDirector.IsBossIntroActive)
            {
                return;
            }

            if (_runController != null && _runController.IsChoosingNextRoom)
                return;

            StepCooldownsForTest(Time.deltaTime);

            if (Keyboard.current == null)
                return;

            if (Keyboard.current.qKey.wasPressedThisFrame)
                TryActivateSlot(0);
            else if (Keyboard.current.eKey.wasPressedThisFrame)
                TryActivateSlot(1);
        }

        public bool TryActivateSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= RelicRules.SlotCount)
                return false;

            RelicId id = _slots[slotIndex];
            if (id == RelicId.None || _cooldowns[slotIndex] > 0.001f)
                return false;

            if (_runController != null && !IsGameplayPhaseForRelics(_runController.Phase))
                return false;

            RelicSpec spec = RelicRules.GetSpec(id);
            _cooldowns[slotIndex] = spec.CooldownSeconds;
            ExecuteRelicEffect(id, spec);
            RelicActivated?.Invoke(slotIndex, id);
            return true;
        }

        private void ExecuteRelicEffect(RelicId id, RelicSpec spec)
        {
            Vector2 center = GetPlayerFocusPosition();
            DropletController primary = _splitSystem != null
                ? _splitSystem.PrimaryController
                : FindAnyObjectByType<DropletController>();

            switch (id)
            {
                case RelicId.VaporShield:
                    _contamination?.GrantDodgeSafeFrames(2.4f);
                    _contamination?.ApplyThermalCleanse(0.12f);
                    PlayRelicPulse(center, spec.AccentColor, isBeam: false);
                    break;

                case RelicId.VortexMagnet:
                    PullNearbyNeutralDroplets(center, 9.5f);
                    if (primary != null)
                        primary.SetMass(primary.CurrentMass + 2.0f);
                    _avalancheRush?.AddCharge(0.25f);
                    _combat?.ApplyBurstInRadius(center, 4.2f, 2.2f, -0.45f);
                    PlayRelicPulse(center, spec.AccentColor, isBeam: false);
                    break;

                case RelicId.PrismFlash:
                    FireCrossBeams(center, halfLength: 5.8f, halfWidth: 0.72f, damage: 3.6f, push: 0.9f);
                    _wetnessField?.DepositWorld(center, 2.2f, 0.95f);
                    PlayRelicPulse(center, spec.AccentColor, isBeam: true);
                    break;

                case RelicId.CryoNova:
                    _combat?.ApplyBurstInRadius(center, 5.5f, 3.2f, 2.6f);
                    _wetnessField?.DepositWorld(center, 3.6f, 1.0f);
                    PlayRelicPulse(center, spec.AccentColor, isBeam: false);
                    break;

                case RelicId.FogWardenCore:
                    _combat?.ApplyBurstInRadius(center, 6.5f, 4.5f, 2.1f);
                    _contamination?.GrantDodgeSafeFrames(1.6f);
                    _contamination?.ApplyThermalCleanse(0.22f);
                    _wetnessField?.DepositWorld(center, 4.2f, 1.0f);
                    PlayRelicPulse(center, spec.AccentColor, isBeam: false);
                    break;

                case RelicId.NeonSovereignCore:
                    FireCrossBeams(center, halfLength: 7.2f, halfWidth: 0.85f, damage: 5.2f, push: 1.15f);
                    _avalancheRush?.AddCharge(0.45f);
                    PlayRelicPulse(center, spec.AccentColor, isBeam: true);
                    break;

                case RelicId.StormHeartCore:
                    _combat?.ApplyBurstInRadius(center, 7.5f, 6.5f, 2.4f);
                    if (primary != null)
                        primary.SetMass(primary.CurrentMass + 3.0f);
                    _contamination?.GrantDodgeSafeFrames(2.0f);
                    PlayRelicPulse(center, spec.AccentColor, isBeam: true);
                    break;
            }
        }

        private void FireCrossBeams(Vector2 center, float halfLength, float halfWidth, float damage, float push)
        {
            if (_combat == null)
                return;

            _combat.ApplyLineBeamBurst(
                center + new Vector2(-halfLength, 0f),
                center + new Vector2(halfLength, 0f),
                halfWidth,
                damage,
                push);
            _combat.ApplyLineBeamBurst(
                center + new Vector2(0f, -halfLength),
                center + new Vector2(0f, halfLength),
                halfWidth,
                damage,
                push);
        }

        private void PullNearbyNeutralDroplets(Vector2 fallbackCenter, float radius)
        {
            NeutralDroplet[] neutrals = FindObjectsByType<NeutralDroplet>();
            float rSq = radius * radius;
            bool isSplit = _splitSystem != null && _splitSystem.IsSplit &&
                           _splitSystem.PrimaryTransform != null && _splitSystem.MirrorTransform != null;
            Vector2 pPos = isSplit ? (Vector2)_splitSystem.PrimaryTransform.position : fallbackCenter;
            Vector2 mPos = isSplit ? (Vector2)_splitSystem.MirrorTransform.position : fallbackCenter;

            for (int i = 0; i < neutrals.Length; i++)
            {
                NeutralDroplet n = neutrals[i];
                if (n == null || !n.gameObject.activeInHierarchy)
                    continue;
                Vector2 nPos = n.transform.position;
                Vector2 target = fallbackCenter;
                if (isSplit)
                {
                    target = (pPos - nPos).sqrMagnitude <= (mPos - nPos).sqrMagnitude ? pPos : mPos;
                }
                Vector2 delta = target - nPos;
                if (delta.sqrMagnitude <= rSq && delta.sqrMagnitude > 0.04f)
                {
                    n.transform.position = Vector2.Lerp(nPos, target, 0.72f);
                }
            }
        }

        private static void PlayRelicPulse(Vector2 center, Color accent, bool isBeam)
        {
            if (!Application.isPlaying || Application.isBatchMode)
                return;

            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            vfx?.PlayResonanceCompleteWave(center);
            vfx?.PlayHitSparks(center, accent * 1.45f, 12, 1.30f);

            if (isBeam)
                GlassfallAudioDirector.PlayPrismBeamRefract();
            else
                GlassfallAudioDirector.PlaySnapMergeBoom();
        }

        private Vector2 GetPlayerFocusPosition()
        {
            if (_splitSystem != null && _splitSystem.PrimaryTransform != null)
            {
                Vector2 p = _splitSystem.PrimaryTransform.position;
                if (_splitSystem.IsSplit && _splitSystem.MirrorTransform != null)
                    return Vector2.Lerp(p, _splitSystem.MirrorTransform.position, 0.5f);
                return p;
            }

            DropletController drop = FindAnyObjectByType<DropletController>();
            return drop != null ? (Vector2)drop.transform.position : Vector2.zero;
        }

        private static bool IsGameplayPhaseForRelics(MicroRunPhase phase)
        {
            switch (phase)
            {
                case MicroRunPhase.Preparation:
                case MicroRunPhase.ArmResonance:
                case MicroRunPhase.Encounter:
                case MicroRunPhase.Recovery:
                case MicroRunPhase.Intermission:
                    return true;
                default:
                    return false;
            }
        }
    }
}
