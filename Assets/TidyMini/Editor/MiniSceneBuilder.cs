using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TidyMini.EditorTools
{
    /// <summary>
    /// One click builds the whole playable scene: menu TidyMini > Build Scene.
    /// Generates the sounds (if needed), the Audio Mixer, the Great Hall, 4 hero stands, 40 items,
    /// the player, the TV, ambience and music, then saves Assets/TidyMini/Scenes/GreatHall.unity.
    /// Own recordings in Assets/TidyMini/Audio/Own replace generated sounds with the same key.
    /// </summary>
    public static class MiniSceneBuilder
    {
        public const string ScenePath = "Assets/TidyMini/Scenes/GreatHall.unity";
        const string MixerPath = "Assets/TidyMini/Audio/TidyMini.mixer";
        const string OwnFolder = "Assets/TidyMini/Audio/Own";
        const string MatFolder = "Assets/TidyMini/Generated/Materials";

        static readonly Color Sky = new Color(0.62f, 0.74f, 0.90f);
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static AudioMixerGroup gMusic, gSfx, gAmb;

        [MenuItem("TidyMini/Build Scene")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        /// <summary>Batch mode: -executeMethod TidyMini.EditorTools.MiniSceneBuilder.BuildCli</summary>
        public static void BuildCli()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Batch mode: builds the scene, then a Windows player into Builds/Windows.</summary>
        public static void BuildPlayerCli()
        {
            try
            {
                Build();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = "Builds/Windows/TidyHeroMini.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None,
                });
                Debug.Log("[TidyMini] Player build: " + report.summary.result + ", " + report.summary.totalErrors + " errors");
                EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void Build()
        {
            SoundSynth.GenerateAll(false);
            Directory.CreateDirectory(OwnFolder);
            Directory.CreateDirectory("Assets/TidyMini/Scenes");
            AssetDatabase.Refresh();

            var mixer = MixerMaker.Ensure(MixerPath);
            gMusic = mixer.FindMatchingGroups("Music")[0];
            gSfx = mixer.FindMatchingGroups("SFX")[0];
            gAmb = mixer.FindMatchingGroups("Ambience")[0];

            if (AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.DeleteAsset(MatFolder);
            Directory.CreateDirectory(MatFolder);
            AssetDatabase.Refresh();
            mats.Clear();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lib = BuildSoundLibrary(mixer);
            Lighting();
            var windows = BuildRoom();
            var stands = BuildStands();
            BuildItems();
            var (motor, interactor) = BuildPlayer();
            BuildTv();
            var game = BuildGameAudio(lib.gameObject, windows);
            game.player = motor;
            game.interactor = interactor;
            game.stands = stands;
            game.windows = windows;

            SettleItems();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "Tidy Hero Mini";
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            Debug.Log("[TidyMini] Scene built: " + ScenePath + " (" + Object.FindObjectsByType<TidyItem>().Length + " items)");
        }

        // ------------------------------------------------------------------ sounds

        static SoundLibrary BuildSoundLibrary(AudioMixer mixer)
        {
            var go = new GameObject("Game");
            var lib = go.AddComponent<SoundLibrary>();
            lib.mixer = mixer;
            lib.music = gMusic; lib.sfx = gSfx; lib.ambience = gAmb;

            var keys = new SortedDictionary<string, List<string>>();
            void Collect(string folder, bool own)
            {
                if (!Directory.Exists(folder)) return;
                var found = new SortedDictionary<string, List<string>>();
                foreach (var f in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".wav" && ext != ".ogg" && ext != ".mp3" && ext != ".aif" && ext != ".aiff") continue;
                    string key = KeyOf(Path.GetFileNameWithoutExtension(f));
                    if (!found.TryGetValue(key, out var list)) found[key] = list = new List<string>();
                    list.Add(f.Replace('\\', '/'));
                }
                foreach (var kv in found)
                {
                    kv.Value.Sort(StringComparer.Ordinal);
                    if (own && keys.ContainsKey(kv.Key)) Debug.Log("[TidyMini] Own recording replaces '" + kv.Key + "' (" + kv.Value.Count + " files)");
                    keys[kv.Key] = kv.Value;
                }
            }
            Collect(SoundSynth.Folder, false);
            Collect(OwnFolder, true);

            var entries = new List<SoundLibrary.Entry>();
            foreach (var kv in keys)
            {
                var clips = kv.Value.Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).Where(c => c != null).ToArray();
                entries.Add(new SoundLibrary.Entry { key = kv.Key, clips = clips });
            }
            lib.entries = entries.ToArray();
            return lib;
        }

        /// <summary>"step_hard_03" → "step_hard"; "combo_00" → "combo"; "amb_city" → "amb_city".</summary>
        static string KeyOf(string name)
        {
            int u = name.LastIndexOf('_');
            if (u > 0 && u < name.Length - 1 && name.Substring(u + 1).All(char.IsDigit)) return name.Substring(0, u);
            return name;
        }

        static AudioClip Clip(SoundLibrary lib, string key, int index = 0)
        {
            var e = lib.entries.FirstOrDefault(x => x.key == key);
            if (e == null || e.clips.Length == 0) { Debug.LogWarning("[TidyMini] Missing sound " + key); return null; }
            return e.clips[Mathf.Min(index, e.clips.Length - 1)];
        }

        static AudioSource Source(GameObject go, AudioClip clip, AudioMixerGroup group, float volume, bool loop,
            bool spatial, float minD = 1f, float maxD = 20f)
        {
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.outputAudioMixerGroup = group;
            s.volume = volume;
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minD;
            s.maxDistance = maxD;
            s.dopplerLevel = 0f;
            return s;
        }

        // ------------------------------------------------------------------ materials / shapes

        static Material Mat(string name, Color c, float smooth = 0.2f, float metal = 0f, Color? emission = null)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            m = new Material(Shader.Find("Standard")) { name = name, color = c };
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            AssetDatabase.CreateAsset(m, MatFolder + "/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m,
            bool collider = true)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m, bool collider = true)
        {
            return Prim(PrimitiveType.Cube, name, parent, pos, size, m, collider);
        }

        static TextMesh Text(string text, Transform parent, Vector3 pos, float size, Color c, float yaw = 180f)
        {
            var go = new GameObject("Label " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            return tm;
        }

        // ------------------------------------------------------------------ world

        static void Lighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.78f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.54f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.33f, 0.42f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 170f;
            RenderSettings.skybox = null;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(38f, 165f, 0f);
        }

        static Transform[] BuildRoom()
        {
            var room = new GameObject("Great Hall").transform;
            var floor = Mat("Floor", new Color(0.50f, 0.47f, 0.56f), 0.35f);
            var rugM = Mat("Rug", new Color(0.55f, 0.32f, 0.42f), 0.05f);
            var wall = Mat("Wall", new Color(0.72f, 0.70f, 0.80f), 0.15f);
            var trim = Mat("Trim", new Color(0.36f, 0.30f, 0.50f), 0.3f);
            var ceil = Mat("Ceiling", new Color(0.80f, 0.79f, 0.86f), 0.1f);
            var lampM = Mat("CeilingLamp", Color.white, 0.5f, 0f, new Color(1.6f, 1.45f, 1.2f));

            const float W = 24f, D = 18f, H = 6f, T = 0.3f;
            Box("Floor", room, new Vector3(0, -0.05f, 0), new Vector3(W, 0.1f, D), floor).AddComponent<Surface>().carpet = false;
            Box("Rug", room, new Vector3(0, 0.005f, 0.5f), new Vector3(11f, 0.01f, 8f), rugM).AddComponent<Surface>().carpet = true;
            Box("Ceiling", room, new Vector3(0, H + 0.1f, 0), new Vector3(W + 2 * T, 0.2f, D + 2 * T), ceil);
            Box("Wall South", room, new Vector3(0, H / 2, -D / 2 - T / 2), new Vector3(W + 2 * T, H, T), wall);
            Box("Wall West", room, new Vector3(-W / 2 - T / 2, H / 2, 0), new Vector3(T, H, D), wall);
            Box("Wall East", room, new Vector3(W / 2 + T / 2, H / 2, 0), new Vector3(T, H, D), wall);
            Box("Skirting", room, new Vector3(0, 0.08f, -D / 2 + 0.02f), new Vector3(W, 0.16f, 0.04f), trim, false);

            // North wall: three tall windows over the city.
            float z = D / 2 + T / 2;
            Box("Wall North Low", room, new Vector3(0, 0.6f, z), new Vector3(W + 2 * T, 1.2f, T), wall);
            Box("Wall North High", room, new Vector3(0, 5.4f, z), new Vector3(W + 2 * T, 1.2f, T), wall);
            float[] pillarX = { -10.75f, -3.5f, 3.5f, 10.75f };
            float[] pillarW = { 2.5f + 2 * T, 2f, 2f, 2.5f + 2 * T };
            for (int i = 0; i < 4; i++)
                Box("Pillar " + i, room, new Vector3(pillarX[i] + (i == 0 ? -T : i == 3 ? T : 0), 3f, z), new Vector3(pillarW[i], 3.6f, T), wall);
            var windows = new Transform[3];
            float[] wx = { -7f, 0f, 7f };
            for (int i = 0; i < 3; i++)
            {
                var w = new GameObject("Window " + i).transform;
                w.SetParent(room, false);
                w.localPosition = new Vector3(wx[i], 3f, D / 2);
                w.localRotation = Quaternion.identity; // forward = +Z = out to the city
                var col = w.gameObject.AddComponent<BoxCollider>(); // invisible glass
                col.size = new Vector3(5f, 3.6f, 0.1f);
                Box("Sill", w, new Vector3(0, -1.75f, -0.1f), new Vector3(5f, 0.1f, 0.4f), trim, false);
                Box("Mullion", w, new Vector3(0, 0, 0), new Vector3(0.08f, 3.6f, 0.08f), trim, false);
                Box("Transom", w, new Vector3(0, 0.6f, 0), new Vector3(5f, 0.08f, 0.08f), trim, false);
                windows[i] = w;
            }

            // Ceiling lamps (visible sources for the point lights)
            float[] lx = { -6.5f, 0f, 6.5f };
            foreach (var x in lx)
            {
                Prim(PrimitiveType.Cylinder, "Lamp", room, new Vector3(x, H - 0.03f, 0.5f), new Vector3(1.4f, 0.03f, 1.4f), lampM, false);
                var l = new GameObject("Lamp Light").AddComponent<Light>();
                l.transform.SetParent(room, false);
                l.transform.localPosition = new Vector3(x, H - 0.4f, 0.5f);
                l.type = LightType.Point;
                l.range = 14f;
                l.intensity = 0.9f;
                l.color = new Color(1f, 0.92f, 0.8f);
            }

            // The city outside
            var city = new GameObject("City").transform;
            var bm = new[]
            {
                Mat("City A", new Color(0.45f, 0.48f, 0.66f), 0.2f), Mat("City B", new Color(0.56f, 0.52f, 0.70f), 0.2f),
                Mat("City C", new Color(0.40f, 0.56f, 0.64f), 0.2f),
            };
            var rnd = new System.Random(7);
            for (int i = 0; i < 70; i++)
            {
                float x = (float)(rnd.NextDouble() * 220 - 110);
                float zz = 25f + (float)(rnd.NextDouble() * 120);
                float h = 8f + (float)(rnd.NextDouble() * 40);
                float wdt = 6f + (float)(rnd.NextDouble() * 10);
                Box("Tower", city, new Vector3(x, -60f + h, zz), new Vector3(wdt, 120f, wdt), bm[i % 3], false);
            }
            return windows;
        }

        static HeroStand[] BuildStands()
        {
            var parent = new GameObject("Hero Stands").transform;
            var frame = Mat("Stand Frame", new Color(0.32f, 0.27f, 0.45f), 0.3f);
            var shelf = Mat("Stand Shelf", new Color(0.78f, 0.75f, 0.84f), 0.3f);
            var off = Mat("Lamp Off", new Color(0.25f, 0.23f, 0.30f), 0.4f);
            var lib = Object.FindAnyObjectByType<SoundLibrary>();

            var places = new (Hero hero, Vector3 pos, float yaw)[]
            {
                (Hero.Ember, new Vector3(-11.55f, 0, -4f), 90f),
                (Hero.Tide, new Vector3(-11.55f, 0, 4f), 90f),
                (Hero.Grove, new Vector3(11.55f, 0, 4f), -90f),
                (Hero.Spark, new Vector3(11.55f, 0, -4f), -90f),
            };
            var result = new HeroStand[4];
            for (int i = 0; i < 4; i++)
            {
                var (hero, pos, yaw) = places[i];
                var c = HeroInfo.Color(hero);
                var heroM = Mat("Hero " + hero, c, 0.3f);
                var on = Mat("Lamp On " + hero, c, 0.5f, 0f, c * 2.2f);

                var root = new GameObject(hero + " Stand").transform;
                root.SetParent(parent, false);
                root.localPosition = pos;
                root.localRotation = Quaternion.Euler(0f, yaw, 0f); // local +Z faces the room
                var st = root.gameObject.AddComponent<HeroStand>();
                st.hero = hero;

                Box("Back", root, new Vector3(0, 1.3f, -0.28f), new Vector3(2.7f, 2.6f, 0.06f), heroM);
                Box("Plinth", root, new Vector3(0, 0.08f, 0), new Vector3(2.7f, 0.16f, 0.6f), frame);
                Box("Post L", root, new Vector3(-1.3f, 1.2f, 0), new Vector3(0.1f, 2.4f, 0.6f), frame);
                Box("Post R", root, new Vector3(1.3f, 1.2f, 0), new Vector3(0.1f, 2.4f, 0.6f), frame);
                Box("Header", root, new Vector3(0, 2.3f, 0), new Vector3(2.7f, 0.3f, 0.6f), frame);
                Text(hero.ToString().ToUpperInvariant(), root, new Vector3(0, 2.72f, 0.05f), 0.09f, c);

                var slots = new List<Transform>();
                float[] shelfY = { 0.75f, 1.45f };
                foreach (var y in shelfY)
                {
                    Box("Shelf", root, new Vector3(0, y - 0.025f, 0), new Vector3(2.5f, 0.05f, 0.55f), shelf);
                    for (int k = 0; k < 5; k++)
                    {
                        var s = new GameObject("Slot " + slots.Count).transform;
                        s.SetParent(root, false);
                        s.localPosition = new Vector3(-0.96f + k * 0.48f, y, 0.02f);
                        slots.Add(s);
                    }
                }
                st.slots = slots.ToArray();

                var lamps = new List<Renderer>();
                for (int k = 0; k < 10; k++)
                {
                    var l = Prim(PrimitiveType.Sphere, "Lamp " + k, root, new Vector3(-1.08f + k * 0.24f, 2.3f, 0.3f),
                        Vector3.one * 0.1f, off, false);
                    lamps.Add(l.GetComponent<Renderer>());
                }
                st.lamps = lamps.ToArray();
                st.lampOff = off;
                st.lampOn = on;

                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(root, false);
                glow.transform.localPosition = new Vector3(0, 2.0f, 1.2f);
                glow.type = LightType.Point;
                glow.color = c;
                glow.range = 5f;
                glow.intensity = 0f;
                st.glow = glow;

                var humGo = new GameObject("Hum");
                humGo.transform.SetParent(root, false);
                humGo.transform.localPosition = new Vector3(0, 1.2f, 0.2f);
                st.hum = Source(humGo, Clip(lib, "hum_" + HeroInfo.Key(hero)), gSfx, 0.2f, true, true, 1.5f, 16f);
                result[i] = st;
            }
            return result;
        }

        struct Shape
        {
            public string name; public ItemMaterial mat; public PrimitiveType type; public Vector3 scale; public float half;
            public Shape(string n, ItemMaterial m, PrimitiveType t, Vector3 s, float h) { name = n; mat = m; type = t; scale = s; half = h; }
        }

        static readonly Shape[] Shapes =
        {
            new Shape("Gauntlet", ItemMaterial.Metal, PrimitiveType.Cylinder, new Vector3(0.16f, 0.11f, 0.16f), 0.11f),
            new Shape("Power Cell", ItemMaterial.Metal, PrimitiveType.Cylinder, new Vector3(0.1f, 0.15f, 0.1f), 0.15f),
            new Shape("Helmet", ItemMaterial.Metal, PrimitiveType.Sphere, new Vector3(0.28f, 0.24f, 0.28f), 0.12f),
            new Shape("Cape", ItemMaterial.Cloth, PrimitiveType.Cube, new Vector3(0.38f, 0.06f, 0.28f), 0.03f),
            new Shape("Mask", ItemMaterial.Cloth, PrimitiveType.Cube, new Vector3(0.24f, 0.05f, 0.12f), 0.025f),
            new Shape("Scarf", ItemMaterial.Cloth, PrimitiveType.Cube, new Vector3(0.4f, 0.05f, 0.1f), 0.025f),
            new Shape("Training Crate", ItemMaterial.Wood, PrimitiveType.Cube, new Vector3(0.26f, 0.26f, 0.26f), 0.13f),
            new Shape("Practice Staff", ItemMaterial.Wood, PrimitiveType.Cube, new Vector3(0.4f, 0.06f, 0.06f), 0.03f),
            new Shape("Orb", ItemMaterial.Plastic, PrimitiveType.Sphere, new Vector3(0.2f, 0.2f, 0.2f), 0.1f),
            new Shape("Comm Badge", ItemMaterial.Plastic, PrimitiveType.Cylinder, new Vector3(0.18f, 0.02f, 0.18f), 0.02f),
        };

        static void BuildItems()
        {
            var parent = new GameObject("Pile").transform;
            var rnd = new System.Random(42);
            int n = 0;
            foreach (var hero in HeroInfo.All)
            {
                var c = HeroInfo.Color(hero);
                foreach (var sh in Shapes)
                {
                    Material m;
                    switch (sh.mat)
                    {
                        case ItemMaterial.Metal: m = Mat(hero + " Metal", Color.Lerp(c, Color.white, 0.15f), 0.65f, 0.5f); break;
                        case ItemMaterial.Cloth: m = Mat(hero + " Cloth", c, 0.05f); break;
                        case ItemMaterial.Wood: m = Mat(hero + " Wood", Color.Lerp(c, new Color(0.55f, 0.38f, 0.25f), 0.4f), 0.25f); break;
                        default: m = Mat(hero + " Plastic", Color.Lerp(c, Color.white, 0.08f), 0.75f); break;
                    }
                    var g = Prim(sh.type, hero + " " + sh.name, parent, Vector3.zero, sh.scale, m);
                    if (sh.type == PrimitiveType.Cylinder)
                    {
                        Object.DestroyImmediate(g.GetComponent<Collider>());
                        var mc = g.AddComponent<MeshCollider>();
                        mc.convex = true;
                    }
                    float ang = (float)(rnd.NextDouble() * Math.PI * 2);
                    float rad = (float)Math.Sqrt(rnd.NextDouble()) * 2.0f;
                    g.transform.position = new Vector3(Mathf.Cos(ang) * rad, 0.3f + n * 0.07f, 0.8f + Mathf.Sin(ang) * rad);
                    g.transform.rotation = Quaternion.Euler((float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f);

                    var rb = g.AddComponent<Rigidbody>();
                    rb.mass = sh.mat == ItemMaterial.Metal ? 1.2f : sh.mat == ItemMaterial.Wood ? 0.8f : sh.mat == ItemMaterial.Cloth ? 0.3f : 0.4f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    rb.angularDamping = 0.3f;

                    var it = g.AddComponent<TidyItem>();
                    it.hero = hero;
                    it.material = sh.mat;
                    it.displayName = hero + " " + sh.name;
                    it.halfHeight = sh.half;
                    n++;
                }
            }
        }

        /// <summary>Lets the pile fall and settle in the editor so the game starts with a calm heap.</summary>
        static void SettleItems()
        {
            var old = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            Physics.SyncTransforms();
            for (int i = 0; i < 700; i++) Physics.Simulate(0.02f);
            Physics.simulationMode = old;
            foreach (var rb in Object.FindObjectsByType<Rigidbody>())
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        static (PlayerMotor, Interactor) BuildPlayer()
        {
            var p = new GameObject("Player");
            p.transform.position = new Vector3(0f, 0.02f, -6.5f);
            var cc = p.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.3f;
            cc.minMoveDistance = 0f; // else tiny moves at high frame rates are skipped

            var eye = new GameObject("Eye").transform;
            eye.SetParent(p.transform, false);
            eye.localPosition = new Vector3(0, 1.65f, 0);
            var cam = eye.gameObject.AddComponent<Camera>();
            cam.tag = "MainCamera";
            eye.gameObject.tag = "MainCamera";
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            eye.gameObject.AddComponent<AudioListener>();

            var hold = new GameObject("Hold Point").transform;
            hold.SetParent(eye, false);
            hold.localPosition = new Vector3(0, -0.2f, 1f);

            var motor = p.AddComponent<PlayerMotor>();
            motor.cameraPivot = eye;
            var it = eye.gameObject.AddComponent<Interactor>();
            it.view = cam;
            it.holdPoint = hold;
            it.motor = motor;
            return (motor, it);
        }

        static void BuildTv()
        {
            var lib = Object.FindAnyObjectByType<SoundLibrary>();
            var tv = new GameObject("TV").transform;
            tv.position = new Vector3(0, 2.7f, -8.9f);
            Box("Frame", tv, Vector3.zero, new Vector3(2.5f, 1.45f, 0.12f), Mat("TV Frame", new Color(0.22f, 0.20f, 0.30f), 0.4f));
            var screen = Box("Screen", tv, new Vector3(0, 0, 0.065f), new Vector3(2.3f, 1.28f, 0.01f),
                Mat("TV Screen", new Color(0.16f, 0.20f, 0.34f), 0.6f, 0f, new Color(0.1f, 0.12f, 0.2f)), false);
            Text("CITY 9 NEWS", tv, new Vector3(0, 0.38f, 0.075f), 0.05f, Color.white);
            Text("HEROES SAVE THE HARBOUR!", tv, new Vector3(0, -0.4f, 0.075f), 0.02f, new Color(1f, 0.9f, 0.5f));
            var news = tv.gameObject.AddComponent<TvNews>();
            news.screen = screen.GetComponent<Renderer>();
            news.speaker = Source(tv.gameObject, Clip(lib, "tv_jingle"), gSfx, 0.8f, false, true, 2f, 30f);
        }

        static MiniGame BuildGameAudio(GameObject game, Transform[] windows)
        {
            var lib = game.GetComponent<SoundLibrary>();
            var mg = game.AddComponent<MiniGame>();

            var amb = new GameObject("Ambience");
            amb.transform.SetParent(game.transform, false);
            var city = Source(amb, Clip(lib, "amb_city"), gAmb, 0.55f, true, false);
            city.playOnAwake = true;
            var roomGo = new GameObject("Room Tone");
            roomGo.transform.SetParent(amb.transform, false);
            var room = Source(roomGo, Clip(lib, "amb_room"), gAmb, 0.3f, true, false);
            room.playOnAwake = true;
            foreach (var w in windows)
            {
                Source(w.gameObject, Clip(lib, "amb_wind"), gAmb, 0.45f, true, true, 1.5f, 14f);
                w.gameObject.AddComponent<LoopStart>();
            }

            string[] layers = { "music_base", "music_marimba", "music_drums", "music_bells", "music_strings" };
            var srcs = new AudioSource[layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                var go = new GameObject("Music " + layers[i].Substring(6));
                go.transform.SetParent(game.transform, false);
                srcs[i] = Source(go, Clip(lib, layers[i]), gMusic, 0f, true, false);
                var lp = go.AddComponent<AudioLowPassFilter>();
                lp.cutoffFrequency = 22000f;
            }
            mg.musicLayers = srcs;

            var vgo = new GameObject("Victory");
            vgo.transform.SetParent(game.transform, false);
            mg.victory = Source(vgo, Clip(lib, "victory"), gMusic, 1f, false, false);
            return mg;
        }
    }
}
