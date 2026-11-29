using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Game
{
    /// <summary>
    /// Particles for the game's events: hearts when petted, bread crumbs when eating, stars when playing,
    /// soap bubbles when scrubbing, sparkles when a crumb is wiped, confetti at birth, and Zzz while asleep.
    /// The systems live in the habitat (they scale with it) and simulate in world space.
    /// </summary>
    public class PetEffects : MonoBehaviour
    {
        [SerializeField] PetController controller;
        [SerializeField] PetView pet;
        [SerializeField] PetInteraction interaction;
        [SerializeField] ParticleSystem hearts;
        [SerializeField] ParticleSystem bubbles;
        [SerializeField] ParticleSystem zzz;
        [SerializeField] ParticleSystem confetti;
        [SerializeField] ParticleSystem sparkles;
        [SerializeField] ParticleSystem crumbs;
        [SerializeField] float zzzInterval = 1.4f;

        float nextZ;

        void OnEnable()
        {
            controller.PetEventRaised += OnPetEvent;
            interaction.Scrubbed += OnScrubbed;
            interaction.CrumbWiped += OnCrumbWiped;
        }

        void OnDisable()
        {
            controller.PetEventRaised -= OnPetEvent;
            interaction.Scrubbed -= OnScrubbed;
            interaction.CrumbWiped -= OnCrumbWiped;
        }

        float Scale => pet.transform.lossyScale.y;
        Vector3 AboveHead => pet.HeadCenter + Vector3.up * 0.07f * Scale;

        static void Emit(ParticleSystem system, Vector3 position, int count)
        {
            var p = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = true };
            system.Emit(p, count);
        }

        void OnPetEvent(PetEvent e)
        {
            switch (e)
            {
                case PetEvent.Born:
                    Emit(confetti, pet.BodyCenter, 60);
                    Emit(hearts, AboveHead, 6);
                    break;
                case PetEvent.Petted: Emit(hearts, AboveHead, 3); break;
                case PetEvent.Ate: Emit(crumbs, pet.Mouth, 10); break;
                case PetEvent.Played: Emit(sparkles, AboveHead, 8); break;
                case PetEvent.WokeUp: Emit(sparkles, AboveHead, 4); break;
            }
        }

        void OnScrubbed(Vector3 position) => Emit(bubbles, position, 5);

        void OnCrumbWiped(Vector3 position)
        {
            Emit(sparkles, position, 4);
            Emit(bubbles, position, 2);
        }

        void Update()
        {
            var sim = controller.Sim;
            if (sim.IsAlive && sim.IsAsleep && pet.IsInBed && Time.time >= nextZ)
            {
                Emit(zzz, pet.HeadCenter + Vector3.up * 0.04f * Scale, 1);
                nextZ = Time.time + zzzInterval;
            }
        }
    }
}
