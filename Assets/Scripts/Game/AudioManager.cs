using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Game
{
    /// <summary>
    /// Music and sound effects. Listens to the simulation and the scene like the views do.
    /// Teto's sounds come from a 3D source on her (louder when the phone is close); UI sounds are 2D.
    /// The day loop plays while she is awake, the night loop while she sleeps, nothing once she is dead.
    /// Music and effect volumes are player settings (saved in PlayerPrefs).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [SerializeField] PetController controller;
        [SerializeField] PetLifecycle lifecycle;
        [SerializeField] PetInteraction interaction;

        [Header("Sources")]
        [SerializeField] AudioSource musicA;
        [SerializeField] AudioSource musicB;
        [SerializeField] AudioSource ui;
        [Tooltip("3D source on Teto.")]
        [SerializeField] AudioSource pet;
        [Tooltip("3D source on the box.")]
        [SerializeField] AudioSource box;
        [Tooltip("3D source on the pear.")]
        [SerializeField] AudioSource pear;

        [Header("Music")]
        [SerializeField] AudioClip dayMusic;
        [SerializeField] AudioClip nightMusic;
        [SerializeField] float musicLevel = 0.5f;
        [SerializeField] float crossfadeSeconds = 2f;

        [Header("Effects")]
        [SerializeField] AudioClip click;
        [SerializeField] AudioClip squeak;
        [SerializeField] AudioClip nom;
        [SerializeField] AudioClip snore;
        [SerializeField] AudioClip[] scrubs;
        [SerializeField] AudioClip bounce;
        [SerializeField] AudioClip boxTap;
        [SerializeField] AudioClip fanfare;
        [SerializeField] AudioClip whine;
        [SerializeField] AudioClip deathMelody;
        [SerializeField] AudioClip sparkle;
        [Tooltip("Seconds between whines while a need is low.")]
        [SerializeField] float whineInterval = 40f;
        [Tooltip("Seconds between snores while asleep.")]
        [SerializeField] float snoreInterval = 4.5f;

        const string MusicKey = "musicVolume", SfxKey = "sfxVolume";

        public float MusicVolume
        {
            get => PlayerPrefs.GetFloat(MusicKey, 0.8f);
            set { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); ApplyVolumes(); }
        }

        public float SfxVolume
        {
            get => PlayerPrefs.GetFloat(SfxKey, 1f);
            set { PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); ApplyVolumes(); }
        }

        AudioSource currentMusic;
        float fade = 1f;
        AudioClip wantedMusic;
        float nextWhine, nextSnore;

        void OnEnable()
        {
            controller.PetEventRaised += OnPetEvent;
            lifecycle.BoxTapped += OnBoxTapped;
            interaction.PearBounced += OnPearBounced;
            interaction.CrumbWiped += OnCrumbWiped;
        }

        void OnDisable()
        {
            controller.PetEventRaised -= OnPetEvent;
            lifecycle.BoxTapped -= OnBoxTapped;
            interaction.PearBounced -= OnPearBounced;
            interaction.CrumbWiped -= OnCrumbWiped;
        }

        void Start()
        {
            currentMusic = musicA;
            ApplyVolumes();
            nextWhine = Time.time + whineInterval * 0.5f;
        }

        void ApplyVolumes()
        {
            float sfx = SfxVolume;
            ui.volume = pet.volume = box.volume = pear.volume = sfx;
        }

        public void Click() => ui.PlayOneShot(click, 0.7f);

        void OnBoxTapped() => box.PlayOneShot(boxTap);

        void OnPearBounced(float speed)
        {
            float v = Mathf.Clamp01(speed / Mathf.Max(0.01f, pear.transform.lossyScale.y) / 1.5f);
            if (v > 0.08f) pear.PlayOneShot(bounce, v);
        }

        void OnCrumbWiped(Vector3 _) => pet.PlayOneShot(sparkle, 0.6f);

        void OnPetEvent(PetEvent e)
        {
            pet.pitch = 1f;
            switch (e)
            {
                case PetEvent.Born: ui.PlayOneShot(fanfare, 0.8f); pet.PlayOneShot(squeak); break;
                case PetEvent.Petted: pet.pitch = Random.Range(0.92f, 1.1f); pet.PlayOneShot(squeak); break;
                case PetEvent.Ate: pet.PlayOneShot(nom); break;
                case PetEvent.Stuffed:
                case PetEvent.RefusedFood:
                case PetEvent.WokeGrumpy: pet.PlayOneShot(whine, 0.8f); break;
                case PetEvent.WokeUp:
                case PetEvent.Played: pet.pitch = 1.15f; pet.PlayOneShot(squeak); break;
                case PetEvent.CantWake: pet.PlayOneShot(snore); break;
                case PetEvent.Scrubbed:
                    if (scrubs.Length > 0) pet.PlayOneShot(scrubs[Random.Range(0, scrubs.Length)], 0.8f);
                    break;
                case PetEvent.Died: ui.PlayOneShot(deathMelody); break;
            }
        }

        void Update()
        {
            var sim = controller.Sim;
            bool alive = sim.IsAlive;
            bool asleep = alive && sim.IsAsleep;

            // Snores while asleep, whines when a need is low
            if (asleep && Time.time >= nextSnore)
            {
                pet.pitch = 1f;
                pet.PlayOneShot(snore, 0.7f);
                nextSnore = Time.time + snoreInterval;
            }
            if (alive && !asleep && sim.Mood is PetMood.Hungry or PetMood.Tired or PetMood.Bored or PetMood.Dirty or PetMood.Sick)
            {
                if (Time.time >= nextWhine)
                {
                    pet.pitch = 1f;
                    pet.PlayOneShot(whine, 0.6f);
                    nextWhine = Time.time + whineInterval;
                }
            }
            else nextWhine = Mathf.Max(nextWhine, Time.time + 5f);

            UpdateMusic(sim.State.stage == LifeStage.Dead ? null : asleep ? nightMusic : dayMusic);
        }

        /// <summary>Crossfades between the two music sources when the wanted loop changes.</summary>
        void UpdateMusic(AudioClip wanted)
        {
            var other = currentMusic == musicA ? musicB : musicA;
            if (wanted != wantedMusic)
            {
                wantedMusic = wanted;
                (currentMusic, other) = (other, currentMusic);
                currentMusic.clip = wanted;
                if (wanted != null) currentMusic.Play();
                fade = 0f;
            }
            fade = Mathf.MoveTowards(fade, 1f, Time.deltaTime / crossfadeSeconds);
            float level = musicLevel * MusicVolume;
            currentMusic.volume = level * fade;
            other.volume = level * (1f - fade);
            if (fade >= 1f && other.isPlaying) other.Stop();
        }
    }
}
