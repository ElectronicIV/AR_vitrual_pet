using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Game
{
    /// <summary>
    /// Shows the simulation on the plush, which has no skeleton: everything is procedural.
    /// Breathing (squash and stretch), hops, a head shake, turning toward the phone, and the face's expressions.
    /// The model's origin is at its feet, so scaling keeps her on the rug; the head is a separate child with its
    /// pivot at the neck. A soft contact shadow stays on the rug and fades as she hops.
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

        [Header("Breathing")]
        [SerializeField] float breathPeriod = 3f;
        [SerializeField] float breathAmount = 0.015f;
        [SerializeField] float sleepBreathPeriod = 4.5f;
        [SerializeField] float sleepBreathAmount = 0.03f;

        [Header("Squash spring")]
        [SerializeField] float stiffness = 220f;
        [SerializeField] float damping = 9f;

        [Header("Hop")]
        [SerializeField] float hopHeight = 0.03f;
        [SerializeField] float hopDuration = 0.35f;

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

        [Header("Sleep")]
        [SerializeField] float sleepSlump = 12f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        Camera arCamera;
        MaterialPropertyBlock shadowBlock;
        Color shadowColor;
        Vector3 shadowScale;

        float squash, squashVelocity;
        float hopStart = -10f;
        int hopsLeft;
        float shakeStart = -10f;
        float yaw, headYaw, headPitch, headTilt, slump, lean;
        Quaternion headRest;
        PetMood shownMood = (PetMood)(-1);

        void Awake()
        {
            arCamera = Camera.main;
            headRest = head.localRotation;
            shadowBlock = new MaterialPropertyBlock();
            shadowColor = contactShadow.sharedMaterial.GetColor(BaseColor);
            shadowScale = contactShadow.transform.localScale;
        }

        void OnEnable() => controller.PetEventRaised += OnPetEvent;

        void OnDisable() => controller.PetEventRaised -= OnPetEvent;

        PetSimulation Sim => controller.Sim;

        void OnPetEvent(PetEvent e)
        {
            switch (e)
            {
                case PetEvent.Born:
                    face.React(EyeShape.Love, MouthShape.Open, 2f);
                    Hop(2);
                    break;
                case PetEvent.Petted:
                    face.React(EyeShape.Happy, MouthShape.Cat, 1.5f);
                    Squash(-0.12f);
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
                    Hop(1);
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
                    Hop(1);
                    break;
                case PetEvent.Scrubbed:
                    face.React(EyeShape.Closed, MouthShape.Smile, 1f);
                    Squash(-0.04f);
                    break;
            }
        }

        public void Squash(float amount) => squashVelocity += amount * 12f;

        public void Hop(int count)
        {
            hopsLeft = count - 1;
            hopStart = Time.time;
        }

        public void Shake() => shakeStart = Time.time;

        void Update()
        {
            UpdateMood();
            float dt = Time.deltaTime;
            bool asleep = Sim.IsAlive && Sim.IsAsleep;
            bool watching = Sim.State.stage != LifeStage.Dead && !asleep;

            // Hops, chained; each landing squashes
            float hopT = (Time.time - hopStart) / hopDuration;
            float height = 0f;
            if (hopT >= 0f && hopT < 1f) height = 4f * hopHeight * hopT * (1f - hopT);
            else if (hopT >= 1f && hopT < 10f)
            {
                hopStart = -10f;
                Squash(-0.1f);
                if (hopsLeft-- > 0) hopStart = Time.time + 0.05f;
            }

            // Damped spring toward no squash
            squashVelocity += (-stiffness * squash - damping * squashVelocity) * dt;
            squash += squashVelocity * dt;

            float period = asleep ? sleepBreathPeriod : breathPeriod;
            float amount = asleep ? sleepBreathAmount : breathAmount;
            float breath = Mathf.Sin(Time.time * 2f * Mathf.PI / period) * amount;
            float stretch = Mathf.Clamp(squash + breath, -0.4f, 0.4f);
            model.localScale = new Vector3(1f - stretch * 0.5f, 1f + stretch, 1f - stretch * 0.5f);

            // Look at the phone: the head turns fast, the body follows slowly with half the angle;
            // asleep or dead, both settle back
            float toPhone = 0f, elevation = 0f;
            if (watching && arCamera != null)
            {
                var local = transform.InverseTransformPoint(arCamera.transform.position);
                var flat = new Vector2(local.x, local.z);
                if (flat.sqrMagnitude > 1e-4f)
                {
                    toPhone = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    elevation = Mathf.Atan2(local.y - head.position.y + transform.position.y, flat.magnitude) * Mathf.Rad2Deg;
                }
            }
            float k = 1f - Mathf.Exp(-turnSpeed * dt);
            float kHead = 1f - Mathf.Exp(-headTurnSpeed * dt);
            yaw = Mathf.Lerp(yaw, Mathf.Clamp(toPhone * 0.5f, -maxTurn, maxTurn), k);
            headYaw = Mathf.Lerp(headYaw, Mathf.Clamp(Mathf.DeltaAngle(yaw, toPhone), -maxHeadTurn, maxHeadTurn), kHead);
            headPitch = Mathf.Lerp(headPitch, Mathf.Clamp(elevation * lookUpShare, 0f, maxLookUp), kHead);
            lean = Mathf.Lerp(lean, Mathf.Clamp(elevation * 0.2f, 0f, maxLeanBack), k);
            headTilt = Mathf.Lerp(headTilt, watching ? curiousTilt * Mathf.Clamp(headYaw / maxHeadTurn, -1f, 1f) : 0f, kHead);
            slump = Mathf.Lerp(slump, asleep ? sleepSlump : 0f, k * 0.5f);

            float shakeT = Time.time - shakeStart;
            float shake = shakeT < 1f ? Mathf.Sin(shakeT * 30f) * 20f * (1f - shakeT) : 0f;

            model.localPosition = new Vector3(0f, height, 0f);
            model.localRotation = Quaternion.Euler(slump - lean, yaw, 0f);
            head.localRotation = headRest * Quaternion.Euler(-headPitch, headYaw + shake, -headTilt);

            // Contact shadow: smaller and lighter as she leaves the rug
            float lift = Mathf.Clamp01(height / (hopHeight * 2f));
            contactShadow.transform.localScale = shadowScale * (1f - 0.3f * lift);
            var c = shadowColor;
            c.a *= 1f - 0.6f * lift;
            shadowBlock.SetColor(BaseColor, c);
            contactShadow.SetPropertyBlock(shadowBlock);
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
