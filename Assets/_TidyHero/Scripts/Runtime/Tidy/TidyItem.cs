using System;
using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// A loose object the player can pick up and put in its correct <see cref="PlacementSlot"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TidyItem : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] TidyItemDefinition definition;

        public TidyItemDefinition Definition => definition;
        public Rigidbody Body { get; private set; }
        public Collider[] Colliders { get; private set; }
        public bool IsHeld { get; private set; }
        /// <summary>Where it was put (slot or fixture slot); invalid while loose.</summary>
        public TidySpot PlacedAt { get; private set; }
        /// <summary>The exact-item slot it was put in (null for fixture items).</summary>
        public PlacementSlot PlacedIn => PlacedAt.Slot;
        public bool IsPlaced { get; private set; }
        public bool CanBeGrabbed => !IsPlaced && !IsHeld;
        /// <summary>Bounds of the drawn parts around the pivot, unrotated but including the item's own scale (cached at Awake).</summary>
        public Bounds LocalBounds { get; private set; }

        public static TidyItem CurrentlyHeld { get; private set; }
        public static event Action<TidyItem> Grabbed;
        public static event Action<TidyItem> Released;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            CurrentlyHeld = null;
            Grabbed = null;
            Released = null;
        }

        Renderer[] renderers;
        Color[] baseColors;
        MaterialPropertyBlock block;
        bool highlighted, setUp;

        void Awake() => EnsureSetUp();

        /// <summary>Runs the Awake setup now if it hasn't run yet (the mess generator's Awake runs first).</summary>
        public void EnsureSetUp()
        {
            if (setUp) return;
            setUp = true;
            Body = GetComponent<Rigidbody>();
            Colliders = GetComponentsInChildren<Collider>();
            if (Colliders.Length == 0)
            {
                // Model items built by the scene builder get their per-part colliders here (see ItemPhysics).
                ItemPhysics.AddPartColliders(gameObject, VisualBoundsLocal(), definition ? definition.family : null);
                Colliders = GetComponentsInChildren<Collider>();
            }
            // The player walks through loose items (see ItemPhysics); also covers items built elsewhere.
            if (gameObject.layer != ItemPhysics.ItemLayer) ItemPhysics.SetItemLayer(gameObject);
            renderers = GetComponentsInChildren<Renderer>();
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Material m = renderers[i].sharedMaterial;
                baseColors[i] = m && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }
            block = new MaterialPropertyBlock();

            // Perf: interpolation only while held (and while flying after a throw).
            Body.interpolation = RigidbodyInterpolation.None;
            Bounds lb = VisualBoundsLocal();
            Vector3 k = transform.localScale; // primitive-built items carry their size in the root scale
            LocalBounds = new Bounds(Vector3.Scale(lb.center, k), Vector3.Scale(lb.size, new Vector3(Mathf.Abs(k.x), Mathf.Abs(k.y), Mathf.Abs(k.z))));
            // Every item casts a shadow, however small: the heap and the racks only look grounded with them (an old
            // "no shadow under 0.5 m" perf cut left nearly all items floating). Held items switch it off themselves.
            foreach (Renderer r in renderers)
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off && Eligible(r))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>Opaque parts only (no glass, no glowing bits): those cast shadows.</summary>
        static bool Eligible(Renderer r)
        {
            Material m = r.sharedMaterial;
            return m && m.renderQueue < 2450 && !m.IsKeywordEnabled("_EMISSION");
        }

        /// <summary>Sets the definition of an item built in code (see <see cref="ItemFactory"/>).</summary>
        public void Init(TidyItemDefinition def) => definition = def;

        /// <summary>World-space bounds of everything that is drawn for this item.</summary>
        public Bounds VisualBounds()
        {
            if (renderers == null || renderers.Length == 0) return new Bounds(transform.position, Vector3.one * 0.2f);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        /// <summary>Bounds of the drawn parts in the item's own space (pivot-relative, unrotated).</summary>
        public Bounds VisualBoundsLocal()
        {
            var b = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            foreach (Renderer r in renderers ?? GetComponentsInChildren<Renderer>())
            {
                Bounds lb = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1);
                    Vector3 p = lb.min + Vector3.Scale(lb.size, corner);
                    Vector3 q = transform.InverseTransformPoint(r.transform.TransformPoint(p));
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }
            return any ? b : new Bounds(Vector3.zero, Vector3.one * 0.2f);
        }

        public void SetHighlighted(bool on)
        {
            if (on == highlighted) return;
            highlighted = on;
            ApplyTint();
        }

        /// <summary>Slightly greyed and darker: items carried further down the pile in the hands (Super Strength).</summary>
        public void SetDimmed(bool on)
        {
            if (on == dimmed) return;
            dimmed = on;
            ApplyTint();
        }

        bool dimmed;

        void ApplyTint()
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!highlighted && !dimmed) { renderers[i].SetPropertyBlock(null); continue; }
                Color c = baseColors[i];
                if (highlighted) c = Color.Lerp(c, Color.white, 0.35f);
                else
                {
                    float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    c = Color.Lerp(c, new Color(grey, grey, grey, c.a), 0.35f) * 0.86f;
                    c.a = baseColors[i].a;
                }
                block.SetColor(BaseColorId, c);
                renderers[i].SetPropertyBlock(block);
            }
        }

        internal void NotifyGrabbed()
        {
            IsHeld = true;
            CurrentlyHeld = this;
            SetHighlighted(false);
            Body.useGravity = false;
            // Items in the hands are kinematic view models driven by their transform (PlayerInteractor):
            // no interpolation (it would fight the transform) and no ContinuousDynamic (not allowed when kinematic).
            Body.interpolation = RigidbodyInterpolation.None;
            if (!Body.isKinematic) Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Grabbed?.Invoke(this);
        }

        /// <summary>
        /// Taken by a hero power (vine pull, lightning flight) or straight onto the carry pile: counts as held
        /// (nobody can grab it) without becoming <see cref="CurrentlyHeld"/> or raising <see cref="Grabbed"/>.
        /// </summary>
        internal void NotifyCarried()
        {
            IsHeld = true;
            SetHighlighted(false);
            Body.useGravity = false;
            Body.interpolation = RigidbodyInterpolation.None;
            if (!Body.isKinematic) Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        internal void NotifyReleased()
        {
            IsHeld = false;
            if (CurrentlyHeld == this) CurrentlyHeld = null;
            Body.useGravity = true;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            if (isActiveAndEnabled) StartCoroutine(StopInterpolatingWhenSettled());
            Released?.Invoke(this);
        }

        System.Collections.IEnumerator StopInterpolatingWhenSettled()
        {
            float until = Time.time + 4f;
            while (Time.time < until && !IsHeld && !IsPlaced && !Body.IsSleeping()) yield return null;
            if (!IsHeld) Body.interpolation = RigidbodyInterpolation.None;
        }

        internal void NotifyPlaced(TidySpot spot)
        {
            PlacedAt = spot;
            IsPlaced = true;
            if (!Body.isKinematic) // a save restore hands over items that are already kinematic
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.interpolation = RigidbodyInterpolation.None;
            Body.isKinematic = true;
        }
    }
}
