using System;
using UnityEngine;

namespace TetoPet.Game
{
    /// <summary>
    /// The Teto pear: held in the glove, thrown with a swipe, then a ball rolling on the rug between invisible walls.
    /// Raises <see cref="Landed"/> once it rests, so Teto can fetch it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PearToy : MonoBehaviour
    {
        [Tooltip("Speed under which the pear counts as resting (world units per second).")]
        [SerializeField] float restSpeed = 0.06f;
        [SerializeField] float restSeconds = 0.4f;
        [Tooltip("Gives up waiting for the pear to rest after this long.")]
        [SerializeField] float maxRollSeconds = 4f;

        public enum PearState { Hidden, Held, Rolling, Resting }

        public PearState State { get; private set; } = PearState.Hidden;

        public event Action Landed;
        /// <summary>A bounce, with its impact speed: for the sound.</summary>
        public event Action<float> Bounced;

        Rigidbody body;
        Vector3 scale;
        float restTimer, thrownAt;
        float popStart = -1f;
        bool popIn;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            scale = transform.localScale;
            Hide();
        }

        public void Hide()
        {
            State = PearState.Hidden;
            body.isKinematic = true;
            gameObject.SetActive(false);
        }

        /// <summary>Shrinks away (Teto picked it up).</summary>
        public void PopOut()
        {
            if (State == PearState.Hidden) return;
            body.isKinematic = true;
            popIn = false;
            popStart = Time.time;
        }

        /// <summary>In the glove, following it.</summary>
        public void Hold(Vector3 position, Quaternion rotation)
        {
            if (State != PearState.Held)
            {
                gameObject.SetActive(true);
                State = PearState.Held;
                body.isKinematic = true;
                popIn = true;
                popStart = Time.time;
            }
            transform.SetPositionAndRotation(position, rotation);
        }

        public void Throw(Vector3 velocity)
        {
            State = PearState.Rolling;
            body.isKinematic = false;
            body.linearVelocity = velocity;
            body.angularVelocity = UnityEngine.Random.onUnitSphere * 6f;
            restTimer = 0f;
            thrownAt = Time.time;
        }

        void Update()
        {
            if (popStart >= 0f)
            {
                float t = Mathf.Clamp01((Time.time - popStart) / 0.2f);
                transform.localScale = scale * (popIn ? t : 1f - t);
                if (t >= 1f)
                {
                    popStart = -1f;
                    if (!popIn) Hide();
                }
            }
        }

        void FixedUpdate()
        {
            if (State != PearState.Rolling) return;
            float speed = body.linearVelocity.magnitude / Mathf.Max(0.01f, transform.lossyScale.y);
            restTimer = speed < restSpeed ? restTimer + Time.fixedDeltaTime : 0f;
            if (restTimer >= restSeconds || Time.time - thrownAt > maxRollSeconds)
            {
                State = PearState.Resting;
                Landed?.Invoke();
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            if (State == PearState.Rolling) Bounced?.Invoke(collision.relativeVelocity.magnitude);
        }
    }
}
