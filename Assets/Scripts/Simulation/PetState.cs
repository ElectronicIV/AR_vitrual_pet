using System;

namespace TetoPet.Simulation
{
    public enum LifeStage { Unborn, Alive, Dead }

    public enum DeathCause { None, Starved, Lonely, Dirty }

    /// <summary>Everything the simulation needs to resume. Plain fields so JsonUtility can save it.</summary>
    [Serializable]
    public class PetState
    {
        public string name = "Teto";
        public LifeStage stage = LifeStage.Unborn;

        public float hunger;
        public float energy;
        public float fun;
        public float cleanliness;
        public float health = 100f;

        public bool asleep;
        [UnityEngine.Tooltip("Passed out from exhaustion: can't be woken up early.")]
        public bool passedOut;

        public int crumbs;
        public float secondsSinceInteraction;
        public float secondsSinceThrow = float.MaxValue;
        public int throwStreak;
        public float secondsSincePetting = float.MaxValue;

        /// <summary>Health lost to each cause, to tell what killed Teto.</summary>
        public float healthLostStarving, healthLostLonely, healthLostDirty;
        public DeathCause deathCause;

        public double ageSeconds;
        public long bornUnixSeconds;
        public long diedUnixSeconds;

        public PetState Clone() => (PetState)MemberwiseClone();
    }
}
