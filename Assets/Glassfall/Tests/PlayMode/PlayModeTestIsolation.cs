using System;
using System.Reflection;

namespace Glassfall.Tests.PlayMode
{
    internal static class PlayModeTestIsolation
    {
        public static void BeginIsolatedRun()
        {
            Type storeType = Type.GetType("Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp");
            Type profileType = Type.GetType("Glassfall.Gameplay.Meta.MetaProgressionProfile, Assembly-CSharp");
            if (storeType != null && profileType != null)
            {
                object freshProfile = Activator.CreateInstance(profileType);
                storeType.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static)
                    ?.Invoke(null, new[] { freshProfile });
            }

            SetRunSummaryTestSuppression(true);
            ResetTimeScaleArbiter();
        }

        public static void EndIsolatedRun()
        {
            Type storeType = Type.GetType("Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp");
            storeType?.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static)
                ?.Invoke(null, null);

            SetRunSummaryTestSuppression(false);
            ResetTimeScaleArbiter();
        }

        private static void SetRunSummaryTestSuppression(bool suppress)
        {
            Type summaryType = Type.GetType("Glassfall.Presentation.RunSummaryOverlay, Assembly-CSharp");
            PropertyInfo prop = summaryType?.GetProperty("SuppressDiskPersistenceForTests", BindingFlags.Public | BindingFlags.Static);
            prop?.SetValue(null, suppress);
        }

        private static void ResetTimeScaleArbiter()
        {
            Type arbiterType = Type.GetType("Glassfall.Gameplay.Run.TimeScaleArbiter, Assembly-CSharp");
            arbiterType?.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.Static)
                ?.Invoke(null, null);
        }
    }
}
