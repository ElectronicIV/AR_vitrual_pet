using UnityEngine;

namespace TetoPet.Simulation
{
    /// <summary>Every balance number of the pet simulation. Durations are in hours to read like the design document.</summary>
    [CreateAssetMenu(fileName = "PetConfig", menuName = "Teto Pet/Pet Config")]
    public class PetConfig : ScriptableObject
    {
        [Header("Simulation")]
        [Tooltip("Fixed step of the simulation, in seconds. The same step is used live and for catch-up after loading.")]
        [Min(1)] public float tickSeconds = 10f;
        [Range(0, 100)] public float startValue = 80f;

        [Header("Hunger: steady drain, recovered in chunks")]
        [Min(0.01f)] public float hungerHoursToEmpty = 8f;
        [Tooltip("Drain multiplier while asleep.")]
        [Range(0, 1)] public float hungerSleepFactor = 0.5f;
        public float baguetteFood = 35f;
        [Tooltip("Eating above this value makes Teto stuffed.")]
        public float stuffedThreshold = 90f;
        public float stuffedFunPenalty = 15f;

        [Header("Energy: a gate, not a killer")]
        [Min(0.01f)] public float energyHoursAwake = 14f;
        [Min(1)] public float nightFactor = 1.5f;
        [Range(0, 23)] public int nightStartHour = 22;
        [Range(0, 23)] public int nightEndHour = 7;
        [Min(0.01f)] public float energyHoursToRefill = 6f;
        public float throwEnergyCost = 3f;
        [Tooltip("After passing out, Teto can't be woken up before this energy.")]
        public float passOutWakeThreshold = 30f;
        [Tooltip("Waking Teto up below this energy makes her grumpy.")]
        public float grumpyWakeThreshold = 80f;
        public float grumpyFunPenalty = 10f;

        [Header("Fun: depends on attention and on the other needs")]
        [Min(0.01f)] public float funHoursToEmpty = 10f;
        [Tooltip("Hours without interaction for the drain to reach its maximum multiplier.")]
        [Min(0.01f)] public float neglectHoursToMax = 2f;
        [Min(1)] public float neglectMaxFactor = 2f;
        [Tooltip("Fun drains faster while Hunger or Energy is below this.")]
        public float lowNeedThreshold = 25f;
        [Min(1)] public float lowNeedFactor = 1.5f;
        public float fetchFun = 12f;
        [Tooltip("Throws closer than this to the previous one count as the same play session.")]
        public float boredomWindowMinutes = 5f;
        [Tooltip("Each throw in a session gives this fraction of the previous one.")]
        [Range(0, 1)] public float boredomFactor = 0.7f;
        public float petFun = 3f;
        public float petCooldownSeconds = 20f;

        [Header("Cleanliness: driven by events, not time")]
        public float eatDirt = 8f;
        public int crumbsMin = 2;
        public int crumbsMax = 4;
        public int stuffedExtraCrumbs = 2;
        public int maxCrumbs = 12;
        [Tooltip("Cleanliness lost per hour for each crumb on the rug.")]
        public float crumbDirtPerHour = 4f;
        public float scrubCleanPerStroke = 4f;

        [Header("Health: the link between needs")]
        [Min(0.01f)] public float starvingHoursToKill = 8f;
        [Min(0.01f)] public float lonelyHoursToKill = 16f;
        public float dirtyThreshold = 20f;
        [Min(0.01f)] public float dirtyHoursToKill = 24f;
        [Tooltip("Health regenerates while every need is at or above this.")]
        public float healthyThreshold = 50f;
        [Min(0.01f)] public float healthHoursToRegen = 12f;

        /// <summary>Per-second rate that moves a 0-100 value across its whole range in the given hours.</summary>
        public static float PerSecond(float hours) => 100f / (hours * 3600f);

        public bool IsNight(System.DateTime localTime)
        {
            int h = localTime.Hour;
            return nightStartHour > nightEndHour ? h >= nightStartHour || h < nightEndHour
                                                 : h >= nightStartHour && h < nightEndHour;
        }
    }
}
