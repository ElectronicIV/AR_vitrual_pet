namespace TetoPet.Simulation
{
    /// <summary>
    /// Steady drain, recovered in chunks.
    /// Drains at a constant rate, slower while asleep. A baguette restores a fixed amount at once;
    /// eating while nearly full makes Teto stuffed.
    /// </summary>
    public class HungerNeed : PetNeed
    {
        public HungerNeed(PetSimulation sim) : base(sim) { }

        public override string Name => "Hunger";

        public override float Value
        {
            get => State.hunger;
            protected set => State.hunger = value;
        }

        public override void Tick(in TickContext context)
        {
            float rate = PetConfig.PerSecond(Config.hungerHoursToEmpty);
            if (State.asleep) rate *= Config.hungerSleepFactor;
            Add(-rate * context.DeltaSeconds);
        }

        /// <summary>Eats one baguette. Returns true when Teto was already nearly full (stuffed).</summary>
        public bool Eat()
        {
            bool stuffed = Value > Config.stuffedThreshold;
            Add(Config.baguetteFood);
            return stuffed;
        }
    }
}
