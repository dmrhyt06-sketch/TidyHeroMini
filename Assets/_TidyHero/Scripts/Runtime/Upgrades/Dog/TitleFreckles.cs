using TidyHero.Audio;
using TidyHero.Feedback;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Upgrades.Dog
{
    /// <summary>
    /// Freckles on the title screen: the real model, rig and cape on a closed flight path close to the camera: a low skim over
    /// the heap, a swoop past the camera, a climb to the dome, barrel rolls, banked turns and two short hovers where he looks at
    /// the player. Presentation only, not a <see cref="FrecklesDog"/>: no navmesh, work, energy, saves, counters or HUD, and he
    /// never touches an item. Owned by the title scene and destroyed with it; the gameplay dog appears as always once a shift
    /// starts. The motion itself is <see cref="TitleFlightPath"/> (tables over time, read at render time); here the body follows
    /// it: the head leads the turns, legs, tail and ears trail them (read from the same tables a moment earlier or later, so the
    /// follow-through is the same at any frame rate), the body undulates, the hind legs paddle.
    /// </summary>
    public class TitleFreckles : MonoBehaviour
    {
        // The path is laid out in the shot: metres in front of the title camera's base pose and to the right of its middle
        // (screen x = 0.5 + 0.54 right / ahead at 16:9), body centre height in the hall. Control points, not passed exactly.
        static TitleFlightPath.Key K(float ahead, float right, float y, int roll = 0, bool hover = false) => new()
        {
            p = new Vector3(-6.8f + 0.72f * ahead - 0.695f * right, y, 20f - 0.695f * ahead - 0.72f * right), roll = roll, hover = hover,
        };

        static readonly TitleFlightPath.Key[] Path =
        {
            K(11f, 4.8f, 5f),
            K(8.6f, 5.4f, 3.3f),               // dives in
            K(6.8f, 4.1f, 2.1f),               // low skim over the heap
            K(5.8f, 2.4f, 2.1f),
            K(4.8f, 1.2f, 2.5f),               // turns toward the camera
            K(2.7f, 0.85f, 2.9f),               // swoop past it
            K(2.6f, 1.75f, 3.25f),
            K(3.9f, 3f, 4f),                 // climbs away
            K(6.6f, 3.9f, 5.3f),
            K(9.2f, 3.4f, 6.3f),               // under the dome
            K(9f, 1.2f, 6f, 1),                // rolls across the view
            K(7.2f, 0.5f, 5f),
            K(5.8f, 2.2f, 4.2f),
            K(5.6f, 4.1f, 3.7f),
            K(4.4f, 3.9f, 3.3f),
            K(4.3f, 2.2f, 3.2f, 0, true),      // close hover
            K(5f, 0.95f, 3.4f),
            K(7f, 0.4f, 4.2f),
            K(8.8f, 2.6f, 4.8f, -1),           // second roll, outward
            K(8.2f, 5.3f, 4.2f),
            K(5.8f, 4.9f, 3f),
            K(4.4f, 2.6f, 2.7f),               // side pass
            K(5f, 0.4f, 3.5f),
            K(6.4f, 1.6f, 4.4f, 0, true),      // short hover, higher up
            K(7.6f, 3.9f, 5f),
            K(10.4f, 4.4f, 5.6f),              // the one far pass
        };

        /// <summary>Body centre above the paws: he banks and rolls around it.</summary>
        static readonly Vector3 Pivot = new(0f, 0.33f, 0f);
        /// <summary>The title camera's base position (TitleScene.CamBase), which <see cref="K"/> is measured from.</summary>
        static readonly Vector3 ShotOrigin = new(-6.8f, 3.4f, 20f);
        static readonly Color Teal = new(0.24f, 0.78f, 0.74f);
        const float Volume = 0.2f, SkimHeight = 2.6f, HeapClearance = 0.72f;

        Camera cam;
        Transform root, earL, earR;
        readonly Transform[] legs = new Transform[4], paws = new Transform[4], tail = new Transform[3]; // FL, FR, BL, BR
        FrecklesRig rig;
        ResourceRequest load;
        AudioSource voice;
        AudioClip[] barks;
        AudioClip whoosh;
        TrailRenderer[] streaks;
        Material streakMat, moteMat;
        ParticleSystem motes, puffs;

        readonly TitleFlightPath path = new();
        readonly TitleFlightPath.Key[] keys = new TitleFlightPath.Key[Path.Length];
        float clock, hover, speed, jawT, nextBark = -1f, barkTwo, nextMote, nextPuff;
        bool begun, prepared, wasClose;

        public bool Flying => rig != null && begun;
        public Vector3 Center => root ? root.TransformPoint(Pivot) : Vector3.zero;
        public float Hover => hover;
        public float Speed => speed;
        public float Progress => path.Duration > 0f ? Mathf.Repeat(clock, path.Duration) / path.Duration : 0f;
        public float LoopLength => path.Length;
        public float LoopSeconds => path.Duration;
        public TitleFlightPath Flight => path;
        public FrecklesRig Rig => rig;
        public int Rolls { get; private set; }
        public int Barks { get; private set; }
        public int Hovers { get; private set; }
        public int Laps { get; private set; }

        public static TitleFreckles Create(Transform parent, Camera cam)
        {
            var go = new GameObject("Title Freckles");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TitleFreckles>();
            t.cam = cam;
            t.load = Resources.LoadAsync<FrecklesModelData>(FrecklesModelData.ResourcePath);
            Path.CopyTo(t.keys, 0);
            t.path.Build(t.keys);
            return t;
        }

        /// <summary>The heap has settled (still behind the page): makes the low part of the path clear it.</summary>
        public void Prepare()
        {
            if (prepared) return;
            prepared = true;
            // The heap is different every time: raises the low keys until no item is within HeapClearance of the path.
            for (int pass = 0; pass < 8; pass++)
            {
                bool changed = false;
                for (float t = 0f; t < path.Duration; t += 0.12f)
                {
                    Vector3 p = path.Position(t);
                    if (p.y > 3.8f || !Physics.CheckSphere(p, HeapClearance, 1 << ItemPhysics.ItemLayer, QueryTriggerInteraction.Ignore)) continue;
                    for (int k = 0; k < keys.Length; k++)
                    {
                        Vector3 d = keys[k].p - p;
                        d.y = 0f;
                        if (d.sqrMagnitude < 2.2f * 2.2f) keys[k].p.y += 0.05f;
                    }
                    changed = true;
                    t += 0.3f;
                }
                if (!changed) return;
                path.Build(keys);
            }
        }

        /// <summary>The page has opened: he may fly in.</summary>
        public void Begin()
        {
            Prepare();
            begun = true;
        }

        void BuildModel()
        {
            var data = load.asset as FrecklesModelData;
            load = null;
            if (!data) { enabled = false; return; }
            root = new GameObject("Freckles (Title)").transform;
            root.SetParent(transform, false);
            rig = new FrecklesRig(data, root);
            rig.Cape.FreeAir = true;
            rig.Cape.Stream = 1f;
            rig.FlyTarget = 1f;
            string[] side = { "FL", "FR", "BL", "BR" };
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                for (int i = 0; i < 4; i++)
                {
                    if (t.name == "Leg" + side[i]) legs[i] = t;
                    else if (t.name == "Paw" + side[i]) paws[i] = t;
                }
                if (t.name == "EarL") earL = t;
                else if (t.name == "EarR") earR = t;
                else if (t.name.StartsWith("Tail") && t.name.Length == 5) tail[t.name[4] - '0'] = t;
            }
            root.position = new Vector3(0f, -40f, 0f); // out of sight until the page opens
            barks = new[] { FrecklesSounds.Bark(430f, 0.16f, 1), FrecklesSounds.Bark(500f, 0.13f, 2) };
            whoosh = FrecklesSounds.Whoosh();
            voice = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(voice, TidyHero.Audio.GameAudio.Bus.Sfx);
            voice.playOnAwake = false;
            voice.spatialBlend = 0f; // the listener stays in the elevator: distance and pan are set by hand
            BuildFx();
        }

        // ---------------- Streaks, motes, puffs ----------------

        void BuildFx()
        {
            var feedback = FindAnyObjectByType<FeedbackService>();
            Material src = feedback ? feedback.ParticleMaterial : null;
            if (!src) return; // looks only
            streakMat = new Material(src) { name = "TitleFreckles_Streak" };
            streakMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            moteMat = new Material(src) { name = "TitleFreckles_Mote" };
            moteMat.SetTexture("_BaseMap", RuntimeSprites.SoftDotTexture(32));
            streaks = new TrailRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Streak");
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(i == 0 ? -0.2f : 0.2f, 0.30f, -0.34f);
                TrailRenderer t = streaks[i] = go.AddComponent<TrailRenderer>();
                t.sharedMaterial = streakMat;
                t.time = 0.34f;
                t.minVertexDistance = 0.08f;
                t.widthCurve = AnimationCurve.Linear(0f, 0.034f, 1f, 0f);
                t.startColor = new Color(Teal.r, Teal.g, Teal.b, 0.6f);
                t.endColor = new Color(Teal.r, Teal.g, Teal.b, 0f);
                t.shadowCastingMode = ShadowCastingMode.Off;
                t.receiveShadows = false;
                t.emitting = false;
            }
            motes = MakeSystem("Motes", 80, 0.5f, 0.9f, 0.05f, 0.25f, 0.025f, 0.055f);
            puffs = MakeSystem("Puffs", 80, 0.35f, 0.7f, 0.2f, 0.7f, 0.10f, 0.22f);
        }

        ParticleSystem MakeSystem(string name, int max, float lifeA, float lifeB, float speedA, float speedB, float sizeA, float sizeB)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeA, lifeB);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedA, speedB);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeA, sizeB);
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.16f;
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = moteMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // ---------------- Flight ----------------

        void LateUpdate()
        {
            if (rig == null)
            {
                if (load == null || !load.isDone) return;
                BuildModel();
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (!begun || dt <= 0f) return;
            Fly(dt);
        }

        /// <summary>The path's point, following the camera's slow drift near it (a near pass keeps its place in the frame).</summary>
        Vector3 Place(float t)
        {
            Vector3 p = path.Position(t);
            return p + (cam.transform.position - ShotOrigin) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7.5f, 3.5f, Vector3.Distance(p, ShotOrigin)));
        }

        /// <summary>Advances the clock and poses him. The whole pose is a function of the clock; only the soft parts (cape, rig springs) use dt.</summary>
        void Fly(float dt, bool first = false)
        {
            float last = clock;
            clock += dt;
            float t = clock, d = path.Duration;
            Laps = (int)(t / d);

            hover = path.Hover(t);
            speed = path.Speed(t);
            Vector3 p = Place(t);
            Vector3 toCam = cam.transform.position - p;
            float camYaw = Mathf.Atan2(toCam.x, toCam.z) * Mathf.Rad2Deg, camDist = toCam.magnitude;

            float yaw = path.Heading(t);
            // Hovering he keeps a 3/4 angle to the camera (the cape shows), the head turns the rest.
            float face = (path.Hover(t - 0.36f) + path.Hover(t - 0.12f) + path.Hover(t + 0.12f) + path.Hover(t + 0.36f)) * 0.25f; // an unhurried turn
            float toFace = Mathf.DeltaAngle(yaw, camYaw - 26f + 7f * Mathf.Sin(t * 0.9f));
            yaw += toFace * face * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(110f, 172f, Mathf.Abs(toFace)))); // never through the +-180 wrap
            float bank = path.Bank(t), pitch = path.Pitch(t);

            // Undulation: a wave through the body, the hind legs a beat later; never quite still, also in a hover.
            float pace = Mathf.Lerp(5.2f, 3.4f, hover), wave = Mathf.Sin(t * 5.2f), amp = Mathf.Lerp(0.6f + 0.1f * speed, 0.8f, hover);
            pitch += wave * 2.6f * amp;
            bank += Mathf.Sin(t * 2.3f + 0.6f) * Mathf.Lerp(2.2f, 4.5f, hover);
            Vector3 bob = new Vector3(Mathf.Sin(t * 1.5f) * 0.045f * hover, Mathf.Sin(t * 5.2f - 0.9f) * 0.018f * amp + Mathf.Sin(t * 2.2f) * 0.06f * hover, 0f);

            Quaternion rot = Quaternion.Euler(pitch, yaw, bank);
            root.SetPositionAndRotation(p + bob - rot * Pivot, rot);

            Moments(last, t, camDist);

            jawT = Mathf.MoveTowards(jawT, 0f, dt / 0.24f);
            rig.Speed = 0f;
            rig.FlyTarget = 1f - 0.65f * hover;
            rig.WagTarget = 0.2f + 0.8f * hover;
            rig.PantTarget = hover * 0.75f;
            rig.JawTarget = jawT > 0f ? 0.6f * Mathf.Sin(jawT * Mathf.PI) : 0f;
            float look = Mathf.Max(hover, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.2f, 3.4f, camDist)));
            rig.HasLook = true;
            rig.LookAt = Vector3.Lerp(p + rot * new Vector3(0f, 0.45f, 4f), cam.transform.position, look);
            rig.TiltTarget = hover * Mathf.Sin(t * 1.9f) * 0.75f;
            rig.Cape.Stream = 1f - 0.45f * hover;
            rig.Tick(dt);
            Soft(t, look, pace);
            Fx(p, t);
        }

        /// <summary>Barks, whooshes and counters at fixed moments of the lap.</summary>
        void Moments(float from, float to, float camDist)
        {
            foreach (float r in path.RollTimes) if (Passed(from, to, r)) { Rolls++; Play(whoosh, 0.5f, 1.05f); }
            foreach (float h in path.HoverTimes) if (Passed(from, to, h)) { Hovers++; nextBark = to + 0.9f; barkTwo = 1f; }
            bool close = camDist < 3.6f;
            if (close && !wasClose) { nextBark = to; barkTwo = 0f; }
            wasClose = close;
            if (nextBark > 0f && to >= nextBark) Bark(to);
        }

        bool Passed(float from, float to, float at)
        {
            float d = path.Duration, a = Mathf.Repeat(from, d), b = Mathf.Repeat(to, d);
            at = Mathf.Repeat(at, d);
            return a <= b ? at > a && at <= b : at > a || at <= b;
        }

        /// <summary>
        /// Over the rig's own pose. Head: leads (where the body will be 0.2 s later) and stays leveler than the body. Forelegs reach
        /// forward, hind legs stream back and paddle, both trailing the body's turns (where it was); in a hover the forepaws tuck
        /// and paddle and the hind legs tread the air. Tail and ears trail too, with a wave running down.
        /// </summary>
        void Soft(float t, float look, float pace)
        {
            float h0 = path.Heading(t), yawLead = Mathf.DeltaAngle(h0, path.Heading(t + 0.24f)), yawLag = Mathf.DeltaAngle(h0, path.Heading(t - 0.18f));
            float p0 = path.Pitch(t), pitchLead = path.Pitch(t + 0.22f) - p0, pitchLag = path.Pitch(t - 0.16f) - p0, pitchLag2 = path.Pitch(t - 0.28f) - p0;
            float bankLag = Mathf.Clamp(Mathf.DeltaAngle(path.Bank(t), path.Bank(t - 0.14f)), -40f, 40f);
            float free = 1f - look;
            yawLead = Mathf.Clamp(yawLead, -38f, 38f);
            yawLag = Mathf.Clamp(yawLag, -40f, 40f);

            if (rig.Head)
            {
                float level = -path.Lean(t) * 0.35f;
                rig.Head.localRotation = rig.Head.localRotation *
                    Quaternion.Euler(Mathf.Clamp(pitchLead * 0.6f, -16f, 16f) * free - Mathf.Sin(t * 5.2f + 0.4f) * 2.2f, yawLead * 0.55f * free, level * free);
            }

            for (int i = 0; i < 4; i++)
            {
                if (!legs[i] || !paws[i]) continue;
                bool front = i < 2;
                float side = i % 2 == 0 ? -1f : 1f, odd = (i % 2) * Mathf.PI;
                float upper, lower, hUpper, hLower, splay;
                if (front)
                {
                    float stroke = Mathf.Sin(t * 2.6f + odd);
                    upper = -88f + 6.5f * stroke + pitchLag * 0.55f;
                    lower = -4f + 7f * Mathf.Sin(t * 2.6f + odd - 1f) + Mathf.Max(0f, pitchLag2) * 0.4f;
                    hUpper = -44f + 11f * Mathf.Sin(t * 3.4f + odd);
                    hLower = 82f + 14f * Mathf.Sin(t * 3.4f + odd - 0.9f);
                    splay = side * Mathf.Lerp(-2f, 4f, hover) + yawLag * 0.16f + bankLag * 0.10f;
                }
                else
                {
                    float kick = Mathf.Sin(t * 6.1f + odd);
                    upper = 80f + 9f * kick - pitchLag * 0.8f;
                    lower = 8f + 12f * Mathf.Sin(t * 6.1f + odd - 1.1f) - pitchLag2 * 0.7f;
                    hUpper = 46f + 20f * Mathf.Sin(t * 3.4f + odd + 0.5f);
                    hLower = 34f + 20f * Mathf.Sin(t * 3.4f + odd - 0.5f);
                    splay = side * Mathf.Lerp(3f, 5f, hover) + yawLag * 0.42f + bankLag * 0.22f;
                }
                legs[i].localRotation = Quaternion.Euler(Mathf.Lerp(upper, hUpper, hover), 0f, splay);
                paws[i].localRotation = Quaternion.Euler(Mathf.Lerp(lower, hLower, hover), 0f, splay * 0.4f);
            }

            for (int i = 0; i < 3; i++)
            {
                if (!tail[i]) continue;
                float w = Mathf.Sin(t * 5.2f - 1.1f - i * 0.95f) * (5f + 3f * i) * (1f - 0.6f * hover);
                float sway = Mathf.Sin(t * 3.7f - i * 0.8f) * 5f * (1f - hover);
                tail[i].localRotation = tail[i].localRotation * Quaternion.Euler(w - pitchLag * 0.35f, sway - yawLag * 0.45f, 0f);
            }
            float flutter = Mathf.Sin(t * 8.3f) * (4f + speed * 0.8f) * (1f - hover), flutter2 = Mathf.Sin(t * 8.3f - 1.3f) * (4f + speed * 0.8f) * (1f - hover);
            if (earL) earL.localRotation = earL.localRotation * Quaternion.Euler(-pitchLag * 0.5f, 0f, flutter + bankLag * 0.3f);
            if (earR) earR.localRotation = earR.localRotation * Quaternion.Euler(-pitchLag * 0.5f, 0f, -flutter2 + bankLag * 0.3f);
        }

        void Fx(Vector3 p, float t)
        {
            if (streaks == null) return;
            bool fast = speed > 2.5f && hover < 0.15f;
            for (int i = 0; i < 2; i++) if (streaks[i].emitting != fast) streaks[i].emitting = fast;
            if (speed > 2.2f && t >= nextMote)
            {
                nextMote = t + 0.09f;
                var e = new ParticleSystem.EmitParams
                {
                    position = root.TransformPoint(new Vector3(0f, 0.34f, -0.42f)), applyShapeToPosition = true,
                    startColor = Random.value < 0.5f ? new Color(Teal.r, Teal.g, Teal.b, 0.85f) : new Color(1f, 0.9f, 0.6f, 0.85f),
                };
                motes.Emit(e, 1);
            }
            // Skimming: his slipstream puffs a little dust off the heap below (the items themselves are never touched).
            if (p.y < SkimHeight && speed > 2f && t >= nextPuff)
            {
                nextPuff = t + 0.1f;
                if (Physics.Raycast(p, Vector3.down, out RaycastHit hit, 2.4f, 1 << ItemPhysics.ItemLayer, QueryTriggerInteraction.Ignore))
                    puffs.Emit(new ParticleSystem.EmitParams { position = hit.point + Vector3.up * 0.05f, applyShapeToPosition = true, startColor = new Color(0.97f, 0.93f, 0.86f, 0.55f) }, 2);
            }
        }

        void Bark(float now)
        {
            nextBark = barkTwo > 0f ? now + 0.34f : -1f;
            barkTwo -= 1f;
            Barks++;
            jawT = 1f;
            Play(barks[Barks % barks.Length], 0.8f, Random.Range(0.96f, 1.08f));
        }

        void Play(AudioClip clip, float volume, float pitchScale)
        {
            float d = Vector3.Distance(cam.transform.position, Center);
            voice.pitch = pitchScale;
            voice.panStereo = Mathf.Clamp((cam.WorldToViewportPoint(Center).x - 0.5f) * 1.2f, -0.7f, 0.7f);
            voice.PlayOneShot(clip, Volume * volume * GameAudio.Effects * Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(3f, 14f, d)));
        }

        void OnDestroy()
        {
            rig?.Cape.Destroy();
            rig?.Tongue.Destroy();
            if (barks != null) foreach (AudioClip b in barks) Destroy(b);
            if (whoosh) Destroy(whoosh);
            if (streakMat) Destroy(streakMat);
            if (moteMat) Destroy(moteMat);
        }
    }
}
