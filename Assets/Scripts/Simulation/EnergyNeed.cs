namespace TetoPet.Simulation
{
    /// <summary>
    /// A gate, not a killer.
    /// Drains only while awake, faster at night (real local time). Recovers only while asleep, gradually.
    /// At 0 Teto passes out and can't be woken up early; asleep, she can't eat or play.
    /// Energy never hurts health directly: it blocks the actions that keep the other needs up.
    /// </summary>
    public class EnergyNeed : PetNeed
    {
        public EnergyNeed(PetSimulation sim) : base(sim) { }

        public override string Name => "Energy";

        public override float Value
        {
            get => State.energy;
            protected set => State.energy = value;
        }

        public override void Tick(in TickContext context)
        {
            if (State.asleep)
            {
                Add(PetConfig.PerSecond(Config.energyHoursToRefill) * context.DeltaSeconds);
                if (Value >= Max) WakeUp(natural: true);
            }
            else
            {
                float rate = PetConfig.PerSecond(Config.energyHoursAwake);
                if (context.IsNight) rate *= Config.nightFactor;
                Add(-rate * context.DeltaSeconds);
                if (IsEmpty) PassOut();
            }
        }

        /// <summary>Playing tires Teto out.</summary>
        public void Spend(float amount)
        {
            Add(-amount);
            if (IsEmpty && !State.asleep) PassOut();
        }

        public void FallAsleep()
        {
            if (State.asleep) return;
            State.asleep = true;
            Sim.Raise(PetEvent.FellAsleep);
        }

        public bool CanBeWoken => !State.passedOut || Value >= Config.passOutWakeThreshold;

        /// <summary>Wakes Teto up on request. Returns false when she is too exhausted.</summary>
        public bool TryWake()
        {
            if (!State.asleep) return true;
            if (!CanBeWoken)
            {
                Sim.Raise(PetEvent.CantWake);
                return false;
            }
            WakeUp(natural: false);
            return true;
        }

        void WakeUp(bool natural)
        {
            bool grumpy = !natural && Value < Config.grumpyWakeThreshold;
            State.asleep = false;
            State.passedOut = false;
            if (grumpy)
            {
                Sim.Fun.Grump();
                Sim.Raise(PetEvent.WokeGrumpy);
            }
            Sim.Raise(PetEvent.WokeUp);
        }

        void PassOut()
        {
            State.asleep = true;
            State.passedOut = true;
            Sim.Raise(PetEvent.PassedOut);
        }
    }
}
