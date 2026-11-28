using UnityEngine;

namespace TetoPet.Simulation
{
    /// <summary>
    /// Depends on attention and on the other needs.
    /// The drain speeds up the longer Teto is ignored, and while she is hungry or tired. Paused while asleep.
    /// Fetch gives a lot but gets boring when repeated; petting gives a little, with a cooldown.
    /// </summary>
    public class FunNeed : PetNeed
    {
        public FunNeed(PetSimulation sim) : base(sim) { }

        public override string Name => "Fun";

        public override float Value
        {
            get => State.fun;
            protected set => State.fun = value;
        }

        /// <summary>Drain multiplier from being ignored: 1 right after an interaction, up to the max.</summary>
        public float NeglectFactor =>
            Mathf.Lerp(1f, Config.neglectMaxFactor, State.secondsSinceInteraction / (Config.neglectHoursToMax * 3600f));

        /// <summary>Drain multiplier from the other needs being low.</summary>
        public float LowNeedsFactor =>
            Sim.Hunger.Value < Config.lowNeedThreshold || Sim.Energy.Value < Config.lowNeedThreshold
                ? Config.lowNeedFactor : 1f;

        public override void Tick(in TickContext context)
        {
            if (State.asleep) return;
            float rate = PetConfig.PerSecond(Config.funHoursToEmpty) * NeglectFactor * LowNeedsFactor;
            Add(-rate * context.DeltaSeconds);
        }

        /// <summary>Fun the next throw would give: less for each throw within the boredom window.</summary>
        public float NextFetchFun =>
            Config.fetchFun * Mathf.Pow(Config.boredomFactor, IsSameSession ? State.throwStreak : 0);

        bool IsSameSession => State.secondsSinceThrow < Config.boredomWindowMinutes * 60f;

        public float Fetch()
        {
            float gain = NextFetchFun;
            State.throwStreak = IsSameSession ? State.throwStreak + 1 : 1;
            State.secondsSinceThrow = 0f;
            Add(gain);
            return gain;
        }

        public bool CanBePetted => State.secondsSincePetting >= Config.petCooldownSeconds;

        /// <summary>Returns the fun gained, 0 during the cooldown.</summary>
        public float Pet()
        {
            if (!CanBePetted) return 0f;
            State.secondsSincePetting = 0f;
            Add(Config.petFun);
            return Config.petFun;
        }

        public void Stuffed() => Add(-Config.stuffedFunPenalty);

        public void Grump() => Add(-Config.grumpyFunPenalty);
    }
}
