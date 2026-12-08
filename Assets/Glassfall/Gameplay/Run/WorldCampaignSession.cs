using Glassfall.Gameplay.Meta;
using UnityEngine;

namespace Glassfall.Gameplay.Run
{
    /// <summary>
    /// Survives scene reloads (Retry / Next World / World Select) so the freshly loaded
    /// MicroRunController can launch the requested standalone world + its intro cinematic
    /// without re-opening the World Select screen. Reset on every new play session.
    /// </summary>
    public static class WorldCampaignSession
    {
        private static int _pendingWorldIndex = -1;
        private static bool _openWorldSelectOnNextMenu;

        public static bool HasPendingLaunch => _pendingWorldIndex >= 0;

        /// <summary>True when the next main menu load should open the World Select screen directly.</summary>
        public static bool OpenWorldSelectOnNextMenu
        {
            get => _openWorldSelectOnNextMenu;
            set => _openWorldSelectOnNextMenu = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _pendingWorldIndex = -1;
            _openWorldSelectOnNextMenu = false;
        }

        public static void RequestLaunch(WorldCampaignId world)
        {
            _pendingWorldIndex = WorldCampaignRules.ClampWorldIndex((int)world);
        }

        public static void ClearPendingLaunch()
        {
            _pendingWorldIndex = -1;
        }

        public static bool TryConsumePendingLaunch(out WorldCampaignId world)
        {
            if (_pendingWorldIndex < 0)
            {
                world = WorldCampaignId.MistyWindow;
                return false;
            }

            world = (WorldCampaignId)_pendingWorldIndex;
            _pendingWorldIndex = -1;
            return true;
        }
    }
}
