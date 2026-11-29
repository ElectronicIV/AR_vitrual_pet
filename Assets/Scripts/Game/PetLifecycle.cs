using System;
using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Game
{
    public enum LifePhase { Unborn, Naming, Alive, Dead }

    /// <summary>
    /// Birth and death in the scene. Before birth a delivery box sits on the rug: each tap shakes it, the third
    /// opens its flaps and asks for a name; naming hatches the pet, she pops out and the box shrinks away.
    /// Death is permanent: the dead pet stays (her pose is in <see cref="PetView"/>) until the player adopts
    /// a new one, which deletes the save and brings the box back.
    /// </summary>
    public class PetLifecycle : MonoBehaviour
    {
        [SerializeField] PetController controller;
        [SerializeField] PetView pet;
        [SerializeField] Transform box;
        [SerializeField] Transform flapLeft;
        [SerializeField] Transform flapRight;
        [SerializeField, Min(1)] int tapsToOpen = 3;
        [SerializeField] float flapOpenAngle = 125f;
        [SerializeField] float flapSpeed = 3f;

        public LifePhase Phase { get; private set; }

        public event Action<LifePhase> PhaseChanged;
        public event Action BoxTapped;
        public event Action BoxOpened;

        int taps;
        float wobbleStart = -10f;
        float flapsOpen;
        float leaveStart = -1f;
        Quaternion flapLeftRest, flapRightRest;
        Vector3 boxScale;
        Quaternion boxRotation;

        void Awake()
        {
            flapLeftRest = flapLeft.localRotation;
            flapRightRest = flapRight.localRotation;
            boxScale = box.localScale;
            boxRotation = box.localRotation;
        }

        void OnEnable()
        {
            controller.PetEventRaised += OnPetEvent;
            controller.PetReplaced += OnPetReplaced;
        }

        void OnDisable()
        {
            controller.PetEventRaised -= OnPetEvent;
            controller.PetReplaced -= OnPetReplaced;
        }

        void Start() => Refresh();

        /// <summary>Shows the scene for the saved stage: box before birth, the pet after.</summary>
        void Refresh()
        {
            var stage = controller.Sim.State.stage;
            taps = 0;
            flapsOpen = 0f;
            leaveStart = -1f;
            box.localScale = boxScale;
            box.gameObject.SetActive(stage == LifeStage.Unborn);
            pet.SetVisible(stage != LifeStage.Unborn);
            SetPhase(stage switch
            {
                LifeStage.Alive => LifePhase.Alive,
                LifeStage.Dead => LifePhase.Dead,
                _ => LifePhase.Unborn,
            });
        }

        void SetPhase(LifePhase phase)
        {
            if (phase == Phase && phase != LifePhase.Unborn) return;
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        void OnPetEvent(PetEvent e)
        {
            if (e == PetEvent.Died) SetPhase(LifePhase.Dead);
        }

        void OnPetReplaced()
        {
            pet.ResetView();
            Refresh();
        }

        public bool IsBox(Collider c) => c != null && c.transform.IsChildOf(box);

        public void TapBox()
        {
            if (Phase != LifePhase.Unborn) return;
            taps++;
            wobbleStart = Time.time;
            BoxTapped?.Invoke();
            if (taps < tapsToOpen) return;
            BoxOpened?.Invoke();
            SetPhase(LifePhase.Naming);
        }

        /// <summary>Names and hatches the pet: she pops out of the box.</summary>
        public void Hatch(string petName)
        {
            if (Phase != LifePhase.Naming) return;
            pet.ResetView();
            pet.SetVisible(true);
            controller.Hatch(petName);
            leaveStart = Time.time + 0.8f;
            SetPhase(LifePhase.Alive);
        }

        /// <summary>After a death: a new pet in a new box.</summary>
        public void AdoptNew() => controller.StartOver();

        void Update()
        {
            if (!box.gameObject.activeSelf) return;

            // A shake per tap: tilt back and forth and squash
            float t = Time.time - wobbleStart;
            float wobble = t < 0.6f ? Mathf.Sin(t * 40f) * 8f * (1f - t / 0.6f) : 0f;
            float squash = t < 0.3f ? Mathf.Sin(t / 0.3f * Mathf.PI) * 0.08f : 0f;
            box.localRotation = boxRotation * Quaternion.Euler(0f, 0f, wobble);

            float open = Phase is LifePhase.Naming or LifePhase.Alive ? 1f : 0f;
            flapsOpen = Mathf.MoveTowards(flapsOpen, open, flapSpeed * Time.deltaTime);
            float angle = flapOpenAngle * Mathf.SmoothStep(0f, 1f, flapsOpen);
            // The flaps hinge on the box's long edges and fold outward
            flapLeft.localRotation = flapLeftRest * Quaternion.Euler(0f, 0f, -angle);
            flapRight.localRotation = flapRightRest * Quaternion.Euler(0f, 0f, angle);

            float shrink = 1f;
            if (leaveStart >= 0f && Time.time > leaveStart)
            {
                shrink = 1f - Mathf.Clamp01((Time.time - leaveStart) / 0.5f);
                if (shrink <= 0f)
                {
                    box.gameObject.SetActive(false);
                    leaveStart = -1f;
                    return;
                }
            }
            box.localScale = new Vector3(boxScale.x * (1f + squash), boxScale.y * (1f - squash), boxScale.z * (1f + squash)) * shrink;
        }
    }
}
