using System;
using UnityEngine;

namespace TetoPet.Simulation
{
    public enum PetEvent
    {
        Born, Ate, Stuffed, RefusedFood, FellAsleep, PassedOut, WokeUp, WokeGrumpy, CantWake,
        Petted, Played, Scrubbed, CrumbsDropped, CrumbCleaned, Died,
    }

    public enum PetMood { Happy, Content, Hungry, Tired, Bored, Dirty, Sick, Asleep, Dead }

    /// <summary>
    /// The whole pet simulation, in plain C# with no MonoBehaviour.
    /// Time only moves through <see cref="Advance"/>, in fixed steps: the same code runs every frame in play
    /// and once on loading to catch up with the time the app was closed.
    /// </summary>
    public class PetSimulation
    {
        public PetConfig Config { get; }
        public PetState State { get; }

        public HungerNeed Hunger { get; }
        public EnergyNeed Energy { get; }
        public FunNeed Fun { get; }
        public CleanlinessNeed Cleanliness { get; }
        public PetNeed[] Needs { get; }

        public event Action<PetEvent> EventRaised;

        /// <summary>Seconds received by Advance that don't make a full step yet.</summary>
        double pendingSeconds;

        public PetSimulation(PetConfig config, PetState state, System.Random random = null)
        {
            Config = config;
            State = state;
            Hunger = new HungerNeed(this);
            Energy = new EnergyNeed(this);
            Fun = new FunNeed(this);
            Cleanliness = new CleanlinessNeed(this, random ?? new System.Random());
            Needs = new PetNeed[] { Hunger, Energy, Fun, Cleanliness };
        }

        public bool IsAlive => State.stage == LifeStage.Alive;
        public bool IsAsleep => State.asleep;
        public float Health => State.health;

        internal void Raise(PetEvent e) => EventRaised?.Invoke(e);

        // ---------- lifecycle ----------

        /// <summary>Birth: the pet comes out of its box with every need at the start value.</summary>
        public void Hatch(string name, long nowUnixSeconds)
        {
            State.name = string.IsNullOrWhiteSpace(name) ? "Teto" : name.Trim();
            State.stage = LifeStage.Alive;
            State.hunger = State.energy = State.fun = State.cleanliness = Config.startValue;
            State.health = 100f;
            State.bornUnixSeconds = nowUnixSeconds;
            Raise(PetEvent.Born);
        }

        // ---------- time ----------

        /// <summary>
        /// Moves the simulation forward. <paramref name="localTimeNow"/> is the local time at the end of the
        /// period; each step gets its own time of day, so a long catch-up crosses nights correctly.
        /// </summary>
        public void Advance(double seconds, DateTime localTimeNow)
        {
            if (seconds <= 0 || !IsAlive) return;
            pendingSeconds += seconds;
            float step = Config.tickSeconds;
            while (pendingSeconds >= step && IsAlive)
            {
                pendingSeconds -= step;
                Step(step, localTimeNow.AddSeconds(-pendingSeconds));
            }
        }

        void Step(float dt, DateTime localTime)
        {
            var context = new TickContext(dt, Config.IsNight(localTime));
            State.ageSeconds += dt;
            State.secondsSinceInteraction += dt;
            State.secondsSinceThrow = SafeAdd(State.secondsSinceThrow, dt);
            State.secondsSincePetting = SafeAdd(State.secondsSincePetting, dt);

            foreach (var need in Needs) need.Tick(context);
            TickHealth(dt, localTime);
        }

        static float SafeAdd(float a, float b) => a >= float.MaxValue - b ? float.MaxValue : a + b;

        /// <summary>Health links the needs: it drops while any is neglected and comes back when all are fine.</summary>
        void TickHealth(float dt, DateTime localTime)
        {
            float starving = Hunger.IsEmpty ? PetConfig.PerSecond(Config.starvingHoursToKill) * dt : 0f;
            float lonely = Fun.IsEmpty ? PetConfig.PerSecond(Config.lonelyHoursToKill) * dt : 0f;
            float dirty = Cleanliness.Value < Config.dirtyThreshold ? PetConfig.PerSecond(Config.dirtyHoursToKill) * dt : 0f;
            float loss = starving + lonely + dirty;

            if (loss > 0f)
            {
                State.healthLostStarving += starving;
                State.healthLostLonely += lonely;
                State.healthLostDirty += dirty;
                State.health = Mathf.Max(0f, State.health - loss);
                if (State.health <= 0f) Die(localTime);
            }
            else if (IsHealthy)
            {
                State.health = Mathf.Min(100f, State.health + PetConfig.PerSecond(Config.healthHoursToRegen) * dt);
            }
        }

