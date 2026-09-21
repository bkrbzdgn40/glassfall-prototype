using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class MicroRunOverlay : MonoBehaviour
    {
        [SerializeField] private MicroRunController runController;
        [SerializeField] private MicroBuildChoiceController buildController;
        [SerializeField] private DropletSplitSystem splitSystem;

        private GUIStyle _objectiveTitle;
        private GUIStyle _objectiveBody;
        private GUIStyle _progressStyle;
        private GUIStyle _completeTitle;
        private GUIStyle _completeBody;
        private GUIStyle _massTitle;
        private GUIStyle _massBody;

        public void Configure(
            MicroRunController run,
            MicroBuildChoiceController builds)
        {
            runController = run;
            buildController = builds;
        }

        public void ConfigureMass(DropletSplitSystem playerSplitSystem)
        {
            splitSystem = playerSplitSystem;
        }

        private void Awake()
        {
            if (runController == null)
                runController = GetComponent<MicroRunController>();
            if (buildController == null)
                buildController = FindAnyObjectByType<MicroBuildChoiceController>();
            if (splitSystem == null)
                splitSystem = FindAnyObjectByType<DropletSplitSystem>();
        }

        private void OnGUI()
        {
            if (runController == null)
                return;

            EnsureStyles();

            if (runController.Phase == MicroRunPhase.ChooseBuild)
                return;

            DrawMassStatus();

            if (runController.Phase == MicroRunPhase.Complete)
            {
                DrawCompletePanel();
                return;
            }

            DrawObjectivePanel();
        }


        private void DrawMassStatus()
        {
            if (splitSystem == null || splitSystem.PrimaryController == null)
                return;

            const float width = 310f;
            const float height = 66f;
            const float margin = 16f;
            Rect box = new Rect(margin, 108f, width, height);

            GUI.Box(box, GUIContent.none);

            float totalMass = splitSystem.PrimaryController.CurrentMass;
            if (splitSystem.IsSplit && splitSystem.MirrorController != null)
                totalMass += splitSystem.MirrorController.CurrentMass;

            GUI.Label(
                new Rect(box.x + 16f, box.y + 7f, box.width - 32f, 28f),
                $"MASS  {totalMass:0.0}",
                _massTitle);

            string state = splitSystem.IsSplit
                ? $"SPLIT · {NeutralCollectionRules.DefaultSplitMultiplier * 100f:0}% COLLECTION · LINK ACTIVE"
                : "MERGED · FULL COLLECTION";

            GUI.Label(
                new Rect(box.x + 16f, box.y + 34f, box.width - 32f, 24f),
                state,
                _massBody);
        }

        private void DrawObjectivePanel()
        {
            const float width = 390f;
            const float height = 132f;
            const float margin = 16f;

            Rect box = new Rect(
                Screen.width - width - margin,
                margin,
                width,
                height);

            GUI.Box(box, GUIContent.none);

            string title;
            string body;

            switch (runController.Phase)
            {
                case MicroRunPhase.ArmResonance:
                    title = "ARM THE GLASS";
                    body = "Split and hold the link through the Resonance Node.";
                    break;

                case MicroRunPhase.Encounter:
                    title =
                        $"HUNT {runController.CurrentEncounter}/" +
                        $"{runController.EncounterCount}";
                    body = GetEncounterSubtitle(
                        runController.CurrentMovementMode);
                    break;

                case MicroRunPhase.Intermission:
                    title = "ENCOUNTER CLEAR";
                    body =
                        $"Next hunt in {runController.IntermissionRemaining:0.0}s";
                    break;

                default:
                    return;
            }

            GUI.Label(
                new Rect(box.x + 16f, box.y + 10f, box.width - 32f, 34f),
                title,
                _objectiveTitle);

            GUI.Label(
                new Rect(box.x + 16f, box.y + 43f, box.width - 32f, 54f),
                body,
                _objectiveBody);

            GUI.Label(
                new Rect(box.x + 16f, box.y + 104f, box.width - 32f, 20f),
                FormatTime(runController.ElapsedSeconds),
                _progressStyle);
        }

        private static string GetEncounterSubtitle(
            ArcHunterMovementMode movementMode)
        {
            switch (movementMode)
            {
                case ArcHunterMovementMode.Strafe:
                    return "STRAFE HUNTER\nKeep rotating the link.";
                case ArcHunterMovementMode.WetRoutePressure:
                    return "WET-ROUTE HUNTER\nUse your wet routes.";
                default:
                    return "ARC HUNTER\nEliminate it with the central split link.";
            }
        }

        private void DrawCompletePanel()
        {
            float width = Mathf.Min(620f, Screen.width - 48f);
            const float height = 230f;
            Rect box = new Rect(
                (Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f,
                width,
                height);

            GUI.Box(box, GUIContent.none);

            GUI.Label(
                new Rect(box.x + 24f, box.y + 24f, box.width - 48f, 54f),
                "RUN COMPLETE",
                _completeTitle);

            string buildName = buildController != null
                ? GetBuildName(buildController.SelectedBuild)
                : "UNKNOWN";

            GUI.Label(
                new Rect(box.x + 34f, box.y + 92f, box.width - 68f, 86f),
                $"{runController.EncounterCount}/{runController.EncounterCount} hunts cleared\n" +
                $"Build: {buildName}\n" +
                $"Time: {FormatTime(runController.ElapsedSeconds)}",
                _completeBody);

            GUI.Label(
                new Rect(box.x + 34f, box.y + 188f, box.width - 68f, 28f),
                "Restart Play Mode to try another build.",
                _progressStyle);
        }

        private void EnsureStyles()
        {
            if (_objectiveTitle != null)
                return;

            _objectiveTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _objectiveTitle.normal.textColor = Color.white;

            _objectiveBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            _objectiveBody.normal.textColor =
                new Color(0.92f, 0.95f, 1f, 1f);

            _progressStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            _progressStyle.normal.textColor =
                new Color(0.70f, 0.86f, 1f, 1f);

            _completeTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _completeTitle.normal.textColor =
                new Color(0.70f, 1f, 0.90f, 1f);

            _completeBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _completeBody.normal.textColor = Color.white;

            _massTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _massTitle.normal.textColor =
                new Color(0.80f, 0.95f, 1f, 1f);

            _massBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            _massBody.normal.textColor =
                new Color(0.78f, 0.86f, 0.94f, 1f);
        }

        private static string FormatTime(float seconds)
        {
            int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int minutes = totalSeconds / 60;
            int remainingSeconds = totalSeconds % 60;
            return $"{minutes:00}:{remainingSeconds:00}";
        }

        private static string GetBuildName(MicroBuildChoice choice)
        {
            switch (choice)
            {
                case MicroBuildChoice.ConductiveFocus:
                    return "CONDUCTIVE FOCUS";
                case MicroBuildChoice.BroadArc:
                    return "BROAD ARC";
                case MicroBuildChoice.Capacitor:
                    return "CAPACITOR";
                default:
                    return "NONE";
            }
        }
    }
}
