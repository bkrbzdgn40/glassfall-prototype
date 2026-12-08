using System;
using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Encounter;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Relics;
using Glassfall.Gameplay.Rewards;
using Glassfall.Gameplay.Surface;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Run
{
    [DisallowMultipleComponent]
    public sealed class MicroRunController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MicroBuildChoiceController buildController;
        [SerializeField] private ResonanceNode resonanceNode;
        [SerializeField] private ArcHunter arcHunter;
        [SerializeField] private SplitLinkCombat combat;
        [SerializeField] private NeutralDropletSpawner neutralSpawner;
        [SerializeField] private MidRunRewardController rewardController;
        [SerializeField] private DropletSplitSystem splitSystem;
        [SerializeField] private ContaminationSystem contaminationSystem;
        [SerializeField] private WetnessField wetnessField;

        [Header("Encounter Route")]
        [SerializeField] private Vector2[] encounterSpawnPositions =
        {
            new Vector2(-4.0f, 2.5f),
            new Vector2(4.0f, 2.5f),
            new Vector2(0.0f, -3.0f)
        };
        [SerializeField] private ArcHunterMovementMode[] encounterMovementModes =
        {
            ArcHunterMovementMode.Chase,
            ArcHunterMovementMode.Strafe,
            ArcHunterMovementMode.WetRoutePressure
        };

        [Header("M28A Seeded Encounter Variety")]
        [SerializeField] private SeededEncounterCandidatePool[] encounterCandidatePools =
            Array.Empty<SeededEncounterCandidatePool>();
        [SerializeField] private int developmentFixedSeedOverride;
        [SerializeField] private bool logEncounterPlanToConsole;

        [Header("World Segments")]
        [SerializeField] private MicroRunWorldSegment[] worldSegments =
            new MicroRunWorldSegment[0];

        [Header("Legacy World Progress Fallback")]
        [Min(1)]
        [SerializeField] private int currentWorldStartEncounter = 1;
        [Min(0)]
        [SerializeField] private int currentWorldEncounterCount;

        [Header("Micro Run V2 Pacing")]
        [Min(0f)]
        [SerializeField] private float preparationMassGainTarget = 2.0f;

        [Min(0f)]
        [SerializeField] private float preparationMaxSeconds = 4.0f;

        [Min(0f)]
        [SerializeField] private float recoveryMassGainTarget = 3.5f;

        [Min(0f)]
        [SerializeField] private float recoveryMaxSeconds = 5.0f;

        [Min(0f)]
        [SerializeField] private float intermissionSeconds = 1.0f;

        [Header("Encounter Presentation")]
        [Min(0f)]
        [SerializeField] private float encounterCompletionBeatSeconds = 0.80f;

        [Header("World Navigation")]
        [Min(0.1f)]
        [SerializeField] private float encounterActivationRadius = 3.75f;

        [Header("Contamination Failure")]
        [Min(0f)]
        [SerializeField] private float failureBeatSeconds = 0.65f;

        [Header("Runtime Mirrors")]
        [SerializeField] private MicroRunPhase debugPhase =
            MicroRunPhase.ChooseBuild;
        [SerializeField] private int debugCurrentEncounter;
        [SerializeField] private float debugElapsedSeconds;
        [SerializeField] private float debugIntermissionRemaining;
        [SerializeField] private float debugPreparationRemaining;
        [SerializeField] private float debugRecoveryRemaining;
        [SerializeField] private float debugPhaseStartMass;
        [SerializeField] private float debugPhaseTargetMass;
        [SerializeField] private float debugPhaseBestMassGain;
        [SerializeField] private float debugContamination01;
        [SerializeField] private ContaminationState debugContaminationState;

        private MicroRunProgress _progress;
        private float _runStartedAt = -1f;
        private float _completedElapsedSeconds;
        private float _intermissionRemaining;
        private float _awaitingArrivalElapsed;
        private float _preparationRemaining;
        private float _recoveryRemaining;
        private float _phaseStartMass;
        private float _phaseTargetMass;
        private float _phaseBestMassGain;
        private float _encounterCompletionBeatRemaining;
        private int _pendingRewardEncounter;
        private float _failureBeatRemaining;
        private MicroRunPhase _failedFromPhase = MicroRunPhase.ChooseBuild;
        private bool _awaitingEncounterArrival;
        private int _activeWorldSegmentIndex = -1;
        private int _worldHandoffCount;
        private MicroRunWorldSegment[] _authoredWorldSegments =
            Array.Empty<MicroRunWorldSegment>();
        private Vector2[] _authoredEncounterSpawnPositions =
            Array.Empty<Vector2>();
        private ArcHunterMovementMode[] _authoredMovementModes =
            Array.Empty<ArcHunterMovementMode>();
        private SeededEncounterCandidatePool[] _authoredCandidatePools =
            Array.Empty<SeededEncounterCandidatePool>();
        private SeededEncounterPlan _encounterPlan;
        private int _runSeed;
        private bool _encounterPlanGenerated;
        private EncounterSupportDirector _supportDirector;
        private SnapMergeBurstSystem _snapMergeBurst;
        private GlassEnvironmentDirector _environmentDirector;
        private BossEncounterDirector _bossDirector;
        private ActiveRelicController _relicController;
        private LinkMorphController _linkMorphController;
        private ActiveRelicHudOverlay _relicHud;
        private BranchRoomChoiceOverlay _roomOverlay;
        private BossFailureSnapshot _lastBossFailureSnapshot;
        private MetaSkillModifiers _activeRunMetaModifiers = MetaSkillModifiers.Default;
        private LiquidFormId _activeRunLiquidForm = LiquidFormId.PureWater;
        private LiquidFormModifiers _activeRunLiquidModifiers = LiquidFormModifiers.Default;
        private int _activeStormPactsMask;
        private StormPactModifiers _activeStormPactModifiers = StormPactModifiers.Default;
        private int _totalClearedEncountersAcrossLoops;
        private bool _metaModifiersAppliedForRun;
        private bool _isWaveAssaultActive;
        private float _miniBossAlertRemaining;
        private MiniBossMutation _lastMiniBossMutation = MiniBossMutation.None;
        private bool _useWavePreludeForNonBossEncounters;
        private bool _useBranchingRoomChoices;
        private bool _isChoosingNextRoom;
        private BranchRoomType _roomOptionA = BranchRoomType.None;
        private BranchRoomType _roomOptionB = BranchRoomType.None;
        private BranchRoomType _activeEncounterRoomBuff = BranchRoomType.None;
        private float _activeEncounterXpMultiplier = 1f;
        private bool _activeEncounterGuaranteesRelic;
        private bool _pendingBonusSpeedLaneAfterHandoff;

        // Phase 1: standalone 6-stage world campaign
        private bool _isStandaloneWorldCampaign;
        private int _standaloneWorldIndex;
        private MicroRunWorldSegment[] _legacySegmentsSnapshot;
        private bool _waveOnlyEncounterCleared;
        private bool _holdingWorldCompletion;
        private bool _worldVictoryHadKeyBefore;
        private bool _lastWorldVictoryUnlockedNewWorld;
        private int _lastWorldVictoryUnlockedWorldIndex = -1;

        public bool IsStandaloneWorldCampaign => _isStandaloneWorldCampaign;
        public WorldCampaignId StandaloneWorld => (WorldCampaignId)_standaloneWorldIndex;
        /// <summary>World index (0..2) used for theme/boss/difficulty: the standalone world or the legacy segment.</summary>
        public int CurrentWorldIndex => _isStandaloneWorldCampaign
            ? _standaloneWorldIndex
            : Mathf.Clamp(CurrentWorldSegmentIndex, 0, WorldCampaignRules.WorldCount - 1);
        /// <summary>1-based stage inside the current world (1..6 in a standalone campaign).</summary>
        public int CurrentStageIndex => Mathf.Max(1, CurrentWorldEncounter);
        public WorldStageKind CurrentStageKind => _isStandaloneWorldCampaign
            ? WorldCampaignRules.GetStageKind(CurrentStageIndex)
            : (IsCurrentWorldFinalEncounter ? WorldStageKind.WorldBoss : WorldStageKind.VanguardMiniBoss);
        public bool IsHoldingWorldCompletion => _holdingWorldCompletion;
        public bool WorldVictoryHadKeyBefore => _worldVictoryHadKeyBefore;
        public bool LastWorldVictoryUnlockedNewWorld => _lastWorldVictoryUnlockedNewWorld;
        public int LastWorldVictoryUnlockedWorldIndex => _lastWorldVictoryUnlockedWorldIndex;
        public bool IsWaveOnlyEncounterCleared => _waveOnlyEncounterCleared;

        public MicroRunPhase Phase =>
            _progress != null ? _progress.Phase : MicroRunPhase.ChooseBuild;
        public MetaSkillModifiers ActiveRunMetaModifiers => _activeRunMetaModifiers;
        public LiquidFormId ActiveRunLiquidForm => _activeRunLiquidForm;
        public LiquidFormModifiers ActiveRunLiquidModifiers => _activeRunLiquidModifiers;
        public bool HasAppliedRunMetaModifiers => _metaModifiersAppliedForRun;
        public int RunXpEarned => MetaProgressionStore.RunXpEarned;
        public int RunLevelsGained => MetaProgressionStore.RunLevelsGained;
        public bool IsWaveAssaultActive => _isWaveAssaultActive && Phase == MicroRunPhase.Encounter;
        public int WaveKills => _supportDirector != null ? _supportDirector.WaveKills : 0;
        public int WaveKillTarget => _supportDirector != null ? _supportDirector.WaveKillTarget : 0;
        public float WaveProgress01 => _supportDirector != null ? _supportDirector.WaveProgress01 : 0f;
        public float MiniBossAlertRemaining => Mathf.Max(0f, _miniBossAlertRemaining);
        public MiniBossMutation ActiveMiniBossMutation => arcHunter != null && arcHunter.IsMiniBoss
            ? arcHunter.ActiveMiniBossMutation
            : MiniBossMutation.None;
        public bool UseWavePreludeForNonBossEncounters
        {
            get => _useWavePreludeForNonBossEncounters;
            set => _useWavePreludeForNonBossEncounters = value;
        }
        public ActiveRelicController RelicController => _relicController;
        public LinkMorphController LinkMorphController => _linkMorphController;
        public ArcHunter ActiveArcHunter => arcHunter;
        public EncounterSupportDirector SupportDirector => _supportDirector;
        public DynamicGlassEventDirector DynamicGlassEvents => _environmentDirector != null ? _environmentDirector.DynamicGlassEvents : null;
        public int CurrentLoopIndex => _progress != null ? _progress.LoopIndex : 1;
        public int ActiveStormPactsMask => _activeStormPactsMask;
        public int ActiveStormPressure => _activeStormPactModifiers.TotalPressure;
        public StormPactModifiers ActiveStormPactModifiers => _activeStormPactModifiers;
        public int TotalClearedEncountersAcrossLoops => _totalClearedEncountersAcrossLoops;
        public bool UseBranchingRoomChoices
        {
            get => _useBranchingRoomChoices;
            set => _useBranchingRoomChoices = value;
        }
        public bool IsChoosingNextRoom => _isChoosingNextRoom;
        public BranchRoomType ActiveRoomOptionA => _roomOptionA;
        public BranchRoomType ActiveRoomOptionB => _roomOptionB;
        public BranchRoomType ActiveEncounterRoomBuff => _activeEncounterRoomBuff;
        public float ActiveEncounterXpMultiplier => _activeEncounterXpMultiplier;
        public BossFailureSnapshot LastBossFailureSnapshot => _lastBossFailureSnapshot;
        public bool CanRetryBossFromCheckpoint =>
            Phase == MicroRunPhase.Failed &&
            _lastBossFailureSnapshot.WasWorldBossFight &&
            CurrentLoopIndex <= 1 &&
            ActiveStormPressure <= 0;
        public int CurrentEncounter =>
            _progress != null ? _progress.CurrentEncounter : 0;
        public int EncounterCount =>
            _progress != null ? _progress.EncounterCount : GetEncounterCount();
        public int WorldSegmentCount =>
            Mathf.Max(1, GetConfiguredWorldSegmentCount());
        public int CurrentWorldSegmentIndex => ResolveCurrentWorldSegmentIndex();
        public bool HasNextWorldSegment =>
            GetConfiguredWorldSegmentCount() > 0 &&
            CurrentWorldSegmentIndex + 1 < WorldSegmentCount;
        public int NextWorldSegmentIndex => HasNextWorldSegment
            ? CurrentWorldSegmentIndex + 1
            : -1;
        public string NextWorldId
        {
            get
            {
                return TryGetWorldSegmentCopy(
                    NextWorldSegmentIndex,
                    out MicroRunWorldSegment segment)
                    ? segment.WorldId
                    : string.Empty;
            }
        }
        public string CurrentWorldId
        {
            get
            {
                if (TryResolveWorldSegment(
                        Mathf.Max(1, CurrentEncounter),
                        out MicroRunWorldSegment segment,
                        out _,
                        out _,
                        out _))
                {
                    return segment.WorldId;
                }

                return "WORLD_1";
            }
        }
        public int CurrentWorldStartEncounter
        {
            get
            {
                if (TryResolveWorldSegment(
                        Mathf.Max(1, CurrentEncounter),
                        out _,
                        out _,
                        out int startEncounter,
                        out _))
                {
                    return startEncounter;
                }

                return Mathf.Clamp(
                    currentWorldStartEncounter,
                    1,
                    Mathf.Max(1, EncounterCount));
            }
        }
        public int CurrentWorldEncounterCount
        {
            get
            {
                if (TryResolveWorldSegment(
                        Mathf.Max(1, CurrentEncounter),
                        out MicroRunWorldSegment segment,
                        out _,
                        out _,
                        out _))
                {
                    return Mathf.Max(1, segment.EncounterCount);
                }

                int remaining = Mathf.Max(
                    1,
                    EncounterCount - CurrentWorldStartEncounter + 1);
                return currentWorldEncounterCount <= 0
                    ? remaining
                    : Mathf.Clamp(currentWorldEncounterCount, 1, remaining);
            }
        }
        public int CurrentWorldEncounter => Mathf.Clamp(
            CurrentEncounter - CurrentWorldStartEncounter + 1,
            0,
            CurrentWorldEncounterCount);
        public int CompletedCurrentWorldEncounterCount =>
            GetCompletedCurrentWorldEncounterCount();
        public bool IsCurrentWorldFinalEncounter =>
            Phase == MicroRunPhase.Encounter &&
            CurrentWorldEncounter > 0 &&
            CurrentWorldEncounter == CurrentWorldEncounterCount;
        public bool IsRunFinalEncounter =>
            Phase == MicroRunPhase.Encounter &&
            CurrentEncounter > 0 &&
            CurrentEncounter == EncounterCount;
        public bool IsCurrentWorldComplete =>
            CurrentWorldEncounterCount > 0 &&
            CompletedCurrentWorldEncounterCount >= CurrentWorldEncounterCount;
        public bool IsWorldCompletionBeat =>
            IsEncounterCompletionBeat &&
            IsWorldFinalEncounter(CurrentEncounter);
        public int WorldHandoffCount => Mathf.Max(0, _worldHandoffCount);
        public float EncounterCompletionBeatDuration =>
            Mathf.Max(0f, encounterCompletionBeatSeconds);
        public float IntermissionRemaining =>
            Mathf.Max(0f, _intermissionRemaining);
        public float PreparationRemaining =>
            Mathf.Max(0f, _preparationRemaining);
        public float RecoveryRemaining =>
            Mathf.Max(0f, _recoveryRemaining);
        public float EncounterCompletionBeatRemaining =>
            Mathf.Max(0f, _encounterCompletionBeatRemaining);
        public bool IsEncounterCompletionBeat =>
            _encounterCompletionBeatRemaining > 0f;
        public float Contamination01 => contaminationSystem != null
            ? contaminationSystem.Value01
            : 0f;
        public ContaminationState CurrentContaminationState => contaminationSystem != null
            ? contaminationSystem.State
            : ContaminationState.Clean;
        public bool IsContaminationFailed => contaminationSystem != null &&
            contaminationSystem.HasFailed;
        public float FailureBeatRemaining =>
            Mathf.Max(0f, _failureBeatRemaining);
        public float FailureBeatDuration =>
            Mathf.Max(0f, failureBeatSeconds);
        public bool IsFailureBeat => _failureBeatRemaining > 0f;
        public bool IsFailed => Phase == MicroRunPhase.Failed;
        public MicroRunPhase FailedFromPhase => _failedFromPhase;
        public float PhaseStartMass => Mathf.Max(0f, _phaseStartMass);
        public float PhaseTargetMass => Mathf.Max(0f, _phaseTargetMass);
        public float CurrentCombinedMass => GetCombinedMass();
        public float PhaseMassGain => Mathf.Max(0f, _phaseBestMassGain);
        public bool IsComplete => Phase == MicroRunPhase.Complete;
        public bool IsAwaitingEncounterArrival =>
            _awaitingEncounterArrival && Phase == MicroRunPhase.Encounter;
        public float EncounterActivationRadius =>
            Mathf.Max(0.1f, encounterActivationRadius);
        public Vector2 CurrentEncounterTargetPosition
        {
            get
            {
                return TryGetEncounterTargetPosition(
                    Mathf.Max(1, CurrentEncounter),
                    out Vector2 position)
                    ? position
                    : Vector2.zero;
            }
        }
        public int RunSeed => _runSeed;
        public string EncounterPlanSignature => _encounterPlan != null
            ? _encounterPlan.Signature
            : string.Empty;
        public int EncounterPlanCount => _encounterPlan != null
            ? _encounterPlan.Count
            : 0;
        public ArcHunterMovementMode CurrentMovementMode => arcHunter != null
            ? arcHunter.MovementMode
            : ArcHunterMovementMode.Chase;
        public float ElapsedSeconds
        {
            get
            {
                if (_runStartedAt < 0f)
                    return 0f;

                return IsComplete || IsFailed
                    ? _completedElapsedSeconds
                    : Mathf.Max(0f, Time.time - _runStartedAt);
            }
        }

        public void Configure(
            MicroBuildChoiceController builds,
            ResonanceNode node,
            ArcHunter hunter,
            SplitLinkCombat linkCombat)
        {
            buildController = builds;
            resonanceNode = node;
            arcHunter = hunter;
            combat = linkCombat;
        }

        public void ConfigureMassEconomy(NeutralDropletSpawner spawner)
        {
            neutralSpawner = spawner;
        }

        public void ConfigureRewards(MidRunRewardController rewards)
        {
            rewardController = rewards;
        }

        public void ConfigureMicroRunV2(
            DropletSplitSystem playerSplitSystem,
            float preparationGain = 2.0f,
            float preparationTimeout = 4.0f,
            float recoveryGain = 3.5f,
            float recoveryTimeout = 5.0f,
            float intermissionDuration = 1.0f)
        {
            splitSystem = playerSplitSystem;
            preparationMassGainTarget = Mathf.Max(0f, preparationGain);
            preparationMaxSeconds = Mathf.Max(0f, preparationTimeout);
            recoveryMassGainTarget = Mathf.Max(0f, recoveryGain);
            recoveryMaxSeconds = Mathf.Max(0f, recoveryTimeout);
            intermissionSeconds = Mathf.Max(0f, intermissionDuration);
        }

        public void ConfigureRecoveryPolish(
            float recoveryGain = 3.5f,
            float recoveryTimeout = 5.0f)
        {
            recoveryMassGainTarget = Mathf.Max(0f, recoveryGain);
            recoveryMaxSeconds = Mathf.Max(0f, recoveryTimeout);
        }

        public void ConfigureEncounterPresentation(
            float completionBeatSeconds = 0.80f)
        {
            encounterCompletionBeatSeconds = Mathf.Max(
                0f,
                completionBeatSeconds);
        }

        public void ConfigureContaminationFailure(
            ContaminationSystem source,
            float collapseBeatSeconds = 0.65f)
        {
            contaminationSystem = source;
            failureBeatSeconds = Mathf.Max(0f, collapseBeatSeconds);
        }

        public void ConfigureWorldHandoff(WetnessField field)
        {
            wetnessField = field;
        }

        /// <summary>
        /// Development-only fixed seed hook. Set a non-zero value before a
        /// run starts to reproduce the same six-slot encounter plan across
        /// play-session restarts. Zero restores normal time-based seeding.
        /// </summary>
        public void ConfigureDevelopmentFixedSeed(int seed)
        {
            developmentFixedSeedOverride = seed;
        }

        public void RegenerateEncounterPlanForDevelopment()
        {
            _encounterPlanGenerated = false;
            CaptureAuthoredEncounterConfiguration();
            GenerateEncounterPlanForNewRun();
        }

        public bool TryGetEncounterPlanEntry(
            int encounterIndex,
            out SeededEncounterPlanEntry entry)
        {
            if (_encounterPlan != null &&
                _encounterPlan.TryGetEntry(encounterIndex, out entry))
            {
                return true;
            }

            entry = default;
            return false;
        }

        public void ConfigureEncounterCandidatePools(
            SeededEncounterCandidatePool[] pools)
        {
            if (pools == null || pools.Length == 0)
                return;

            encounterCandidatePools = new SeededEncounterCandidatePool[
                pools.Length];
            for (int i = 0; i < pools.Length; i++)
            {
                SeededEncounterCandidatePool source = pools[i];
                encounterCandidatePools[i] = source == null
                    ? new SeededEncounterCandidatePool()
                    : new SeededEncounterCandidatePool(
                        source.CopyPositions());
            }

            _encounterPlanGenerated = false;
            CaptureAuthoredEncounterConfiguration();
        }

        public void ConfigureEncounterVariation(Vector2[] spawnPositions)
        {
            if (spawnPositions == null || spawnPositions.Length == 0)
                return;

            encounterSpawnPositions = (Vector2[])spawnPositions.Clone();
            _encounterPlanGenerated = false;

            if (GetConfiguredWorldSegmentCount() == 1 &&
                worldSegments[0] != null)
            {
                worldSegments[0].Configure(
                    worldSegments[0].WorldId,
                    encounterSpawnPositions,
                    worldSegments[0].CopyMovementModes());
            }

            CaptureAuthoredEncounterConfiguration();
        }

        public void ConfigureEncounterMovementModes(
            ArcHunterMovementMode[] movementModes)
        {
            if (movementModes == null || movementModes.Length == 0)
                return;

            encounterMovementModes =
                (ArcHunterMovementMode[])movementModes.Clone();
            _encounterPlanGenerated = false;

            if (GetConfiguredWorldSegmentCount() == 1 &&
                worldSegments[0] != null)
            {
                worldSegments[0].Configure(
                    worldSegments[0].WorldId,
                    worldSegments[0].CopyEncounterPositions(),
                    encounterMovementModes);
            }

            CaptureAuthoredEncounterConfiguration();
        }

        public void ConfigureSingleWorldSegment(string worldId)
        {
            if (encounterSpawnPositions == null ||
                encounterSpawnPositions.Length == 0)
            {
                return;
            }

            ConfigureWorldSegments(new[]
            {
                new MicroRunWorldSegment(
                    worldId,
                    encounterSpawnPositions,
                    encounterMovementModes)
            });
        }

        /// <summary>
        /// Phase 1: configures this controller as a single standalone world campaign with
        /// 6 stages (1/2/4 wave-only, 3 vanguard Mini-Boss, 5 elite Mini-Boss, 6 World Boss).
        /// The legacy multi-segment route is untouched unless this is called.
        /// The world's segment is stored at array slot == world index (earlier slots empty)
        /// so every presentation router keyed on CurrentWorldSegmentIndex/CurrentWorldId
        /// resolves the chosen world's theme, music and background automatically.
        /// Only valid before the run starts (ChooseBuild).
        /// </summary>
        public bool ConfigureStandaloneWorldCampaign(WorldCampaignId worldId)
        {
            if (_progress != null && _progress.Phase != MicroRunPhase.ChooseBuild)
                return false;

            int w = WorldCampaignRules.ClampWorldIndex((int)worldId);
            WorldCampaignSpec spec = WorldCampaignRules.GetSpecByIndex(w);

            if (_legacySegmentsSnapshot == null)
                _legacySegmentsSnapshot = CloneWorldSegments(worldSegments);

            BuildStandaloneStageLayout(
                w,
                out Vector2[] positions,
                out ArcHunterMovementMode[] modes,
                out SeededEncounterCandidatePool[] pools);

            MicroRunWorldSegment[] padded = new MicroRunWorldSegment[w + 1];
            for (int i = 0; i < w; i++)
                padded[i] = new MicroRunWorldSegment(string.Empty, Array.Empty<Vector2>(), Array.Empty<ArcHunterMovementMode>());
            padded[w] = new MicroRunWorldSegment(spec.LegacyWorldId, positions, modes);

            worldSegments = padded;
            encounterSpawnPositions = (Vector2[])positions.Clone();
            encounterMovementModes = (ArcHunterMovementMode[])modes.Clone();
            encounterCandidatePools = pools;
            currentWorldStartEncounter = 1;
            currentWorldEncounterCount = WorldCampaignRules.StageCount;

            _isStandaloneWorldCampaign = true;
            _standaloneWorldIndex = w;
            ResetStandaloneVictoryState();
            _encounterPlanGenerated = false;
            CaptureAuthoredEncounterConfiguration();
            _progress = new MicroRunProgress(WorldCampaignRules.StageCount);
            _activeWorldSegmentIndex = w;
            _worldHandoffCount = 0;

            if (Application.isPlaying && _supportDirector != null)
                PrepareChooseBuildState();
            else
                GenerateEncounterPlanForNewRun();

            UpdateDiagnostics();
            return true;
        }

        private void ResetStandaloneVictoryState()
        {
            _waveOnlyEncounterCleared = false;
            _holdingWorldCompletion = false;
            _worldVictoryHadKeyBefore = false;
            _lastWorldVictoryUnlockedNewWorld = false;
            _lastWorldVictoryUnlockedWorldIndex = -1;
        }

        private void BuildStandaloneStageLayout(
            int worldIndex,
            out Vector2[] positions,
            out ArcHunterMovementMode[] modes,
            out SeededEncounterCandidatePool[] pools)
        {
            Vector2[] basePositions = null;
            ArcHunterMovementMode[] baseModes = null;

            // Use the world's authored legacy segment (n-th valid segment) when available.
            if (_legacySegmentsSnapshot != null)
            {
                int ordinal = 0;
                for (int i = 0; i < _legacySegmentsSnapshot.Length; i++)
                {
                    MicroRunWorldSegment seg = _legacySegmentsSnapshot[i];
                    if (seg == null || seg.EncounterCount <= 0)
                        continue;
                    if (ordinal == worldIndex)
                    {
                        basePositions = seg.CopyEncounterPositions();
                        baseModes = seg.CopyMovementModes();
                        break;
                    }

                    ordinal++;
                }
            }

            if (basePositions == null || basePositions.Length == 0)
            {
                basePositions = worldIndex == 0
                    ? new[] { new Vector2(-4.0f, 2.5f), new Vector2(4.0f, 2.5f), new Vector2(0.0f, -3.0f) }
                    : worldIndex == 1
                        ? new[] { new Vector2(-4.4f, -2.0f), new Vector2(4.4f, 2.2f), new Vector2(0.0f, 3.0f) }
                        : new[] { new Vector2(-4.2f, 2.4f), new Vector2(4.2f, -2.2f), new Vector2(0.0f, 2.8f) };
            }

            int count = WorldCampaignRules.StageCount;
            positions = new Vector2[count];
            modes = new ArcHunterMovementMode[count];
            pools = new SeededEncounterCandidatePool[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 b = basePositions[i % basePositions.Length];
                // Second half of the campaign mirrors the route so stages 4–6 travel new ground.
                Vector2 p = i < basePositions.Length ? b : new Vector2(-b.x, b.y);
                positions[i] = p;
                modes[i] = baseModes != null && baseModes.Length > 0
                    ? baseModes[i % baseModes.Length]
                    : GetMovementModeForEncounter(i + 1);
                pools[i] = SeededEncounterPlanBuilder.CreateDefaultCandidatePool(i, p);
            }
        }

        private int ResolveFirstWorldSegmentIndex()
        {
            return _isStandaloneWorldCampaign ? _standaloneWorldIndex : 0;
        }

        private int CountEquippedRelics()
        {
            if (_relicController == null)
                return 0;
            int count = 0;
            for (int i = 0; i < 2; i++)
            {
                if (_relicController.GetSlotRelic(i) != RelicId.None)
                    count++;
            }

            return count;
        }

        public void ConfigureWorldSegments(MicroRunWorldSegment[] segments)
        {
            if (segments == null || segments.Length == 0)
                return;

            int validCount = 0;
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] != null && segments[i].EncounterCount > 0)
                    validCount++;
            }

            if (validCount == 0)
                return;

            _isStandaloneWorldCampaign = false;
            _standaloneWorldIndex = 0;
            ResetStandaloneVictoryState();
            worldSegments = new MicroRunWorldSegment[validCount];
            int writeIndex = 0;
            for (int i = 0; i < segments.Length; i++)
            {
                MicroRunWorldSegment segment = segments[i];
                if (segment == null || segment.EncounterCount <= 0)
                    continue;

                worldSegments[writeIndex++] = segment.Clone();
            }

            SyncLegacyEncounterArraysFromWorldSegments();
            currentWorldStartEncounter = 1;
            currentWorldEncounterCount = worldSegments[0].EncounterCount;
            _activeWorldSegmentIndex = 0;
            _worldHandoffCount = 0;
            _encounterPlanGenerated = false;
            CaptureAuthoredEncounterConfiguration();
        }

        public bool TryGetWorldSegmentCopy(
            int segmentIndex,
            out MicroRunWorldSegment segment)
        {
            segment = null;
            if (worldSegments == null ||
                segmentIndex < 0 ||
                segmentIndex >= worldSegments.Length ||
                worldSegments[segmentIndex] == null ||
                worldSegments[segmentIndex].EncounterCount <= 0)
            {
                return false;
            }

            segment = worldSegments[segmentIndex].Clone();
            return true;
        }

        public bool TryGetEncounterTargetPosition(
            int encounterIndex,
            out Vector2 position)
        {
            position = Vector2.zero;
            if (_encounterPlan != null &&
                _encounterPlan.TryGetEntry(
                    encounterIndex,
                    out SeededEncounterPlanEntry plannedEntry))
            {
                position = plannedEntry.TargetPosition;
                return true;
            }

            int clampedEncounter = Mathf.Clamp(
                encounterIndex,
                1,
                Mathf.Max(1, GetEncounterCount()));

            if (TryResolveWorldSegment(
                    clampedEncounter,
                    out MicroRunWorldSegment segment,
                    out _,
                    out _,
                    out int localEncounterIndex))
            {
                position = segment.GetEncounterPosition(localEncounterIndex);
                return true;
            }

            if (encounterSpawnPositions == null ||
                encounterSpawnPositions.Length == 0)
            {
                return false;
            }

            int index = Mathf.Clamp(
                clampedEncounter - 1,
                0,
                encounterSpawnPositions.Length - 1);
            position = encounterSpawnPositions[index];
            return true;
        }

        public bool TryGetNextCurrentWorldEncounterTargetPosition(
            out Vector2 position)
        {
            position = Vector2.zero;
            if (CurrentWorldEncounter <= 0 ||
                CurrentWorldEncounter >= CurrentWorldEncounterCount)
            {
                return false;
            }

            return TryGetEncounterTargetPosition(
                CurrentEncounter + 1,
                out position);
        }

        public bool TryGetNextEncounterTargetPosition(
            out Vector2 position)
        {
            position = Vector2.zero;
            if (CurrentEncounter <= 0 ||
                CurrentEncounter >= EncounterCount)
            {
                return false;
            }

            return TryGetEncounterTargetPosition(
                CurrentEncounter + 1,
                out position);
        }

        public void ConfigureWorldProgressScope(
            int firstEncounterIndex,
            int encounterCount)
        {
            currentWorldStartEncounter = Mathf.Max(1, firstEncounterIndex);
            currentWorldEncounterCount = Mathf.Max(0, encounterCount);
        }

        public void ConfigureWorldNavigation(
            float activationRadius = 3.75f)
        {
            encounterActivationRadius = Mathf.Max(
                0.1f,
                activationRadius);
        }

        public static float CalculatePhaseMassTarget(
            float startingMass,
            float requiredGain)
        {
            return Mathf.Max(0f, startingMass) + Mathf.Max(0f, requiredGain);
        }

        public static bool HasReachedPhaseMassTarget(
            float currentMass,
            float targetMass)
        {
            return Mathf.Max(0f, currentMass) + 0.0001f >=
                Mathf.Max(0f, targetMass);
        }

        public static float CalculateBestPhaseMassGain(
            float startingMass,
            float previousBestGain,
            float currentMass)
        {
            float currentGain = Mathf.Max(
                0f,
                Mathf.Max(0f, currentMass) - Mathf.Max(0f, startingMass));
            return Mathf.Max(Mathf.Max(0f, previousBestGain), currentGain);
        }

        public static bool HasReachedPhaseMassGainTarget(
            float bestGain,
            float requiredGain)
        {
            return Mathf.Max(0f, bestGain) + 0.0001f >=
                Mathf.Max(0f, requiredGain);
        }

        public static ArcHunterMovementMode GetMovementModeForEncounter(
            int encounterIndex)
        {
            switch (encounterIndex)
            {
                case 2:
                    return ArcHunterMovementMode.Strafe;
                case 3:
                    return ArcHunterMovementMode.WetRoutePressure;
                default:
                    return ArcHunterMovementMode.Chase;
            }
        }

        public static bool ShouldNeutralPopulationRefill(
            MicroRunPhase phase)
        {
            switch (phase)
            {
                case MicroRunPhase.Preparation:
                case MicroRunPhase.ArmResonance:
                case MicroRunPhase.Encounter:
                case MicroRunPhase.Recovery:
                case MicroRunPhase.Intermission:
                    return true;
                case MicroRunPhase.RewardChoice:
                    return false;
                default:
                    return false;
            }
        }

        private void Awake()
        {
            if (buildController == null)
                buildController = FindAnyObjectByType<MicroBuildChoiceController>();
            if (resonanceNode == null)
                resonanceNode = FindAnyObjectByType<ResonanceNode>();
            if (arcHunter == null)
                arcHunter = FindAnyObjectByType<ArcHunter>();
            if (combat == null)
                combat = FindAnyObjectByType<SplitLinkCombat>();
            if (neutralSpawner == null)
                neutralSpawner = FindAnyObjectByType<NeutralDropletSpawner>();
            if (rewardController == null)
                rewardController =
                    FindAnyObjectByType<MidRunRewardController>();
            if (splitSystem == null)
                splitSystem = FindAnyObjectByType<DropletSplitSystem>();
            if (contaminationSystem == null)
                contaminationSystem = FindAnyObjectByType<ContaminationSystem>();
            if (wetnessField == null)
                wetnessField = FindAnyObjectByType<WetnessField>();

            EnsurePhase2CombatSystems();

            // Migrate the original 0.28s serialized value without requiring
            // users to recreate or manually edit the existing scene setup.
            if (encounterCompletionBeatSeconds < 0.50f)
                encounterCompletionBeatSeconds = 0.80f;

            CaptureAuthoredEncounterConfiguration();
            GenerateEncounterPlanForNewRun();
            _progress = new MicroRunProgress(GetEncounterCount());
            _encounterCompletionBeatRemaining = 0f;
            _pendingRewardEncounter = 0;
            _failureBeatRemaining = 0f;
            _failedFromPhase = MicroRunPhase.ChooseBuild;
            _activeWorldSegmentIndex = ResolveCurrentWorldSegmentIndex();
            _worldHandoffCount = 0;
            _useWavePreludeForNonBossEncounters = Application.isPlaying;
            _useBranchingRoomChoices = Application.isPlaying;
            PrepareChooseBuildState();

            // Phase 1: Retry / Next World / World Select reloads launch the requested world directly.
            if (Application.isPlaying &&
                WorldCampaignSession.TryConsumePendingLaunch(out WorldCampaignId pendingWorld) &&
                ConfigureStandaloneWorldCampaign(pendingWorld))
            {
                WorldIntroCinematicDirector.RequestIntro(this, pendingWorld);
            }

            UpdateDiagnostics();
        }

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlaySessionTimeScale()
        {
            // Enter Play Mode Options can keep static engine state when domain
            // reload is disabled. A reward decision may leave timeScale at
            // zero if Play Mode is stopped while gameplay is frozen, which
            // prevents physics and WASD movement on the next session.
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (_progress == null)
                return;

            if (!PauseMenuOverlay.IsPaused)
            {
                _encounterCompletionBeatRemaining = Mathf.Max(
                    0f,
                    _encounterCompletionBeatRemaining -
                    Time.unscaledDeltaTime);
                _failureBeatRemaining = Mathf.Max(
                    0f,
                    _failureBeatRemaining - Time.unscaledDeltaTime);
                _miniBossAlertRemaining = Mathf.Max(
                    0f,
                    _miniBossAlertRemaining - Time.unscaledDeltaTime);
            }

            if (Phase == MicroRunPhase.Failed)
            {
                UpdateDiagnostics();
                return;
            }

            if (EvaluateContaminationFailure())
            {
                UpdateDiagnostics();
                return;
            }

            switch (_progress.Phase)
            {
                case MicroRunPhase.ChooseBuild:
                    if (buildController != null &&
                        buildController.HasChoice &&
                        _progress.SelectBuild())
                    {
                        _runStartedAt = Time.time;
                        BeginPreparationPhase();
                    }
                    break;

                case MicroRunPhase.Preparation:
                    _preparationRemaining = Mathf.Max(
                        0f,
                        _preparationRemaining - Time.deltaTime);
                    TrackPhaseMassGain();

                    if ((HasReachedPhaseMassGainTarget(
                             _phaseBestMassGain,
                             _phaseTargetMass - _phaseStartMass) ||
                         _preparationRemaining <= 0f) &&
                        _progress.CompletePreparation())
                    {
                        BeginResonanceObjective();
                    }
                    break;

                case MicroRunPhase.ArmResonance:
                    if (resonanceNode != null &&
                        resonanceNode.IsCompleted &&
                        _progress.CompleteResonance())
                    {
                        BeginCurrentEncounter();
                    }
                    break;

                case MicroRunPhase.Encounter:
                    if (_holdingWorldCompletion)
                    {
                        UpdateWorldCompletionHold();
                        break;
                    }

                    if (_awaitingEncounterArrival)
                    {
                        _awaitingArrivalElapsed += Time.deltaTime;
                        if (IsPlayerNearEncounterTarget() || _awaitingArrivalElapsed >= 3.2f)
                            ActivateCurrentEncounter();
                        break;
                    }

                    if (_isWaveAssaultActive)
                    {
                        CheckWaveCompletionAndSpawnMiniBoss();
                        break;
                    }

                    bool encounterCleared = arcHunter != null &&
                        (arcHunter.IsDefeated || _waveOnlyEncounterCleared);
                    if (!encounterCleared)
                        break;

                    if (ShouldHoldForSymbolicKeyCeremony())
                    {
                        BeginWorldCompletionHold();
                        break;
                    }

                    if (_progress.DefeatEncounter())
                    {
                        ApplyEncounterDefeatEffects();
                        FinalizePhaseAfterEncounterDefeat();
                    }
                    break;

                case MicroRunPhase.RewardChoice:
                    if (IsEncounterCompletionBeat)
                        break;

                    if (_pendingRewardEncounter > 0)
                    {
                        int rewardStep = MidRunRewardController.GetLoopScopedStepKey(CurrentLoopIndex, _pendingRewardEncounter);
                        _pendingRewardEncounter = 0;

                        if (rewardController != null && rewardController.HasExhaustedAllRewards)
                        {
                            GrantExhaustedRewardOverdriveBonus();
                            BeginRecoveryAfterReward();
                            break;
                        }

                        if (rewardController != null &&
                            _isStandaloneWorldCampaign &&
                            _linkMorphController != null &&
                            WorldCampaignRules.ShouldGuaranteeSynergyCard(CurrentWorldEncounter) &&
                            WorldCampaignRules.TryPickGuaranteedSynergyReward(
                                _linkMorphController.PrimaryMorph,
                                _linkMorphController.UnlockedEvolutionsMask,
                                rewardController.SelectedOneTimeRewards,
                                out MidRunReward synergyCard))
                        {
                            rewardController.SetGuaranteedChoiceForNextOffer(synergyCard);
                        }

                        if (rewardController == null ||
                            !rewardController.BeginRewardChoice(rewardStep))
                        {
                            BeginRecoveryAfterReward();
                        }

                        break;
                    }

                    int activeStepKey = MidRunRewardController.GetLoopScopedStepKey(CurrentLoopIndex, CurrentEncounter);
                    if (rewardController == null ||
                        rewardController.HasCompletedStep(activeStepKey))
                    {
                        if (!_isChoosingNextRoom)
                            BeginRecoveryAfterReward();
                    }
                    break;

                case MicroRunPhase.Recovery:
                    _recoveryRemaining = Mathf.Max(
                        0f,
                        _recoveryRemaining - Time.deltaTime);
                    TrackPhaseMassGain();

                    bool reachedRecoveryTarget = HasReachedPhaseMassGainTarget(
                        _phaseBestMassGain,
                        _phaseTargetMass - _phaseStartMass);
                    bool arrivedEarlyAtNextBeacon =
                        _recoveryRemaining <= Mathf.Max(0f, recoveryMaxSeconds - 0.8f) &&
                        IsPlayerAtNextBeacon(2.6f);
                    if ((reachedRecoveryTarget ||
                         arrivedEarlyAtNextBeacon ||
                         _recoveryRemaining <= 0f) &&
                        _progress.CompleteRecovery())
                    {
                        if (reachedRecoveryTarget || arrivedEarlyAtNextBeacon)
                            contaminationSystem?.ApplyRecoveryCleanse();
                        BeginIntermission();
                    }
                    break;

                case MicroRunPhase.Intermission:
                    _intermissionRemaining = Mathf.Max(
                        0f,
                        _intermissionRemaining - Time.deltaTime);

                    if (_intermissionRemaining <= 0f &&
                        _progress.FinishIntermission())
                    {
                        BeginCurrentEncounter();
                    }
                    break;
            }

            UpdateDiagnostics();
        }

        private void ApplyEncounterDefeatEffects()
        {
            _totalClearedEncountersAcrossLoops++;
            bool wasWaveOnly = _waveOnlyEncounterCleared && !arcHunter.IsDefeated;
            _waveOnlyEncounterCleared = false;
            float runXpMult = GetRunXpScaleMultiplier();
            int encounterXp = Mathf.RoundToInt(
                MetaSkillTreeRules.GetXpRewardForEnemy(
                    isHeatDryer: false,
                    isMiniBoss: !wasWaveOnly && arcHunter.IsMiniBoss,
                    isWorldBoss: !wasWaveOnly && arcHunter.IsWorldBoss,
                    worldIndex: arcHunter.IsWorldBoss
                        ? arcHunter.BossWorldIndex
                        : CurrentWorldSegmentIndex) *
                Mathf.Max(1f, _activeEncounterXpMultiplier) *
                runXpMult);
            MetaProgressionStore.AwardXp(encounterXp, flushToDisk: true);
            if (!wasWaveOnly && arcHunter.IsWorldBoss)
            {
                MetaProgressionStore.RecordWorldBossDefeated(arcHunter.BossWorldIndex);
                RelicId bossCore = RelicRules.GetBossCoreForWorld(arcHunter.BossWorldIndex);
                _relicController?.TryEquipRelic(bossCore);
            }
            else if (_relicController != null)
            {
                int equipped = CountEquippedRelics();
                if (_isStandaloneWorldCampaign &&
                    !wasWaveOnly &&
                    WorldCampaignRules.ShouldGuaranteeSecondRelic(CurrentWorldEncounter, equipped))
                {
                    // Stage 3 Vanguard: guarantee the 2nd Active Relic.
                    for (int attempt = 0; attempt < 4 && CountEquippedRelics() < 2; attempt++)
                    {
                        RelicId relic = RelicRules.PickStandardRelic(
                            _runSeed + CurrentEncounter * 31 + attempt * 7919,
                            _relicController.GetSlotRelic(0),
                            _relicController.GetSlotRelic(1));
                        int freeSlot = _relicController.GetSlotRelic(0) == RelicId.None ? 0 : 1;
                        _relicController.TryEquipRelic(relic, freeSlot);
                    }
                }
                else if (_activeEncounterGuaranteesRelic ||
                         (CurrentEncounter == 1 && !_relicController.HasAnyRelic))
                {
                    RelicId standardRelic = RelicRules.PickStandardRelic(
                        _runSeed + CurrentEncounter * 31,
                        _relicController.GetSlotRelic(0),
                        _relicController.GetSlotRelic(1));
                    _relicController.TryEquipRelic(standardRelic);
                }
            }

            ClearEncounterRoomModifiers();

            _bossDirector?.EndBossEncounter(bossDefeated: !wasWaveOnly);
            _supportDirector?.ClearSupport(combat);
            _environmentDirector?.DynamicGlassEvents?.ClearActiveEvent();
            _linkMorphController?.ClearTransientEffects();
            combat?.SetEncounterActive(false);
            if (wasWaveOnly && arcHunter != null)
                arcHunter.gameObject.SetActive(false);
            _encounterCompletionBeatRemaining =
                Mathf.Max(0f, encounterCompletionBeatSeconds);
        }

        private void FinalizePhaseAfterEncounterDefeat()
        {
            if (_progress.Phase == MicroRunPhase.Complete)
            {
                float runXpMult = GetRunXpScaleMultiplier();
                int victoryBonus = Mathf.RoundToInt(MetaSkillTreeRules.RunVictoryBonusXp * runXpMult);
                MetaProgressionStore.AwardXp(victoryBonus, flushToDisk: true);
                MetaProgressionStore.RecordLoopCompleted(CurrentLoopIndex, ActiveStormPressure);
                ApplyNeutralPopulationPolicy();
                _completedElapsedSeconds =
                    Mathf.Max(0f, Time.time - _runStartedAt);
            }
            else if (_progress.Phase ==
                     MicroRunPhase.RewardChoice)
            {
                ApplyNeutralPopulationPolicy(true);
                _pendingRewardEncounter = CurrentEncounter;
            }
        }

        /// <summary>
        /// Loop 1 standalone World Boss defeat: the Symbolic Key ceremony plays before
        /// MicroRunPhase.Complete so RunSummaryOverlay does not freeze time early.
        /// </summary>
        private bool ShouldHoldForSymbolicKeyCeremony()
        {
            return _isStandaloneWorldCampaign &&
                   !_holdingWorldCompletion &&
                   CurrentLoopIndex <= 1 &&
                   arcHunter != null &&
                   arcHunter.IsDefeated &&
                   arcHunter.IsWorldBoss &&
                   IsCurrentWorldFinalEncounter;
        }

        private void BeginWorldCompletionHold()
        {
            WorldCampaignSpec spec = WorldCampaignRules.GetSpecByIndex(_standaloneWorldIndex);
            // MUST be captured before RecordWorldBossDefeated: the profile's
            // BossesDefeatedMask→SymbolicKeysMask migration would otherwise swallow the first unlock.
            _worldVictoryHadKeyBefore = MetaProgressionStore.HasSymbolicKey(spec.DroppedSymbolicKey);
            Vector2 bossPos = arcHunter != null ? (Vector2)arcHunter.transform.position : GetPlayerFocusPosition();

            ApplyEncounterDefeatEffects();
            _holdingWorldCompletion = true;

            SymbolicKeyCeremonyOutcome outcome = SymbolicKeyDropDirector.BeginCeremony(
                this,
                spec,
                bossPos,
                _worldVictoryHadKeyBefore,
                splitSystem);
            _lastWorldVictoryUnlockedNewWorld = outcome.UnlockedNewWorld;
            _lastWorldVictoryUnlockedWorldIndex = outcome.UnlockedNewWorld ? (int)outcome.UnlockedWorld : -1;
            UpdateWorldCompletionHold();
        }

        private void UpdateWorldCompletionHold()
        {
            if (!_holdingWorldCompletion || SymbolicKeyDropDirector.IsCeremonyActive)
                return;

            _holdingWorldCompletion = false;
            if (_progress.DefeatEncounter())
                FinalizePhaseAfterEncounterDefeat();
        }

        /// <summary>
        /// Test/automation hook: resolves the current encounter as if cleared
        /// (World Boss, Mini-Boss or wave) through the same pipeline Update uses.
        /// </summary>
        public bool ResolveCurrentEncounterForTest(bool waveOnlyCleared)
        {
            if (_progress == null || _progress.Phase != MicroRunPhase.Encounter || arcHunter == null)
                return false;

            _awaitingEncounterArrival = false;
            _isWaveAssaultActive = false;
            if (waveOnlyCleared)
                _waveOnlyEncounterCleared = true;

            if (ShouldHoldForSymbolicKeyCeremony())
            {
                BeginWorldCompletionHold();
                return true;
            }

            if (!_progress.DefeatEncounter())
                return false;

            ApplyEncounterDefeatEffects();
            FinalizePhaseAfterEncounterDefeat();
            return true;
        }

        private void PrepareChooseBuildState()
        {
            _bossDirector?.EndBossEncounter(bossDefeated: false);
            _supportDirector?.ClearSupport(combat);
            _environmentDirector?.DynamicGlassEvents?.ResetForNewRun();
            combat?.SetEncounterActive(false);
            rewardController?.ResetRewardsForSession();
            ApplyNeutralPopulationPolicy();

            if (resonanceNode != null)
                resonanceNode.gameObject.SetActive(false);

            if (arcHunter != null)
                arcHunter.gameObject.SetActive(false);

            _intermissionRemaining = 0f;
            _preparationRemaining = 0f;
            _recoveryRemaining = 0f;
            _phaseStartMass = 0f;
            _phaseTargetMass = 0f;
            _completedElapsedSeconds = 0f;
            _encounterCompletionBeatRemaining = 0f;
            _pendingRewardEncounter = 0;
            _failureBeatRemaining = 0f;
            _failedFromPhase = MicroRunPhase.ChooseBuild;
            _awaitingEncounterArrival = false;
            _isWaveAssaultActive = false;
            _miniBossAlertRemaining = 0f;
            _isChoosingNextRoom = false;
            _roomOptionA = BranchRoomType.None;
            _roomOptionB = BranchRoomType.None;
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.Hitstop);
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.ModalReward);
            ClearEncounterRoomModifiers();
            _relicController?.ResetForNewRun();
            _metaModifiersAppliedForRun = false;
            _lastMiniBossMutation = MiniBossMutation.None;
            _totalClearedEncountersAcrossLoops = 0;
            _activeStormPactsMask = 0;
            _activeStormPactModifiers = StormPactModifiers.Default;
            splitSystem?.SetPactSeparationMultiplier(1f);
            combat?.SetPactDamageMultiplier(1f);
            contaminationSystem?.SetPactContaminationModifiers(1f, 1f);
            wetnessField?.SetPactEvaporationMultiplier(1f);
            _supportDirector?.SetLoopAndPactScaling(1f, 1f, 0, 1f);
            _environmentDirector?.DynamicGlassEvents?.SetRelentlessEventsEnabled(false);
            _linkMorphController?.ResetForNewRun(LinkMorphRules.PickDefaultForSeed(_runSeed));
            _activeRunMetaModifiers = MetaSkillModifiers.Default;
            _activeRunLiquidForm = LiquidFormId.PureWater;
            _activeRunLiquidModifiers = LiquidFormModifiers.Default;
            MetaProgressionStore.ResetRunTracking();
            _activeWorldSegmentIndex = ResolveFirstWorldSegmentIndex();
            _worldHandoffCount = 0;
            ResetStandaloneVictoryState();
            contaminationSystem?.ResetForNewRun();
            GenerateEncounterPlanForNewRun();
            _environmentDirector?.InitializeForRun(
                _runSeed,
                this,
                splitSystem,
                FindAnyObjectByType<Glassfall.Gameplay.Link.SplitLinkSystem>(),
                combat,
                wetnessField,
                contaminationSystem,
                arcHunter != null ? arcHunter.PlayableBounds : null);
            if (_isStandaloneWorldCampaign && _standaloneWorldIndex > 0)
            {
                // Standalone World 2/3 start directly on their own glass theme (no handoff pulse).
                _environmentDirector?.ApplyWorldTheme(
                    _standaloneWorldIndex,
                    _runSeed + _standaloneWorldIndex * 997,
                    arcHunter != null ? arcHunter.PlayableBounds : null,
                    wetnessField,
                    playHandoffPulse: false);
            }
            _relicController?.Configure(
                this,
                splitSystem,
                combat,
                wetnessField,
                contaminationSystem,
                _environmentDirector != null ? _environmentDirector.AvalancheRush : null);
        }

        private void BeginPreparationPhase()
        {
            _bossDirector?.EndBossEncounter(bossDefeated: false);
            combat?.SetEncounterActive(false);
            neutralSpawner?.BeginRun();
            ApplyRunStartMetaModifiers();
            ApplyNeutralPopulationPolicy(true);

            if (resonanceNode != null)
                resonanceNode.gameObject.SetActive(false);

            if (arcHunter != null)
                arcHunter.gameObject.SetActive(false);

            StartMassPhase(
                preparationMassGainTarget,
                preparationMaxSeconds,
                isPreparation: true);
        }

        private void BeginResonanceObjective()
        {
            _awaitingEncounterArrival = false;
            _bossDirector?.EndBossEncounter(bossDefeated: false);
            combat?.SetEncounterActive(false);
            ApplyNeutralPopulationPolicy();

            if (arcHunter != null)
                arcHunter.gameObject.SetActive(false);

            if (resonanceNode != null)
            {
                PositionResonanceNodeRandomly();
                resonanceNode.gameObject.SetActive(true);
                resonanceNode.ResetNode();
            }

            _preparationRemaining = 0f;
            ClearMassPhaseTarget();
        }

        private void BeginRecoveryAfterReward()
        {
            if (_progress == null || _progress.Phase != MicroRunPhase.RewardChoice)
                return;

            int nextEncounter = CurrentEncounter + 1;
            if (_useBranchingRoomChoices &&
                !_isChoosingNextRoom &&
                nextEncounter < EncounterCount &&
                !IsWorldFinalEncounter(nextEncounter))
            {
                BranchRoomRules.RollTwoDistinctOptions(
                    _runSeed,
                    nextEncounter,
                    out _roomOptionA,
                    out _roomOptionB);
                _isChoosingNextRoom = true;
                TimeScaleArbiter.SetLayer(TimeScaleLayer.ModalReward, 0f);
                return;
            }

            EnterRecoveryPhaseInternal();
        }

        public bool TryChooseNextRoom(BranchRoomType chosen)
        {
            if (!_isChoosingNextRoom ||
                chosen == BranchRoomType.None ||
                (chosen != _roomOptionA && chosen != _roomOptionB))
            {
                return false;
            }

            _isChoosingNextRoom = false;
            _roomOptionA = BranchRoomType.None;
            _roomOptionB = BranchRoomType.None;
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.Hitstop);
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.ModalReward);

            ApplyChosenBranchRoom(chosen);
            EnterRecoveryPhaseInternal();
            return true;
        }

        private void ApplyChosenBranchRoom(BranchRoomType chosen)
        {
            ClearEncounterRoomModifiers();
            _activeEncounterRoomBuff = chosen;

            switch (chosen)
            {
                case BranchRoomType.EliteStormWave:
                    _activeEncounterXpMultiplier = 2f;
                    _activeEncounterGuaranteesRelic = true;
                    _supportDirector?.SetNextWaveIntensityMultiplier(1.30f);
                    rewardController?.AddBonusRerollCharges(1);
                    break;

                case BranchRoomType.PurifyingSpring:
                    contaminationSystem?.ApplyThermalCleanse(0.35f);
                    if (splitSystem != null && splitSystem.PrimaryController != null)
                        splitSystem.PrimaryController.SetMass(splitSystem.PrimaryController.CurrentMass + 3.0f);
                    neutralSpawner?.AddWorldSpawnBudget(6);
                    break;

                case BranchRoomType.RelicVault:
                    if (_relicController != null)
                    {
                        RelicId relic = RelicRules.PickStandardRelic(
                            _runSeed + CurrentEncounter * 97 + 13,
                            _relicController.GetSlotRelic(0),
                            _relicController.GetSlotRelic(1));
                        _relicController.TryEquipRelic(relic);
                    }
                    _environmentDirector?.AvalancheRush?.AddCharge(0.20f);
                    break;

                case BranchRoomType.PrismSurge:
                    _environmentDirector?.AvalancheRush?.AddCharge(0.55f);
                    combat?.SetEncounterTemporaryDamageMultiplier(1.15f);
                    _pendingBonusSpeedLaneAfterHandoff = true;
                    _environmentDirector?.SpawnBonusSpeedLane(
                        arcHunter != null ? arcHunter.PlayableBounds : null,
                        wetnessField,
                        _runSeed + CurrentEncounter * 73);
                    break;
            }
        }

        private void ClearEncounterRoomModifiers()
        {
            _activeEncounterRoomBuff = BranchRoomType.None;
            _activeEncounterXpMultiplier = 1f;
            _activeEncounterGuaranteesRelic = false;
            _pendingBonusSpeedLaneAfterHandoff = false;
            combat?.SetEncounterTemporaryDamageMultiplier(1f);
        }

        private void EnterRecoveryPhaseInternal()
        {
            if (_progress == null ||
                !_progress.CompleteRewardChoice())
            {
                return;
            }

            _bossDirector?.EndBossEncounter(bossDefeated: false);
            combat?.SetEncounterActive(false);
            _awaitingEncounterArrival = false;

            if (resonanceNode != null)
                resonanceNode.gameObject.SetActive(false);

            if (arcHunter != null)
                arcHunter.gameObject.SetActive(false);

            ApplyNeutralPopulationPolicy(true);
            StartMassPhase(
                recoveryMassGainTarget,
                recoveryMaxSeconds,
                isPreparation: false);
        }

        private void BeginIntermission()
        {
            _awaitingEncounterArrival = false;
            ClearMassPhaseTarget();
            ApplyNeutralPopulationPolicy(true);
            _intermissionRemaining = intermissionSeconds;
        }

        private void BeginCurrentEncounter()
        {
            _awaitingEncounterArrival = false;
            _isWaveAssaultActive = false;
            _waveOnlyEncounterCleared = false;
            _miniBossAlertRemaining = 0f;
            ApplyWorldHandoffIfNeeded();
            ClearMassPhaseTarget();
            ApplyNeutralPopulationPolicy();

            if (resonanceNode != null)
                resonanceNode.gameObject.SetActive(false);

            if (arcHunter == null)
                return;

            if (!TryGetEncounterTargetPosition(
                    CurrentEncounter,
                    out Vector2 encounterPosition))
            {
                return;
            }

            arcHunter.gameObject.SetActive(false);
            arcHunter.transform.position = encounterPosition;
            arcHunter.ResetHunter();
            bool isWorldBoss = IsCurrentWorldFinalEncounter || IsRunFinalEncounter || CurrentEncounter >= EncounterCount;
            if (isWorldBoss)
            {
                int worldIdx = CurrentWorldSegmentIndex;
                string bossTitle = worldIdx == 0
                    ? "☠ BUĞU KORUYUCUSU  ·  BÖLÜM BOSSU"
                    : worldIdx == 1
                        ? "☠ NEON HÜKÜMDARI  ·  BÖLÜM BOSSU"
                        : "☠ FIRTINA ÇEKİRDEĞİ  ·  FİNAL BOSSU";
                float hpScale = BossFairFightRules.GetWorldBossHpMultiplier(worldIdx);
                float sizeScale = worldIdx == 0 ? 1.38f : worldIdx == 1 ? 1.44f : 1.50f;
                arcHunter.ConfigureBossTier(true, bossTitle, hpScale, sizeScale, worldIdx);
                if (CurrentLoopIndex > 1)
                    arcHunter.ApplyLoopHealthMultiplier(EndlessLoopRules.GetEnemyHealthMultiplier(CurrentLoopIndex));

                arcHunter.ConfigureCombatCycle(
                    preferredDistance: 2.55f,
                    telegraphDuration: 0.48f,
                    attackDashSpeed: 6.6f,
                    attackMaxDistance: 3.45f,
                    recoverDuration: 0.55f,
                    repositionDuration: 0.60f,
                    attackCooldown: 0.82f,
                    avoidanceRadius: 0.55f);
            }
            else if (_useWavePreludeForNonBossEncounters &&
                     _isStandaloneWorldCampaign &&
                     WorldCampaignRules.IsWaveOnlyStage(CurrentWorldEncounter))
            {
                // Stages 1/2/4: wave-only — no Mini-Boss is configured or spawned.
                arcHunter.ConfigureBossTier(false);
                arcHunter.ConfigureMiniBossTier(false, 1f, 1f);
                arcHunter.ConfigureCombatCycle();
            }
            else if (_useWavePreludeForNonBossEncounters)
            {
                arcHunter.ConfigureMiniBossTier(
                    true,
                    ComputeMiniBossHpMultiplier(),
                    WaveEncounterRules.GetMiniBossScaleMultiplier());
                ConfigureMiniBossMutationsForCurrentEncounter();
                arcHunter.ConfigureCombatCycle();
            }
            else
            {
                arcHunter.ConfigureBossTier(false);
                arcHunter.ConfigureCombatCycle();
            }
            arcHunter.SetMetaCritAndStaggerMultiplier(
                _activeRunMetaModifiers.BossCoreCritAndStaggerMultiplier *
                _activeRunLiquidModifiers.BossCoreCritAndStaggerMultiplier);
            arcHunter.ConfigureMovementMode(
                ResolveMovementModeForEncounter(CurrentEncounter));

            _awaitingEncounterArrival = true;
            _awaitingArrivalElapsed = 0f;
            if (IsPlayerNearEncounterTarget())
            {
                ActivateCurrentEncounter();
            }
            else
            {
                _bossDirector?.EndBossEncounter(bossDefeated: false);
                combat?.SetEncounterActive(false);
            }
            _intermissionRemaining = 0f;
        }

        private void ApplyWorldHandoffIfNeeded()
        {
            int segmentIndex = ResolveCurrentWorldSegmentIndex();
            if (_activeWorldSegmentIndex < 0)
            {
                _activeWorldSegmentIndex = segmentIndex;
                return;
            }

            if (segmentIndex == _activeWorldSegmentIndex)
                return;

            wetnessField?.Clear();
            _activeWorldSegmentIndex = segmentIndex;
            _worldHandoffCount++;
            // Replenish neutral droplet budget per new world so World 2 & World 3 never starve!
            neutralSpawner?.AddWorldSpawnBudget(20);
            _environmentDirector?.ApplyWorldTheme(
                segmentIndex,
                _runSeed + segmentIndex * 997,
                arcHunter != null ? arcHunter.PlayableBounds : null,
                wetnessField,
                playHandoffPulse: true);
            if (_pendingBonusSpeedLaneAfterHandoff)
            {
                _pendingBonusSpeedLaneAfterHandoff = false;
                _environmentDirector?.SpawnBonusSpeedLane(
                    arcHunter != null ? arcHunter.PlayableBounds : null,
                    wetnessField,
                    _runSeed + CurrentEncounter * 73);
            }
            _environmentDirector?.AvalancheRush?.ApplyWorldStartBonus();
        }

        private void ActivateCurrentEncounter()
        {
            if (arcHunter == null || Phase != MicroRunPhase.Encounter)
                return;

            _awaitingEncounterArrival = false;

            if (arcHunter.IsWorldBoss)
            {
                // Ensure the sealed boss arena always has neutral droplet refill budget and splittable starting mass.
                neutralSpawner?.AddWorldSpawnBudget(16);
                if (splitSystem != null && !splitSystem.IsSplit && splitSystem.PrimaryController != null &&
                    splitSystem.PrimaryController.CurrentMass < 14f)
                {
                    splitSystem.PrimaryController.SetMass(14f);
                }

                arcHunter.gameObject.SetActive(true);
                if (_bossDirector == null)
                    _bossDirector = BossEncounterDirector.EnsureInstalled(this);

                combat?.SetEncounterActive(false);
                int encounterSnapshot = CurrentEncounter;
                _environmentDirector?.DynamicGlassEvents?.ClearActiveEvent();
                _bossDirector.BeginBossEntrance(
                    arcHunter,
                    splitSystem,
                    arcHunter.PlayableBounds,
                    CurrentWorldSegmentIndex,
                    onIntroComplete: () =>
                    {
                        if (Phase != MicroRunPhase.Encounter ||
                            CurrentEncounter != encounterSnapshot ||
                            arcHunter == null ||
                            arcHunter.IsDefeated)
                        {
                            return;
                        }

                        // Pure Boss duel: boss summons its own Phase 2 minions so first attempt & checkpoint retry stay fair!
                        _supportDirector?.ClearSupport(combat);
                        _environmentDirector?.DynamicGlassEvents?.ClearActiveEvent();
                        combat?.SetEncounterActive(true);
                    });
                return;
            }

            if (_useWavePreludeForNonBossEncounters)
            {
                if (_supportDirector == null)
                    EnsurePhase2CombatSystems();

                _isWaveAssaultActive = true;
                if (_isStandaloneWorldCampaign)
                {
                    _supportDirector?.SetNextWaveProfileOverride(
                        WaveEncounterRules.GetProfileForWorldStage(_standaloneWorldIndex, CurrentWorldEncounter));
                }
                _environmentDirector?.DynamicGlassEvents?.ResetForNewEncounter();
                arcHunter.gameObject.SetActive(false);
                combat?.SetEncounterActive(true);
                _supportDirector?.BeginWaveAssault(
                    CurrentEncounter,
                    arcHunter.transform.position,
                    GetPlayerFocusPosition,
                    combat,
                    FindAnyObjectByType<Glassfall.Gameplay.Link.SplitLinkSystem>(),
                    wetnessField,
                    contaminationSystem,
                    arcHunter.PlayableBounds);
                return;
            }

            arcHunter.gameObject.SetActive(true);
            combat?.SetEncounterActive(true);
            _supportDirector?.SpawnSupportForEncounter(
                CurrentEncounter,
                arcHunter.transform.position,
                GetPlayerFocusPosition(),
                combat,
                FindAnyObjectByType<Glassfall.Gameplay.Link.SplitLinkSystem>(),
                wetnessField,
                contaminationSystem,
                arcHunter.PlayableBounds);
        }

        private Vector2 GetPlayerFocusPosition()
        {
            if (splitSystem == null || splitSystem.PrimaryTransform == null)
                return Vector2.zero;

            Vector2 focus = splitSystem.PrimaryTransform.position;
            if (splitSystem.IsSplit && splitSystem.MirrorTransform != null)
                focus = Vector2.Lerp(focus, splitSystem.MirrorTransform.position, 0.5f);
            return focus;
        }

        private void PositionResonanceNodeRandomly()
        {
            if (resonanceNode == null)
                return;

            Collider2D boundsCollider = arcHunter != null ? arcHunter.PlayableBounds : null;
            if (boundsCollider == null)
                return;

            Bounds b = boundsCollider.bounds;
            const float edgeMargin = 1.6f;
            float minX = b.min.x + edgeMargin;
            float maxX = b.max.x - edgeMargin;
            float minY = b.min.y + edgeMargin;
            float maxY = b.max.y - edgeMargin;
            if (minX >= maxX || minY >= maxY)
                return;

            Vector2 playerPos = GetPlayerFocusPosition();
            System.Random rng = new System.Random(
                unchecked(_runSeed ^ (Environment.TickCount * 397)));

            Vector2 best = b.center;
            float bestDist = -1f;
            const float preferredMinDist = 3.6f;
            const float preferredMaxDist = 9.5f;

            for (int attempt = 0; attempt < 20; attempt++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float y = Mathf.Lerp(minY, maxY, (float)rng.NextDouble());
                Vector2 candidate = new Vector2(x, y);
                float dist = Vector2.Distance(candidate, playerPos);

                if (dist >= preferredMinDist && dist <= preferredMaxDist)
                {
                    best = candidate;
                    break;
                }

                if (dist > bestDist)
                {
                    bestDist = dist;
                    best = candidate;
                }
            }

            resonanceNode.transform.position = new Vector3(
                best.x,
                best.y,
                resonanceNode.transform.position.z);
        }

        private void EnsurePhase2CombatSystems()
        {
            _supportDirector = GetComponent<EncounterSupportDirector>();
            if (_supportDirector == null)
                _supportDirector = gameObject.AddComponent<EncounterSupportDirector>();
            _supportDirector.ArchetypeEnemyDefeated -= HandleArchetypeEnemyDefeated;
            _supportDirector.ArchetypeEnemyDefeated += HandleArchetypeEnemyDefeated;

            _snapMergeBurst = FindAnyObjectByType<SnapMergeBurstSystem>();
            if (_snapMergeBurst == null)
            {
                _snapMergeBurst = gameObject.AddComponent<SnapMergeBurstSystem>();
                _snapMergeBurst.Configure(splitSystem, combat, wetnessField);
            }

            SnapMergeShockwaveVisual shockwaveVisual =
                FindAnyObjectByType<SnapMergeShockwaveVisual>();
            if (shockwaveVisual == null)
            {
                shockwaveVisual = gameObject.AddComponent<SnapMergeShockwaveVisual>();
                shockwaveVisual.Configure(_snapMergeBurst);
            }

            _environmentDirector = GetComponent<GlassEnvironmentDirector>();
            if (_environmentDirector == null)
                _environmentDirector = gameObject.AddComponent<GlassEnvironmentDirector>();

            _bossDirector = BossEncounterDirector.EnsureInstalled(this);
            _relicController = ActiveRelicController.EnsureInstalled(this);
            _relicController.Configure(
                this,
                splitSystem,
                combat,
                wetnessField,
                contaminationSystem,
                _environmentDirector != null ? _environmentDirector.AvalancheRush : null);

            _linkMorphController = GetComponent<LinkMorphController>();
            if (_linkMorphController == null)
                _linkMorphController = gameObject.AddComponent<LinkMorphController>();
            _linkMorphController.Configure(
                splitSystem,
                FindAnyObjectByType<Glassfall.Gameplay.Link.SplitLinkSystem>(),
                combat,
                _snapMergeBurst,
                wetnessField,
                contaminationSystem,
                rewardController,
                arcHunter,
                arcHunter != null ? arcHunter.PlayableBounds : null);
            if (Application.isPlaying)
            {
                _relicHud = ActiveRelicHudOverlay.EnsureInstalled(this, _relicController);
                _roomOverlay = BranchRoomChoiceOverlay.EnsureInstalled(this);
            }
        }

        private void OnDisable()
        {
            if (_isChoosingNextRoom)
            {
                _isChoosingNextRoom = false;
                TimeScaleArbiter.ClearLayer(TimeScaleLayer.ModalReward);
            }
        }

        private void OnDestroy()
        {
            if (_isChoosingNextRoom || (_progress != null && _progress.Phase == MicroRunPhase.RewardChoice))
            {
                _isChoosingNextRoom = false;
                TimeScaleArbiter.ClearLayer(TimeScaleLayer.ModalReward);
            }

            if (_supportDirector != null)
                _supportDirector.ArchetypeEnemyDefeated -= HandleArchetypeEnemyDefeated;
        }

        private void HandleArchetypeEnemyDefeated(PixelEnemyArchetype archetype, int baseXp)
        {
            if (baseXp <= 0)
                return;

            float worldScale = 1f + Mathf.Clamp(CurrentWorldSegmentIndex, 0, 2) * 0.25f;
            int xp = Mathf.RoundToInt(
                baseXp * worldScale *
                Mathf.Max(1f, _activeEncounterXpMultiplier) *
                GetRunXpScaleMultiplier());
            MetaProgressionStore.AwardXp(xp, flushToDisk: false);
        }

        private float GetRunXpScaleMultiplier()
        {
            return EndlessLoopRules.GetLoopXpAndScoreMultiplier(CurrentLoopIndex) *
                   Mathf.Max(1f, _activeStormPactModifiers.XpMultiplier);
        }

        private void GrantExhaustedRewardOverdriveBonus()
        {
            if (splitSystem != null && splitSystem.PrimaryController != null)
            {
                splitSystem.PrimaryController.SetMass(splitSystem.PrimaryController.CurrentMass + 2.0f);
            }
            _environmentDirector?.AvalancheRush?.AddCharge(0.20f);
        }

        private float ComputeMiniBossHpMultiplier()
        {
            float mult = WaveEncounterRules.GetMiniBossHpMultiplier(CurrentWorldSegmentIndex) *
                         EndlessLoopRules.GetEnemyHealthMultiplier(CurrentLoopIndex) *
                         (_activeStormPactModifiers.TwinWardens ? 1.25f : 1f);
            if (_isStandaloneWorldCampaign &&
                WorldCampaignRules.GetStageKind(CurrentWorldEncounter) == WorldStageKind.EliteMiniBoss)
            {
                mult *= WorldCampaignRules.GetEliteMiniBossHpBonus(_standaloneWorldIndex);
            }

            return mult;
        }

        private void ConfigureMiniBossMutationsForCurrentEncounter()
        {
            if (arcHunter == null)
                return;

            if (_isStandaloneWorldCampaign)
            {
                int stage = CurrentWorldEncounter;
                // encounterIndex >= 2 so the mutation pool never returns None for a world vanguard.
                MiniBossMutation vanguard = WaveEncounterRules.PickMiniBossMutation(
                    _runSeed + CurrentLoopIndex * 101 + _standaloneWorldIndex * 7,
                    stage + 1,
                    _lastMiniBossMutation);
                _lastMiniBossMutation = vanguard;
                arcHunter.ConfigureMiniBossMutation(vanguard);

                bool dualElite = WorldCampaignRules.GetStageKind(stage) == WorldStageKind.EliteMiniBoss &&
                                 WorldCampaignRules.UseDualMutationsForElite(
                                     _standaloneWorldIndex,
                                     CurrentLoopIndex,
                                     _activeStormPactModifiers.TwinWardens);
                arcHunter.ConfigureMiniBossSecondaryMutation(dualElite
                    ? WaveEncounterRules.PickMiniBossMutation(
                        _runSeed + CurrentLoopIndex * 733 + 17,
                        stage + 2,
                        vanguard)
                    : MiniBossMutation.None);
                return;
            }

            MiniBossMutation primary = WaveEncounterRules.PickMiniBossMutation(
                _runSeed + CurrentLoopIndex * 101,
                CurrentEncounter,
                _lastMiniBossMutation);
            _lastMiniBossMutation = primary;
            arcHunter.ConfigureMiniBossMutation(primary);

            bool dualMutations = (CurrentLoopIndex >= 2 || _activeStormPactModifiers.TwinWardens) &&
                                 CurrentEncounter >= 2 &&
                                 primary != MiniBossMutation.None;
            if (dualMutations)
            {
                MiniBossMutation secondary = WaveEncounterRules.PickMiniBossMutation(
                    _runSeed + CurrentLoopIndex * 733 + 17,
                    CurrentEncounter + 1,
                    primary);
                arcHunter.ConfigureMiniBossSecondaryMutation(secondary);
            }
            else
            {
                arcHunter.ConfigureMiniBossSecondaryMutation(MiniBossMutation.None);
            }
        }

        private void ApplyLoopAndPactScalingToDirectors()
        {
            float hpMult = EndlessLoopRules.GetEnemyHealthMultiplier(CurrentLoopIndex);
            float speedMult = EndlessLoopRules.GetEnemySpeedMultiplier(CurrentLoopIndex) *
                              _activeStormPactModifiers.EnemySpeedMultiplier;
            int extraKills = EndlessLoopRules.GetWaveKillTargetBonus(CurrentLoopIndex);
            float spawnIntervalMult = _activeStormPactModifiers.SpawnIntervalMultiplier;

            _supportDirector?.SetLoopAndPactScaling(hpMult, speedMult, extraKills, spawnIntervalMult);
            arcHunter?.SetLoopAndPactSpeedMultiplier(speedMult);
            _environmentDirector?.DynamicGlassEvents?.SetRelentlessEventsEnabled(_activeStormPactModifiers.RelentlessEvents);
        }

        public bool TryEnterNextEndlessLoop()
        {
            if (_progress == null || _progress.Phase != MicroRunPhase.Complete)
                return false;

            MetaProgressionStore.RecordLoopCompleted(_progress.LoopIndex, ActiveStormPressure);
            if (!_progress.BeginNextEndlessLoop())
                return false;

            GlassfallAudioDirector.PlayEndlessLoopShatter();

            // Loop transition relief: preserve build/cards/relics/morphs, guarantee healthy mass floor & 35% cleanse
            if (splitSystem != null && splitSystem.PrimaryController != null)
            {
                if (splitSystem.IsSplit)
                    splitSystem.TryForceMerge();
                if (splitSystem.PrimaryController.CurrentMass < 10f)
                    splitSystem.PrimaryController.SetMass(10f);
            }
            contaminationSystem?.ApplyThermalCleanse(0.35f);

            _lastMiniBossMutation = MiniBossMutation.None;
            _activeWorldSegmentIndex = ResolveFirstWorldSegmentIndex();
            ResetStandaloneVictoryState();
            int nextLoopSeed = unchecked(_runSeed ^ (CurrentLoopIndex * 0x45D9F3B));
            _encounterPlanGenerated = false;
            GenerateEncounterPlanForSeed(nextLoopSeed);

            _environmentDirector?.ApplyWorldTheme(
                ResolveFirstWorldSegmentIndex(),
                _runSeed,
                arcHunter != null ? arcHunter.PlayableBounds : null,
                wetnessField,
                playHandoffPulse: true);
            ApplyLoopAndPactScalingToDirectors();
            BeginCurrentEncounter();

            if (Application.isPlaying && !Application.isBatchMode && _linkMorphController != null)
            {
                LinkMorphChoiceOverlay.OpenForLoopTransition(_linkMorphController, CurrentLoopIndex);
            }

            UpdateDiagnostics();
            return true;
        }

        private void ApplyRunStartMetaModifiers()
        {
            if (_metaModifiersAppliedForRun)
                return;

            _metaModifiersAppliedForRun = true;
            _activeRunMetaModifiers = MetaSkillTreeRules.EvaluateModifiers(MetaProgressionStore.Current);
            _activeRunLiquidForm = LiquidFormRules.ResolveSelectedFormId(MetaProgressionStore.Current);
            _activeRunLiquidModifiers = LiquidFormRules.EvaluateModifiers(_activeRunLiquidForm);
            _activeStormPactsMask = MetaProgressionStore.SelectedStormPactsMask;
            _activeStormPactModifiers = StormPactRules.EvaluateModifiers(_activeStormPactsMask);

            splitSystem?.SetPactSeparationMultiplier(_activeStormPactModifiers.SplitSeparationMultiplier);
            combat?.SetPactDamageMultiplier(_activeStormPactModifiers.LinkDamageMultiplier);
            contaminationSystem?.SetPactContaminationModifiers(
                _activeStormPactModifiers.IncomingContaminationMultiplier,
                _activeStormPactModifiers.CleanseRecoveryMultiplier);
            wetnessField?.SetPactEvaporationMultiplier(_activeStormPactModifiers.WetnessEvaporationMultiplier);
            ApplyLoopAndPactScalingToDirectors();

            float combinedStartingMass =
                _activeRunMetaModifiers.StartingMassBonus + _activeRunLiquidModifiers.StartingMassBonus;
            float combinedMoveSpeed =
                _activeRunMetaModifiers.MoveSpeedMultiplier * _activeRunLiquidModifiers.MoveSpeedMultiplier;
            float combinedSplitCost =
                _activeRunMetaModifiers.SplitCostMultiplier * _activeRunLiquidModifiers.SplitCostMultiplier;
            float combinedLinkDamage =
                _activeRunMetaModifiers.LinkDamageMultiplier * _activeRunLiquidModifiers.LinkDamageMultiplier;
            float combinedSnapDamage =
                _activeRunMetaModifiers.SnapMergeDamageMultiplier * _activeRunLiquidModifiers.SnapMergeDamageMultiplier;
            float combinedSnapRadius =
                _activeRunMetaModifiers.SnapMergeRadiusMultiplier * _activeRunLiquidModifiers.SnapMergeRadiusMultiplier;
            float combinedBossCritStagger =
                _activeRunMetaModifiers.BossCoreCritAndStaggerMultiplier * _activeRunLiquidModifiers.BossCoreCritAndStaggerMultiplier;
            float combinedContamDamage =
                _activeRunMetaModifiers.ContaminationDamageMultiplier * _activeRunLiquidModifiers.ContaminationDamageMultiplier;

            if (splitSystem != null)
            {
                splitSystem.SetMetaSplitCostMultiplier(combinedSplitCost);
                if (splitSystem.PrimaryController != null)
                {
                    ApplyDropletLiquidAndMeta(
                        splitSystem.PrimaryController,
                        combinedMoveSpeed,
                        combinedStartingMass,
                        applyMassBonus: true);
                }

                if (splitSystem.MirrorController != null)
                {
                    ApplyDropletLiquidAndMeta(
                        splitSystem.MirrorController,
                        combinedMoveSpeed,
                        0f,
                        applyMassBonus: false);
                }
            }
            else
            {
                DropletController fallbackDroplet = FindAnyObjectByType<DropletController>();
                if (fallbackDroplet != null)
                {
                    ApplyDropletLiquidAndMeta(
                        fallbackDroplet,
                        combinedMoveSpeed,
                        combinedStartingMass,
                        applyMassBonus: true);
                }
            }

            DropletMergeSystem mergeSystem = FindAnyObjectByType<DropletMergeSystem>();
            mergeSystem?.SetMetaCollectionMultiplier(
                _activeRunMetaModifiers.MergedAttractionAndCollectionMultiplier);

            MergedFormIdentity mergedIdentity = FindAnyObjectByType<MergedFormIdentity>();
            mergedIdentity?.SetMetaAttractionMultiplier(
                _activeRunMetaModifiers.MergedAttractionAndCollectionMultiplier);

            combat?.SetMetaDamageMultiplier(combinedLinkDamage);
            _snapMergeBurst?.SetMetaShockwaveModifiers(combinedSnapDamage, combinedSnapRadius);
            arcHunter?.SetMetaCritAndStaggerMultiplier(combinedBossCritStagger);
            contaminationSystem?.SetMetaDamageMultiplier(combinedContamDamage);

            AvalancheRushSystem avalanche = _environmentDirector != null
                ? _environmentDirector.AvalancheRush
                : FindAnyObjectByType<AvalancheRushSystem>();
            if (avalanche != null)
            {
                avalanche.SetMetaAvalancheModifiers(
                    _activeRunMetaModifiers.WorldStartAvalancheCharge01,
                    _activeRunMetaModifiers.AvalancheDurationBonusSeconds);
                avalanche.SetLiquidChargeGainMultiplier(
                    _activeRunLiquidModifiers.AvalancheChargeGainMultiplier);
                avalanche.ApplyWorldStartBonus();
            }

            if (rewardController != null)
            {
                rewardController.SetMetaRerollCharges(_activeRunMetaModifiers.RewardRerollCharges);
                if (_activeRunMetaModifiers.GrantStarterPassiveReward)
                {
                    rewardController.TryGrantRandomStarterReward();
                    _linkMorphController?.RefreshSynergyEvolutions(announce: true);
                }
            }
        }

        private void ApplyDropletLiquidAndMeta(
            DropletController droplet,
            float moveSpeedMultiplier,
            float startingMassBonus,
            bool applyMassBonus)
        {
            droplet.SetMetaMoveSpeedMultiplier(moveSpeedMultiplier);
            droplet.SetLiquidWarmEvaporationMultiplier(_activeRunLiquidModifiers.WarmMassEvaporationMultiplier);

            DropletTrailDepositor depositor = droplet.GetComponent<DropletTrailDepositor>();
            depositor?.SetLiquidTrailModifiers(
                _activeRunLiquidModifiers.TrailDepositMultiplier,
                _activeRunLiquidModifiers.TrailWidthMultiplier);

            if (applyMassBonus && startingMassBonus > 0f)
                droplet.SetMass(droplet.CurrentMass + startingMassBonus);
        }

        private void CheckWaveCompletionAndSpawnMiniBoss()
        {
            if (!_isWaveAssaultActive || arcHunter == null)
                return;

            if (_supportDirector != null && !_supportDirector.IsWaveComplete)
                return;

            _isWaveAssaultActive = false;
            if (_isStandaloneWorldCampaign && WorldCampaignRules.IsWaveOnlyStage(CurrentWorldEncounter))
            {
                // Wave cleared → stage ends directly (no ArcHunter Mini-Boss).
                _supportDirector?.ClearSupport(combat);
                _waveOnlyEncounterCleared = true;
                return;
            }

            _supportDirector?.SwitchToMiniBossTrickle();

            // Spawn Mini-Boss cleanly outside the visible camera viewport so it swoops in from off-screen
            Vector2 playerPos = GetPlayerFocusPosition();
            WaveEncounterRules.GetCameraViewRect(
                playerPos,
                out Vector2 viewCenter,
                out float viewHalfW,
                out float viewHalfH);

            Vector2 preferredDir = arcHunter.PlayableBounds != null
                ? ((Vector2)arcHunter.PlayableBounds.bounds.center - playerPos)
                : ((Vector2)arcHunter.transform.position - playerPos);
            float preferredAngle = preferredDir.sqrMagnitude > 0.01f
                ? Mathf.Atan2(preferredDir.y, preferredDir.x)
                : 0f;

            Vector2 spawnPos = WaveEncounterRules.ComputeOffScreenSpawnPositionWithBoundsPreference(
                viewCenter,
                viewHalfW,
                viewHalfH,
                preferredAngle,
                offScreenPadding: 1.75f,
                arcHunter.PlayableBounds);
            arcHunter.transform.position = spawnPos;

            if (!arcHunter.IsMiniBoss)
            {
                arcHunter.ConfigureMiniBossTier(
                    true,
                    ComputeMiniBossHpMultiplier(),
                    WaveEncounterRules.GetMiniBossScaleMultiplier());
                ConfigureMiniBossMutationsForCurrentEncounter();
            }
            arcHunter.AllowOffScreenEntry();
            arcHunter.SetMetaCritAndStaggerMultiplier(
                _activeRunMetaModifiers.BossCoreCritAndStaggerMultiplier *
                _activeRunLiquidModifiers.BossCoreCritAndStaggerMultiplier);
            arcHunter.gameObject.SetActive(true);
            combat?.SetEncounterActive(true);
            _miniBossAlertRemaining = 1.65f;
            if (Application.isPlaying && !Application.isBatchMode)
                GlassfallAudioDirector.PlayPrismBeamRefract();
        }

        private bool IsPlayerNearEncounterTarget()
        {
            if (splitSystem == null ||
                splitSystem.PrimaryTransform == null)
                return false;

            Vector2 targetPos = CurrentEncounterTargetPosition;
            float radius = Mathf.Max(EncounterActivationRadius, 4.4f);
            Vector2 primaryPos = splitSystem.PrimaryTransform.position;
            if (Vector2.Distance(primaryPos, targetPos) <= radius)
                return true;

            if (splitSystem.IsSplit && splitSystem.MirrorTransform != null)
            {
                Vector2 mirrorPos = splitSystem.MirrorTransform.position;
                if (Vector2.Distance(mirrorPos, targetPos) <= radius)
                    return true;
                Vector2 mid = Vector2.Lerp(primaryPos, mirrorPos, 0.5f);
                if (Vector2.Distance(mid, targetPos) <= radius)
                    return true;
            }

            return false;
        }

        private bool IsPlayerAtNextBeacon(float radius)
        {
            if (splitSystem == null || splitSystem.PrimaryTransform == null)
                return false;
            if (!TryGetNextEncounterTargetPosition(out Vector2 nextTarget))
                return false;

            if (Vector2.Distance(splitSystem.PrimaryTransform.position, nextTarget) <= radius)
                return true;
            if (splitSystem.IsSplit && splitSystem.MirrorTransform != null &&
                Vector2.Distance(splitSystem.MirrorTransform.position, nextTarget) <= radius)
                return true;

            return false;
        }

        private void StartMassPhase(
            float requiredGain,
            float maxSeconds,
            bool isPreparation)
        {
            _phaseStartMass = GetCombinedMass();
            _phaseTargetMass = CalculatePhaseMassTarget(
                _phaseStartMass,
                requiredGain);
            _phaseBestMassGain = 0f;

            if (isPreparation)
            {
                _preparationRemaining = Mathf.Max(0f, maxSeconds);
                _recoveryRemaining = 0f;
            }
            else
            {
                _recoveryRemaining = Mathf.Max(0f, maxSeconds);
                _preparationRemaining = 0f;
            }
        }

        private void ClearMassPhaseTarget()
        {
            _phaseStartMass = 0f;
            _phaseTargetMass = 0f;
            _phaseBestMassGain = 0f;
            _preparationRemaining = 0f;
            _recoveryRemaining = 0f;
        }

        private void TrackPhaseMassGain()
        {
            _phaseBestMassGain = CalculateBestPhaseMassGain(
                _phaseStartMass,
                _phaseBestMassGain,
                GetCombinedMass());
        }

        private float GetCombinedMass()
        {
            if (splitSystem == null || splitSystem.PrimaryController == null)
                return 0f;

            float mass = splitSystem.PrimaryController.CurrentMass;
            if (splitSystem.IsSplit && splitSystem.MirrorController != null)
                mass += splitSystem.MirrorController.CurrentMass;

            return Mathf.Max(0f, mass);
        }

        private bool EvaluateContaminationFailure()
        {
            if (!CanEvaluateContamination() ||
                contaminationSystem == null ||
                !contaminationSystem.HasFailed)
                return false;

            return EnterFailedState();
        }

        private bool CanEvaluateContamination()
        {
            if (_holdingWorldCompletion)
                return false;

            switch (Phase)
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

        private bool EnterFailedState()
        {
            MicroRunPhase phaseBeforeFailure = Phase;
            if (_progress == null ||
                !_progress.FailRun())
            {
                return false;
            }

            _failedFromPhase = phaseBeforeFailure;
            _completedElapsedSeconds = _runStartedAt >= 0f
                ? Mathf.Max(0f, Time.time - _runStartedAt)
                : 0f;
            _encounterCompletionBeatRemaining = 0f;
            _pendingRewardEncounter = 0;
            _failureBeatRemaining = Mathf.Max(0f, failureBeatSeconds);
            _awaitingEncounterArrival = false;

            // Part 3 Step 7 (The Retry): Snapshot boss remaining HP ("6% LEFT!") & Phase 2 Checkpoint!
            if (phaseBeforeFailure == MicroRunPhase.Encounter &&
                arcHunter != null &&
                arcHunter.IsWorldBoss &&
                !arcHunter.IsDefeated)
            {
                BossThemePalette pal = BossEntranceTimeline.GetPalette(arcHunter.BossWorldIndex);
                _lastBossFailureSnapshot = new BossFailureSnapshot(
                    wasWorldBossFight: true,
                    bossDisplayName: pal.DisplayName,
                    remainingHp01: arcHunter.Health01,
                    phase2CheckpointReached: arcHunter.IsPhase2CheckpointSaved,
                    worldIndex: arcHunter.BossWorldIndex);
            }
            else
            {
                _lastBossFailureSnapshot = default;
            }

            _isWaveAssaultActive = false;
            _waveOnlyEncounterCleared = false;
            _miniBossAlertRemaining = 0f;
            _isChoosingNextRoom = false;
            _roomOptionA = BranchRoomType.None;
            _roomOptionB = BranchRoomType.None;
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.Hitstop);
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.ModalReward);
            ClearEncounterRoomModifiers();
            _bossDirector?.EndBossEncounter(bossDefeated: false);
            _supportDirector?.ClearSupport(combat);
            _environmentDirector?.DynamicGlassEvents?.ClearActiveEvent();
            _linkMorphController?.ClearTransientEffects();
            combat?.SetEncounterActive(false);
            neutralSpawner?.SetPopulationRefillActive(false);
            MetaProgressionStore.Save();

            if (resonanceNode != null)
                resonanceNode.gameObject.SetActive(false);

            if (arcHunter != null)
                arcHunter.gameObject.SetActive(false);

            return true;
        }

        /// <summary>
        /// Part 3 Step 7 (The Retry): Puts the player straight back into the World Boss
        /// fight at the Phase 2 (50% HP) checkpoint if reached, or cleanly at the Boss start
        /// without losing run progress or replaying the entrance cutscene.
        /// </summary>
        public bool TryRetryBossFromCheckpoint()
        {
            if (!CanRetryBossFromCheckpoint || _progress == null || arcHunter == null)
                return false;

            if (!_progress.RetryCurrentEncounterFromCheckpoint())
                return false;

            _linkMorphController?.ClearTransientEffects();

            _failureBeatRemaining = 0f;
            _awaitingEncounterArrival = false;

            // Cleanse player contamination WITHOUT wiping earned mid-run rewards (e.g. PurifyingResonance)!
            contaminationSystem?.ClearContamination();
            if (splitSystem != null)
            {
                if (splitSystem.IsSplit)
                    splitSystem.TryForceMerge();
                if (splitSystem.PrimaryController != null)
                {
                    if (splitSystem.PrimaryController.CurrentMass < 15f)
                        splitSystem.PrimaryController.SetMass(15f);
                }
            }

            // Replenish neutral droplets inside the sealed boss arena on checkpoint retry so splitting never starves.
            neutralSpawner?.AddWorldSpawnBudget(16);
            neutralSpawner?.ReplenishForIntermission();

            int worldIdx = _lastBossFailureSnapshot.WorldIndex;
            Vector2 bossPos = arcHunter.transform.position;
            Vector2 playerSpot = bossPos + new Vector2(-2.4f, -1.8f);
            if (arcHunter.PlayableBounds != null)
            {
                Bounds b = arcHunter.PlayableBounds.bounds;
                playerSpot.x = Mathf.Clamp(playerSpot.x, b.min.x + 1.0f, b.max.x - 1.0f);
                playerSpot.y = Mathf.Clamp(playerSpot.y, b.min.y + 1.0f, b.max.y - 1.0f);
            }
            if (splitSystem != null && splitSystem.PrimaryController != null)
            {
                splitSystem.PrimaryController.transform.position = playerSpot;
                Rigidbody2D rb = splitSystem.PrimaryController.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.position = playerSpot;
                    rb.linearVelocity = Vector2.zero;
                }
            }

            _supportDirector?.ClearSupport(combat);
            arcHunter.gameObject.SetActive(true);

            if (_bossDirector == null)
                _bossDirector = BossEncounterDirector.EnsureInstalled(this);

            BossEncounterDirector.ComputeArenaSealGeometry(
                bossPos,
                playerSpot,
                arcHunter.PlayableBounds,
                out Vector2 arenaCenter,
                out float arenaRadius);

            if (_lastBossFailureSnapshot.Phase2CheckpointReached)
            {
                arcHunter.RestoreBossToPhase2Checkpoint(arenaCenter, arenaRadius - 0.95f);
            }
            else
            {
                float hpScale = BossFairFightRules.GetWorldBossHpMultiplier(worldIdx);
                float sizeScale = worldIdx == 0 ? 1.38f : worldIdx == 1 ? 1.44f : 1.50f;
                arcHunter.ResetHunter();
                arcHunter.ConfigureBossTier(true, _lastBossFailureSnapshot.BossDisplayName, hpScale, sizeScale, worldIdx);
                arcHunter.ConfigureCombatCycle(
                    preferredDistance: 2.55f,
                    telegraphDuration: 0.48f,
                    attackDashSpeed: 6.6f,
                    attackMaxDistance: 3.45f,
                    recoverDuration: 0.55f,
                    repositionDuration: 0.60f,
                    attackCooldown: 0.82f,
                    avoidanceRadius: 0.55f);
                arcHunter.ConfigureMovementMode(ResolveMovementModeForEncounter(CurrentEncounter));
            }
            arcHunter.SetMetaCritAndStaggerMultiplier(
                _activeRunMetaModifiers.BossCoreCritAndStaggerMultiplier *
                _activeRunLiquidModifiers.BossCoreCritAndStaggerMultiplier);

            _bossDirector.ResumeBossFromCheckpoint(
                arcHunter,
                splitSystem,
                arcHunter.PlayableBounds,
                worldIdx,
                phase2BrokenArena: _lastBossFailureSnapshot.Phase2CheckpointReached);

            combat?.SetEncounterActive(true);
            neutralSpawner?.SetPopulationRefillActive(true);
            RunSummaryOverlay.DismissForCheckpointRetry();
            return true;
        }

        private ArcHunterMovementMode ResolveMovementModeForEncounter(
            int encounterIndex)
        {
            if (_encounterPlan != null &&
                _encounterPlan.TryGetEntry(
                    encounterIndex,
                    out SeededEncounterPlanEntry plannedEntry))
            {
                return plannedEntry.MovementMode;
            }

            if (TryResolveWorldSegment(
                    encounterIndex,
                    out MicroRunWorldSegment segment,
                    out _,
                    out _,
                    out int localEncounterIndex))
            {
                return segment.GetMovementMode(localEncounterIndex);
            }

            int index = encounterIndex - 1;
            if (encounterMovementModes != null &&
                index >= 0 &&
                index < encounterMovementModes.Length)
            {
                return encounterMovementModes[index];
            }

            return GetMovementModeForEncounter(encounterIndex);
        }

        private int GetCompletedCurrentWorldEncounterCount()
        {
            int total = CurrentWorldEncounterCount;
            int start = CurrentWorldStartEncounter;
            int end = start + total - 1;
            int current = CurrentEncounter;

            if (current < start)
                return 0;
            if (current > end || IsComplete)
                return total;

            int completedGlobalEncounter;
            MicroRunPhase effectivePhase = Phase == MicroRunPhase.Failed
                ? _failedFromPhase
                : Phase;
            switch (effectivePhase)
            {
                case MicroRunPhase.RewardChoice:
                case MicroRunPhase.Recovery:
                case MicroRunPhase.Intermission:
                    completedGlobalEncounter = current;
                    break;
                case MicroRunPhase.Encounter:
                    completedGlobalEncounter = current - 1;
                    break;
                default:
                    completedGlobalEncounter = start - 1;
                    break;
            }

            return Mathf.Clamp(
                completedGlobalEncounter - start + 1,
                0,
                total);
        }

        private bool IsWorldFinalEncounter(int encounterIndex)
        {
            if (TryResolveWorldSegment(
                    encounterIndex,
                    out MicroRunWorldSegment segment,
                    out _,
                    out _,
                    out int localEncounterIndex))
            {
                return localEncounterIndex == segment.EncounterCount - 1;
            }

            return encounterIndex > 0 && encounterIndex == EncounterCount;
        }

        private void ApplyNeutralPopulationPolicy(
            bool allowImmediateAttempt = false)
        {
            if (neutralSpawner == null)
                return;

            neutralSpawner.SetPopulationRefillActive(
                ShouldNeutralPopulationRefill(Phase),
                allowImmediateAttempt);
        }

        private void CaptureAuthoredEncounterConfiguration()
        {
            _authoredWorldSegments = CloneWorldSegments(worldSegments);
            _authoredEncounterSpawnPositions = encounterSpawnPositions != null
                ? (Vector2[])encounterSpawnPositions.Clone()
                : Array.Empty<Vector2>();
            _authoredMovementModes = encounterMovementModes != null
                ? (ArcHunterMovementMode[])encounterMovementModes.Clone()
                : Array.Empty<ArcHunterMovementMode>();
            _authoredCandidatePools = CloneCandidatePools(
                encounterCandidatePools);
        }

        private void GenerateEncounterPlanForNewRun()
        {
            if (_encounterPlanGenerated)
                return;

            GenerateEncounterPlanForSeed(ResolveRunSeed());
        }

        private void GenerateEncounterPlanForSeed(int seed)
        {
            if (_authoredWorldSegments == null)
                CaptureAuthoredEncounterConfiguration();

            _runSeed = seed;
            SeededEncounterCandidatePool[] pools = _authoredCandidatePools;
            if (pools == null || pools.Length == 0)
                pools = BuildDefaultCandidatePools();

            Collider2D playableBounds = arcHunter != null
                ? arcHunter.PlayableBounds
                : null;
            _encounterPlan = SeededEncounterPlanBuilder.Build(
                _runSeed,
                _authoredWorldSegments,
                _authoredEncounterSpawnPositions,
                _authoredMovementModes,
                pools,
                playableBounds);
            _encounterPlanGenerated = true;

            if (Application.isEditor || Debug.isDebugBuild)
            {
                if (logEncounterPlanToConsole)
                {
                    Debug.Log(
                        "[Glassfall M28A] Run seed=" +
                        _runSeed +
                        " plan=" +
                        _encounterPlan.Signature);
                }

                SeededEncounterPlanEntry[] entries =
                    _encounterPlan.CopyEntries();
                for (int i = 0; i < entries.Length; i++)
                {
                    if (logEncounterPlanToConsole)
                    {
                        Debug.Log(
                            "[Glassfall M28A] E" +
                            entries[i].EncounterIndex +
                            " " +
                            entries[i].WorldId +
                            " mode=" +
                            entries[i].MovementMode +
                            " target=" +
                            entries[i].TargetPosition +
                            (entries[i].UsedFallback ? " fallback" : string.Empty));
                    }

                    if (entries[i].UsedFallback)
                    {
                        Debug.LogWarning(
                            "[Glassfall M28A] Spawn fallback for E" +
                            entries[i].EncounterIndex +
                            " at " +
                            entries[i].TargetPosition +
                            ". Authored candidate pool was invalid or empty.");
                    }
                }
            }
        }

        private int ResolveRunSeed()
        {
            if ((Application.isEditor || Debug.isDebugBuild) &&
                developmentFixedSeedOverride != 0)
            {
                return developmentFixedSeedOverride;
            }

            long ticks = DateTime.UtcNow.Ticks;
            return unchecked((int)(ticks ^ (ticks >> 32) ^ Environment.TickCount));
        }

        private SeededEncounterCandidatePool[] BuildDefaultCandidatePools()
        {
            int slotCount = Mathf.Max(
                SeededEncounterPlanBuilder.RequiredSlotCount,
                GetEncounterCount());
            SeededEncounterCandidatePool[] pools =
                new SeededEncounterCandidatePool[slotCount];
            for (int slot = 0; slot < pools.Length; slot++)
            {
                Vector2 authoredPosition =
                    GetAuthoredPositionForSlot(slot);
                pools[slot] =
                    SeededEncounterPlanBuilder.CreateDefaultCandidatePool(
                        slot,
                        authoredPosition);
            }

            return pools;
        }

        private Vector2 GetAuthoredPositionForSlot(int slot)
        {
            int cursor = 0;
            if (_authoredWorldSegments != null)
            {
                for (int i = 0; i < _authoredWorldSegments.Length; i++)
                {
                    MicroRunWorldSegment segment = _authoredWorldSegments[i];
                    if (segment == null || segment.EncounterCount <= 0)
                        continue;

                    if (slot < cursor + segment.EncounterCount)
                    {
                        return segment.GetEncounterPosition(slot - cursor);
                    }

                    cursor += segment.EncounterCount;
                }
            }

            if (_authoredEncounterSpawnPositions != null &&
                _authoredEncounterSpawnPositions.Length > 0)
            {
                return _authoredEncounterSpawnPositions[Mathf.Clamp(
                    slot,
                    0,
                    _authoredEncounterSpawnPositions.Length - 1)];
            }

            return Vector2.zero;
        }

        private static MicroRunWorldSegment[] CloneWorldSegments(
            MicroRunWorldSegment[] source)
        {
            if (source == null || source.Length == 0)
                return Array.Empty<MicroRunWorldSegment>();

            MicroRunWorldSegment[] clone =
                new MicroRunWorldSegment[source.Length];
            for (int i = 0; i < source.Length; i++)
                clone[i] = source[i] != null ? source[i].Clone() : null;
            return clone;
        }

        private static SeededEncounterCandidatePool[] CloneCandidatePools(
            SeededEncounterCandidatePool[] source)
        {
            if (source == null || source.Length == 0)
                return Array.Empty<SeededEncounterCandidatePool>();

            SeededEncounterCandidatePool[] clone =
                new SeededEncounterCandidatePool[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                clone[i] = source[i] == null
                    ? new SeededEncounterCandidatePool()
                    : new SeededEncounterCandidatePool(
                        source[i].CopyPositions());
            }

            return clone;
        }

        private int GetEncounterCount()
        {
            int segmentEncounterCount = 0;
            if (worldSegments != null)
            {
                for (int i = 0; i < worldSegments.Length; i++)
                {
                    if (worldSegments[i] != null)
                        segmentEncounterCount += worldSegments[i].EncounterCount;
                }
            }

            if (segmentEncounterCount > 0)
                return segmentEncounterCount;

            return encounterSpawnPositions == null ||
                   encounterSpawnPositions.Length == 0
                ? 1
                : encounterSpawnPositions.Length;
        }

        private int GetConfiguredWorldSegmentCount()
        {
            if (worldSegments == null || worldSegments.Length == 0)
                return 0;

            int count = 0;
            for (int i = 0; i < worldSegments.Length; i++)
            {
                if (worldSegments[i] != null &&
                    worldSegments[i].EncounterCount > 0)
                {
                    count++;
                }
            }

            return count;
        }

        private int ResolveCurrentWorldSegmentIndex()
        {
            return TryResolveWorldSegment(
                Mathf.Max(1, CurrentEncounter),
                out _,
                out int segmentIndex,
                out _,
                out _)
                ? segmentIndex
                : 0;
        }

        private bool TryResolveWorldSegment(
            int encounterIndex,
            out MicroRunWorldSegment segment,
            out int segmentIndex,
            out int startEncounter,
            out int localEncounterIndex)
        {
            segment = null;
            segmentIndex = -1;
            startEncounter = 1;
            localEncounterIndex = 0;

            if (GetConfiguredWorldSegmentCount() == 0)
                return false;

            int target = Mathf.Clamp(
                encounterIndex,
                1,
                Mathf.Max(1, GetEncounterCount()));
            int cursor = 1;
            for (int i = 0; i < worldSegments.Length; i++)
            {
                MicroRunWorldSegment candidate = worldSegments[i];
                if (candidate == null || candidate.EncounterCount <= 0)
                    continue;

                int end = cursor + candidate.EncounterCount - 1;
                if (target >= cursor && target <= end)
                {
                    segment = candidate;
                    segmentIndex = i;
                    startEncounter = cursor;
                    localEncounterIndex = target - cursor;
                    return true;
                }

                cursor = end + 1;
            }

            return false;
        }

        private void SyncLegacyEncounterArraysFromWorldSegments()
        {
            int total = GetEncounterCount();
            if (total <= 0 || GetConfiguredWorldSegmentCount() == 0)
                return;

            Vector2[] positions = new Vector2[total];
            ArcHunterMovementMode[] modes =
                new ArcHunterMovementMode[total];
            int writeIndex = 0;

            for (int i = 0; i < worldSegments.Length; i++)
            {
                MicroRunWorldSegment segment = worldSegments[i];
                if (segment == null || segment.EncounterCount <= 0)
                    continue;

                Vector2[] segmentPositions = segment.CopyEncounterPositions();
                ArcHunterMovementMode[] segmentModes = segment.CopyMovementModes();
                for (int local = 0; local < segment.EncounterCount; local++)
                {
                    positions[writeIndex] = segmentPositions[local];
                    modes[writeIndex] = local < segmentModes.Length
                        ? segmentModes[local]
                        : ArcHunterMovementMode.Chase;
                    writeIndex++;
                }
            }

            encounterSpawnPositions = positions;
            encounterMovementModes = modes;
        }

        private void UpdateDiagnostics()
        {
            debugPhase = Phase;
            debugCurrentEncounter = CurrentEncounter;
            debugElapsedSeconds = ElapsedSeconds;
            debugIntermissionRemaining = IntermissionRemaining;
            debugPreparationRemaining = PreparationRemaining;
            debugRecoveryRemaining = RecoveryRemaining;
            debugPhaseStartMass = PhaseStartMass;
            debugPhaseTargetMass = PhaseTargetMass;
            debugPhaseBestMassGain = PhaseMassGain;
            debugContamination01 = Contamination01;
            debugContaminationState = CurrentContaminationState;
        }

        private void OnValidate()
        {
            preparationMassGainTarget = Mathf.Max(0f, preparationMassGainTarget);
            preparationMaxSeconds = Mathf.Max(0f, preparationMaxSeconds);
            recoveryMassGainTarget = Mathf.Max(0f, recoveryMassGainTarget);
            recoveryMaxSeconds = Mathf.Max(0f, recoveryMaxSeconds);
            intermissionSeconds = Mathf.Max(0f, intermissionSeconds);
            encounterCompletionBeatSeconds = Mathf.Max(
                0f,
                encounterCompletionBeatSeconds);
            failureBeatSeconds = Mathf.Max(0f, failureBeatSeconds);
            encounterActivationRadius = Mathf.Max(
                0.1f,
                encounterActivationRadius);
            currentWorldStartEncounter = Mathf.Max(
                1,
                currentWorldStartEncounter);
            currentWorldEncounterCount = Mathf.Max(
                0,
                currentWorldEncounterCount);

            if (encounterSpawnPositions == null ||
                encounterSpawnPositions.Length == 0)
            {
                encounterSpawnPositions =
                    new[] { new Vector2(-4.0f, 2.5f) };
            }
        }
    }
}
