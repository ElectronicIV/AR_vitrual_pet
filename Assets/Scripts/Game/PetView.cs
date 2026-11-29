using System;
using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Game
{
    /// <summary>
    /// Shows the simulation on the plush, which has no skeleton: everything is procedural.
    /// Breathing (squash and stretch), hops, a head shake, looking at the phone (or the glove), expressions,
    /// hopping to a spot on the rug (her bed when asleep, the pear when fetching), lying in bed, the death pose
    /// with its halo, and a dirt tint when she is dirty.
    /// The model's origin is at its feet, so scaling keeps her on the rug; the head is a separate child with its
    /// pivot at the neck. Positions are in the habitat's local space.
    /// Reads the simulation only; never changes it.
    /// </summary>
    public class PetView : MonoBehaviour
    {
        [SerializeField] PetController controller;
        [SerializeField] PetFace face;
        [Tooltip("The animated plush (child of this object, origin at its feet).")]
        [SerializeField] Transform model;
        [Tooltip("The head (child of the model, pivot at the neck).")]
        [SerializeField] Transform head;
        [SerializeField] Renderer contactShadow;
        [Tooltip("Floats above her head once she is dead.")]
        [SerializeField] Transform halo;
        [Tooltip("Where she lies in bed: forward points to the pillow.")]
        [SerializeField] Transform bedSpot;

        [Header("Breathing")]
        [SerializeField] float breathPeriod = 3f;
        [SerializeField] float breathAmount = 0.015f;
        [SerializeField] float sleepBreathPeriod = 4.5f;
        [SerializeField] float sleepBreathAmount = 0.03f;

        [Header("Squash spring")]
        [SerializeField] float stiffness = 220f;
        [Tooltip("About 18 settles after one wobble; lower values jiggle longer.")]
        [SerializeField] float damping = 18f;

        [Header("Touch shape")]
        [Tooltip("Her head, as an ellipsoid in the head's space: center and half sizes.")]
        [SerializeField] Vector3 headShapeCenter = new Vector3(0f, 0.03f, -0.003f);
        [SerializeField] Vector3 headShapeSize = new Vector3(0.042f, 0.033f, 0.03f);
        [Tooltip("Her body, as an ellipsoid in the model's space.")]
        [SerializeField] Vector3 bodyShapeCenter = new Vector3(0f, 0.024f, 0f);
        [SerializeField] Vector3 bodyShapeSize = new Vector3(0.035f, 0.024f, 0.03f);
        [Tooltip("How far a touch on her head slides toward its top: pats land on top of her head.")]
        [SerializeField] float headTopBias = 0.8f;

        [Header("Hops")]
        [SerializeField] float hopHeight = 0.03f;
        [SerializeField] float hopDuration = 0.35f;
        [Tooltip("Longest distance covered by one hop when moving, before the habitat's scale.")]
        [SerializeField] float hopStep = 0.06f;

        [Header("Gaze")]
        [Tooltip("How far her body turns from its resting direction toward the phone, in degrees.")]
        [SerializeField] float maxTurn = 50f;
        [Tooltip("How far her head turns on top of the body, in degrees.")]
        [SerializeField] float maxHeadTurn = 35f;
        [SerializeField] float turnSpeed = 2.5f;
        [SerializeField] float headTurnSpeed = 7f;
        [Tooltip("Tilting the head back to look up at a phone held above her, in degrees.")]
        [SerializeField] float maxLookUp = 35f;
        [Tooltip("Share of the phone's elevation the head follows.")]
        [SerializeField] float lookUpShare = 0.7f;
        [Tooltip("Leaning the body back to look up, in degrees.")]
        [SerializeField] float maxLeanBack = 10f;
        [Tooltip("Head tilt to the side while looking at the phone, in degrees: curious.")]
        [SerializeField] float curiousTilt = 6f;
        [Tooltip("Closer than this to her head (before the habitat's scale), the phone surprises her.")]
        [SerializeField] float closeDistance = 0.12f;

        [Header("Poses")]
        [SerializeField] float poseSpeed = 4f;
        [Tooltip("Lift of the body while lying on her side (dead), before the habitat's scale.")]
        [SerializeField] float sideLift = 0.05f;
        [Tooltip("Lift of the body while lying on her back (in bed), before the habitat's scale.")]
        [SerializeField] float backLift = 0.03f;

        [Header("Dirt")]
        [SerializeField] Color dirtTint = new Color(0.72f, 0.62f, 0.5f);
        [Tooltip("Cleanliness under which the dirt starts to show.")]
        [SerializeField] float dirtStartsAt = 60f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Quaternion LyingOnBack = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        static readonly Quaternion LyingOnSide = Quaternion.Euler(0f, 0f, 90f);

        /// <summary>Something to look at instead of the phone (the glove), while it is active.</summary>
        public Transform LookTarget { get; set; }

        public bool IsMoving { get; private set; }
        public bool IsInBed { get; private set; }
        public Vector3 HomePosition => homePosition;

        /// <summary>Middle of her body, in world space: for touches.</summary>
        public Vector3 BodyCenter => model.TransformPoint(0f, 0.025f, 0f);
        /// <summary>Middle of her head, in world space: for touches.</summary>
        public Vector3 HeadCenter => head.TransformPoint(0f, 0.05f, 0f);
        /// <summary>Her mouth, in world space: for feeding.</summary>
        public Vector3 Mouth => head.TransformPoint(0f, 0.02f, 0.03f);
        public bool IsVisible => model.gameObject.activeSelf;

        Camera arCamera;
        MaterialPropertyBlock block;
        Color shadowColor;
        Vector3 shadowScale;
        Renderer[] plushRenderers;
        Color[][] plushColors;
        float shownDirt = -1f;

        Vector3 homePosition;
        Quaternion homeRotation;

        float squash, squashVelocity;
        float hopStart = -10f;
        int hopsLeft;
        float shakeStart = -10f;
        float yaw, headYaw, headPitch, headTilt, lean;
        Quaternion headRest, pose = Quaternion.identity;
        float poseLift;
        PetMood shownMood = (PetMood)(-1);
        bool greeted;
        float nextSurprise;

        Vector3 moveFrom, moveTo;
        float moveStart;
        int moveHops;
        Action arrived;
        float height;

        void Awake()
        {
            arCamera = Camera.main;
            block = new MaterialPropertyBlock();
            headRest = head.localRotation;
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            shadowColor = contactShadow.sharedMaterial.GetColor(BaseColor);
            shadowScale = contactShadow.transform.localScale;
            plushRenderers = model.GetComponentsInChildren<Renderer>();
            plushColors = new Color[plushRenderers.Length][];
            for (int r = 0; r < plushRenderers.Length; r++)
            {
                var mats = plushRenderers[r].sharedMaterials;
                plushColors[r] = new Color[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                    plushColors[r][m] = mats[m] != null && mats[m].HasProperty(BaseColor) ? mats[m].GetColor(BaseColor) : Color.white;
            }
            halo.gameObject.SetActive(false);
        }

        void OnEnable()
        {

            controller.PetEventRaised += OnPetEvent;
            controller.PetReplaced += ResetView;
        }

        void OnDisable()
        {
            controller.PetEventRaised -= OnPetEvent;
            controller.PetReplaced -= ResetView;
        }

        PetSimulation Sim => controller.Sim;

        /// <summary>Hides or shows the plush (hidden in the box before birth).</summary>
        public void SetVisible(bool visible)
        {
            model.gameObject.SetActive(visible);
            contactShadow.gameObject.SetActive(visible);
        }

        /// <summary>Back home, standing, no halo: for a new pet.</summary>
        public void ResetView()
        {
            IsMoving = false;
            IsInBed = false;
            arrived = null;
            transform.SetLocalPositionAndRotation(homePosition, homeRotation);
            pose = Quaternion.identity;
            poseLift = 0f;
            halo.gameObject.SetActive(false);
            shownMood = (PetMood)(-1);
            face.StopReaction();
        }

        void OnPetEvent(PetEvent e)
        {
            switch (e)
            {
                case PetEvent.Born:
                    face.React(EyeShape.Love, MouthShape.Open, 2.5f);
                    Hop(3);
                    break;
                case PetEvent.Petted:
                    face.React(Sim.IsAsleep ? EyeShape.Closed : EyeShape.Happy, MouthShape.Cat, 1.5f);
                    Squash(-0.07f);
                    break;
                case PetEvent.Ate:
                    face.React(EyeShape.Happy, MouthShape.Chew, 1.3f, MouthShape.Open);
                    Squash(-0.06f);
                    break;
                case PetEvent.Stuffed:
                    face.React(EyeShape.Closed, MouthShape.Wavy, 2f);
                    Squash(0.08f);
                    break;
                case PetEvent.RefusedFood:
                    face.React(EyeShape.Closed, MouthShape.Frown, 1.5f);
                    Shake();
                    break;
                case PetEvent.WokeUp:
                    face.React(EyeShape.Normal, MouthShape.O, 1f);
                    break;
                case PetEvent.WokeGrumpy:
                    face.React(EyeShape.Tired, MouthShape.Frown, 2.5f);
                    Shake();
                    break;
                case PetEvent.CantWake:
                    face.React(EyeShape.Closed, MouthShape.Wavy, 1.5f);
                    Squash(-0.05f);
                    break;
                case PetEvent.Played:
                    face.React(EyeShape.Happy, MouthShape.Open, 1.5f);
                    Hop(2);
                    break;
                case PetEvent.Scrubbed:
                    // no squash: strokes come fast and would make her jiggle
                    face.React(EyeShape.Closed, MouthShape.Smile, 1f);
                    break;
                case PetEvent.Died:
                    face.StopReaction();
                    break;
            }
        }

        public void Squash(float amount) => squashVelocity += amount * 12f;

        public void Hop(int count)
        {
            if (IsMoving) return;
            hopsLeft = count - 1;
            hopStart = Time.time;
        }

        public void Shake() => shakeStart = Time.time;

        /// <summary>Hops to a point on the rug (habitat space), then calls back.</summary>
        public void MoveTo(Vector3 localTarget, Action onArrived = null)
        {
            moveFrom = transform.localPosition;
            moveTo = localTarget;
            var flat = moveTo - moveFrom;
            flat.y = 0f;
            moveHops = Mathf.Max(1, Mathf.CeilToInt(flat.magnitude / hopStep));
            moveStart = Time.time;
            arrived = onArrived;
            IsMoving = true;
            IsInBed = false;
            hopStart = -10f;
        }

        public void GoHome(Action onArrived = null) => MoveTo(homePosition, onArrived);

        /// <summary>
        /// Whether a ray passes within reach (world units) of her head or body, and where it touches her: the point
        /// on her surface (where the ray meets it, or the nearest point when it passes by) and the surface's normal.
        /// </summary>
        public bool Touch(Ray ray, float reach, out Vector3 contact, out Vector3 normal) =>
            TouchPart(head, headShapeCenter, headShapeSize, headTopBias, ray, reach, out contact, out normal)
            || TouchPart(model, bodyShapeCenter, bodyShapeSize, 0f, ray, reach, out contact, out normal);

        static bool TouchPart(Transform part, Vector3 center, Vector3 size, float topBias, Ray ray, float reach,
                              out Vector3 contact, out Vector3 normal)
        {
            contact = normal = Vector3.zero;
            var origin = part.InverseTransformPoint(ray.origin) - center;
            var dir = part.InverseTransformVector(ray.direction);
            // Within reach: the ray meets the ellipsoid grown by the reach (scaled to a unit sphere)
            var grown = size + Vector3.one * reach / part.lossyScale.y;
            var o = Divide(origin, grown);
            var d = Divide(dir, grown);
            float t = -Vector3.Dot(o, d) / d.sqrMagnitude;
            if (t <= 0f || (o + d * t).sqrMagnitude > 1f) return false;

            // On her surface, in the space where the ellipsoid is a unit sphere
            o = Divide(origin, size);
            d = Divide(dir, size);
            float a = d.sqrMagnitude, b = 2f * Vector3.Dot(o, d), c = o.sqrMagnitude - 1f;
            float disc = b * b - 4f * a * c;
            var u = disc >= 0f ? o + d * ((-b - Mathf.Sqrt(disc)) / (2f * a)) : (o + d * (-Vector3.Dot(o, d) / a)).normalized;
            if (topBias > 0f)
                u = (u + Divide(part.InverseTransformDirection(Vector3.up), size).normalized * topBias).normalized;

            contact = part.TransformPoint(center + Vector3.Scale(u, size));
            normal = part.TransformDirection(Divide(u, size)).normalized;
            return true;
        }

        static Vector3 Divide(Vector3 v, Vector3 by) => new Vector3(v.x / by.x, v.y / by.y, v.z / by.z);

        void Update()
        {
            if (!model.gameObject.activeSelf) return;
            float dt = Time.deltaTime;
            var stage = Sim.State.stage;
            bool dead = stage == LifeStage.Dead;
            bool asleep = Sim.IsAlive && Sim.IsAsleep;

            UpdateMood();
            UpdateBed(asleep, dead);

            // Hopping in place (reactions) or across the rug
            height = 0f;
            if (IsMoving) UpdateMove();
            else UpdateHopInPlace();

            squashVelocity += (-stiffness * squash - damping * squashVelocity) * dt;
            squash += squashVelocity * dt;
            float breath = dead ? 0f : Mathf.Sin(Time.time * 2f * Mathf.PI / (asleep ? sleepBreathPeriod : breathPeriod))
                                       * (asleep ? sleepBreathAmount : breathAmount);
            float stretch = Mathf.Clamp(squash + breath, -0.4f, 0.4f);
            model.localScale = new Vector3(1f - stretch * 0.5f, 1f + stretch, 1f - stretch * 0.5f);

            UpdateGaze(dt, !dead && !asleep && !IsMoving);
            if (!dead && !asleep) CheckPhoneClose();
            // The first time she is on screen after a launch or a birth, she greets the player
            if (!greeted && plushRenderers[0].isVisible && stage == LifeStage.Alive)
            {
                greeted = true;
                if (!asleep && !face.IsReacting)
                {
                    face.React(EyeShape.Happy, MouthShape.Open, 1.5f);
                    Hop(2);
                }
            }
            UpdatePose(dt, dead);

            float shakeT = Time.time - shakeStart;
            float shake = shakeT < 1f ? Mathf.Sin(shakeT * 30f) * 20f * (1f - shakeT) : 0f;
            model.localPosition = new Vector3(0f, height + poseLift, 0f);
            model.localRotation = pose * Quaternion.Euler(-lean, yaw, 0f);
            head.localRotation = headRest * Quaternion.Euler(-headPitch, headYaw + shake, -headTilt);

            UpdateHalo(dead);
            UpdateShadow(dead);
            UpdateDirt();
        }

        void UpdateHopInPlace()
        {
            float t = (Time.time - hopStart) / hopDuration;
            if (t >= 0f && t < 1f) height = 4f * hopHeight * t * (1f - t);
            else if (t >= 1f && t < 10f)
            {
                hopStart = -10f;
                Squash(-0.1f);
                if (hopsLeft-- > 0) hopStart = Time.time + 0.05f;
            }
        }

        void UpdateMove()
        {
            float total = moveHops * hopDuration;
            float t = Mathf.Clamp01((Time.time - moveStart) / total);
            float hop = t * moveHops - Mathf.Floor(t * moveHops);
            if (t >= 1f) hop = 0f;
            var p = Vector3.Lerp(moveFrom, moveTo, t);
            transform.localPosition = p;
            height = 4f * hopHeight * hop * (1f - hop);
            var dir = moveTo - moveFrom;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-6f)
                transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (t >= 1f)
            {
                IsMoving = false;
                Squash(-0.1f);
                var done = arrived;
                arrived = null;
                done?.Invoke();
            }
        }

        /// <summary>Asleep, she hops into bed and lies down; awake, she gets up and goes home.</summary>
        void UpdateBed(bool asleep, bool dead)
        {
            if (IsMoving || arrived != null) return;
            if (asleep && !IsInBed && !dead)
            {
                MoveTo(bedSpot.localPosition, () => IsInBed = true);
            }
            else if ((!asleep || dead) && IsInBed)
            {
                IsInBed = false;
                if (!dead) GoHome();
            }
            else if (!IsInBed && !asleep)
            {
                // settle back to her resting direction once home
                transform.localRotation = Quaternion.Slerp(transform.localRotation, homeRotation, 1f - Mathf.Exp(-3f * Time.deltaTime));
            }
            if (IsInBed)
                transform.localRotation = Quaternion.Slerp(transform.localRotation, bedSpot.localRotation, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        void UpdateGaze(float dt, bool watching)
        {
            float toTarget = 0f, elevation = 0f;
            var target = LookTarget != null && LookTarget.gameObject.activeInHierarchy ? LookTarget : arCamera != null ? arCamera.transform : null;
            if (watching && target != null)
            {
                var local = transform.InverseTransformPoint(target.position);
                var flat = new Vector2(local.x, local.z);
                if (flat.sqrMagnitude > 1e-6f)
                {
                    toTarget = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float headHeight = transform.InverseTransformPoint(head.position).y;
                    elevation = Mathf.Atan2(local.y - headHeight, flat.magnitude) * Mathf.Rad2Deg;
                }
            }
            float k = 1f - Mathf.Exp(-turnSpeed * dt);
            float kHead = 1f - Mathf.Exp(-headTurnSpeed * dt);
            yaw = Mathf.Lerp(yaw, Mathf.Clamp(toTarget * 0.5f, -maxTurn, maxTurn), k);
            headYaw = Mathf.Lerp(headYaw, Mathf.Clamp(Mathf.DeltaAngle(yaw, toTarget), -maxHeadTurn, maxHeadTurn), kHead);
            headPitch = Mathf.Lerp(headPitch, Mathf.Clamp(elevation * lookUpShare, 0f, maxLookUp), kHead);
            headTilt = Mathf.Lerp(headTilt, watching ? curiousTilt * Mathf.Clamp(headYaw / maxHeadTurn, -1f, 1f) : 0f, kHead);
            lean = Mathf.Lerp(lean, Mathf.Clamp(elevation * 0.2f, 0f, maxLeanBack), k);
        }

        /// <summary>A phone pushed right into her face surprises her.</summary>
        void CheckPhoneClose()
        {
            if (arCamera == null || Time.time < nextSurprise || face.IsReacting) return;
            if (Vector3.Distance(arCamera.transform.position, HeadCenter) > closeDistance * transform.lossyScale.y) return;
            face.React(EyeShape.Normal, MouthShape.O, 1f);
            Squash(0.1f);
            nextSurprise = Time.time + 6f;
        }

        void UpdatePose(float dt, bool dead)
        {
            var target = dead ? LyingOnSide : IsInBed ? LyingOnBack : Quaternion.identity;
            float lift = dead ? sideLift : IsInBed ? backLift : 0f;
            float k = 1f - Mathf.Exp(-poseSpeed * dt);
            pose = Quaternion.Slerp(pose, target, k);
            poseLift = Mathf.Lerp(poseLift, lift, k);
        }

        void UpdateHalo(bool dead)
        {
            if (halo.gameObject.activeSelf != dead) halo.gameObject.SetActive(dead);
            if (!dead) return;
            // Straight above the middle of her head, whatever her pose
            float scale = transform.lossyScale.y;
            var center = head.TransformPoint(0f, 0.05f, 0f);
            halo.position = center + Vector3.up * (0.1f + 0.006f * Mathf.Sin(Time.time * 2f)) * scale;
            halo.rotation = Quaternion.Euler(0f, Time.time * 30f, 0f);
        }

        void UpdateShadow(bool dead)
        {
            float lift = Mathf.Clamp01(height / (hopHeight * 2f));
            contactShadow.transform.localScale = shadowScale * (1f - 0.3f * lift) * (IsInBed || dead ? 1.2f : 1f);
            var c = shadowColor;
            c.a *= (1f - 0.6f * lift) * (IsInBed ? 0f : 1f);
            block.Clear();
            block.SetColor(BaseColor, c);
            contactShadow.SetPropertyBlock(block);
        }

        /// <summary>Tints every plush material toward dirt brown as cleanliness drops.</summary>
        void UpdateDirt()
        {
            float dirt = Sim.State.stage == LifeStage.Alive ? Mathf.Clamp01(1f - Sim.State.cleanliness / dirtStartsAt) : 0f;
            dirt = Mathf.Round(dirt * 20f) / 20f; // only update in steps
            if (Mathf.Approximately(dirt, shownDirt)) return;
            shownDirt = dirt;
            var tint = Color.Lerp(Color.white, dirtTint, dirt);
            for (int r = 0; r < plushRenderers.Length; r++)
            {
                for (int m = 0; m < plushColors[r].Length; m++)
                {
                    plushRenderers[r].GetPropertyBlock(block, m);
                    block.SetColor(BaseColor, plushColors[r][m] * tint);
                    plushRenderers[r].SetPropertyBlock(block, m);
                }
            }
        }

        void UpdateMood()
        {
            var mood = Sim.State.stage == LifeStage.Unborn ? PetMood.Content : Sim.Mood;
            if (mood == shownMood) return;
            shownMood = mood;
            var (eyes, mouth) = mood switch
            {
                PetMood.Happy => (EyeShape.Normal, MouthShape.Smile),
                PetMood.Content => (EyeShape.Normal, MouthShape.Cat),
                PetMood.Hungry => (EyeShape.Sad, MouthShape.O),
                PetMood.Tired => (EyeShape.Tired, MouthShape.Wavy),
                PetMood.Bored => (EyeShape.Tired, MouthShape.Flat),
                PetMood.Dirty => (EyeShape.Sad, MouthShape.Wavy),
                PetMood.Sick => (EyeShape.Sad, MouthShape.Frown),
                PetMood.Asleep => (EyeShape.Closed, MouthShape.Flat),
                _ => (EyeShape.Dead, MouthShape.Flat),
            };
            face.SetMood(eyes, mouth);
        }
    }
}
