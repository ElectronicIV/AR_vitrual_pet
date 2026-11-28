using System;

namespace TetoPet.Simulation
{
    /// <summary>
    /// Driven by events, not time.
    /// Does not drain on its own: eating makes Teto dirty and drops crumbs on the rug,
    /// and every crumb left there dirties her over time. The sponge removes crumbs and scrubs her clean.
    /// </summary>
    public class CleanlinessNeed : PetNeed
    {
        readonly Random random;

        public CleanlinessNeed(PetSimulation sim, Random random) : base(sim) => this.random = random;

        public override string Name => "Cleanliness";

        public override float Value
        {
            get => State.cleanliness;
            protected set => State.cleanliness = value;
        }

        public int Crumbs => State.crumbs;

        public override void Tick(in TickContext context)
        {
            if (State.crumbs == 0) return;
            Add(-State.crumbs * Config.crumbDirtPerHour / 3600f * context.DeltaSeconds);
        }

        /// <summary>A messy eater. Returns how many crumbs fell on the rug.</summary>
        public int AfterMeal(bool stuffed)
        {
            Add(-Config.eatDirt);
            int dropped = random.Next(Config.crumbsMin, Config.crumbsMax + 1) + (stuffed ? Config.stuffedExtraCrumbs : 0);
            dropped = Math.Min(dropped, Config.maxCrumbs - State.crumbs);
            State.crumbs += dropped;
            return dropped;
        }

        public bool RemoveCrumb()
        {
            if (State.crumbs == 0) return false;
            State.crumbs--;
            return true;
        }

        public void Scrub() => Add(Config.scrubCleanPerStroke);
    }
}
