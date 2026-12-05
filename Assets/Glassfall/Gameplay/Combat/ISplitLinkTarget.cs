using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    public interface ISplitLinkTarget
    {
        Vector2 Position { get; }
        float InteractionRadius { get; }
        bool IsDefeated { get; }
        bool IsActiveTarget { get; }

        void SetConductivity(float value);
        void SetTakingLinkDamage(bool value);
        void ApplyLinkDamage(float amount);
        void ApplyBurstDamage(float amount, Vector2 displacement);
    }
}
