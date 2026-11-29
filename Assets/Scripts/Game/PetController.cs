using System;
using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Game
{
    /// <summary>
    /// Owns the simulation and its save. Loads on Awake and simulates the time the app was closed,
    /// advances the simulation every frame, autosaves, and saves when the app is paused or closed.
    /// The rest of the game reads the state from here and listens to <see cref="PetEventRaised"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PetController : MonoBehaviour
    {
        [SerializeField] PetConfig config;
        [SerializeField, Min(1)] float autosaveSeconds = 10f;

        [Header("Debug")]
        [Tooltip("Simulation speed. 1 is real time.")]
        [Min(0)] public float timeScale = 1f;

        public PetConfig Config => config;
        public PetSimulation Sim { get; private set; }
        public SaveData Data { get; private set; }

        /// <summary>Seconds simulated on load for the time the app was closed.</summary>
        public double OfflineSeconds { get; private set; }

        /// <summary>A one-shot simulation event, for feedback (sounds, particles, expressions).</summary>
        public event Action<PetEvent> PetEventRaised;

        /// <summary>A new pet replaced the old one (after a death). Views must read the state again.</summary>
        public event Action PetReplaced;

        /// <summary>Raised before writing the save, so scene objects (crumbs) can store their state.</summary>
        public event Action<SaveData> Saving;

        float autosaveTimer;

        void Awake()
        {
            Data = SaveSystem.Load() ?? new SaveData();
            Bind(Data.pet);
            if (Sim.IsAlive)
            {
                OfflineSeconds = Math.Max(0, SaveSystem.NowUnixSeconds - Data.savedUnixSeconds);
                Sim.Advance(OfflineSeconds, DateTime.Now);
            }
        }

        void Bind(PetState state)
        {
            if (Sim != null) Sim.EventRaised -= Forward;
            Sim = new PetSimulation(config, state);
            Sim.EventRaised += Forward;
        }

        void Forward(PetEvent e)
        {
            PetEventRaised?.Invoke(e);
            if (e is PetEvent.Died or PetEvent.Born) Save(); // lifecycle changes are saved at once
        }

        void Update()
        {
            Sim.Advance(Time.unscaledDeltaTime * timeScale, DateTime.Now);
            autosaveTimer += Time.unscaledDeltaTime;
            if (autosaveTimer >= autosaveSeconds) Save();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        void OnApplicationQuit() => Save();

        public void Save()
        {
            autosaveTimer = 0f;
            if (Sim.State.stage == LifeStage.Unborn) return; // nothing to keep before birth
            Saving?.Invoke(Data);
            SaveSystem.Save(Data);
        }

        /// <summary>Birth: names the pet and starts its life.</summary>
        public void Hatch(string petName)
        {
            Sim.Hatch(petName, SaveSystem.NowUnixSeconds);
        }

        /// <summary>After a death: deletes the save and starts over with an unborn pet.</summary>
        public void StartOver()
        {
            SaveSystem.Delete();
            Data = new SaveData();
            Bind(Data.pet);
            PetReplaced?.Invoke();
        }

        /// <summary>Debug: simulates hours at once, as if they had passed before now.</summary>
        public void SkipHours(float hours)
        {
            Sim.Advance(hours * 3600.0, DateTime.Now);
            Save();
        }

        /// <summary>Debug: every need drops to a low value, to show the sad faces and the health loss.</summary>
        public void SetNeedsLow()
        {
            Sim.SetNeeds(config.lowNeedThreshold - 15f);
            Save();
        }

        /// <summary>Debug: dies at once (of hunger), to show the death screen.</summary>
        public void Kill() => Sim.Kill(DeathCause.Starved, DateTime.Now);
    }
}
