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
        [Tooltip("The rug's collider: the glove and the pear stay above it.")]
        [SerializeField] BoxCollider rug;

        [Header("Glove (before the habitat's scale)")]
        [Tooltip("The glove's origin is the middle of its palm, palm down, fingers forward.")]
        [SerializeField] Transform glove;
        [Tooltip("The hand model in the glove, posed palm down.")]
        [SerializeField] Transform gloveModel;
        [Tooltip("The tool models in the glove, in Tool order (none for the hand).")]
        [SerializeField] GameObject[] heldTools = new GameObject[4];
        [Tooltip("Tools carried on the upturned palm, in Tool order; the others are under the palm.")]
        [SerializeField] bool[] palmUp = { false, true, false, true };
        [Tooltip("Height of the glove above the rug, in Tool order.")]
        [SerializeField] float[] hover = { 0.02f, 0.03f, 0.035f, 0.03f };
        [Tooltip("Gap between the palm and Teto, in Tool order: the sponge sits in between.")]
        [SerializeField] float[] surfaceGap = { 0.004f, 0f, 0.027f, 0f };
        [Tooltip("The baguette's tip in the glove's space: brought to her mouth.")]
        [SerializeField] Vector3 baguetteTip = new Vector3(0f, 0.0175f, 0.11f);
        [Tooltip("Where the pear's base sits on the palm, in the glove's space.")]
        [SerializeField] Vector3 pearHold = new Vector3(0f, 0.004f, 0.01f);
        [SerializeField] float followSpeed = 25f;

        [Header("Touch (before the habitat's scale)")]
        [Tooltip("A finger ray passing this close to Teto's surface touches her.")]
        [SerializeField] float touchRadius = 0.025f;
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
        Vector3 target, lastTarget, glovePosition;
        Quaternion targetRotation = Quaternion.identity;
        Vector3 modelPosition;
        Quaternion modelRotation;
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

        void Awake()
        {
            modelPosition = gloveModel.localPosition;
            modelRotation = gloveModel.localRotation;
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
            // Palm up: the hand turned over around its fingers
            bool up = palmUp[(int)CurrentTool];
            gloveModel.SetLocalPositionAndRotation(
                up ? Vector3.Scale(modelPosition, new Vector3(-1f, -1f, 1f)) : modelPosition,
                up ? Quaternion.Euler(0f, 0f, 180f) * modelRotation : modelRotation);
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
            // She watches the glove coming, and looks back at the player once it touches her
            pet.LookTarget = pressing && !touchingPet ? glove : null;
        }

        /// <summary>
        /// Where the glove goes and how it is turned. On Teto (when the finger passes near her), the palm lies on her
        /// surface with the fingers pointing away, or the baguette's tip goes to her mouth. Elsewhere the glove
        /// hovers over the rug, palm down, fingers pointing away from the phone.
        /// </summary>
        void FindTarget(Vector2 screen)
        {
            var ray = arCamera.ScreenPointToRay(screen);
            var up = habitat.up;
            var contact = Vector3.zero;
            var normal = Vector3.up;
            touchingPet = CurrentTool != Tool.Pear && pet.IsVisible && lifecycle.Phase == LifePhase.Alive
                          && pet.Touch(ray, touchRadius * Scale, out contact, out normal);
            if (touchingPet)
            {
                if (CurrentTool == Tool.Baguette)
                {
                    var toMouth = Vector3.ProjectOnPlane(pet.Mouth - arCamera.transform.position, up);
                    targetRotation = Quaternion.LookRotation(toMouth.sqrMagnitude > 1e-6f ? toMouth : -normal, up);
                    target = pet.Mouth - targetRotation * baguetteTip * Scale;
                }
                else
                {
                    var fingers = Vector3.ProjectOnPlane(Away(contact), normal);
                    targetRotation = Quaternion.LookRotation(fingers.sqrMagnitude > 1e-6f ? fingers : up, normal);
                    target = contact + normal * surfaceGap[(int)CurrentTool] * Scale;
                }
                return;
            }
            var plane = new Plane(up, habitat.position);
            if (!plane.Raycast(ray, out float d)) return;
            // stay above the rug
            var local = habitat.InverseTransformPoint(ray.GetPoint(d));
            var half = rug.size * 0.5f - Vector3.one * 0.02f;
            local.x = Mathf.Clamp(local.x, rug.center.x - half.x, rug.center.x + half.x);
            local.z = Mathf.Clamp(local.z, rug.center.z - half.z, rug.center.z + half.z);
            local.y = hover[(int)CurrentTool];
            target = habitat.TransformPoint(local);
            targetRotation = Quaternion.LookRotation(Away(target), up);
        }

        /// <summary>Along the rug, from the phone toward a point.</summary>
        Vector3 Away(Vector3 point)
        {
            var away = Vector3.ProjectOnPlane(point - arCamera.transform.position, habitat.up);
            return away.sqrMagnitude > 1e-6f ? away : Vector3.ProjectOnPlane(arCamera.transform.up, habitat.up);
        }

        void BeginTouch()
        {
            trail.Clear();
            rubbed = 0f;
            lastTarget = target;
            glovePosition = target;
            glove.SetPositionAndRotation(target, targetRotation);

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
                    if (now >= toolBackAt && Vector3.Distance(glove.TransformPoint(baguetteTip), pet.Mouth) < feedRadius * Scale)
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
                        // under the sponge, on the rug
                        var under = glove.position - habitat.up * hover[(int)Tool.Sponge] * Scale;
                        var crumb = crumbs.Nearest(under, crumbRadius * Scale);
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

        Vector3 PearHoldPoint => glove.TransformPoint(pearHold);

        void UpdateGlove()
        {
            bool show = pressing;
            if (glove.gameObject.activeSelf != show) glove.gameObject.SetActive(show);
            if (!show) return;

            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            glovePosition = Vector3.Lerp(glovePosition, target, k);
            glove.rotation = Quaternion.Slerp(glove.rotation, targetRotation, k);
            // a tap pokes toward the palm
            poke = Mathf.MoveTowards(poke, 0f, Time.deltaTime * 5f);
            glove.position = glovePosition - glove.up * Mathf.Sin(poke * Mathf.PI) * 0.02f * Scale;
        }

        /// <summary>Whether a point (habitat space) is above the rug, keeping a margin from its edges.</summary>
        bool OnRug(Vector3 local, float margin)
        {
            var half = rug.size * 0.5f;
            return Mathf.Abs(local.x - rug.center.x) <= half.x - margin && Mathf.Abs(local.z - rug.center.z) <= half.z - margin
                   && local.y > -0.05f;
        }

        void OnPearLanded()
        {
            var local = habitat.InverseTransformPoint(pear.transform.position);
            // Lost off the rug: it vanishes, she doesn't leave the rug for it
            if (!OnRug(local, 0f))
            {
                pear.PopOut();
                return;
            }
            if (fetching || lifecycle.Phase != LifePhase.Alive || Sim.IsAsleep || pet.IsMoving) return;
            fetching = true;
            var from = pet.transform.localPosition;
            var to = new Vector3(local.x, from.y, local.z);
            var dir = to - from;
            // stop just in front of the pear, never off the rug
            if (dir.magnitude > 0.06f) to -= dir.normalized * 0.05f;
            else to = from;
            var half = rug.size * 0.5f - Vector3.one * 0.06f;
            to.x = Mathf.Clamp(to.x, rug.center.x - half.x, rug.center.x + half.x);
            to.z = Mathf.Clamp(to.z, rug.center.z - half.z, rug.center.z + half.z);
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
