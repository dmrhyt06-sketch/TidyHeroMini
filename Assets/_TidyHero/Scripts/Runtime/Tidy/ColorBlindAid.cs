using System.Collections.Generic;
using TidyHero.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TidyHero.Tidy
{
    /// <summary>
    /// COLOUR-BLIND AID (Settings > COMFORT, <see cref="Comfort.ColorAid"/>, default off). While on, every renderer that uses
    /// one of the shared hero paints - <c>Hero_{hero}</c> (item bodies, rack accent bands, other hero-painted parts) and
    /// <c>Fixture_Trim_{hero}</c> (the racks' painted trim rings) - draws a runtime copy of it on
    /// <c>Resources/Shaders/HeroPattern</c> (URP Lit + a per-hero object-space pattern: Ember stripes, Tide waves, Grove dots,
    /// Spark zigzag, Team hexagons). Off = the original materials are put back, so the game looks exactly as without it.
    /// The asset materials are never modified. Swapping walks a cached renderer list once per change (no per-frame work but an
    /// int compare). Album thumbnails go through <see cref="ApplyTo"/>.
    /// </summary>
    public class ColorBlindAid : MonoBehaviour
    {
        static readonly string[] Heroes = { "Ember", "Tide", "Grove", "Spark", "Team" };
        static readonly int StrengthId = Shader.PropertyToID("_TH_HeroPatternStrength");

        static ColorBlindAid instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (instance) return;
            instance = new GameObject("Colour-Blind Aid").AddComponent<ColorBlindAid>();
        }

        readonly Dictionary<Material, Material> aidOf = new();      // original -> pattern copy
        readonly Dictionary<Material, Material> originalOf = new(); // pattern copy -> original
        readonly HashSet<string> names = new();
        readonly List<Renderer> renderers = new();
        readonly List<Material> mats = new();
        Shader shader;
        bool scanned, applied;

        // ---------------- test hooks ----------------
        public static ColorBlindAid Instance => instance;
        public static bool Applied => instance && instance.applied;
        /// <summary>Renderers using a hero paint (found by the first scan).</summary>
        public int RendererCount => renderers.Count;
        public int PatternMaterials => aidOf.Count;
        /// <summary>Main-thread time of the last on / off swap (scan included the first time).</summary>
        public float LastSwapMs { get; private set; }
        public int Swaps { get; private set; }

        void Awake()
        {
            foreach (string h in Heroes) { names.Add("Hero_" + h); names.Add("Fixture_Trim_" + h); }
            shader = Resources.Load<Shader>("Shaders/HeroPattern");
            if (!shader) Debug.LogWarning("[TidyHero] ColorBlindAid: Resources/Shaders/HeroPattern not found");
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            foreach (Material m in aidOf.Values) if (m) Destroy(m);
        }

        void LateUpdate()
        {
            if (Comfort.ColorAid != applied) Apply(Comfort.ColorAid);
        }

        void Apply(bool on)
        {
            if (!shader) { applied = on; return; }
            float t0 = Time.realtimeSinceStartup;
            if (on && !scanned) Scan();
            applied = on;
            Shader.SetGlobalFloat(StrengthId, on ? 1f : 0f);
            for (int i = renderers.Count - 1; i >= 0; i--)
            {
                if (!renderers[i]) { renderers.RemoveAt(i); continue; }
                Swap(renderers[i], on);
            }
            LastSwapMs = (Time.realtimeSinceStartup - t0) * 1000f;
            Swaps++;
            Debug.Log($"[TidyHero] Colour-blind aid {(on ? "ON" : "OFF")}: {renderers.Count} renderers, {aidOf.Count} pattern materials, {LastSwapMs:0.0} ms");
        }

        void Scan()
        {
            scanned = true;
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                if (UsesHeroPaint(r)) renderers.Add(r);
        }

        bool UsesHeroPaint(Renderer r)
        {
            r.GetSharedMaterials(mats);
            foreach (Material m in mats)
                if (m && (names.Contains(m.name) || originalOf.ContainsKey(m))) return true;
            return false;
        }

        void Swap(Renderer r, bool on)
        {
            r.GetSharedMaterials(mats);
            bool changed = false;
            for (int i = 0; i < mats.Count; i++)
            {
                Material m = mats[i];
                if (!m) continue;
                Material to = on ? AidFor(m) : (originalOf.TryGetValue(m, out Material orig) ? orig : null);
                if (to && to != m) { mats[i] = to; changed = true; }
            }
            if (changed) r.SetSharedMaterials(mats);
        }

        Material AidFor(Material m)
        {
            if (aidOf.TryGetValue(m, out Material aid)) return aid;
            if (originalOf.ContainsKey(m) || !names.Contains(m.name)) return null;
            aid = new Material(shader) { name = m.name + " (Colour Aid)" };
            aid.CopyPropertiesFromMaterial(m);
            aid.renderQueue = m.renderQueue;
            aid.enableInstancing = m.enableInstancing;
            aidOf[m] = aid;
            originalOf[aid] = m;
            return aid;
        }

        /// <summary>Items made after the first scan (ItemFactory): tracked, and patterned at once while the aid is on.</summary>
        public static void Register(GameObject go)
        {
            if (!instance || !instance.scanned || !go) return;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                if (instance.UsesHeroPaint(r))
                {
                    instance.renderers.Add(r);
                    if (instance.applied) instance.Swap(r, true);
                }
        }

        /// <summary>One-off visuals (album thumbnails): patterned if the aid is on, not tracked.</summary>
        public static void ApplyTo(GameObject go)
        {
            if (!Comfort.ColorAid || !instance || !instance.shader || !go) return;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) instance.Swap(r, true);
        }
    }
}
