namespace Glassfall.Gameplay.Run
{
    public enum MicroRunPhase
    {
        ChooseBuild = 0,
        ArmResonance = 1,
        Encounter = 2,
        Intermission = 3,
        Complete = 4
    }

    public sealed class MicroRunProgress
    {
        public MicroRunProgress(int encounterCount)
        {
            EncounterCount = encounterCount < 1 ? 1 : encounterCount;
            Phase = MicroRunPhase.ChooseBuild;
            CurrentEncounter = 0;
        }

        public MicroRunPhase Phase { get; private set; }
        public int CurrentEncounter { get; private set; }
        public int EncounterCount { get; }

        public bool SelectBuild()
        {
            if (Phase != MicroRunPhase.ChooseBuild)
                return false;

            Phase = MicroRunPhase.ArmResonance;
            return true;
        }

        public bool CompleteResonance()
        {
            if (Phase != MicroRunPhase.ArmResonance)
                return false;

            CurrentEncounter = 1;
            Phase = MicroRunPhase.Encounter;
            return true;
        }

        public bool DefeatEncounter()
        {
            if (Phase != MicroRunPhase.Encounter)
                return false;

            if (CurrentEncounter >= EncounterCount)
            {
                Phase = MicroRunPhase.Complete;
                return true;
            }

            Phase = MicroRunPhase.Intermission;
            return true;
        }

        public bool FinishIntermission()
        {
            if (Phase != MicroRunPhase.Intermission)
                return false;

            CurrentEncounter++;
            Phase = MicroRunPhase.Encounter;
            return true;
        }
    }
}
