using UnityEngine;

namespace TetoPet.Game
{
    public enum EyeShape { Normal, Happy, Closed, Tired, Sad, Dead, Love }

    public enum MouthShape { Smile, Open, Chew, O, Frown, Wavy, Flat, Cat }

    /// <summary>
    /// Teto's facial expressions: swaps the textures of the eyes material and the mouth material on the plush.
    /// A base expression follows her mood; a reaction overrides it for a few seconds; she blinks on her own.
    /// Uses property blocks, so the shared materials stay untouched.
    /// </summary>
    public class PetFace : MonoBehaviour
    {
        [SerializeField] Renderer body;
        [SerializeField] string eyesMaterial = "Teto_body";
        [SerializeField] string mouthMaterial = "Teto_smile";
        [Tooltip("One texture per EyeShape, in its order.")]
        [SerializeField] Texture2D[] eyes;
        [Tooltip("One texture per MouthShape, in its order.")]
        [SerializeField] Texture2D[] mouths;

        [SerializeField] Vector2 blinkInterval = new Vector2(2.5f, 6f);
        [SerializeField] float blinkDuration = 0.12f;
        [Tooltip("Seconds between the two mouth shapes of a chewing reaction.")]
        [SerializeField] float chewPeriod = 0.16f;

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        MaterialPropertyBlock block;
        int eyesIndex = -1, mouthIndex = -1;

        EyeShape moodEyes = EyeShape.Normal;
        MouthShape moodMouth = MouthShape.Smile;
        EyeShape reactionEyes;
        MouthShape reactionMouth, reactionMouthAlt;
        float reactionUntil = -1f;
        float nextBlink, blinkUntil;
        EyeShape shownEyes = (EyeShape)(-1);
        MouthShape shownMouth = (MouthShape)(-1);

        public bool IsReacting => Time.time < reactionUntil;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            var materials = body.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null) continue;
                if (materials[i].name == eyesMaterial) eyesIndex = i;
                if (materials[i].name == mouthMaterial) mouthIndex = i;
            }
            if (eyesIndex < 0 || mouthIndex < 0)
                Debug.LogError($"PetFace: materials '{eyesMaterial}' or '{mouthMaterial}' not found on {body.name}", this);
            ScheduleBlink();
        }

        /// <summary>The expression to show when nothing else happens.</summary>
        public void SetMood(EyeShape eyes, MouthShape mouth)
        {
            moodEyes = eyes;
            moodMouth = mouth;
        }

        /// <summary>Shows an expression for a while, over the mood. With two mouths, alternates them (chewing).</summary>
        public void React(EyeShape eyes, MouthShape mouth, float seconds, MouthShape? alternateMouth = null)
        {
            reactionEyes = eyes;
            reactionMouth = mouth;
            reactionMouthAlt = alternateMouth ?? mouth;
            reactionUntil = Time.time + seconds;
        }

        public void StopReaction() => reactionUntil = -1f;

        void Update()
        {
            EyeShape e;
            MouthShape m;
            if (IsReacting)
            {
                e = reactionEyes;
                bool alt = Mathf.FloorToInt((reactionUntil - Time.time) / chewPeriod) % 2 == 1;
                m = alt ? reactionMouthAlt : reactionMouth;
            }
            else
            {
                e = moodEyes;
                m = moodMouth;
            }

            if (Time.time >= nextBlink)
            {
                blinkUntil = Time.time + blinkDuration;
                ScheduleBlink();
            }
            if (Time.time < blinkUntil && CanBlink(e)) e = EyeShape.Closed;

            if (e != shownEyes) Apply(eyesIndex, eyes, (int)e);
            if (m != shownMouth) Apply(mouthIndex, mouths, (int)m);
            shownEyes = e;
            shownMouth = m;
        }

        static bool CanBlink(EyeShape e) => e is EyeShape.Normal or EyeShape.Sad or EyeShape.Tired;

        void ScheduleBlink() => nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);

        void Apply(int materialIndex, Texture2D[] textures, int shape)
        {
            if (materialIndex < 0 || shape < 0 || shape >= textures.Length || textures[shape] == null) return;
            body.GetPropertyBlock(block, materialIndex);
            block.SetTexture(BaseMap, textures[shape]);
            body.SetPropertyBlock(block, materialIndex);
        }
    }
}
