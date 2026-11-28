using UnityEngine;

namespace TetoPet.Simulation
{
    /// <summary>What a need knows about the moment it is ticked.</summary>
    public readonly struct TickContext
    {
        public readonly float DeltaSeconds;
        public readonly bool IsNight;

        public TickContext(float deltaSeconds, bool isNight)
        {
            DeltaSeconds = deltaSeconds;
            IsNight = isNight;
        }
    }

    /// <summary>
    /// One need of the pet, a value from 0 (empty) to 100 (full).
    /// The base class only holds what all needs share: the value and its bounds.
    /// How the value moves over time and how it recovers is each subclass's own rules.
    /// </summary>
    public abstract class PetNeed
    {
        public const float Max = 100f;

        protected readonly PetSimulation Sim;
        protected PetConfig Config => Sim.Config;
        protected PetState State => Sim.State;

        protected PetNeed(PetSimulation sim) => Sim = sim;

        public abstract string Name { get; }

        /// <summary>Stored in <see cref="PetState"/> so it is saved with the rest.</summary>
        public abstract float Value { get; protected set; }

        public float Normalized => Value / Max;
        public bool IsEmpty => Value <= 0f;

        /// <summary>Advances this need by one simulation step.</summary>
        public abstract void Tick(in TickContext context);

        protected void Add(float delta) => Value = Mathf.Clamp(Value + delta, 0f, Max);
    }
}
