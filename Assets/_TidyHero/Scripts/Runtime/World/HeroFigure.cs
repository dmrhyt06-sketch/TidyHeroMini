using TidyHero.Tidy;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.World
{
    /// <summary>Procedural poses of the hero figures (directions of the limbs in their parent's space, blended).</summary>
    public enum HeroPose { Hover, Wave, FlyFist, FlyArmsBack, FlyTwoFists, Ride, Help, Guard, Punch, Block, Blast, Recoil, Tumble, Menace, Victory, Spray, Dive, Zip, Soar }

    /// <summary>Each hero's body language: how they hover, wave and fly (set from the look / the worn figure).</summary>
    public enum HeroStyle { Classic, Fire, Water, Nature, Volt, Brawler, Sun }

    /// <summary>Where a flight jet comes out: the soles (along the shins), the rear edge of Grove's leaf sail, or the hands
    /// (each hero's power smouldering round the fists: flames, droplets, leaves, crackles, energy, sun motes).</summary>
    public enum JetSource { Feet, Sail, Hands }

    /// <summary>
    /// One hero / villain figure built at runtime from the baked <see cref="HeroFigureData"/>: a 23-bone rig, one
    /// SkinnedMeshRenderer, a rigid chest emblem (and Grove's leaf glider), all on the shared HeroFigure material with
    /// this figure's colours in a property block (<see cref="HeroLooks"/>). Whoever moves the root (the world events)
    /// sets <see cref="Pose"/>; this component blends the limbs toward it, animates waves / flutter, swings the cape from
    /// the root's own velocity (lift, trailing in flight, spread) and drives its trail emitters. No lights, no shadows,
    /// nothing allocated per frame.
    /// </summary>
    public sealed class HeroFigure : MonoBehaviour
    {
        static HeroFigureData data;
        static bool loaded;
        static readonly System.Diagnostics.Stopwatch watch = new();
        static int cpuFrame = -1;
        static double cpuThisFrame;

        /// <summary>CPU time of all hero figures' LateUpdate in the last finished frame (ms).</summary>
        public static double CpuMs { get; private set; }
        public static int Alive { get; private set; }
        /// <summary>Bytes allocated by all figures' LateUpdate since the last reset (test hook: must stay 0 in flight).</summary>
        public static long AllocBytes;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { data = null; loaded = false; CpuMs = 0; cpuFrame = -1; cpuThisFrame = 0; Alive = 0; AllocBytes = 0; System.Array.Clear(castBusy, 0, castBusy.Length); }

        // ---- Who is who (round 36e, owner: "a hero busy in one event - putting out a fire, flying by, fighting - showed up in another
        // one at the same time or came to wave; the same hero may only ever be in ONE event"): every figure is a cast member;
        // Create refuses one who is already out there, so each event picks among the free ones (IsBusy). Freed when the figure
        // leaves (Retire -> ReleaseCast) or is destroyed.

        /// <summary>Cast keys: 0-4 = our five (HeroId), Brightbolt, Solvane, the villains Cinderveil and Dreadcrown.</summary>
        public const int CastBrightbolt = 5, CastSolvane = 6, CastCinderveil = 7, CastDreadcrown = 8, CastCount = 9;
        static readonly bool[] castBusy = new bool[CastCount];

        /// <summary>The cast key of a figure built from these arguments (-1 = the anonymous young waver: no limit).</summary>
        public static int CastKeyOf(HeroLook look, HeroId hero, TripoKind tripo) => tripo switch
        {
            TripoKind.Hero => CastBrightbolt,
            TripoKind.Caped => CastSolvane,
            TripoKind.Villain => CastDreadcrown,
            _ => look == HeroLook.Villain ? CastCinderveil : look == HeroLook.Waver ? -1 : (int)look,
        };

        /// <summary>True while that cast member is out in some event.</summary>
        public static bool IsBusy(int castKey) => castKey >= 0 && castKey < CastCount && castBusy[castKey];
        public static bool IsBusy(HeroId hero) => IsBusy((int)hero);

        /// <summary>This figure's cast key (-1 none / released).</summary>
        public int CastKey { get; private set; } = -1;

        /// <summary>The figure is leaving its event: its hero may appear elsewhere again.</summary>
        public void ReleaseCast()
        {
            if (CastKey >= 0) castBusy[CastKey] = false;
            CastKey = -1;
        }

        /// <summary>Test hook: how many cast members are out right now.</summary>
        public static int BusyCount { get { int n = 0; foreach (bool b in castBusy) if (b) n++; return n; } }

        public static HeroFigureData Data
        {
            get
            {
                if (!loaded) { loaded = true; data = Resources.Load<HeroFigureData>(HeroFigureData.ResourcePath); }
                return data;
            }
        }

        public static bool Available
        {
            get
            {
                HeroFigureData d = Data;
                return d && d.bodies != null && d.bodies.Length >= 7 && d.material && d.boneRest != null && d.boneRest.Length == HeroFigureData.BoneCount;
            }
        }

        public HeroLook Look { get; private set; }
        public HeroId Hero { get; private set; }
        public float Scale { get; private set; } = 1f;

        /// <summary>Target pose; the limbs ease toward it at <see cref="PoseSharpness"/> (1/s).</summary>
        public HeroPose Pose = HeroPose.Hover;
        public float PoseSharpness = 7f;
        /// <summary>Extra cape lift (degrees) and sideways spread (degrees), e.g. the villain's menace.</summary>
        public float CapeLift, CapeSpread;
        /// <summary>Wave speed of the waving arm (0 = still).</summary>
        public float WaveRate = 7f;

        /// <summary>World direction both arms point in the Spray pose (Tide's hose blast); zero = straight ahead.</summary>
        public Vector3 Aim;
        /// <summary>Flight-jet multiplier set by the events (0 = off). The jets are off on their own while tumbling.</summary>
        public float Thrust = 1f;

        public Transform Bone(int i) => bones[i];
        public Transform HandR => bones[HeroFigureData.HandR];
        public Transform HandL => bones[HeroFigureData.HandL];
        /// <summary>Tripo-made figure worn over the (then hidden) built body, or None.</summary>
        public TripoKind Tripo => skin != null ? skin.Entry.kind : TripoKind.None;
        public TripoSkin Skin => skin;

        /// <summary>Middle of the open palm (world): the wrist bone plus ~8.5 cm along the forearm, scaled. A Tripo figure:
        /// the middle knuckle of its sculpted fist / claw.</summary>
        public Vector3 Palm(bool right) => orb ? orb.Center : HandPoint(right);

        /// <summary>The dark-energy orb between the hands (Dreadcrown), or null. While it exists, <see cref="Palm"/> and
        /// <see cref="PalmsMid"/> are its centre: beams and charge glows come out of it.</summary>
        public DarkOrb Orb => orb;
        DarkOrb orb;

        /// <summary>Gives this figure the spinning dark-energy orb held between its hands (arms cradle / push it).</summary>
        public DarkOrb AddDarkOrb()
        {
            if (orb) return orb;
            orb = DarkOrb.Create(transform, Scale);
            if (orb) orb.Snap(Pose, OrbPoint(), Scale);
            return orb;
        }

        /// <summary>Where the orb sits: between the hands, a little in front (well in front while it is pushed at a foe).</summary>
        Vector3 OrbPoint()
        {
            Vector3 mid = (HandPoint(true) + HandPoint(false)) * 0.5f;
            float ahead = Pose == HeroPose.Blast || Pose == HeroPose.Punch ? 0.95f : Pose == HeroPose.Victory ? 0.3f : 0.4f;
            Vector3 fwd = Pose == HeroPose.Victory ? transform.up : transform.forward;
            return mid + fwd * (DarkOrb.BaseRadius * Scale * (orb ? orb.Size : 1f) * ahead);
        }

        /// <summary>The hand point itself (knuckles of a Tripo figure, else the palm middle), whatever is held.</summary>
        public Vector3 HandPoint(bool right)
        {
            if (skin != null)
            {
                Transform k = right ? skin.KnuckleR : skin.KnuckleL;
                if (k) return k.position;
            }
            Transform h = bones[right ? HeroFigureData.HandR : HeroFigureData.HandL];
            Transform f = bones[right ? HeroFigureData.ForeArmR : HeroFigureData.ForeArmL];
            Vector3 d = h.position - f.position;
            return h.position + (d.sqrMagnitude > 1e-8f ? d.normalized : transform.forward) * (0.085f * Scale);
        }

        /// <summary>Between both palms (the Spray pose holds them together).</summary>
        public Vector3 PalmsMid => (Palm(true) + Palm(false)) * 0.5f;
        public Transform Chest => skin != null && skin.Bones[HeroFigureData.Chest] ? skin.Bones[HeroFigureData.Chest] : bones[HeroFigureData.Chest];
        public Vector3 Velocity => velocity;
        public SkinnedMeshRenderer Body => skin != null ? skin.Renderer : body;
        TripoSkin skin;

        Transform[] bones;
        Quaternion[] current;
        Vector3[] restDir;
        Vector3[] restLocal;
        SkinnedMeshRenderer body;
        MeshRenderer emblem, glider;
        MaterialPropertyBlock block;
        Vector3 lastPos, velocity;
        bool first = true;
        float clock, flutterAmpShown = -1f;
        Quaternion capeR, capeL;

        // ---- Trail / effect emitters (driven here so the director doesn't need a per-figure loop) ----
        struct Emitter { public Transform t; public Vector3 basePos; public float orbitR, orbitRate, phase, jitter; }
        readonly Emitter[] emitters = new Emitter[6];
        int emitterCount;
        ParticleSystem fx;
        float fxRate, fxAccum, fxMinSpeed;

        public static HeroFigure Create(HeroLook look, HeroId hero, float scale, string name = null, TripoKind tripo = TripoKind.None)
        {
            if (!Available) return null;
            if (tripo != TripoKind.None && !TripoSkin.Available(tripo)) return null;
            int cast = CastKeyOf(look, hero, tripo);
            if (IsBusy(cast)) return null;      // already out in another event: never the same hero twice at once
            // the five team heroes wear their Blender-made figures whenever those are baked
            if (tripo == TripoKind.None && TripoSkin.Available(TripoSkin.AuthoredFor(look))) tripo = TripoSkin.AuthoredFor(look);
            var go = new GameObject(name ?? $"Hero_{look}");
            var fig = go.AddComponent<HeroFigure>();
            fig.Init(look, hero, scale);
            if (tripo != TripoKind.None) fig.WearTripo(tripo);
            fig.Style = StyleOf(look, tripo);
            fig.CastKey = cast;
            if (cast >= 0) castBusy[cast] = true;
            return fig;
        }

        /// <summary>Body language of this figure (hover stance, wave, flight pose).</summary>
        public HeroStyle Style { get; private set; }

        static HeroStyle StyleOf(HeroLook look, TripoKind kind) => kind switch
        {
            TripoKind.Hero => HeroStyle.Brawler,
            TripoKind.Caped => HeroStyle.Sun,
            _ => look switch
            {
                HeroLook.Ember => HeroStyle.Fire, HeroLook.Tide => HeroStyle.Water, HeroLook.Grove => HeroStyle.Nature,
                HeroLook.Spark => HeroStyle.Volt, _ => HeroStyle.Classic,
            },
        };

        /// <summary>How this hero flies: Team one fist forward, Ember a rocket (arms back), Tide a diver (hands together, dolphin
        /// kick), Grove under his leaf sail, Spark a crouched sprinter streak, Brightbolt a battering ram (both fists), Solvane
        /// soaring with the arms spread like rays; villains arms back.</summary>
        public HeroPose FlyPose => Style switch
        {
            HeroStyle.Fire => HeroPose.FlyArmsBack,
            HeroStyle.Water => HeroPose.Dive,
            HeroStyle.Nature => HeroPose.Ride,
            HeroStyle.Volt => HeroPose.Zip,
            HeroStyle.Brawler => HeroPose.FlyTwoFists,
            HeroStyle.Sun => HeroPose.Soar,
            _ => Look == HeroLook.Villain ? HeroPose.FlyArmsBack : HeroPose.FlyFist,
        };

        /// <summary>The tempo this hero waves at (Spark fast, Grove slow and calm...).</summary>
        public float StyleWaveRate => Style switch
        {
            HeroStyle.Fire => 10f, HeroStyle.Water => 4.6f, HeroStyle.Nature => 3.2f, HeroStyle.Volt => 13.5f,
            HeroStyle.Brawler => 8.5f, HeroStyle.Sun => 4.2f, _ => 7f,
        };

        /// <summary>Hides the built body and puts the Tripo-made figure on the same rig (it follows every pose).</summary>
        void WearTripo(TripoKind kind)
        {
            skin = TripoSkin.Create(this, bones, kind);
            if (skin == null) return;
            body.enabled = false;
            emblem.enabled = false;
            if (glider && kind != TripoKind.Grove) glider.enabled = false;   // Grove keeps his leaf sail
            skin.Retarget();
        }

        void Init(HeroLook look, HeroId hero, float scale)
        {
            HeroFigureData d = Data;
            Look = look;
            Scale = scale;
            transform.localScale = Vector3.one * scale;
            int nb = d.boneRest.Length;
            bones = new Transform[nb];
            current = new Quaternion[nb];
            restDir = new Vector3[nb];
            restLocal = new Vector3[nb];
            for (int i = 0; i < nb; i++)
            {
                var b = new GameObject(d.boneNames[i]).transform;
                int parent = d.boneParents[i];
                b.SetParent(parent < 0 ? transform : bones[parent], false);
                restLocal[i] = parent < 0 ? d.boneRest[i] : d.boneRest[i] - d.boneRest[parent];
                b.localPosition = restLocal[i];
                bones[i] = b;
                current[i] = Quaternion.identity;
            }
            // Rest directions of the limb segments (toward the child joint).
            void Dir(int bone, int child) => restDir[bone] = (d.boneRest[child] - d.boneRest[bone]).normalized;
            Dir(HeroFigureData.UpperArmR, HeroFigureData.ForeArmR); Dir(HeroFigureData.ForeArmR, HeroFigureData.HandR);
            Dir(HeroFigureData.UpperArmL, HeroFigureData.ForeArmL); Dir(HeroFigureData.ForeArmL, HeroFigureData.HandL);
            Dir(HeroFigureData.ThighR, HeroFigureData.ShinR); Dir(HeroFigureData.ShinR, HeroFigureData.FootR);
            Dir(HeroFigureData.ThighL, HeroFigureData.ShinL); Dir(HeroFigureData.ShinL, HeroFigureData.FootL);

            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            body = bodyGo.AddComponent<SkinnedMeshRenderer>();
            body.sharedMesh = d.bodies[(int)look];
            body.bones = bones;
            body.rootBone = bones[HeroFigureData.Hips];
            body.localBounds = new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(2.6f, 3.4f, 2.6f));
            body.updateWhenOffscreen = false;
            body.quality = SkinQuality.Bone4;
            body.skinnedMotionVectors = false;
            Setup(body, d.material);

            var em = new GameObject("Emblem");
            em.transform.SetParent(bones[HeroFigureData.Chest], false);
            em.AddComponent<MeshFilter>();
            emblem = em.AddComponent<MeshRenderer>();
            Setup(emblem, d.material);

            if (look == HeroLook.Grove && d.glider)
            {
                var gl = new GameObject("Leaf Sail");
                gl.transform.SetParent(transform, false);
                gl.transform.localScale = Vector3.zero;
                gl.AddComponent<MeshFilter>().sharedMesh = d.glider;
                glider = gl.AddComponent<MeshRenderer>();
                Setup(glider, d.material);
            }

            block = new MaterialPropertyBlock();
            SetHero(hero);
            Alive++;
        }

        static void Setup(Renderer r, Material m)
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        void OnDestroy() { Alive--; ReleaseCast(); }

        /// <summary>Colours + emblem of this hero (the waving hero can be any of the five).</summary>
        public void SetHero(HeroId hero)
        {
            Hero = hero;
            HeroFigureData d = Data;
            HeroLooks.Apply(block, Look, hero, Scale);
            body.SetPropertyBlock(block);
            int emblemId = Look == HeroLook.Waver ? HeroFigureData.EmblemWaver + HeroLooks.EmblemOf(hero) : (int)Look;
            emblem.GetComponent<MeshFilter>().sharedMesh = d.emblems[emblemId];            emblem.SetPropertyBlock(block);
            if (glider) glider.SetPropertyBlock(block);
            flutterAmpShown = -1f;
            handsShown = -1;
        }

        /// <summary>Jump to the target pose now (first frame of an event).</summary>
        public void SnapPose()
        {
            EvaluatePose(Pose, clock);
            for (int i = 0; i < 17; i++) current[i] = target[i];
            hipDropCur = hipDrop;
            sail = Pose == HeroPose.Ride ? 1f : 0f;
            if (skin != null)
            {
                OpenHands(Pose, out float r, out float l);
                skin.OpenR = r; skin.OpenL = l; skin.TwistR = skin.TwistL = skin.RelaxL = Pose == HeroPose.Wave ? 1f : 0f;
            }
            Apply();
            if (orb) orb.Snap(Pose, OrbPoint(), Scale);
        }

        // ---------------- Emitters ----------------

        /// <summary>A child point (for a TrailRenderer) on a bone, optionally orbiting (water ribbons) or jittering (lightning).</summary>
        public Transform AddEmitter(int bone, Vector3 localPos, float orbitRadius = 0f, float orbitRate = 0f, float phase = 0f, float jitter = 0f)
        {
            if (emitterCount >= emitters.Length) return null;
            var t = new GameObject("Trail Point").transform;
            Transform parent = bone < 0 ? transform : bones[bone];
            if (skin != null && bone >= 0 && bone < skin.Bones.Length && skin.Bones[bone])
            {
                // on the Tripo figure's own bone (its proportions differ); offsets converted into that bone's units
                Transform sb = skin.Bones[bone];
                float k = transform.lossyScale.x / Mathf.Max(1e-6f, sb.lossyScale.x);
                localPos = sb.InverseTransformVector(transform.TransformVector(localPos));
                orbitRadius *= k;
                jitter *= k;
                parent = sb;
            }
            t.SetParent(parent, false);
            t.localPosition = localPos;
            emitters[emitterCount++] = new Emitter { t = t, basePos = localPos, orbitR = orbitRadius, orbitRate = orbitRate, phase = phase, jitter = jitter };
            return t;
        }

        /// <summary>Particles emitted while moving faster than <paramref name="minSpeed"/> (embers, leaves, crackles).</summary>
        public void SetFx(ParticleSystem system, float perSecond, float minSpeed = 4f)
        {
            fx = system;
            fxRate = perSecond;
            fxMinSpeed = minSpeed;
        }

        /// <summary>Stops trails / particles (before the figure is destroyed).</summary>
        public void StopEffects()
        {
            fxRate = 0f;
            Thrust = 0f;
            for (int i = 0; i < emitterCount; i++)
                if (emitters[i].t && emitters[i].t.TryGetComponent(out TrailRenderer tr)) tr.emitting = false;
            for (int i = 0; i < 2; i++) if (bolts[i]) bolts[i].enabled = false;
        }

        // ---------------- Flight jets (thrust from the soles, or wind off Grove's sail) ----------------

        struct Jet
        {
            public ParticleSystem ps;
            public JetSource src;
            public float rate, speed, spread, accum, inherit;
            public Color a, b;
            public bool heroColour;
        }

        readonly Jet[] jets = new Jet[5];
        int jetCount, jetSide;
        ParticleSystem.EmitParams jetParams;
        readonly LineRenderer[] bolts = new LineRenderer[2];
        readonly Vector3[] boltPts = new Vector3[7];
        readonly Vector3[] boltOffsets = new Vector3[14];
        float boltLength, boltTimer;

        /// <summary>
        /// A jet layer: <paramref name="perSecond"/> particles (shared between both feet) leaving the source at
        /// <paramref name="speed"/> x scale m/s along it (feet: along the shins = away from the soles, opposite to the
        /// thrust), spread by <paramref name="spread"/>, coloured between a and b (or the hero colour: the waver).
        /// <paramref name="inherit"/> = share of the figure's own velocity the particles keep (0 = left behind = a trail).
        /// </summary>
        public void AddJet(ParticleSystem system, JetSource source, float perSecond, float speed, float spread, Color a, Color b,
                           float inherit = 0f, bool heroColour = false)
        {
            if (!system || jetCount >= jets.Length) return;
            jets[jetCount++] = new Jet { ps = system, src = source, rate = perSecond, speed = speed, spread = spread, a = a, b = b, inherit = inherit, heroColour = heroColour };
        }

        /// <summary>Two crackling zigzag bolts out of the soles (Spark), <paramref name="length"/> m before scale.</summary>
        public void SetBolts(LineRenderer right, LineRenderer left, float length)
        {
            bolts[0] = right;
            bolts[1] = left;
            boltLength = length;
            for (int i = 0; i < 2; i++) if (bolts[i]) { bolts[i].positionCount = boltPts.Length; bolts[i].useWorldSpace = true; }
        }

        /// <summary>Out of the sole: the point under the foot and the direction along the shin (away from the body).</summary>
        void SoleSource(int side, out Vector3 pos, out Vector3 dir)
        {
            Transform[] b = skin != null ? skin.Bones : bones; // a Tripo figure: its own feet (other proportions)
            Transform foot = b[side == 0 ? HeroFigureData.FootR : HeroFigureData.FootL];
            Transform shin = b[side == 0 ? HeroFigureData.ShinR : HeroFigureData.ShinL];
            if (!foot || !shin) { foot = bones[side == 0 ? HeroFigureData.FootR : HeroFigureData.FootL]; shin = bones[side == 0 ? HeroFigureData.ShinR : HeroFigureData.ShinL]; }
            dir = foot.position - shin.position;
            dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : -transform.up;
            pos = foot.position + dir * (0.075f * Scale);
        }

        /// <summary>Off a hand: the knuckles / palm, rising and leaving along the forearm.</summary>
        void HandSource(int side, out Vector3 pos, out Vector3 dir)
        {
            bool right = side == 0;
            pos = HandPoint(right);
            Transform[] b = skin != null ? skin.Bones : bones;
            Transform fore = b[right ? HeroFigureData.ForeArmR : HeroFigureData.ForeArmL];
            Vector3 along = fore ? pos - fore.position : Vector3.zero;
            along = along.sqrMagnitude > 1e-8f ? along.normalized : transform.up;
            dir = (Vector3.up * 0.65f + along * 0.35f).normalized;
        }

        void SailSource(int side, out Vector3 pos, out Vector3 dir)
        {
            pos = transform.TransformPoint(new Vector3(side == 0 ? 0.78f : -0.78f, 1.95f, -0.8f));
            Vector3 back = transform.TransformDirection(new Vector3(0f, -0.25f, -1f)).normalized;
            float sp = velocity.magnitude;
            dir = sp > 2f ? Vector3.Slerp(back, -velocity / sp, 0.7f) : back;
        }

        void UpdateJets(float dt)
        {
            float thrust = Pose == HeroPose.Tumble ? 0f : Thrust;
            bool boltsOn = thrust > 0.05f && gameObject.activeInHierarchy;
            for (int i = 0; i < 2; i++) if (bolts[i] && bolts[i].enabled != boltsOn) bolts[i].enabled = boltsOn;
            if (thrust <= 0f) return;
            // a little more while really flying, never nothing while hovering
            float sp = velocity.magnitude / Mathf.Max(1f, Scale);
            float boost = 0.6f + 0.6f * Mathf.Clamp01(sp / 14f);
            Color hero = HeroInfo.Color(Hero);
            Vector3 step = velocity * dt;
            for (int j = 0; j < jetCount; j++)
            {
                ref Jet jet = ref jets[j];
                if (!jet.ps) continue;
                jet.accum += jet.rate * thrust * boost * dt;
                int n = (int)jet.accum;
                if (n <= 0) continue;
                jet.accum -= n;
                for (int k = 0; k < n; k++)
                {
                    jetSide ^= 1;
                    Vector3 pos, dir;
                    if (jet.src == JetSource.Sail) SailSource(jetSide, out pos, out dir);
                    else if (jet.src == JetSource.Hands) HandSource(jetSide, out pos, out dir);
                    else SoleSource(jetSide, out pos, out dir);
                    float r = Random.value;
                    jetParams.position = pos - step * r;                     // spread over this frame's travel (no clumps at speed)
                    jetParams.velocity = (dir + Random.insideUnitSphere * jet.spread) * (jet.speed * Scale * Random.Range(0.75f, 1.25f)) + velocity * jet.inherit;
                    jetParams.startColor = jet.heroColour ? Color.Lerp(hero, Color.white, r * 0.45f) : Color.Lerp(jet.a, jet.b, r);
                    jet.ps.Emit(jetParams, 1);
                }
            }
        }

        void UpdateBolts(float dt)
        {
            if (!bolts[0] || !bolts[0].enabled) return;
            boltTimer -= dt;
            if (boltTimer <= 0f)
            {
                boltTimer = Random.Range(0.04f, 0.08f);       // re-crackle
                for (int i = 0; i < boltOffsets.Length; i++) boltOffsets[i] = Random.insideUnitSphere;
            }
            for (int side = 0; side < 2; side++)
            {
                if (!bolts[side]) continue;
                SoleSource(side, out Vector3 pos, out Vector3 dir);
                float len = boltLength * Scale * (0.8f + 0.4f * Mathf.Clamp01(velocity.magnitude / (12f * Mathf.Max(1f, Scale))));
                for (int i = 0; i < boltPts.Length; i++)
                {
                    float u = i / (boltPts.Length - 1f);
                    Vector3 off = i == 0 ? Vector3.zero : Vector3.ProjectOnPlane(boltOffsets[side * 7 + i], dir) * (0.16f * Scale * Mathf.Sqrt(u));
                    boltPts[i] = pos + dir * (len * u) - velocity * (dt * u) + off;
                }
                bolts[side].SetPositions(boltPts);
            }
        }

        // ---------------- Poses ----------------

        readonly Quaternion[] target = new Quaternion[17];
        float hipDrop, hipDropCur;

        static Vector3 V(float x, float y, float z) => new(x, y, z);
        static Vector3 M(Vector3 v) => new(-v.x, v.y, v.z);

        void Arm(int upper, Vector3 du, Vector3 df)
        {
            Quaternion u = Quaternion.FromToRotation(restDir[upper], du.normalized);
            target[upper] = u;
            target[upper + 1] = Quaternion.FromToRotation(restDir[upper + 1], Quaternion.Inverse(u) * df.normalized);
            target[upper + 2] = Quaternion.identity;
        }

        void Leg(int thigh, Vector3 dt, Vector3 ds, float footPitch)
        {
            Quaternion u = Quaternion.FromToRotation(restDir[thigh], dt.normalized);
            target[thigh] = u;
            Quaternion s = Quaternion.FromToRotation(restDir[thigh + 1], Quaternion.Inverse(u) * ds.normalized);
            target[thigh + 1] = s;
            target[thigh + 2] = Quaternion.Euler(footPitch, 0f, 0f);
        }

        void Spine(Vector3 hips, Vector3 spine, Vector3 chest, Vector3 neck, Vector3 head)
        {
            target[HeroFigureData.Hips] = Quaternion.Euler(hips);
            target[HeroFigureData.Spine] = Quaternion.Euler(spine);
            target[HeroFigureData.Chest] = Quaternion.Euler(chest);
            target[HeroFigureData.Neck] = Quaternion.Euler(neck);
            target[HeroFigureData.Head] = Quaternion.Euler(head);
        }

        void EvaluatePose(HeroPose pose, float t)
        {
            // Small living sway so nothing ever freezes.
            float s1 = Mathf.Sin(t * 1.9f + phaseSeed), s2 = Mathf.Sin(t * 2.7f + phaseSeed * 1.7f);
            hipDrop = 0f;
            switch (pose)
            {
                case HeroPose.Wave when Style != HeroStyle.Classic:
                    StyleWave(t, Mathf.Sin(t * WaveRate), s1, s2);
                    break;
                case HeroPose.Hover when Style != HeroStyle.Classic || Tripo == TripoKind.Team:
                    StyleHover(t, s1, s2);
                    break;
                case HeroPose.Dive: // Tide: hands together ahead, head tucked between the arms, a dolphin kick
                {
                    float kick = Mathf.Sin(t * 5.2f + phaseSeed);
                    Spine(V(0f, 0f, 0f), V(kick * 3f, 0f, 0f), V(-kick * 4f, s1 * 2f, 0f), V(-12f, 0f, 0f), V(-18f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.16f, 1f, 0.08f), V(-0.08f, 1f, 0.04f));
                    Arm(HeroFigureData.UpperArmL, M(V(0.16f, 1f, 0.08f)), M(V(-0.08f, 1f, 0.04f)));
                    Leg(HeroFigureData.ThighR, V(0.03f, -1f, 0.08f * kick), V(0f, -1f, -0.12f + 0.32f * kick), 50f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, 0.08f * kick), V(0f, -1f, -0.12f + 0.32f * kick), 50f);
                    break;
                }
                case HeroPose.Zip: // Spark: a crouched sprinter streak, one fist ahead, one arm flung back, twitching with charge
                {
                    float j = Mathf.Sin(t * 31f) * Mathf.Sin(t * 17f + 1f);
                    Spine(V(0f, 0f, 0f), V(6f, 0f, 0f), V(8f, s1 * 3f + j * 3f, 0f), V(-18f, j * 4f, 0f), V(-24f, j * 6f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.22f, 0.9f, 0.35f), V(0.05f, 1f, 0.25f + j * 0.06f));
                    Arm(HeroFigureData.UpperArmL, V(-0.28f, -0.85f, -0.45f), V(-0.15f, -0.7f, -0.7f + j * 0.06f));
                    Leg(HeroFigureData.ThighR, V(0.06f, -0.55f, 0.8f), V(0f, -1f, -0.3f), 30f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, -0.25f + j * 0.05f), V(0f, -0.8f, -0.6f), 45f);
                    break;
                }
                case HeroPose.Soar: // Solvane: chest up, arms spread wide like the sun's rays, legs together
                    Spine(V(0f, 0f, 0f), V(-4f, 0f, 0f), V(-8f, s1 * 2f, 0f), V(-22f, 0f, 0f), V(-26f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.95f, 0.28f + s2 * 0.03f, -0.12f), V(1f, 0.34f, -0.05f));
                    Arm(HeroFigureData.UpperArmL, M(V(0.95f, 0.28f - s2 * 0.03f, -0.12f)), M(V(1f, 0.34f, -0.05f)));
                    Leg(HeroFigureData.ThighR, V(0.02f, -1f, -0.06f), V(0f, -1f, -0.12f + s1 * 0.03f), 48f);
                    Leg(HeroFigureData.ThighL, V(-0.02f, -1f, -0.06f), V(0f, -1f, -0.12f - s1 * 0.03f), 48f);
                    break;
                case HeroPose.Wave:
                {
                    float w = Mathf.Sin(t * WaveRate);
                    Spine(V(0f, 0f, 0f), V(0f, 0f, -2f), V(-2f, 4f, -4f + w * 1.5f), V(0f, 0f, 3f), V(-4f, 8f, 7f));
                    Arm(HeroFigureData.UpperArmR, V(0.72f, 0.62f, 0.2f), V(0.12f + 0.5f * w, 1f, 0.18f));
                    Arm(HeroFigureData.UpperArmL, V(-0.24f, -0.96f, 0.05f + w * 0.02f), V(-0.12f, -0.93f, 0.32f));  // relaxed by the side
                    Leg(HeroFigureData.ThighR, V(0.05f, -1f, 0.16f + s1 * 0.03f), V(0f, -1f, -0.22f), 28f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, -0.02f), V(0f, -1f, -0.34f + s2 * 0.04f), 34f);
                    break;
                }
                case HeroPose.FlyFist:
                    Spine(V(0f, 0f, 0f), V(0f, 0f, 0f), V(0f, s1 * 2f, 0f), V(-20f, 0f, 0f), V(-28f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.12f, 1f, 0.18f), V(0.03f, 1f, 0.12f));
                    Arm(HeroFigureData.UpperArmL, V(-0.32f, -0.9f, -0.25f + s2 * 0.04f), V(-0.2f, -0.92f, -0.36f));
                    Leg(HeroFigureData.ThighR, V(0.04f, -1f, -0.04f), V(0f, -1f, -0.3f + s1 * 0.05f), 42f);
                    Leg(HeroFigureData.ThighL, V(-0.02f, -1f, -0.07f), V(0f, -1f, -0.07f), 45f);
                    break;
                case HeroPose.FlyArmsBack:
                    Spine(V(0f, 0f, 0f), V(0f, 0f, 0f), V(0f, s1 * 2f, 0f), V(-22f, 0f, 0f), V(-30f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.22f, -0.95f, -0.3f), V(0.16f + s2 * 0.03f, -0.9f, -0.44f));
                    Arm(HeroFigureData.UpperArmL, V(-0.22f, -0.95f, -0.3f), V(-0.16f - s1 * 0.03f, -0.9f, -0.44f));
                    Leg(HeroFigureData.ThighR, V(0.02f, -1f, -0.05f), V(0f, -1f, -0.09f), 48f);
                    Leg(HeroFigureData.ThighL, V(-0.02f, -1f, -0.05f), V(0f, -1f, -0.09f), 48f);
                    break;
                case HeroPose.FlyTwoFists:
                    Spine(V(0f, 0f, 0f), V(0f, 0f, 0f), V(0f, 0f, 0f), V(-14f, 0f, 0f), V(-22f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.14f, 1f, 0.16f), V(0.02f, 1f, 0.1f));
                    Arm(HeroFigureData.UpperArmL, V(-0.14f, 1f, 0.16f), V(-0.02f, 1f, 0.1f));
                    Leg(HeroFigureData.ThighR, V(0.03f, -1f, 0.06f), V(0f, -1f, -0.36f + s1 * 0.05f), 40f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, -0.1f), V(0f, -1f, -0.1f), 44f);
                    break;
                case HeroPose.Ride: // hanging under the leaf sail, both hands on the bar, legs trailing
                    Spine(V(0f, 0f, 0f), V(-4f, 0f, 0f), V(-4f, s1 * 2f, 0f), V(4f, 0f, 0f), V(6f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.34f, 1f, 0.28f), V(-0.22f, 1f, -0.06f));
                    Arm(HeroFigureData.UpperArmL, V(-0.34f, 1f, 0.28f), V(0.22f, 1f, -0.06f));
                    Leg(HeroFigureData.ThighR, V(0.05f, -1f, -0.10f + s1 * 0.05f), V(0f, -1f, -0.55f), 40f);
                    Leg(HeroFigureData.ThighL, V(-0.05f, -1f, 0.22f + s2 * 0.05f), V(0f, -1f, -0.75f), 40f);
                    break;                case HeroPose.Help:
                    Spine(V(0f, 0f, 0f), V(4f, 0f, 0f), V(8f, s1 * 2f, 0f), V(6f, 0f, 0f), V(10f, s2 * 4f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.25f, -0.35f, 0.9f), V(0.1f, -0.12f + s1 * 0.05f, 1f));
                    Arm(HeroFigureData.UpperArmL, V(-0.25f, -0.35f, 0.9f), V(-0.1f, -0.12f - s1 * 0.05f, 1f));
                    Leg(HeroFigureData.ThighR, V(0.04f, -1f, 0.18f), V(0f, -1f, -0.2f), 28f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, -0.02f), V(0f, -1f, -0.32f), 34f);
                    break;
                case HeroPose.Guard:
                    Spine(V(0f, 0f, 0f), V(4f, 0f, 0f), V(5f, -10f, 0f), V(0f, 5f, 0f), V(4f, 5f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.45f, -0.6f, 0.55f), V(0.05f, 0.7f, 0.6f));
                    Arm(HeroFigureData.UpperArmL, V(-0.4f, -0.65f, 0.5f), V(0f, 0.75f, 0.55f));
                    Leg(HeroFigureData.ThighR, V(0.05f, -0.8f, 0.5f + s1 * 0.05f), V(0f, -1f, -0.1f), 25f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, -0.05f), V(0f, -1f, -0.3f), 32f);
                    break;
                case HeroPose.Punch:
                    Spine(V(0f, 0f, 0f), V(4f, -8f, 0f), V(6f, -22f, 0f), V(0f, 12f, 0f), V(0f, 12f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.05f, 0.05f, 1f), V(0f, 0.05f, 1f));
                    Arm(HeroFigureData.UpperArmL, V(-0.35f, -0.7f, 0.5f), V(0.15f, 0.75f, 0.55f));
                    Leg(HeroFigureData.ThighR, V(0.04f, -1f, -0.25f), V(0f, -1f, -0.2f), 35f);
                    Leg(HeroFigureData.ThighL, V(-0.05f, -0.8f, 0.5f), V(0f, -1f, -0.05f), 25f);
                    break;
                case HeroPose.Block:
                    Spine(V(0f, 0f, 0f), V(6f, 0f, 0f), V(12f, 0f, 0f), V(6f, 0f, 0f), V(12f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.4f, -0.25f, 0.85f), V(-0.75f, 0.5f, 0.32f));
                    Arm(HeroFigureData.UpperArmL, V(-0.4f, -0.25f, 0.85f), V(0.75f, 0.62f, 0.26f));
                    Leg(HeroFigureData.ThighR, V(0.05f, -0.75f, 0.6f), V(0f, -1f, -0.05f), 20f);
                    Leg(HeroFigureData.ThighL, V(-0.05f, -0.85f, 0.45f), V(0f, -1f, -0.15f), 25f);
                    break;
                case HeroPose.Blast:
                    Spine(V(0f, 0f, 0f), V(2f, -6f, 0f), V(4f, -15f, 0f), V(0f, 10f, 0f), V(0f, 6f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.08f, 0.1f, 1f), V(0f, 0.1f, 1f));
                    Arm(HeroFigureData.UpperArmL, V(-0.05f, -0.15f, 1f), V(0.45f, 0.05f, 0.9f));
                    Leg(HeroFigureData.ThighR, V(0.05f, -1f, -0.2f), V(0f, -1f, -0.25f), 35f);
                    Leg(HeroFigureData.ThighL, V(-0.05f, -0.85f, 0.4f), V(0f, -1f, -0.1f), 25f);
                    break;
                case HeroPose.Recoil:
                case HeroPose.Tumble:
                {
                    float f = pose == HeroPose.Tumble ? 1f : 0.25f;
                    float a = Mathf.Sin(t * 9f) * f, b = Mathf.Sin(t * 7.3f + 1f) * f;
                    Spine(V(0f, 0f, 0f), V(-18f, 0f, 0f), V(-15f, a * 10f, 0f), V(-12f, 0f, 0f), V(-22f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.75f, 0.55f + a * 0.4f, -0.35f), V(0.6f, 0.8f, -0.1f + b * 0.4f));
                    Arm(HeroFigureData.UpperArmL, V(-0.75f, 0.55f - b * 0.4f, -0.35f), V(-0.6f, 0.8f, -0.1f - a * 0.4f));
                    Leg(HeroFigureData.ThighR, V(0.1f, -0.75f, 0.6f + b * 0.3f), V(0f, -0.9f, 0.4f), 20f);
                    Leg(HeroFigureData.ThighL, V(-0.08f, -0.85f, 0.45f - a * 0.3f), V(0f, -1f, 0.2f), 20f);
                    break;
                }
                case HeroPose.Menace:
                    Spine(V(0f, 0f, 0f), V(-3f, 0f, 0f), V(-5f, s1 * 2f, 0f), V(4f, 0f, 0f), V(8f, s2 * 5f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.82f, -0.52f, 0.18f), V(0.86f, -0.36f + s1 * 0.05f, 0.36f));
                    Arm(HeroFigureData.UpperArmL, V(-0.82f, -0.52f, 0.18f), V(-0.86f, -0.36f - s1 * 0.05f, 0.36f));
                    Leg(HeroFigureData.ThighR, V(0.05f, -0.88f, 0.45f), V(0f, -1f, -0.25f), 30f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, 0f), V(0f, -1f, -0.05f), 38f);
                    break;
                case HeroPose.Spray: // both arms straight at Aim, palms together and open (Tide's water blast)
                {
                    Vector3 aim = Quaternion.Inverse(bones[HeroFigureData.Chest].rotation) * (Aim.sqrMagnitude > 1e-6f ? Aim : transform.forward);
                    aim.z = Mathf.Max(aim.z, 0.25f);                   // never behind the back
                    aim.Normalize();
                    Vector3 side = V(1f, 0f, 0f), up = V(0f, 0.06f, 0f);
                    Spine(V(0f, 0f, 0f), V(5f, s1 * 1.5f, 0f), V(7f, 0f, 0f), V(6f, 0f, 0f), V(10f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, aim + side * 0.26f + up, aim - side * 0.09f);
                    Arm(HeroFigureData.UpperArmL, aim - side * 0.26f + up, aim + side * 0.09f);
                    Leg(HeroFigureData.ThighR, V(0.06f, -0.92f, -0.32f + s1 * 0.03f), V(0f, -1f, -0.34f), 42f);
                    Leg(HeroFigureData.ThighL, V(-0.05f, -0.97f, 0.14f), V(0f, -1f, -0.22f + s2 * 0.03f), 36f);
                    break;
                }
                case HeroPose.Victory:
                    Spine(V(0f, 0f, 0f), V(-3f, 0f, 0f), V(-5f, 0f, 0f), V(-6f, 0f, 0f), V(-10f, 0f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.2f, 1f, 0.1f), V(0.05f, 1f, 0f));
                    Arm(HeroFigureData.UpperArmL, V(-0.66f, -0.66f, -0.1f), V(0.48f, -0.55f, 0.36f));
                    Leg(HeroFigureData.ThighR, V(0.05f, -1f, 0.16f), V(0f, -1f, -0.22f), 28f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, -0.02f), V(0f, -1f, -0.3f), 34f);
                    break;
                default: // Hover
                    Spine(V(0f, 0f, 0f), V(2f, 0f, 0f), V(3f, s1 * 2f, 0f), V(0f, 0f, 0f), V(0f, s2 * 4f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.42f, -0.88f, 0.12f), V(0.3f, -0.85f, 0.36f + s1 * 0.04f));
                    Arm(HeroFigureData.UpperArmL, V(-0.42f, -0.88f, 0.12f), V(-0.3f, -0.85f, 0.36f - s2 * 0.04f));
                    Leg(HeroFigureData.ThighR, V(0.04f, -1f, 0.18f + s1 * 0.03f), V(0f, -1f, -0.2f), 28f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, -0.02f), V(0f, -1f, -0.32f + s2 * 0.04f), 34f);
                    break;
            }
            if (orb) OrbArms(pose, s1, s2);
        }

        // Hand on the hip (from the shoulder: elbow out and back, forearm in to the hip), right side; M() for the left.
        static readonly Vector3 HipUpper = new(0.62f, -0.72f, -0.2f), HipFore = new(-0.7f, -0.68f, 0.15f);

        /// <summary>Hovering in each hero's own manner (Team: fists on the hips, Ember: fists up and bouncing with heat, Tide:
        /// arms floating as if treading water, Grove: arms folded, calm and heavy, Spark: twitchy and bouncing, Brightbolt:
        /// a boxer's guard on his toes, Solvane: one hand on the hip, chin up).</summary>
        void StyleHover(float t, float s1, float s2)
        {
            switch (Style)
            {
                case HeroStyle.Fire:
                {
                    float b = Mathf.Sin(t * 4.2f + phaseSeed), f = Mathf.Sin(t * 7.7f + phaseSeed * 2f);
                    hipDrop = 0.02f * (0.5f + 0.5f * b);
                    Spine(V(0f, 0f, 0f), V(4f, 0f, 0f), V(7f + b * 2f, f * 3f, 0f), V(-2f, 0f, 0f), V(-3f, f * 4f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.38f, -0.78f, 0.42f), V(0.04f, 0.4f, 1f + f * 0.08f));
                    Arm(HeroFigureData.UpperArmL, V(-0.38f, -0.78f, 0.42f), V(-0.04f, 0.4f - f * 0.06f, 1f));
                    Leg(HeroFigureData.ThighR, V(0.06f, -0.9f, 0.4f + b * 0.06f), V(0f, -1f, -0.25f), 26f);
                    Leg(HeroFigureData.ThighL, V(-0.05f, -1f, -0.05f), V(0f, -1f, -0.35f - b * 0.05f), 36f);
                    break;
                }
                case HeroStyle.Water:
                {
                    float a = Mathf.Sin(t * 1.25f + phaseSeed), c = Mathf.Sin(t * 1.25f + phaseSeed + 1.6f);
                    Spine(V(0f, 0f, 0f), V(2f, 0f, a * 3f), V(2f, s1 * 2f, -a * 3f), V(0f, 0f, 0f), V(-2f, s2 * 4f, a * 4f));
                    Arm(HeroFigureData.UpperArmR, V(0.78f, -0.55f, 0.1f + 0.12f * a), V(0.82f, -0.3f + 0.15f * c, 0.35f + 0.15f * a));
                    Arm(HeroFigureData.UpperArmL, V(-0.78f, -0.55f, 0.1f - 0.12f * a), V(-0.82f, -0.3f - 0.15f * c, 0.35f - 0.15f * a));
                    Leg(HeroFigureData.ThighR, V(0.04f, -1f, 0.12f * a), V(0f, -1f, -0.22f - 0.12f * c), 40f);
                    Leg(HeroFigureData.ThighL, V(-0.04f, -1f, -0.12f * a), V(0f, -1f, -0.22f + 0.12f * c), 40f);
                    break;
                }
                case HeroStyle.Nature:
                {
                    float a = Mathf.Sin(t * 0.9f + phaseSeed);
                    Spine(V(0f, 0f, 0f), V(1f, 0f, a * 1.5f), V(1f, a * 3f, 0f), V(2f + a * 2f, 0f, 0f), V(4f, a * 5f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.42f, -0.72f, 0.55f), V(-0.95f, 0.18f, 0.25f));
                    Arm(HeroFigureData.UpperArmL, V(-0.42f, -0.76f, 0.5f), V(0.95f, 0.26f, 0.15f));
                    Leg(HeroFigureData.ThighR, V(0.14f, -1f, 0.04f), V(0f, -1f, -0.18f), 34f);
                    Leg(HeroFigureData.ThighL, V(-0.14f, -1f, 0.0f), V(0f, -1f, -0.2f), 34f);
                    break;
                }
                case HeroStyle.Volt:
                {
                    float j = Mathf.Sin(t * 29f) * Mathf.Sin(t * 13f + 2f), b = Mathf.Abs(Mathf.Sin(t * 6.5f + phaseSeed));
                    hipDrop = 0.035f * b;
                    Spine(V(0f, 0f, 0f), V(3f, 0f, j * 2f), V(4f, s1 * 3f + j * 4f, 0f), V(0f, j * 6f, 0f), V(-2f, s2 * 6f + j * 8f, j * 5f));
                    Arm(HeroFigureData.UpperArmR, V(0.48f, -0.82f, 0.18f + j * 0.06f), V(0.3f, -0.6f, 0.75f));
                    Arm(HeroFigureData.UpperArmL, V(-0.48f, -0.82f, 0.18f - j * 0.06f), V(-0.3f, -0.6f, 0.75f));
                    Leg(HeroFigureData.ThighR, V(0.07f, -0.92f, 0.3f * b), V(0f, -1f, -0.3f), 32f);
                    Leg(HeroFigureData.ThighL, V(-0.07f, -0.92f, 0.3f * (1f - b)), V(0f, -1f, -0.3f), 32f);
                    break;
                }
                case HeroStyle.Brawler:
                {
                    float b = 0.5f + 0.5f * Mathf.Sin(t * 6.8f + phaseSeed);
                    hipDrop = 0.03f * b;
                    Spine(V(0f, 0f, 0f), V(5f, -6f, 0f), V(8f, -10f + s1 * 3f, 0f), V(0f, 8f, 0f), V(4f, 6f, 0f));
                    Arm(HeroFigureData.UpperArmR, V(0.45f, -0.7f, 0.5f), V(-0.25f, 0.78f, 0.58f));
                    Arm(HeroFigureData.UpperArmL, V(-0.42f, -0.72f, 0.55f), V(0.2f, 0.75f, 0.62f + s2 * 0.05f));
                    Leg(HeroFigureData.ThighR, V(0.1f, -0.95f, -0.18f), V(0f, -1f, -0.3f), 34f);
                    Leg(HeroFigureData.ThighL, V(-0.08f, -0.92f, 0.32f), V(0f, -1f, -0.12f), 24f);
                    break;
                }
                case HeroStyle.Sun:
                    Spine(V(0f, 0f, 0f), V(-2f, 0f, 0f), V(-4f, s1 * 2f, 0f), V(-6f, 0f, 0f), V(-10f, s2 * 3f, 0f));
                    Arm(HeroFigureData.UpperArmR, HipUpper, HipFore);
                    Arm(HeroFigureData.UpperArmL, V(-0.3f, -0.95f, 0.06f), V(-0.18f, -0.92f, 0.3f + s2 * 0.04f));
                    Leg(HeroFigureData.ThighR, V(0.03f, -1f, 0.04f), V(0f, -1f, -0.14f), 44f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, 0.02f), V(0f, -1f, -0.16f), 44f);
                    break;
                default: // Team: fists on the hips, chest out, feet apart
                    Spine(V(0f, 0f, 0f), V(-2f, 0f, 0f), V(-4f, s1 * 2f, 0f), V(-2f, 0f, 0f), V(-3f, s2 * 3f, 0f));
                    Arm(HeroFigureData.UpperArmR, HipUpper, HipFore);
                    Arm(HeroFigureData.UpperArmL, M(HipUpper), M(HipFore));
                    Leg(HeroFigureData.ThighR, V(0.13f, -1f, 0.02f + s1 * 0.02f), V(0.02f, -1f, -0.16f), 36f);
                    Leg(HeroFigureData.ThighL, V(-0.13f, -1f, 0.02f), V(-0.02f, -1f, -0.18f + s2 * 0.02f), 36f);
                    break;
            }
        }

        /// <summary>Waving in each hero's own manner (the right hand is the open palm, its own tempo and reach): Ember a big eager
        /// wave, Tide gentle and swaying, Grove a calm raised palm, Spark fast and bouncing, Brightbolt wide, Solvane slow and regal.
        /// The other arm always hangs relaxed with an open hand turned to the thigh (round 36c: fists on hips looked stiff).</summary>
        void StyleWave(float t, float w, float s1, float s2)
        {
            switch (Style)
            {
                case HeroStyle.Fire:
                    hipDrop = 0.02f * Mathf.Abs(w);
                    Spine(V(0f, 0f, 0f), V(-2f, 0f, -3f), V(-4f, 4f, -6f + w * 3f), V(0f, 0f, 4f), V(-6f, 6f, 8f));
                    Arm(HeroFigureData.UpperArmR, V(0.4f, 0.92f, 0.12f), V(0.15f + 0.85f * w, 1f, 0.12f));
                    Arm(HeroFigureData.UpperArmL, V(-0.3f, -0.93f, 0.12f), V(-0.2f, -0.82f, 0.5f));          // eager: forearm up a little
                    Leg(HeroFigureData.ThighR, V(0.06f, -1f, 0.18f), V(0f, -1f, -0.26f), 28f);
                    Leg(HeroFigureData.ThighL, V(-0.05f, -1f, -0.06f), V(0f, -1f, -0.4f), 34f);
                    break;
                case HeroStyle.Water:
                {
                    float a = Mathf.Sin(t * 1.3f + phaseSeed);
                    Spine(V(0f, 0f, 0f), V(0f, 0f, a * 3f), V(-1f, 4f, -3f + w * 1f - a * 2f), V(0f, 0f, 3f), V(-3f, 8f, 8f + a * 3f));
                    Arm(HeroFigureData.UpperArmR, V(0.62f, 0.38f, 0.38f), V(0.15f + 0.4f * w, 1f, 0.32f));
                    Arm(HeroFigureData.UpperArmL, V(-0.36f, -0.92f, 0.08f), V(-0.3f, -0.9f, 0.25f + 0.08f * a)); // floating, loose
                    Leg(HeroFigureData.ThighR, V(0.04f, -1f, 0.1f * a), V(0f, -1f, -0.25f), 40f);
                    Leg(HeroFigureData.ThighL, V(-0.04f, -1f, -0.1f * a), V(0f, -1f, -0.25f), 40f);
                    break;
                }
                case HeroStyle.Nature:
                    Spine(V(0f, 0f, 0f), V(1f, 0f, 0f), V(1f, 3f, -2f + w * 0.6f), V(3f, 0f, 2f), V(6f, 6f, 4f));
                    Arm(HeroFigureData.UpperArmR, V(0.58f, 0.52f, 0.32f), V(0.1f + 0.18f * w, 1f, 0.28f));
                    Arm(HeroFigureData.UpperArmL, V(-0.3f, -0.94f, 0.12f), V(-0.12f, -0.88f, 0.45f));         // heavy, calm
                    Leg(HeroFigureData.ThighR, V(0.14f, -1f, 0.04f), V(0f, -1f, -0.18f), 34f);
                    Leg(HeroFigureData.ThighL, V(-0.14f, -1f, 0.0f), V(0f, -1f, -0.2f), 34f);
                    break;
                case HeroStyle.Volt:
                {
                    float b = Mathf.Abs(Mathf.Sin(t * 7f + phaseSeed));
                    hipDrop = 0.04f * b;
                    Spine(V(0f, 0f, 0f), V(-2f, 0f, -2f), V(-3f, 5f, -5f + w * 2f), V(0f, 0f, 5f), V(-6f, 10f, 10f));
                    Arm(HeroFigureData.UpperArmR, V(0.6f, 0.75f, 0.2f), V(0.15f + 0.55f * w, 1f, 0.15f));
                    Arm(HeroFigureData.UpperArmL, V(-0.28f, -0.94f, 0.1f), V(-0.24f, -0.85f, 0.38f + 0.1f * b));   // bouncing with him
                    Leg(HeroFigureData.ThighR, V(0.07f, -0.9f, 0.35f * b), V(0f, -1f, -0.35f), 28f);
                    Leg(HeroFigureData.ThighL, V(-0.07f, -0.9f, 0.35f * (1f - b)), V(0f, -1f, -0.35f), 28f);
                    break;
                }
                case HeroStyle.Brawler:
                    hipDrop = 0.02f * (0.5f + 0.5f * Mathf.Sin(t * 6.8f));
                    Spine(V(0f, 0f, 0f), V(2f, -4f, -2f), V(2f, -2f, -4f + w * 1.5f), V(0f, 6f, 3f), V(-2f, 8f, 6f));
                    Arm(HeroFigureData.UpperArmR, V(0.7f, 0.62f, 0.22f), V(0.12f + 0.5f * w, 1f, 0.2f));
                    Arm(HeroFigureData.UpperArmL, V(-0.34f, -0.92f, 0.1f), V(-0.22f, -0.9f, 0.3f));           // big arm hanging loose
                    Leg(HeroFigureData.ThighR, V(0.1f, -0.95f, -0.16f), V(0f, -1f, -0.3f), 34f);
                    Leg(HeroFigureData.ThighL, V(-0.08f, -0.92f, 0.3f), V(0f, -1f, -0.12f), 24f);
                    break;
                case HeroStyle.Sun:
                    Spine(V(0f, 0f, 0f), V(-2f, 0f, 0f), V(-4f, 3f, -2f + w * 0.8f), V(-4f, 0f, 2f), V(-9f, 6f, 4f));
                    Arm(HeroFigureData.UpperArmR, V(0.6f, 0.45f, 0.36f), V(0.12f + 0.32f * w, 1f, 0.34f));
                    Arm(HeroFigureData.UpperArmL, V(-0.2f, -0.97f, 0.06f), V(-0.06f, -0.95f, 0.28f));         // regal, close to the body
                    Leg(HeroFigureData.ThighR, V(0.03f, -1f, 0.04f), V(0f, -1f, -0.14f), 44f);
                    Leg(HeroFigureData.ThighL, V(-0.03f, -1f, 0.02f), V(0f, -1f, -0.16f), 44f);
                    break;
            }
        }

        /// <summary>Arms of a figure holding the dark orb: cradling it in front of the chest, both pushing it at the foe
        /// (Blast / Punch), raising it (Victory). Menace keeps its spread claws (the orb floats between them); Recoil /
        /// Tumble / Spray / Wave keep their own arms.</summary>
        void OrbArms(HeroPose pose, float s1, float s2)
        {
            switch (pose)
            {
                case HeroPose.Blast:
                case HeroPose.Punch:
                    Arm(HeroFigureData.UpperArmR, V(0.2f, 0.02f, 1f), V(-0.16f, 0.04f, 1f));
                    Arm(HeroFigureData.UpperArmL, M(V(0.2f, 0.02f, 1f)), M(V(-0.16f, 0.04f, 1f)));
                    break;
                case HeroPose.Victory:
                    Arm(HeroFigureData.UpperArmR, V(0.22f, 1f, 0.16f), V(-0.3f, 1f, 0.12f));
                    Arm(HeroFigureData.UpperArmL, M(V(0.22f, 1f, 0.16f)), M(V(-0.3f, 1f, 0.12f)));
                    break;
                case HeroPose.Hover:
                case HeroPose.Guard:
                case HeroPose.Block:
                case HeroPose.Help:
                case HeroPose.FlyFist:
                case HeroPose.FlyArmsBack:
                case HeroPose.FlyTwoFists:
                case HeroPose.Ride:
                    // cupping the orb: elbows out, forearms meeting round it, a slow breathing sway
                    Arm(HeroFigureData.UpperArmR, V(0.34f, -0.68f, 0.52f + s1 * 0.03f), V(-0.52f, 0.2f + s2 * 0.04f, 0.8f));
                    Arm(HeroFigureData.UpperArmL, M(V(0.34f, -0.68f, 0.52f - s1 * 0.03f)), M(V(-0.52f, 0.2f - s2 * 0.04f, 0.8f)));
                    break;
            }
        }

        float phaseSeed;

        void Awake() => phaseSeed = Random.Range(0f, 6.28f);

        float sail;
        int handsShown = -1;

        void Apply()
        {
            for (int i = 0; i < 17; i++) bones[i].localRotation = current[i];
            bones[HeroFigureData.Hips].localPosition = restLocal[HeroFigureData.Hips] + Vector3.down * hipDropCur;
            if (glider) glider.transform.localScale = Vector3.one * sail;
            if (skin != null) { skin.Retarget(); return; }
            // Open palm or fist (both are in the mesh, the shader draws one).
            OpenHands(Pose, out float openR, out float openL);
            int hands = (openR > 0.5f ? 1 : 0) + (openL > 0.5f ? 2 : 0);
            if (hands != handsShown)
            {
                handsShown = hands;
                block.SetVector(HeroLooks.HandsId, new Vector4(hands & 1, hands >> 1, 0f, 0f));
                body.SetPropertyBlock(block);
            }
        }

        /// <summary>Which hands are open palms in a pose (1) or fists (0): the wave, a blast (right), menace / help / spray (both).</summary>
        static void OpenHands(HeroPose pose, out float right, out float left)
        {
            bool both = pose == HeroPose.Menace || pose == HeroPose.Help || pose == HeroPose.Spray || pose == HeroPose.Wave;
            right = both || pose == HeroPose.Blast ? 1f : 0f;
            left = both ? 1f : 0f;   // waving: the other hand hangs relaxed and open (round 36c: a fist on the hip looked stiff)
        }

        void LateUpdate() => Step(Mathf.Min(Time.deltaTime, 0.05f));

        /// <summary>One animation step (LateUpdate; also used by editor previews).</summary>
        public void Step(float dt)
        {
            if (cpuFrame != Time.frameCount) { CpuMs = cpuThisFrame; cpuThisFrame = 0; cpuFrame = Time.frameCount; }
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            watch.Restart();
            clock += dt;

            Vector3 pos = transform.position;
            if (first) { lastPos = pos; first = false; capeR = capeL = Quaternion.identity; }
            if (dt > 1e-5f)
            {
                Vector3 v = (pos - lastPos) / dt;
                if (v.sqrMagnitude > 400f * 400f) v = Vector3.zero; // teleport
                velocity = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-10f * dt));
            }
            lastPos = pos;

            EvaluatePose(Pose, clock);
            float k = 1f - Mathf.Exp(-PoseSharpness * dt);
            for (int i = 0; i < 17; i++) current[i] = Quaternion.Slerp(current[i], target[i], k);
            hipDropCur = Mathf.Lerp(hipDropCur, hipDrop, k);
            sail = Mathf.MoveTowards(sail, Pose == HeroPose.Ride ? 1f : 0f, dt * 3.5f); // the leaf unfurls / folds
            if (skin != null)
            {
                // open palms where the built body opens them (the wave, blasts, menace / help / spray); only the wave turns the palm
                OpenHands(Pose, out float r, out float l);
                skin.OpenR = Mathf.MoveTowards(skin.OpenR, r, dt * 3f);
                skin.OpenL = Mathf.MoveTowards(skin.OpenL, l, dt * 3f);
                skin.TwistR = Mathf.MoveTowards(skin.TwistR, Pose == HeroPose.Wave ? 1f : 0f, dt * 3f);
                skin.TwistL = Mathf.MoveTowards(skin.TwistL, Pose == HeroPose.Wave ? 1f : 0f, dt * 3f);
                skin.RelaxL = Pose == HeroPose.Wave ? 1f : Mathf.MoveTowards(skin.RelaxL, 0f, dt * 3f);   // hanging: the relaxed hand
            }
            Apply();
            if (orb) orb.Tick(dt, Pose, OrbPoint(), Scale);
            UpdateCape(dt);
            UpdateEmitters(dt);
            if (dt > 0f) UpdateJets(dt);
            UpdateBolts(dt);
            watch.Stop();
            cpuThisFrame += watch.Elapsed.TotalMilliseconds;
            AllocBytes += System.GC.GetAllocatedBytesForCurrentThread() - bytes;
        }

        void UpdateCape(float dt)
        {
            bool cape = skin != null ? skin.HasCape : Data.hasCape != null && Data.hasCape[(int)Look];
            if (!cape) return;
            Transform chest = bones[HeroFigureData.Chest];
            Quaternion inv = Quaternion.Inverse(chest.rotation);
            Vector3 air = inv * (-velocity) / Mathf.Max(0.1f, Scale);
            float speed = air.magnitude;
            Vector3 dir = inv * Vector3.down + air * 0.08f;
            dir.z = Mathf.Min(dir.z, -0.14f * dir.magnitude - 0.05f);
            dir.Normalize();
            float gust = Mathf.Clamp01(speed / 25f);
            float flap = Mathf.Lerp(3f, 11f, gust);
            float ph = clock * Mathf.Lerp(3.2f, 11f, gust);

            Quaternion baseRot = Quaternion.FromToRotation(Vector3.down, dir) * Quaternion.Euler(CapeLift, 0f, 0f);
            float kk = 1f - Mathf.Exp(-8f * dt);
            capeR = Quaternion.Slerp(capeR, baseRot * Quaternion.Euler((0.5f + 0.5f * Mathf.Sin(ph)) * flap * 0.4f, 0f, CapeSpread + 3f), kk);
            capeL = Quaternion.Slerp(capeL, baseRot * Quaternion.Euler((0.5f + 0.5f * Mathf.Sin(ph + 0.9f)) * flap * 0.4f, 0f, -CapeSpread - 3f), kk);
            bones[HeroFigureData.CapeR0].localRotation = capeR;
            bones[HeroFigureData.CapeL0].localRotation = capeL;
            float curl = 4f + 10f * gust;
            for (int c = 1; c < 3; c++)
            {
                // Flutter only lifts away from the body (never into the back or legs).
                bones[HeroFigureData.CapeR0 + c].localRotation = Quaternion.Euler(curl * 0.5f + (0.55f + 0.45f * Mathf.Sin(ph - c * 1.3f)) * flap, 0f, CapeSpread * 0.2f);
                bones[HeroFigureData.CapeL0 + c].localRotation = Quaternion.Euler(curl * 0.5f + (0.55f + 0.45f * Mathf.Sin(ph + 0.9f - c * 1.3f)) * flap, 0f, -CapeSpread * 0.2f);
            }

            if (skin != null) { skin.RetargetCape(); return; }
            float amp = Mathf.Lerp(0.012f, 0.05f, gust);
            if (Mathf.Abs(amp - flutterAmpShown) > 0.003f)
            {
                flutterAmpShown = amp;
                block.SetVector(HeroLooks.FlutterId, new Vector4(amp, Mathf.Lerp(4f, 12f, gust), 0f, 0f));
                body.SetPropertyBlock(block);
            }
        }

        void UpdateEmitters(float dt)
        {
            for (int i = 0; i < emitterCount; i++)
            {
                Emitter e = emitters[i];
                if (!e.t) continue;
                Vector3 p = e.basePos;
                if (e.orbitR > 0f)
                {
                    float a = clock * e.orbitRate + e.phase;
                    p += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * e.orbitR;
                }
                if (e.jitter > 0f) p += Random.insideUnitSphere * e.jitter;
                e.t.localPosition = p;
            }
            if (fx && fxRate > 0f && velocity.sqrMagnitude > fxMinSpeed * fxMinSpeed)
            {
                fxAccum += fxRate * dt;
                int n = (int)fxAccum;
                if (n > 0)
                {
                    fxAccum -= n;
                    fx.transform.position = bones[HeroFigureData.Hips].position;
                    fx.Emit(n);
                }
            }
        }
    }
}
