using System;
using System.Collections.Generic;
using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Game
{
    public enum Tool { Hand, Baguette, Sponge, Pear }

    /// <summary>
    /// The player's hand in the scene: while a finger is down, a white glove follows it on the rug (or on Teto) and
    /// holds the current tool.
    /// Hand: tap Teto to pet her (or tap the box before birth). Baguette: bring it to her mouth.
    /// Sponge: rub her, or rub crumbs away. Pear: swipe to throw it; she hops to it.
    /// Touches are generous: a finger passing near Teto counts as touching her.
    /// </summary>
    public class PetInteraction : MonoBehaviour
    {
        [SerializeField] PetController controller;
        [SerializeField] PetLifecycle lifecycle;
        [SerializeField] PetView pet;
        [SerializeField] HabitatPlacement placement;
        [SerializeField] CrumbField crumbs;
        [SerializeField] PearToy pear;
        [SerializeField] Camera arCamera;
        [Tooltip("The rug's root: the glove moves on its plane.")]
        [SerializeField] Transform habitat;

        [Header("Glove")]
        [SerializeField] Transform glove;
        [Tooltip("The tool models in the glove, in Tool order (none for the hand).")]
        [SerializeField] GameObject[] heldTools = new GameObject[4];
        [Tooltip("Height of the glove above what it touches, before the habitat's scale.")]
        [SerializeField] float hover = 0.02f;
        [SerializeField] float followSpeed = 25f;

        [Header("Touch (before the habitat's scale)")]
        [Tooltip("A finger ray passing this close to Teto's body or head touches her.")]
        [SerializeField] float touchRadius = 0.07f;
        [SerializeField] float feedRadius = 0.06f;
        [SerializeField] float crumbRadius = 0.035f;
        [Tooltip("Sponge distance on Teto for one scrub stroke.")]
        [SerializeField] float strokeLength = 0.05f;

        [Header("Pear")]
        [SerializeField] float throwBoost = 1.2f;
        [SerializeField] float maxThrowSpeed = 1.5f;
        [Tooltip("Swipes slower than this just drop the pear.")]
        [SerializeField] float minThrowSpeed = 0.15f;

        public Tool CurrentTool { get; private set; } = Tool.Hand;
        public event Action<Tool> ToolChanged;

        /// <summary>Set by the UI while a panel is open or tracking is lost.</summary>
        public bool Blocked { get; set; }

        /// <summary>A crumb was wiped away (for effects).</summary>
        public event Action<Vector3> CrumbWiped;
        /// <summary>Fired at each sponge stroke on Teto (for effects).</summary>
        public event Action<Vector3> Scrubbed;
        public event Action<float> PearBounced;

        struct Sample { public Vector3 point; public float time; }
        readonly Queue<Sample> trail = new Queue<Sample>();

        bool pressing;
        bool touchingPet;
        Vector3 target, lastTarget;
        float rubbed;
        float toolBackAt;
        float poke;
        int placedFrame = -1;
        bool fetching;

        float Scale => habitat.lossyScale.y;
        PetSimulation Sim => controller.Sim;

        void OnEnable()
        {
            placement.Placed += OnPlaced;
            pear.Landed += OnPearLanded;
            pear.Bounced += OnPearBounced;
            controller.PetReplaced += OnPetReplaced;
        }

        void OnDisable()
        {
            placement.Placed -= OnPlaced;
            pear.Landed -= OnPearLanded;
            pear.Bounced -= OnPearBounced;
            controller.PetReplaced -= OnPetReplaced;
        }

        void Start()
        {
            glove.gameObject.SetActive(false);
            ShowHeldTool();
        }

        void OnPlaced() => placedFrame = Time.frameCount;

        void OnPearBounced(float speed) => PearBounced?.Invoke(speed);

        void OnPetReplaced()
        {
            fetching = false;
            pear.Hide();
        }

        public void SelectTool(Tool tool)
        {
            if (tool == CurrentTool) return;
            CurrentTool = tool;
            ShowHeldTool();
            ToolChanged?.Invoke(tool);
        }

        void ShowHeldTool()
        {
            for (int i = 0; i < heldTools.Length; i++)
                if (heldTools[i] != null) heldTools[i].SetActive(i == (int)CurrentTool && Time.time >= toolBackAt);
        }

        bool CanInteract => placement.IsPlaced && !Blocked && Time.frameCount != placedFrame && Time.frameCount != placedFrame + 1;

        void Update()
        {
            if (Time.time >= toolBackAt) ShowHeldTool();

            bool wasPressing = pressing;
            pressing = CanInteract && PointerInput.IsPressed;
            bool began = pressing && !wasPressing;
            bool ended = !pressing && wasPressing;

            if (pressing)
            {
                FindTarget(PointerInput.Position);
                if (began) BeginTouch();
                Drag();
            }
            if (ended) EndTouch();

            UpdateGlove();
            pet.LookTarget = pressing ? glove : null;
        }

        /// <summary>Where the finger points: on Teto when it passes near her, else on the rug's plane.</summary>
        void FindTarget(Vector2 screen)
        {
            var ray = arCamera.ScreenPointToRay(screen);
            touchingPet = false;
            if (pet.IsVisible && lifecycle.Phase == LifePhase.Alive)
            {
                float radius = touchRadius * Scale;
                foreach (var center in new[] { pet.HeadCenter, pet.BodyCenter })
                {
                    float along = Vector3.Dot(center - ray.origin, ray.direction);
                    var closest = ray.GetPoint(along);
                    if (along > 0f && (closest - center).sqrMagnitude < radius * radius)
                    {
                        touchingPet = true;
                        // in front of her, toward the camera
                        target = center - ray.direction * radius * 0.5f;
                        return;
                    }
                }
            }
            var plane = new Plane(habitat.up, habitat.position);
            if (plane.Raycast(ray, out float d)) target = ray.GetPoint(d) + habitat.up * hover * Scale;
        }

        void BeginTouch()
        {
            trail.Clear();
            rubbed = 0f;
            lastTarget = target;
            glove.position = target;

            if (lifecycle.Phase == LifePhase.Unborn)
            {
                var ray = arCamera.ScreenPointToRay(PointerInput.Position);
                if (Physics.Raycast(ray, out var hit, 10f) && lifecycle.IsBox(hit.collider)) lifecycle.TapBox();
                poke = 1f;
                return;
            }
            if (lifecycle.Phase != LifePhase.Alive) return;

            switch (CurrentTool)
            {
                case Tool.Hand:
                    poke = 1f;
                    if (touchingPet) Sim.Pet();
                    break;
                case Tool.Pear:
                    if (fetching) break;
                    pear.Hold(PearHoldPoint, glove.rotation);
                    break;
            }
        }

        void Drag()
        {
            float now = Time.time;
            trail.Enqueue(new Sample { point = target, time = now });
            while (trail.Count > 2 && now - trail.Peek().time > 0.12f) trail.Dequeue();

            float moved = Vector3.Distance(target, lastTarget);
            lastTarget = target;
            if (lifecycle.Phase != LifePhase.Alive) return;

            switch (CurrentTool)
            {
                case Tool.Baguette:
                    if (now >= toolBackAt && Vector3.Distance(glove.position, pet.Mouth) < feedRadius * Scale)
                    {
                        bool ate = Sim.Feed();
                        toolBackAt = now + (ate ? 1.2f : 1f);
                        ShowHeldTool();
                    }
                    break;
                case Tool.Sponge:
                    if (touchingPet)
                    {
                        rubbed += moved;
                        if (rubbed >= strokeLength * Scale)
                        {
                            rubbed = 0f;
                            Sim.Scrub();
                            Scrubbed?.Invoke(glove.position);
                        }
                    }
                    else
                    {
                        var crumb = crumbs.Nearest(glove.position, crumbRadius * Scale);
                        if (crumb != null && Sim.CleanCrumb())
                        {
                            CrumbWiped?.Invoke(crumb.position);
                            crumbs.Remove(crumb);
                        }
                    }
                    break;
                case Tool.Pear:
                    if (pear.State == PearToy.PearState.Held) pear.Hold(PearHoldPoint, glove.rotation);
                    break;
            }
        }

        void EndTouch()
        {
            if (pear.State != PearToy.PearState.Held) return;
            // Throw with the swipe's speed along the rug
            var first = trail.Count > 0 ? trail.Peek() : new Sample { point = target, time = Time.time };
            float dt = Mathf.Max(0.02f, Time.time - first.time);
            var velocity = Vector3.ProjectOnPlane((target - first.point) / dt, habitat.up);
            float speed = velocity.magnitude / Scale;
            if (speed < minThrowSpeed) velocity = Vector3.zero;
            else velocity = velocity.normalized * Mathf.Min(speed * throwBoost, maxThrowSpeed) * Scale;
            pear.Throw(velocity + habitat.up * (0.4f + 0.3f * velocity.magnitude / Scale) * Scale);
        }

        Vector3 PearHoldPoint => glove.position - habitat.up * 0.01f * Scale + glove.forward * 0.03f * Scale;

        void UpdateGlove()
        {
            bool show = pressing;
            if (glove.gameObject.activeSelf != show) glove.gameObject.SetActive(show);
            if (!show) return;

            poke = Mathf.MoveTowards(poke, 0f, Time.deltaTime * 5f);
            var dip = -habitat.up * Mathf.Sin(poke * Mathf.PI) * 0.02f * Scale;
            glove.position = Vector3.Lerp(glove.position, target, 1f - Mathf.Exp(-followSpeed * Time.deltaTime)) + dip;

            // Fingers point away from the camera, palm down
            var away = Vector3.ProjectOnPlane(glove.position - arCamera.transform.position, habitat.up);
            if (away.sqrMagnitude > 1e-6f) glove.rotation = Quaternion.LookRotation(away, habitat.up);
        }

        void OnPearLanded()
        {
            if (fetching || lifecycle.Phase != LifePhase.Alive || Sim.IsAsleep || pet.IsMoving) return;
            fetching = true;
            var local = habitat.InverseTransformPoint(pear.transform.position);
            var from = pet.transform.localPosition;
            var to = new Vector3(local.x, from.y, local.z);
            var dir = to - from;
            // stop just in front of the pear
            if (dir.magnitude > 0.06f) to -= dir.normalized * 0.05f;
            else to = from;
            pet.MoveTo(to, () =>
            {
                pear.PopOut();
                Sim.Play();
                Invoke(nameof(ReturnHome), 1.6f);
            });
        }

        void ReturnHome()
        {
            fetching = false;
            if (lifecycle.Phase == LifePhase.Alive && !Sim.IsAsleep) pet.GoHome();
        }
    }
}