        bool IsHealthy => Array.TrueForAll(Needs, n => n.Value >= Config.healthyThreshold);

        public bool IsLosingHealth => Hunger.IsEmpty || Fun.IsEmpty || Cleanliness.Value < Config.dirtyThreshold;

        void Die(DateTime localTime)
        {
            State.stage = LifeStage.Dead;
            State.asleep = false;
            State.diedUnixSeconds = new DateTimeOffset(localTime).ToUnixTimeSeconds();
            float max = Mathf.Max(State.healthLostStarving, State.healthLostLonely, State.healthLostDirty);
            State.deathCause = max == State.healthLostStarving ? DeathCause.Starved
                             : max == State.healthLostLonely ? DeathCause.Lonely : DeathCause.Dirty;
            Raise(PetEvent.Died);
        }

        /// <summary>Debug: dies at once, of the given cause.</summary>
        public void Kill(DeathCause cause, DateTime localTime)
        {
            if (!IsAlive) return;
            State.health = 0f;
            State.healthLostStarving = cause == DeathCause.Starved ? 100f : 0f;
            State.healthLostLonely = cause == DeathCause.Lonely ? 100f : 0f;
            State.healthLostDirty = cause == DeathCause.Dirty ? 100f : 0f;
            Die(localTime);
        }

        /// <summary>Debug: sets every need to a value (asleep or not is kept).</summary>
        public void SetNeeds(float value)
        {
            if (!IsAlive) return;
            State.hunger = State.energy = State.fun = State.cleanliness = Mathf.Clamp(value, 0f, 100f);
        }

        // ---------- player actions ----------

        void Interacted() => State.secondsSinceInteraction = 0f;

        /// <summary>Feeds one baguette. Refused while asleep.</summary>
        public bool Feed()
        {
            if (!IsAlive) return false;
            if (IsAsleep)
            {
                Raise(PetEvent.RefusedFood);
                return false;
            }
            Interacted();
            bool stuffed = Hunger.Eat();
            if (stuffed) Fun.Stuffed();
            int crumbs = Cleanliness.AfterMeal(stuffed);
            Raise(PetEvent.Ate);
            if (stuffed) Raise(PetEvent.Stuffed);
            if (crumbs > 0) Raise(PetEvent.CrumbsDropped);
            return true;
        }

        /// <summary>Throws the ball. Refused while asleep. Returns the fun gained.</summary>
        public float Play()
        {
            if (!IsAlive || IsAsleep) return 0f;
            Interacted();
            float gain = Fun.Fetch();
            Energy.Spend(Config.throwEnergyCost);
            Raise(PetEvent.Played);
            return gain;
        }

        /// <summary>Pets Teto. Always gives feedback; gives fun only when awake and off cooldown.</summary>
        public float Pet()
        {
            if (!IsAlive) return 0f;
            Interacted();
            float gain = IsAsleep ? 0f : Fun.Pet();
            Raise(PetEvent.Petted);
            return gain;
        }

        /// <summary>One sponge stroke on Teto.</summary>
        public void Scrub()
        {
            if (!IsAlive) return;
            Interacted();
            Cleanliness.Scrub();
            Raise(PetEvent.Scrubbed);
        }

        /// <summary>The sponge wiped a crumb off the rug.</summary>
        public bool CleanCrumb()
        {
            if (!IsAlive || !Cleanliness.RemoveCrumb()) return false;
            Raise(PetEvent.CrumbCleaned);
            return true;
        }

        public void Sleep()
        {
            if (IsAlive) Energy.FallAsleep();
        }

        public bool Wake() => IsAlive && Energy.TryWake();

        // ---------- presentation helpers ----------

        public PetMood Mood
        {
            get
            {
                if (!IsAlive) return PetMood.Dead;
                if (IsAsleep) return PetMood.Asleep;
                if (IsLosingHealth && State.health < 60f) return PetMood.Sick;
                PetNeed lowest = Needs[0];
                foreach (var n in Needs) if (n.Value < lowest.Value) lowest = n;
                if (lowest.Value < Config.lowNeedThreshold)
                {
                    if (lowest == Hunger) return PetMood.Hungry;
                    if (lowest == Energy) return PetMood.Tired;
                    if (lowest == Fun) return PetMood.Bored;
                    return PetMood.Dirty;
                }
                return lowest.Value >= 70f ? PetMood.Happy : PetMood.Content;
            }
        }
    }
}
