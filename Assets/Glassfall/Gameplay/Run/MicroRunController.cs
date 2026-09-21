using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Encounter;
using Glassfall.Gameplay.Droplet;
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

        [Header("Encounter Route")]
        [SerializeField] private Vector2[] encounterSpawnPositions =
        {
            new Vector2(-4.0f, 2.5f),
            new Vector2(4.0f, 2.5f),
            new Vector2(0.0f, -3.0f)
        };

        [Min(0f)]
        [SerializeField] private float intermissionSeconds = 1.0f;

        [Header("Runtime Mirrors")]
        [SerializeField] private MicroRunPhase debugPhase =
            MicroRunPhase.ChooseBuild;
        [SerializeField] private int debugCurrentEncounter;
        [SerializeField] private float debugElapsedSeconds;
        [SerializeField] private float debugIntermissionRemaining;

        private MicroRunProgress _progress;
        private float _runStartedAt = -1f;
        private float _completedElapsedSeconds;
        private float _intermissionRemaining;

        public MicroRunPhase Phase =>
            _progress != null ? _progress.Phase : MicroRunPhase.ChooseBuild;
        public int CurrentEncounter =>
            _progress != null ? _progress.CurrentEncounter : 0;
        public int EncounterCount =>
            _progress != null ? _progress.EncounterCount : GetEncounterCount();
        public float IntermissionRemaining =>
            Mathf.Max(0f, _intermissionRemaining);
        public bool IsComplete => Phase == MicroRunPhase.Complete;
        public ArcHunterMovementMode CurrentMovementMode => arcHunter != null
            ? arcHunter.MovementMode
            : ArcHunterMovementMode.Chase;
        public float ElapsedSeconds
        {
            get
            {
                if (_runStartedAt < 0f)
                    return 0f;

                return IsComplete
                    ? _completedElapsedSeconds
                    : Mathf.Max(0f, Time.unscaledTime - _runStartedAt);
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

        public void ConfigureEncounterVariation(Vector2[] spawnPositions)
        {
            if (spawnPositions == null || spawnPositions.Length == 0)
                return;

            encounterSpawnPositions = (Vector2[])spawnPositions.Clone();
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
                case MicroRunPhase.ArmResonance:
                case MicroRunPhase.Encounter:
                case MicroRunPhase.Intermission:
                    return true;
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

            _progress = new MicroRunProgress(GetEncounterCount());
            PrepareChooseBuildState();
            UpdateDiagnostics();
        }

        private void Update()
        {
            if (_progress == null)
                return;

            switch (_progress.Phase)
            {
                case MicroRunPhase.ChooseBuild:
                    if (buildController != null &&
                        buildController.HasChoice &&
                        _progress.SelectBuild())
                    {
                        _runStartedAt = Time.unscaledTime;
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
                    if (arcHunter != null &&
                        arcHunter.IsDefeated &&
                        _progress.DefeatEncounter())
                    {
                        combat?.SetEncounterActive(false);

                        if (_progress.Phase == MicroRunPhase.Complete)
                        {
                            ApplyNeutralPopulationPolicy();
                            _completedElapsedSeconds =
                                Mathf.Max(0f, Time.unscaledTime - _runStartedAt);
                        }
                        else
                        {
                            ApplyNeutralPopulationPolicy(true);
                            _intermissionRemaining = intermissionSeconds;
                        }
                    }
                    break;

                case MicroRunPhase.Intermission:
                    _intermissionRemaining = Mathf.Max(
                        0f,
                        _intermissionRemaining - Time.unscaledDeltaTime);

                    if (_intermissionRemaining <= 0f &&
                        _progress.FinishIntermission())
                    {
                        BeginCurrentEncounter();
                    }
                    break;
            }

            UpdateDiagnostics();
        }

        private void PrepareChooseBuildState()
        {
            combat?.SetEncounterActive(false);
            ApplyNeutralPopulationPolicy();

            if (resonanceNode != null)
                resonanceNode.gameObject.SetActive(false);

            if (arcHunter != null)
                arcHunter.gameObject.SetActive(false);

            _intermissionRemaining = 0f;
            _completedElapsedSeconds = 0f;
        }

        private void BeginResonanceObjective()
        {
            combat?.SetEncounterActive(false);
            neutralSpawner?.BeginRun();
            ApplyNeutralPopulationPolicy();

            if (arcHunter != null)
                arcHunter.gameObject.SetActive(false);

            if (resonanceNode != null)
            {
                resonanceNode.gameObject.SetActive(true);
                resonanceNode.ResetNode();
            }
        }

        private void BeginCurrentEncounter()
        {
            ApplyNeutralPopulationPolicy();

            if (resonanceNode != null)
                resonanceNode.gameObject.SetActive(false);

            if (arcHunter == null)
                return;

            int index = Mathf.Clamp(
                CurrentEncounter - 1,
                0,
                encounterSpawnPositions.Length - 1);

            arcHunter.gameObject.SetActive(true);
            arcHunter.transform.position = encounterSpawnPositions[index];
            arcHunter.ResetHunter();
            arcHunter.ConfigureMovementMode(
                GetMovementModeForEncounter(CurrentEncounter));

            combat?.SetEncounterActive(true);
            _intermissionRemaining = 0f;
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

        private int GetEncounterCount()
        {
            return encounterSpawnPositions == null ||
                   encounterSpawnPositions.Length == 0
                ? 1
                : encounterSpawnPositions.Length;
        }

        private void UpdateDiagnostics()
        {
            debugPhase = Phase;
            debugCurrentEncounter = CurrentEncounter;
            debugElapsedSeconds = ElapsedSeconds;
            debugIntermissionRemaining = IntermissionRemaining;
        }

        private void OnValidate()
        {
            intermissionSeconds = Mathf.Max(0f, intermissionSeconds);

            if (encounterSpawnPositions == null ||
                encounterSpawnPositions.Length == 0)
            {
                encounterSpawnPositions =
                    new[] { new Vector2(-4.0f, 2.5f) };
            }
        }
    }
}
