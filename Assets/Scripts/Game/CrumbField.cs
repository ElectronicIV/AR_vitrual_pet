using System.Collections.Generic;
using UnityEngine;

namespace TetoPet.Game
{
    /// <summary>
    /// Shows the simulation's crumb count as crumbs on the rug. New crumbs scatter around Teto; the sponge removes
    /// the one it touches. Crumb positions are saved (habitat space, x and z) so they come back in the same place.
    /// </summary>
    public class CrumbField : MonoBehaviour
    {
        [SerializeField] PetController controller;
        [SerializeField] PetView pet;
        [Tooltip("Inactive crumb copied for each crumb.")]
        [SerializeField] GameObject crumbTemplate;
        [Tooltip("Crumbs stay inside this rectangle (habitat space, half sizes in x and z).")]
        [SerializeField] Vector2 rugHalfSize = new Vector2(0.18f, 0.25f);
        [Tooltip("How far around Teto new crumbs fall.")]
        [SerializeField] float scatterRadius = 0.07f;
        [SerializeField] float popDuration = 0.35f;

        readonly List<Transform> crumbs = new List<Transform>();
        readonly List<float> born = new List<float>();
        Vector3 crumbScale;
        bool loaded;

        public int Count => crumbs.Count;

        void Awake() => crumbScale = crumbTemplate.transform.localScale;

        void OnEnable()
        {
            controller.Saving += OnSaving;
            controller.PetReplaced += Clear;
        }

        void OnDisable()
        {
            controller.Saving -= OnSaving;
            controller.PetReplaced -= Clear;
        }

        void Start()
        {
            foreach (var p in controller.Data.crumbs) Spawn(new Vector3(p.x, 0f, p.y), false);
            loaded = true;
        }

        void Update()
        {
            if (!loaded) return;
            int target = controller.Sim.State.crumbs;
            while (crumbs.Count < target) Spawn(ScatterPoint(), true);
            while (crumbs.Count > target) RemoveAt(0);

            for (int i = 0; i < crumbs.Count; i++)
            {
                float t = (Time.time - born[i]) / popDuration;
                if (t > 1.5f) continue;
                // pop out, then fall onto the rug
                float s = t < 1f ? Mathf.SmoothStep(0f, 1f, t) : 1f;
                crumbs[i].localScale = crumbScale * s;
                var p = crumbs[i].localPosition;
                p.y = t < 1f ? 0.02f * 4f * t * (1f - t) : 0f;
                crumbs[i].localPosition = p;
            }
        }

        Vector3 ScatterPoint()
        {
            var c = pet.transform.localPosition;
            var r = Random.insideUnitCircle * scatterRadius;
            if (r.sqrMagnitude < 0.0009f) r = r.normalized * 0.03f + Vector2.right * 0.001f; // not under her
            return new Vector3(Mathf.Clamp(c.x + r.x, -rugHalfSize.x, rugHalfSize.x), 0f,
                               Mathf.Clamp(c.z + r.y, -rugHalfSize.y, rugHalfSize.y));
        }

        void Spawn(Vector3 local, bool animate)
        {
            var crumb = Instantiate(crumbTemplate, transform).transform;
            crumb.gameObject.SetActive(true);
            crumb.SetLocalPositionAndRotation(local, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            crumbs.Add(crumb);
            born.Add(animate ? Time.time : -10f);
            if (!animate) crumb.localScale = crumbScale;
        }

        /// <summary>The crumb closest to a world point, within a radius (world units), or null.</summary>
        public Transform Nearest(Vector3 world, float radius)
        {
            Transform best = null;
            float bestSq = radius * radius;
            foreach (var c in crumbs)
            {
                var d = c.position - world;
                d.y = 0f;
                if (d.sqrMagnitude < bestSq)
                {
                    bestSq = d.sqrMagnitude;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>Removes a crumb the simulation already counted as cleaned.</summary>
        public void Remove(Transform crumb)
        {
            int i = crumbs.IndexOf(crumb);
            if (i >= 0) RemoveAt(i);
        }

        void RemoveAt(int i)
        {
            Destroy(crumbs[i].gameObject);
            crumbs.RemoveAt(i);
            born.RemoveAt(i);
        }

        void Clear()
        {
            for (int i = crumbs.Count - 1; i >= 0; i--) RemoveAt(i);
        }

        void OnSaving(SaveData data)
        {
            data.crumbs.Clear();
            foreach (var c in crumbs) data.crumbs.Add(new Vector2(c.localPosition.x, c.localPosition.z));
        }
    }
}
