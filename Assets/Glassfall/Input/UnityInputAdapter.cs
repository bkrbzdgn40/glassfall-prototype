using Glassfall.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Glassfall.Input
{
    public class UnityInputAdapter : MonoBehaviour
    {
        private Vector2 _moveDirection;
        private bool _resetQueued;
        private bool _splitQueued;

        private void Update()
        {
            if (MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen ||
                PauseMenuOverlay.IsPaused ||
                RunSummaryOverlay.IsSummaryOpen ||
                MicroBuildChoiceOverlay.IsChoiceOpen ||
                MidRunRewardOverlay.IsOpen ||
                BranchRoomChoiceOverlay.IsOpen ||
                MetaSkillTreeOverlay.IsOpen ||
                LiquidFormOverlay.IsOpen ||
                BossEncounterDirector.IsPlayerInputLocked ||
                Time.timeScale <= 0.001f)
            {
                _moveDirection = Vector2.zero;
                _resetQueued = false;
                _splitQueued = false;
                return;
            }

            Vector2 move = Vector2.zero;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
                    move.y += 1f;

                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
                    move.y -= 1f;

                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
                    move.x -= 1f;

                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
                    move.x += 1f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                // Prevent accidental R teleport reset during active World Boss fights (dev-only hotkey)!
                bool inBossFight = BossEncounterDirector.Instance != null &&
                                   BossEncounterDirector.Instance.IsBossFightOrIntroActive;
                if (!inBossFight && Keyboard.current.rKey.wasPressedThisFrame)
                    _resetQueued = true;
#endif

                if (Keyboard.current.spaceKey.wasPressedThisFrame)
                    _splitQueued = true;
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi)
                    _splitQueued = true;
            }

            if (move.sqrMagnitude > 1f)
                move.Normalize();

            _moveDirection = move;
        }

        public PlayerCommand ConsumeCommand()
        {
            PlayerCommand command = new PlayerCommand
            {
                MoveDirection = _moveDirection,
                ResetPressed = _resetQueued,
                SplitPressed = _splitQueued
            };

            _resetQueued = false;
            _splitQueued = false;

            return command;
        }

        public void ClearQueuedCommands()
        {
            _resetQueued = false;
            _splitQueued = false;
        }
    }
}
