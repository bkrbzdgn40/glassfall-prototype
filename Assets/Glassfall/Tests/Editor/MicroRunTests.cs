using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class MicroRunTests
    {
        private const string ProgressTypeName =
            "Glassfall.Gameplay.Run.MicroRunProgress, Assembly-CSharp";
        private const string CombatTypeName =
            "Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp";
        private const string ControllerTypeName =
            "Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp";
        private const string HunterTypeName =
            "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";
        private const string MovementTypeName =
            "Glassfall.Gameplay.Combat.ArcHunterMovement, Assembly-CSharp";
        private const string MovementModeTypeName =
            "Glassfall.Gameplay.Combat.ArcHunterMovementMode, Assembly-CSharp";

        [Test]
        public void RunProgressMovesFromBuildToResonanceToFirstEncounter()
        {
            object progress = CreateProgress(3);

            Assert.That(GetProperty(progress, "Phase").ToString(),
                Is.EqualTo("ChooseBuild"));
            Assert.That((bool)Invoke(progress, "SelectBuild"), Is.True);
            Assert.That(GetProperty(progress, "Phase").ToString(),
                Is.EqualTo("ArmResonance"));

            Assert.That((bool)Invoke(progress, "CompleteResonance"), Is.True);
            Assert.That(GetProperty(progress, "Phase").ToString(),
                Is.EqualTo("Encounter"));
            Assert.That((int)GetProperty(progress, "CurrentEncounter"),
                Is.EqualTo(1));
        }

        [Test]
        public void ThreeEncounterRunCompletesOnlyAfterThirdDefeat()
        {
            object progress = CreateProgress(3);
            Invoke(progress, "SelectBuild");
            Invoke(progress, "CompleteResonance");

            Assert.That((bool)Invoke(progress, "DefeatEncounter"), Is.True);
            Assert.That(GetProperty(progress, "Phase").ToString(),
                Is.EqualTo("Intermission"));

            Assert.That((bool)Invoke(progress, "FinishIntermission"), Is.True);
            Assert.That((int)GetProperty(progress, "CurrentEncounter"),
                Is.EqualTo(2));

            Invoke(progress, "DefeatEncounter");
            Invoke(progress, "FinishIntermission");
            Assert.That((int)GetProperty(progress, "CurrentEncounter"),
                Is.EqualTo(3));

            Assert.That((bool)Invoke(progress, "DefeatEncounter"), Is.True);
            Assert.That(GetProperty(progress, "Phase").ToString(),
                Is.EqualTo("Complete"));
        }

        [Test]
        public void InvalidProgressCallsDoNotSkipObjectives()
        {
            object progress = CreateProgress(3);

            Assert.That((bool)Invoke(progress, "CompleteResonance"), Is.False);
            Assert.That((bool)Invoke(progress, "DefeatEncounter"), Is.False);
            Assert.That(GetProperty(progress, "Phase").ToString(),
                Is.EqualTo("ChooseBuild"));
            Assert.That((int)GetProperty(progress, "CurrentEncounter"),
                Is.EqualTo(0));
        }

        [Test]
        public void DisablingEncounterResetsCapacitorCharge()
        {
            GameObject gameObject = new GameObject("MicroRunCombatGateTest");
            try
            {
                Type combatType = Type.GetType(CombatTypeName, true);
                Component combat = gameObject.AddComponent(combatType);

                Invoke(combat, "ConfigureCapacitor");
                Invoke(combat, "AdvanceCapacitor", true, 4f);

                float charged = (float)GetProperty(
                    combat,
                    "CapacitorCharge01");
                Assert.That(charged, Is.GreaterThan(0.99f));

                Invoke(combat, "SetEncounterActive", false);

                Assert.That((bool)GetProperty(
                    combat,
                    "IsEncounterActive"), Is.False);
                Assert.That((float)GetProperty(
                    combat,
                    "CapacitorCharge01"), Is.EqualTo(0f).Within(0.0001f));
                Assert.That((float)GetProperty(
                    combat,
                    "CapacitorDamageMultiplier"),
                    Is.EqualTo(1f).Within(0.0001f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void EncounterOneUsesChaseMode()
        {
            Assert.That(
                InvokeStatic(
                    Type.GetType(ControllerTypeName, true),
                    "GetMovementModeForEncounter",
                    1).ToString(),
                Is.EqualTo("Chase"));
        }

        [Test]
        public void EncounterTwoUsesStrafeMode()
        {
            Assert.That(
                InvokeStatic(
                    Type.GetType(ControllerTypeName, true),
                    "GetMovementModeForEncounter",
                    2).ToString(),
                Is.EqualTo("Strafe"));
        }

        [Test]
        public void EncounterThreeUsesWetRouteMode()
        {
            Assert.That(
                InvokeStatic(
                    Type.GetType(ControllerTypeName, true),
                    "GetMovementModeForEncounter",
                    3).ToString(),
                Is.EqualTo("WetRoutePressure"));
        }

        [Test]
        public void NeutralPopulationRefillRunsAcrossActiveRunPhases()
        {
            Type controllerType = Type.GetType(ControllerTypeName, true);
            Type phaseType = Type.GetType(
                "Glassfall.Gameplay.Run.MicroRunPhase, Assembly-CSharp",
                true);

            foreach (string phaseName in new[]
            {
                "ArmResonance",
                "Encounter",
                "Intermission"
            })
            {
                object phase = Enum.Parse(phaseType, phaseName);
                Assert.That(
                    (bool)InvokeStatic(
                        controllerType,
                        "ShouldNeutralPopulationRefill",
                        phase),
                    Is.True,
                    phaseName);
            }
        }

        [Test]
        public void NeutralPopulationRefillStopsOutsideActiveRun()
        {
            Type controllerType = Type.GetType(ControllerTypeName, true);
            Type phaseType = Type.GetType(
                "Glassfall.Gameplay.Run.MicroRunPhase, Assembly-CSharp",
                true);

            foreach (string phaseName in new[]
            {
                "ChooseBuild",
                "Complete"
            })
            {
                object phase = Enum.Parse(phaseType, phaseName);
                Assert.That(
                    (bool)InvokeStatic(
                        controllerType,
                        "ShouldNeutralPopulationRefill",
                        phase),
                    Is.False,
                    phaseName);
            }
        }

        [Test]
        public void ResetHunterClearsMovementAndCombatRuntimeState()
        {
            GameObject gameObject = new GameObject("ArcHunterResetTest");
            try
            {
                Type hunterType = Type.GetType(HunterTypeName, true);
                Component hunter = gameObject.AddComponent(hunterType);
                Type modeType = Type.GetType(MovementModeTypeName, true);
                object strafe = Enum.Parse(modeType, "Strafe");

                Invoke(hunter, "ConfigureMovementMode", strafe);
                Invoke(hunter, "SetTakingLinkDamage", true);
                Invoke(hunter, "SetConductivity", 0.8f);
                Invoke(hunter, "ResetHunter");

                Assert.That(
                    GetProperty(hunter, "MovementMode").ToString(),
                    Is.EqualTo("Chase"));
                Assert.That(
                    (bool)GetProperty(hunter, "IsTakingLinkDamage"),
                    Is.False);
                Assert.That(
                    (float)GetProperty(hunter, "Conductivity01"),
                    Is.EqualTo(0f).Within(0.0001f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void StrafeDirectionIsDeterministicAndTangential()
        {
            Type movementType = Type.GetType(MovementTypeName, true);
            Vector2 result = (Vector2)InvokeStatic(
                movementType,
                "CalculateStrafeDirection",
                new Vector2(0f, 2f),
                Vector2.zero,
                1,
                2.25f);

            Assert.That(result.x, Is.LessThan(-0.9f));
            Assert.That(Mathf.Abs(result.y), Is.LessThan(0.2f));
        }

        [Test]
        public void WetRouteDirectionFollowsTheWetCandidate()
        {
            Type movementType = Type.GetType(MovementTypeName, true);
            Func<Vector2, float> sample = position =>
                position.y > 0.8f ? 1f : 0f;
            Vector2 result = (Vector2)InvokeStatic(
                movementType,
                "CalculateWetRouteDirection",
                Vector2.zero,
                Vector2.right,
                sample,
                1,
                1.25f,
                0.7f);

            Assert.That(result.y, Is.GreaterThan(0.7f));
        }

        private static object CreateProgress(int encounterCount)
        {
            Type type = Type.GetType(ProgressTypeName, true);
            return Activator.CreateInstance(type, encounterCount);
        }

        private static object Invoke(
            object instance,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = instance.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, methodName);

            ParameterInfo[] parameters = method.GetParameters();
            Assert.That(
                arguments.Length,
                Is.LessThanOrEqualTo(parameters.Length),
                $"{methodName} received too many arguments.");

            if (arguments.Length == parameters.Length)
                return method.Invoke(instance, arguments);

            object[] completedArguments = new object[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                if (i < arguments.Length)
                {
                    completedArguments[i] = arguments[i];
                    continue;
                }

                Assert.That(
                    parameters[i].IsOptional,
                    Is.True,
                    $"{methodName} is missing required parameter " +
                    $"'{parameters[i].Name}'.");

                completedArguments[i] = parameters[i].DefaultValue;
            }

            return method.Invoke(instance, completedArguments);
        }

        private static object InvokeStatic(
            Type type,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = type.GetMethod(
                methodName,
                BindingFlags.Static | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, methodName);
            return method.Invoke(null, arguments);
        }

        private static object GetProperty(
            object instance,
            string propertyName)
        {
            PropertyInfo property = instance.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(property, Is.Not.Null, propertyName);
            return property.GetValue(instance);
        }
    }
}
