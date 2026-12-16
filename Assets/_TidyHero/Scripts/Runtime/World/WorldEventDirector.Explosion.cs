using System.Collections;
using System.Collections.Generic;
using TidyHero.Audio;
using TidyHero.Environment;
using TidyHero.Tidy;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // =====================================================================
        // Explosion at a distant tower (owner: "cilala daha iyi dursun", heroes respond while it burns)
        //
        // Layers, back to front in time:
        //   0.00 s  core flash (white-yellow, 0.25 s) + the one point light, which sits IN the fireball (its source)
        //   0.00 s  comic shock rings (one flat on the roof, one facing the camera), sparks, chunky debris with trails,
        //           glass glints twinkling down the facade that faces the HQ
        //   0.05 s  toon fireball puffs (flat cel puffs with a darker hue rim): yellow -> orange -> red -> plum smoke
        //   0.10 s  "KRA-KOOM!" comic burst (our own word) above the fireball, facing the camera, depth-tested
        //   0.6 s+  dark-plum (never black) smoke column leaning with RainOnGlass.Wind, lingers, then thins
        //   roof fire (colored flame tongues + embers) flickers; it dies down over 25-40 s, faster once Tide douses it
        //   ~5 s    2-3 heroes fly in (HEROES' SpawnHeroFlyer), hover round the tower "helping", fly off
        // Sound (CityAudio.Explosion.cs, rendered on a worker thread at Awake): the boom on its own top-priority voice, never
        // through the foreground lane (it was skipped or seconds late while another event spoke), at most 1.2 s after the
        // flash; the roll after it, a quiet crackle loop while the roof burns, a hiss where Tide's water lands.
        // Lights: exactly one (point, range 450 m) for the whole incident; heroes bring their own.
        // =====================================================================

        const string KaboomWord = "KRA-KOOM!";

        Material toonPuffMat, flameMat, chunkMat, glintMat, burstMat, waterMat, wordMat;
        System.Threading.Tasks.Task<float[][]> blastPrep;
        AudioClip boomClip, rumbleClip, fireClip, hissClip;

        /// <summary>Test hooks: the running incident (null when none), its fire level 0..1, smoke level, CPU ms.</summary>
        public Transform IncidentRoot { get; private set; }
        public float IncidentFire { get; private set; }
        public float IncidentSmoke { get; private set; }
        public float IncidentCpuMs { get; private set; }
        /// <summary>Test hook: peak intensity of the fireball light in the last blast (55 normal, 26 with FLASHES: REDUCED).</summary>
        public float IncidentLightPeak { get; private set; }
        public float IncidentCpuMaxMs { get; private set; }
        public int IncidentHeroes { get; private set; }
        public bool IncidentDoused { get; private set; }
        /// <summary>Seconds since the last detonation (huge when none yet).</summary>
        public float IncidentAge => Time.time - lastIncidentTime;

        /// <summary>Test hooks: the last boom (travel delay, source volume, its distance gain at the listener, distance).</summary>
        public float BoomDelay { get; private set; }
        public float BoomVolume { get; private set; }
        public float BoomGain { get; private set; }
        public float BoomDistance { get; private set; }
        public AudioSource BoomSource => blastVoices[0];

        void PrepareExplosionAudio() => blastPrep = System.Threading.Tasks.Task.Run(() => new[]
        {
            CityAudio.ExplosionSamples(), CityAudio.DistantRumbleSamples(), CityAudio.FireCrackleSamples(), CityAudio.DouseHissSamples(),
        });

        /// <summary>Main thread, a frame per clip once the worker is done, so the blast frame creates nothing.</summary>
        IEnumerator MakeExplosionClips()
        {
            while (blastPrep != null && !blastPrep.IsCompleted) yield return null;
            for (int i = 0; i < 4; i++)
            {
                BlastClip(i);
                yield return null;
            }
        }

        /// <summary>0 boom, 1 rumble, 2 fire loop, 3 douse hiss.</summary>
        AudioClip BlastClip(int i)
        {
            ref AudioClip clip = ref boomClip;
            if (i == 1) clip = ref rumbleClip;
            else if (i == 2) clip = ref fireClip;
            else if (i == 3) clip = ref hissClip;
            if (clip) return clip;
            float[] s = null;
            try { s = blastPrep?.Result[i]; }
            catch (System.Exception e) { Debug.LogWarning($"[TidyHero] Explosion: audio prep failed ({e.Message}); rendering it now"); }
            s ??= i switch
            {
                0 => CityAudio.ExplosionSamples(), 1 => CityAudio.DistantRumbleSamples(),
                2 => CityAudio.FireCrackleSamples(), _ => CityAudio.DouseHissSamples(),
            };
            clip = CityAudio.FromSamples(i switch { 0 => "Explosion", 1 => "DistantRumble", 2 => "FireCrackle", _ => "DouseHiss" }, s);
            return clip;
        }

        const float MaxBoomDelay = 1.2f;   // further off the boom would no longer read as this flash's
        const float BoomLead = 3.2f;       // seconds everything else stays behind the boom
        readonly AudioSource[] blastVoices = new AudioSource[3]; // boom, rumble, hiss
        readonly AudioLowPassFilter[] blastFilters = new AudioLowPassFilter[3];

        /// <summary>One of the explosion's own voices: outside the lane and its pool, so it is never skipped or delayed.</summary>
        AudioSource PlayBlast(int voice, AudioClip clip, Vector3 pos, float vol, float minDist, float delay, float pitch)
        {
            AudioSource s = blastVoices[voice];
            if (!s)
            {
                var go = new GameObject("Blast Voice " + voice);
                go.transform.SetParent(transform, false);
                s = blastVoices[voice] = go.AddComponent<AudioSource>();
                TidyHero.Audio.GameAudio.Route(s, TidyHero.Audio.GameAudio.Bus.Ambience);
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.maxDistance = 9000f;
                s.dopplerLevel = 0f;
                s.priority = 4 + voice; // never virtualized
                blastFilters[voice] = go.AddComponent<AudioLowPassFilter>();
            }
            s.transform.position = pos;
            s.clip = clip;
            s.volume = Mathf.Min(1f, vol * Vol);
            s.pitch = pitch;
            s.minDistance = minDist;
            blastFilters[voice].cutoffFrequency = Mathf.Lerp(7500f, 3200f, Mathf.InverseLerp(230f, 950f, Vector3.Distance(pos, ListenerPos)));
            s.PlayDelayed(delay);
            return s;
        }

        /// <summary>The boom and its roll: everything else dips, the music too, and the floor trembles a hair when it arrives.</summary>
        void PlayBoom(EventContext ctx, Vector3 spot)
        {
            float dist = Vector3.Distance(spot, ListenerPos), delay = Mathf.Min(dist / 343f, MaxBoomDelay), pitch = Random.Range(0.94f, 1.04f);
            const float minDist = 520f;
            AudioSource s = PlayBlast(0, BlastClip(0), spot, 0.8f, minDist, delay, pitch);
            PlayBlast(1, BlastClip(1), spot, 0.6f, 420f, delay + 0.9f, Random.Range(0.94f, 1.05f));
            BoomDistance = dist;
            BoomDelay = delay;
            BoomVolume = s.volume;
            BoomGain = Mathf.Min(1f, minDist / Mathf.Max(1f, dist));
            lane.Add(new LaneSlot { start = Time.time, end = Time.time + delay + BoomLead, owner = ctx.id }); // new sounds of other events wait
            StartCoroutine(BoomArrives(ctx, delay));
        }

        IEnumerator BoomArrives(EventContext ctx, float delay)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, delay - 0.15f));
            blastOwner = ctx.id;
            blastUntil = Time.time + 0.15f + BoomLead;
            GameMusic.Duck(2.4f);
            yield return new WaitForSeconds(0.15f);
            var player = FindAnyObjectByType<Player.FirstPersonController>();
            if (!player || !player.MovementEnabled || !player.HasControl) yield break; // no tremble in the lift or a menu
            const float len = 0.7f;
            for (float t = 0f; t < len && player && player.HasControl; t += Time.deltaTime)
            {
                float k = 1f - t / len, n = Time.time * 17f;
                player.SetCameraShake(new Vector3(Mathf.PerlinNoise(n, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, n) - 0.5f, 0f) * (0.009f * k * k));
                yield return null;
            }
            if (player) player.SetCameraShake(Vector3.zero);
        }
        /// <summary>Textures + materials of the explosion, made once at Start (rooftops), not in the blast frame.</summary>
        void EnsureExplosionAssets()
        {
            if (toonPuffMat || !debrisMat) return;
            toonPuffMat = new Material(debrisMat) { name = "WorldFx_ToonPuff" };
            toonPuffMat.SetTexture("_BaseMap", ToonPuffTexture());
            flameMat = new Material(debrisMat) { name = "WorldFx_Flame" };
            flameMat.SetTexture("_BaseMap", FlameTexture());
            flameMat.SetColor("_BaseColor", new Color(1.5f, 1.5f, 1.5f, 1f)); // flame cores just over the bloom threshold
            chunkMat = new Material(debrisMat) { name = "WorldFx_Chunk" };
            chunkMat.SetTexture("_BaseMap", ChunkTexture());
            glintMat = new Material(additiveMat) { name = "WorldFx_Glint" };
            glintMat.SetTexture("_BaseMap", GlintTexture());
            burstMat = new Material(debrisMat) { name = "WorldFx_KaboomBurst" };
            burstMat.SetTexture("_BaseMap", BurstTexture());
            waterMat = new Material(debrisMat) { name = "WorldFx_Water" };
            waterMat.SetColor("_BaseColor", new Color(1.25f, 1.25f, 1.3f, 1f));
        }

        /// <summary>
        /// The city box whose roof the spot sits on (fallback: a 16 x 16 m roof). mx.y is the real roof height: the spot is
        /// baseY + h but the tower was built to Snap(h) (multiples of 4 m), up to 2 m off. The widest box within 2.5 m wins,
        /// so a small rooftop plant room on the same spot never counts as "the roof".
        /// </summary>
        void RoofBox(Vector3 spot, out Vector3 mn, out Vector3 mx)
        {
            int best = -1;
            float bestArea = 0f;
            int n = Mathf.Min(cityBoxMin.Length, cityBoxMax.Length);
            for (int i = 0; i < n; i++)
            {
                Vector3 a = cityBoxMin[i], b = cityBoxMax[i];
                if (spot.x < a.x - 0.5f || spot.x > b.x + 0.5f || spot.z < a.z - 0.5f || spot.z > b.z + 0.5f) continue;
                if (Mathf.Abs(b.y - spot.y) > 2.5f) continue;
                float area = (b.x - a.x) * (b.z - a.z);
                if (area > bestArea) { bestArea = area; best = i; }
            }
            if (best >= 0) { mn = cityBoxMin[best]; mx = cityBoxMax[best]; return; }
            mn = spot - new Vector3(8f, 40f, 8f);
            mx = spot + new Vector3(8f, 0f, 8f);
        }

        /// <summary>True when nothing stands on this roof within <paramref name="r"/> of p (rooftop plant rooms are boxes too).</summary>
        bool RoofClear(Vector3 p, float r)
        {
            int n = Mathf.Min(cityBoxMin.Length, cityBoxMax.Length);
            for (int i = 0; i < n; i++)
            {
                Vector3 a = cityBoxMin[i], b = cityBoxMax[i];
                if (Mathf.Abs(a.y - p.y) > 1f) continue;
                if (p.x > a.x - r && p.x < b.x + r && p.z > a.z - r && p.z < b.z + r) return false;
            }
            return true;
        }

        IEnumerator ExplosionEvent(EventContext ctx)
        {
            if (incidentSpots.Length == 0) yield break;
            EnsureExplosionAssets();
            // prefer a nearby tower (beyond ~600 m the haze eats the fire and the heroes) when there is some choice
            Vector3 spot = PickIncidentSpot(ctx, SpotsInSide(ctx.sideIndex, 600f).Count >= 3 ? 600f : 950f);
            lastIncident = spot;
            lastIncidentTime = Time.time;
            RoofBox(spot, out Vector3 roofMin, out Vector3 roofMax);
            spot.y = roofMax.y; // the real roof (the anchor can be up to 2 m off)
            Vector3 roofSize = roofMax - roofMin;
            float roofHalf = Mathf.Clamp(Mathf.Min(roofSize.x, roofSize.z) * 0.5f, 6f, 24f);
            Vector3 toHq = new Vector3(hqCenter.x - spot.x, 0f, hqCenter.z - spot.z).normalized;
            float dist = Vector3.Distance(spot, ListenerPos);

            var root = new GameObject("Incident").transform;
            root.position = spot;
            IncidentRoot = root;
            IncidentFire = 1f;
            IncidentSmoke = 1f;
            IncidentDoused = false;
            IncidentHeroes = 0;
            IncidentCpuMs = IncidentCpuMaxMs = 0f;
            Vector3 ball = spot + Vector3.up * 14f + toHq * 3f; // fireball center, a little toward the HQ

            // ---- the one light: born in the fireball, later the roof fire's glow ----
            var flash = new GameObject("Fireball Light").AddComponent<Light>();
            flash.transform.SetParent(root, false);
            flash.transform.position = ball;
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.8f, 0.5f);
            flash.range = 450f;
            flash.intensity = 0f;
            flash.shadows = LightShadows.None;

            // ---- core flash: a few huge white-yellow cores, gone in a quarter second ----
            ParticleSystem core = MakeParticles("Core Flash", root, additiveMat, 8);
            {
                var m = core.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.3f);
                m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(55f, 85f);
                m.startColor = new Color(1f, 0.97f, 0.82f, 1f);
                var sz = core.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));
                var col = core.colorOverLifetime; col.enabled = true; col.color = FadeOut(new Color(1f, 1f, 0.9f), new Color(1f, 0.75f, 0.3f));
                core.transform.position = ball;
            }

            // ---- comic shock rings: flat ring racing over the roofs + a camera-facing ring ----
            ParticleSystem ringFlat = MakeParticles("Shock Ring Flat", root, ringMat, 2);
            {
                var m = ringFlat.main;
                m.startLifetime = 0.75f;
                m.startSpeed = 0f;
                m.startSize = 30f;
                m.startRotation3D = true;
                m.startRotationX = new ParticleSystem.MinMaxCurve(Mathf.PI * 0.5f);
                m.startColor = new Color(1f, 0.93f, 0.7f, 1f);
                var sz = ringFlat.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 9f));
                var col = ringFlat.colorOverLifetime; col.enabled = true; col.color = FadeOut(Color.white, new Color(1f, 0.6f, 0.3f));
                var r = ringFlat.GetComponent<ParticleSystemRenderer>();
                r.alignment = ParticleSystemRenderSpace.World;
                ringFlat.transform.position = spot + Vector3.up * 2f;
            }
            ParticleSystem ringFace = MakeParticles("Shock Ring", root, ringMat, 2);
            {
                var m = ringFace.main;
                m.startLifetime = 0.55f;
                m.startSpeed = 0f;
                m.startSize = 40f;
                m.startColor = new Color(1f, 0.97f, 0.85f, 1f);
                var sz = ringFace.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 4.5f));
                var col = ringFace.colorOverLifetime; col.enabled = true; col.color = FadeOut(Color.white, new Color(1f, 0.8f, 0.45f));
                ringFace.transform.position = ball;
            }

            // ---- toon fireball: flat cel puffs, yellow -> orange -> red -> plum smoke, rolling up and out ----
            ParticleSystem fire = MakeParticles("Fireball", root, toonPuffMat, 70);
            {
                var m = fire.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(10f, 34f);
                m.startSize = new ParticleSystem.MinMaxCurve(16f, 34f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.gravityModifier = -0.12f;
                var sh = fire.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 7f;
                var lim = fire.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 4f; lim.dampen = 0.12f;
                var rot = fire.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
                var sz = fire.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.2f, 1f), new Keyframe(1f, 1.9f)));
                var col = fire.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.98f, 0.78f), 0f), new GradientColorKey(new Color(1f, 0.8f, 0.28f), 0.12f),
                            new GradientColorKey(new Color(0.98f, 0.45f, 0.2f), 0.3f), new GradientColorKey(new Color(0.74f, 0.27f, 0.3f), 0.48f),
                            new GradientColorKey(new Color(0.42f, 0.3f, 0.46f), 0.7f), new GradientColorKey(new Color(0.5f, 0.44f, 0.56f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                fire.transform.position = spot + Vector3.up * 6f + toHq * 3f;
            }

            // ---- sparks: fast stretched streaks ----
            ParticleSystem sparks = MakeParticles("Sparks", root, additiveMat, 260);
            {
                var m = sparks.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(30f, 75f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.6f, 0.22f));
                m.gravityModifier = 0.9f;
                var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 4f;
                var col = sparks.colorOverLifetime; col.enabled = true; col.color = FadeOut(Color.white, new Color(1f, 0.4f, 0.15f));
                var r = sparks.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.09f;
                r.lengthScale = 2f;
                sparks.transform.position = spot + Vector3.up * 4f;
            }

            // ---- chunky debris with smoke trails ----
            ParticleSystem debris = MakeParticles("Debris", root, chunkMat, 40);
            {
                var m = debris.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(28f, 58f);
                m.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.46f, 0.36f, 0.46f), new Color(0.6f, 0.5f, 0.52f));
                m.gravityModifier = 1.1f;
                var sh = debris.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 5f;
                var rot = debris.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
                var tr = debris.trails; tr.enabled = true; tr.ratio = 1f; tr.lifetime = 0.45f; tr.minVertexDistance = 2.5f;
                tr.dieWithParticles = false; tr.sizeAffectsWidth = true; tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 0.1f));
                tr.inheritParticleColor = false;
                var tg = new Gradient();
                tg.SetKeys(new[] { new GradientColorKey(new Color(0.55f, 0.42f, 0.5f), 0f), new GradientColorKey(new Color(0.62f, 0.56f, 0.66f), 1f) },
                           new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
                tr.colorOverTrail = tg;
                var r = debris.GetComponent<ParticleSystemRenderer>();
                r.trailMaterial = smokeMat;
                debris.transform.position = spot + Vector3.up * 5f;
            }

            // ---- glass glints: shards twinkling down the facade that faces the HQ ----
            ParticleSystem glints = MakeParticles("Glass Glints", root, glintMat, 90);
            {
                var m = glints.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 11f);
                m.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f), new Color(0.7f, 0.92f, 1f));
                m.gravityModifier = 0.7f;
                var sh = glints.shape; sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(Mathf.Max(8f, roofHalf * 1.7f), 22f, 1f);
                var col = glints.colorOverLifetime; col.enabled = true; col.color = Twinkle();
                var rot = glints.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
                // facade plane facing the HQ, just under the roof line, shards fly out of it
                float face = Mathf.Abs(toHq.x) > Mathf.Abs(toHq.z)
                    ? (toHq.x > 0f ? roofMax.x - spot.x : spot.x - roofMin.x)
                    : (toHq.z > 0f ? roofMax.z - spot.z : spot.z - roofMin.z);
                Vector3 axis = Mathf.Abs(toHq.x) > Mathf.Abs(toHq.z) ? new Vector3(Mathf.Sign(toHq.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toHq.z));
                glints.transform.SetPositionAndRotation(spot + axis * (face + 0.5f) - Vector3.up * 12f, Quaternion.LookRotation(axis));
            }

            // ---- smoke column: dark plum, leans with the wind, lingers, then thins ----
            ParticleSystem smoke = MakeParticles("Smoke", root, toonPuffMat, 420);
            {
                var m = smoke.main;
                m.loop = true;
                m.duration = 5f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(26f, 36f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5f);
                m.startSize = new ParticleSystem.MinMaxCurve(14f, 24f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                // the aged color (lavender-grey aloft); young puffs are darkened to plum below
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.47f, 0.6f, 0.95f), new Color(0.6f, 0.53f, 0.64f, 0.9f));
                var em = smoke.emission; em.rateOverTime = 0f;
                var sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10f; sh.radius = Mathf.Min(roofHalf, 10f); sh.rotation = new Vector3(-90f, 0f, 0f);
                var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                var sz = smoke.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.3f, 1.4f), new Keyframe(1f, 3.8f)));
                var col = smoke.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(0.6f, 0.54f, 0.64f), 0f), new GradientColorKey(new Color(0.68f, 0.62f, 0.72f), 0.2f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.05f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var vel = smoke.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                smoke.transform.position = spot + Vector3.up * 3f;
            }

            // ---- roof fire: colored flame tongues + embers, inside the roof outline ----
            ParticleSystem flames = MakeParticles("Flames", root, flameMat, 260);
            {
                var m = flames.main;
                m.loop = true;
                m.duration = 5f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
                m.startSize = new ParticleSystem.MinMaxCurve(7f, 15f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 1f), new Color(1f, 0.85f, 0.8f, 1f));
                var sh = flames.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(roofHalf * 1.5f, 1f, roofHalf * 1.5f);
                var sz = flames.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.25f)));
                var col = flames.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.75f, 0.6f), 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var r = flames.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.VerticalBillboard; // tongues stay upright
                r.sortingFudge = -2f;                                      // in front of the smoke at their base
                flames.transform.position = spot + Vector3.up * 1.5f;
            }
            ParticleSystem embers = MakeParticles("Embers", root, additiveMat, 120);
            {
                var m = embers.main;
                m.loop = true;
                m.duration = 5f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.5f, 0.2f));
                m.gravityModifier = -0.05f;
                var sh = embers.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(roofHalf * 1.4f, 1f, roofHalf * 1.4f);
                var col = embers.colorOverLifetime; col.enabled = true; col.color = Twinkle();
                var noise = embers.noise; noise.enabled = true; noise.strength = 2.5f; noise.frequency = 0.15f; noise.scrollSpeed = 0.3f;
                embers.transform.position = spot + Vector3.up * 3f;
            }

            // ---- detonation ----
            bool softFlash = Player.Comfort.ReducedFlashes; // FLASHES: REDUCED = a dimmer, smaller core, a slower light without flicker
            if (softFlash)
            {
                var cm = core.main;
                cm.startColor = new Color(1f, 0.97f, 0.82f, 0.45f);
                cm.startSize = new ParticleSystem.MinMaxCurve(40f, 60f);
            }
            core.Emit(softFlash ? 2 : 4);
            ringFlat.Emit(1);
            ringFace.Emit(1);
            sparks.Emit(220);
            debris.Emit(32);
            glints.Emit(70);
            flames.Play();
            embers.Play();
            smoke.Play();
            StartCoroutine(FireballRoll(fire));

            PlayBoom(ctx, spot);
            PlayAt(ctx, screamsClip, StreetPointNear(spot, 60f), 0.9f, 70f, 1800f, Random.Range(0.92f, 1.08f), 3.5f, 6f);
            StartCoroutine(Sirens(ctx, spot));
            StartCoroutine(Kaboom(root, ball, dist));

            // ---- the light: flash curve while the fireball blooms, then the roof fire's flicker ----
            IncidentLightPeak = 0f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float rise = softFlash ? 0.3f : 0.1f;
                float k = t < rise ? t / rise : Mathf.Exp(-(t - rise) * 2.6f);
                flash.intensity = softFlash ? Mathf.Lerp(5f, 26f, k) : Mathf.Lerp(5f, 55f, k) * (1f + Random.Range(-0.12f, 0.12f));
                if (flash.intensity > IncidentLightPeak) IncidentLightPeak = flash.intensity;
                flash.color = Color.Lerp(new Color(1f, 0.55f, 0.28f), new Color(1f, 0.9f, 0.7f), k);
                flash.transform.position = Vector3.Lerp(ball, spot + Vector3.up * 6f, t / 1.6f); // stays in the rolling fireball, then sinks to the fire
                yield return null;
            }

            StartCoroutine(Burn(ctx, root, smoke, flames, embers, flash, spot));
            StartCoroutine(HeroResponse(ctx, spot, roofHalf, toHq, dist));
            yield return new WaitForSeconds(14f);

            // Chained follow-up: the news helicopter covers it (plays inside this event, so nothing else overlaps it).
            if (Random.value < 0.5f && helicopter && !heliBusy)
            {
                yield return new WaitForSeconds(Random.Range(3f, 8f));
                yield return StartCoroutine(HelicopterEvent(ctx, spot));
            }
        }

        /// <summary>Fireball puffs in three quick waves (core, bloom, roll), so it swells instead of popping in at once.</summary>
        IEnumerator FireballRoll(ParticleSystem fire)
        {
            if (!fire) yield break;
            fire.Emit(26);
            yield return new WaitForSeconds(0.08f);
            if (!fire) yield break;
            fire.Emit(22);
            yield return new WaitForSeconds(0.14f);
            if (!fire) yield break;
            fire.Emit(16);
        }

        IEnumerator Sirens(EventContext ctx, Vector3 spot)
        {
            yield return new WaitForSeconds(Random.Range(5f, 9f));
            int count = Random.Range(2, 4);
            for (int i = 0; i < count; i++)
                PlayAt(ctx, sirenClip, StreetPointNear(spot, 250f), 0.8f, 60f, 2000f, Random.Range(0.93f, 1.07f), i * Random.Range(0.8f, 2.5f), 5f);
            yield return new WaitForSeconds(Random.Range(6f, 10f));
            PlayAt(ctx, screamsClip, StreetPointNear(spot, 120f), 0.6f, 70f, 1800f, Random.Range(0.95f, 1.15f), 0f, 4f);
        }

        float douseTime = -1f;

        /// <summary>
        /// The roof fire burns 25-40 s, then dies down over ~14 s (Tide's water puts it out in ~9 s once it hits);
        /// the smoke column follows the fire, leans with the wind, lingers ~30 s and thins out.
        /// </summary>
        IEnumerator Burn(EventContext ctx, Transform root, ParticleSystem smoke, ParticleSystem flames, ParticleSystem embers, Light glow, Vector3 spot)
        {
            douseTime = -1f;
            float burn = Random.Range(25f, 40f), fire = 1f, smokeLevel = 1f, smokeOutAt = -1f;
            var watch = new System.Diagnostics.Stopwatch();
            int frames = 0;
            float cpuSum = 0f, windAt = -9f;
            var crackle = new GameObject("Fire Crackle");
            crackle.transform.SetParent(root, false);
            LoopSound fireSound = StartLoop(ctx, crackle, BlastClip(2), 0.7f, 200f, 3000f, 0f, -1); // under every other loop
            for (float t = 0f; root && (fire > 0.001f || smokeLevel > 0.001f); t += Time.deltaTime)
            {
                watch.Restart();
                float dt = Time.deltaTime;
                // fire: holds, then dies down; water makes it go out quickly
                if (douseTime >= 0f) fire = Mathf.MoveTowards(fire, 0f, dt / 9f);
                else if (t > burn) fire = Mathf.MoveTowards(fire, 0f, dt / 14f);
                float flick = Mathf.PerlinNoise(Time.time * 5.5f, 0.3f);
                var fe = flames.emission; fe.rateOverTime = 32f * fire * (0.75f + 0.5f * flick);
                var ee = embers.emission; ee.rateOverTime = 9f * fire;
                glow.intensity = fire * (4.5f + 4f * flick);
                glow.enabled = fire > 0.01f;
                fireSound.fade = fire;
                if (fire <= 0.001f && !fireSound.stopped) StopLoop(fireSound);

                // smoke: thick while it burns, thins after the fire is out (whiter wisps when doused)
                if (fire <= 0.001f && smokeOutAt < 0f) smokeOutAt = t;
                smokeLevel = smokeOutAt < 0f ? 1f : Mathf.Clamp01(1f - (t - smokeOutAt) / (douseTime >= 0f ? 12f : 22f));
                var se = smoke.emission; se.rateOverTime = 2f + 6f * Mathf.Max(fire, smokeLevel * 0.5f) * (smokeLevel > 0.001f ? 1f : 0f);
                if (smokeLevel <= 0.001f) se.rateOverTime = 0f;
                IncidentFire = fire;
                IncidentSmoke = smokeLevel;

                // wind: re-read every second (weather changes it), drifts every puff of the column
                if (t - windAt > 1f)
                {
                    windAt = t;
                    Vector3 w = RainOnGlass.Wind;
                    var vel = smoke.velocityOverLifetime;
                    vel.x = new ParticleSystem.MinMaxCurve(0.8f * w.x, 1.5f * w.x + 0.4f);
                    vel.y = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
                    vel.z = new ParticleSystem.MinMaxCurve(0.8f * w.z, 1.5f * w.z + 0.3f);
                }
                watch.Stop();
                float ms = (float)watch.Elapsed.TotalMilliseconds;
                cpuSum += ms;
                frames++;
                IncidentCpuMs = cpuSum / frames;
                IncidentCpuMaxMs = Mathf.Max(IncidentCpuMaxMs, ms);
                yield return null;
            }
            StopLoop(fireSound);
            if (glow) glow.enabled = false;
            if (smoke) { var se = smoke.emission; se.rateOverTime = 0f; }
            yield return new WaitForSeconds(36f); // the last puffs drift off and fade
            if (root) Destroy(root.gameObject);
            if (IncidentRoot == root) IncidentRoot = null;
        }

        // =====================================================================
        // Heroes respond (HEROES' public API: SpawnHeroFlyer)
        // =====================================================================

        /// <summary>HEROES' figure API (WorldEventDirector.HeroFigures.cs). False without the hero asset, so the old capsule flyers answer.</summary>
        bool TrySpawnHeroFlyer(int heroIndex, Vector3 from, Vector3 to, float duration, System.Action onArrive, float hover, Vector3 lookAt, float scale, out Transform hero)
        {
            hero = HeroFiguresAvailable ? SpawnHeroFlyer(heroIndex, from, to, duration, onArrive, hover, lookAt, scale) : null;
            return hero;
        }

        static readonly HeroId[] Responders = { HeroId.Ember, HeroId.Grove, HeroId.Spark, HeroId.Team };

        /// <summary>2-3 heroes fly in from off-screen while it burns, hover round the tower helping, then fly off. Tide always comes and douses it.</summary>
        IEnumerator HeroResponse(EventContext ctx, Vector3 spot, float roofHalf, Vector3 toHq, float dist)
        {
            yield return new WaitForSeconds(Random.Range(3.5f, 6f));
            // Tide always douses it: if she is out in another event (waving, flying by, fighting) the fire burns until she is free
            // (never a second Tide); the others are whoever of the responders is free (round 36e)
            for (float w = 0f; HeroFigure.IsBusy(HeroId.Tide) && w < 45f; w += Time.deltaTime) yield return null;
            var pool = FreeHeroes(Responders);
            var picks = new List<HeroId>();
            if (!HeroFigure.IsBusy(HeroId.Tide)) picks.Add(HeroId.Tide);
            int count = Mathf.Min(Random.Range(2, 4), picks.Count + pool.Count);
            while (picks.Count < count) { HeroId h = pool[Random.Range(0, pool.Count)]; pool.Remove(h); picks.Add(h); }

            float scale = Mathf.Clamp(dist / 60f, 3f, 11f); // big enough to read from the HQ windows (dist / 110 was a few pixels)
            Vector3 across = Vector3.Cross(Vector3.up, toHq);
            float side = Random.value < 0.5f ? -1f : 1f;
            bool any = false;
            // Tide first: beside the fire as the player sees it, so his stream crosses the view (from behind it hid in his back)
            Vector3 toEye = Vector3.ProjectOnPlane(ListenerPos - spot, Vector3.up).normalized;
            Vector3 viewAcross = Vector3.Cross(Vector3.up, toEye);
            float tideSide = Random.value < 0.5f ? -1f : 1f;
            Vector3 tideHover = TideHover(spot, toEye, viewAcross, tideSide, roofHalf, scale);
            Vector3 eye = ListenerPos;
            for (int i = 0; i < picks.Count; i++)
            {
                HeroId h = picks[i];
                Vector3 hover;
                if (h == HeroId.Tide) hover = tideHover;
                else
                {
                    // the others round the HQ-facing side, on the far side from Tide, never in front of him or his stream
                    float spread = -tideSide * (i == 1 ? 0.35f : 1.25f) * (roofHalf + 14f);
                    hover = spot + toHq * (roofHalf + 16f + scale) + viewAcross * spread + Vector3.up * Random.Range(10f, 34f);
                    hover = KeepOutsideHq(hover, 6f);
                    Vector3 mid = Vector3.Lerp(tideHover, spot + Vector3.up * 3f, 0.5f);
                    for (int k = 0; k < 4 && (SegmentDistance(hover, eye, tideHover) < 3f * scale || SegmentDistance(hover, eye, mid) < 3f * scale); k++)
                        hover += Vector3.up * (3.5f * scale) - viewAcross * (tideSide * 2f * scale);
                }
                // from off-screen: far out to the side of the incident, high up
                Vector3 from = spot + across * side * Random.Range(380f, 520f) - toHq * Random.Range(60f, 200f) + Vector3.up * Random.Range(90f, 160f);
                from = KeepOutsideHq(from, 10f);
                float fly = Vector3.Distance(from, hover) / Random.Range(55f, 70f);
                float hoverSec = Random.Range(12f, 17f);
                System.Action arrive = null;
                if (h == HeroId.Tide) arrive = () => { if (!IncidentDoused) { IncidentDoused = true; douseTime = Time.time; } };
                if (TrySpawnHeroFlyer((int)h, from, hover, fly, arrive, hoverSec, spot + Vector3.up * 4f, scale, out Transform hero))
                {
                    any = true;
                    IncidentHeroes++;
                    if (h == HeroId.Tide) StartCoroutine(WaterRibbon(hero, spot, fly, hoverSec));
                }
                yield return new WaitForSeconds(Random.Range(0.4f, 0.9f));
            }
            // Fallback (no figure asset / API): the old capsule flyers come to the incident.
            if (!any) StartCoroutine(HeroesEvent(ctx, spot));
        }

        static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        const int StreamPoints = 26;
        const float StreamFlight = 1.5f, StreamGravity = 1f; // s from the palms to the roof, x Physics.gravity: a clear arc

        /// <summary>
        /// Tide's hover point: beside the roof as the player sees it (his side, then the other), at the first height and
        /// distance from which the player sees him, the middle of his arc and the roof (no tower between).
        /// </summary>
        Vector3 TideHover(Vector3 spot, Vector3 toEye, Vector3 viewAcross, float sideSign, float roofHalf, float scale)
        {
            Vector3 eye = ListenerPos;
            bool Seen(Vector3 p) => !Occluded(eye, p + Vector3.up * scale) && !Occluded(eye, Vector3.Lerp(p, spot + Vector3.up * 3f, 0.5f));
            float[] lateral = { 1f, 1.5f, 2.1f };
            float[] up = { 26f, 36f, 18f, 48f };
            Vector3 first = default;
            for (int sd = 0; sd < 2; sd++)
            for (int u = 0; u < up.Length; u++)
            for (int l = 0; l < lateral.Length; l++)
            for (int o = 0; o < 2; o++)
            {
                float sgn = sd == 0 ? sideSign : -sideSign;
                Vector3 p = spot + viewAcross * (sgn * lateral[l] * (roofHalf + 12f + scale * 1.5f)) + toEye * (6f + scale + o * 20f) + Vector3.up * up[u];
                p = KeepOutsideHq(p, 6f);
                if (sd == 0 && u == 0 && l == 0 && o == 0) first = p;
                if (CityClear(p) > scale * 1.5f && Seen(p)) { TideHoverSeen = true; return p; }
            }
            TideHoverSeen = false;
            return first;
        }

        public bool TideHoverSeen { get; private set; }

        /// <summary>Test hooks: Tide's stream while it runs (start point, its distance from his palms, whether it is drawn).</summary>
        public Vector3 TideStreamStart { get; private set; }
        public float TideStreamPalmGap { get; private set; }
        public bool TideStreamActive { get; private set; }

        /// <summary>
        /// Tide's water (owner: "it must shoot from his hand, not his feet"): he aims both open palms at the fire
        /// (HeroPose.Spray) and the stream leaves them every frame: the ballistic arc the droplets fly, drawn as a wobbling
        /// ribbon (Tide blue) with a bright core, droplets along it, a splash at the palms and white steam where it lands.
        /// Everything is sized to the figure (scale 3-11).
        /// </summary>
        IEnumerator WaterRibbon(Transform hero, Vector3 spot, float arriveIn, float hoverSec)
        {
            yield return new WaitForSeconds(arriveIn + 0.4f);
            if (!hero || !IncidentRoot) yield break;
            HeroFigure fig = hero.GetComponent<HeroFigure>();
            float s = fig ? fig.Scale : Mathf.Max(1f, hero.lossyScale.y);
            Vector3 gravity = Physics.gravity * StreamGravity;

            ParticleSystem water = MakeParticles("Tide Water", IncidentRoot, waterMat, 700);
            var m = water.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(StreamFlight * 0.95f, StreamFlight * 1.08f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f * s, 0.3f * s);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.82f, 1f, 0.95f), new Color(0.85f, 0.95f, 1f, 0.9f));
            m.gravityModifier = StreamGravity;
            var col = water.colorOverLifetime; col.enabled = true; col.color = FadeOut(Color.white, new Color(0.8f, 0.9f, 1f));
            var r = water.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1.4f;
            water.Play();

            ParticleSystem spray = MakeParticles("Tide Palm Spray", IncidentRoot, waterMat, 240);
            var pm = spray.main;
            pm.loop = true;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.1f * s, 0.24f * s);
            pm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.93f, 1f, 0.95f), Color.white);
            pm.gravityModifier = 0.6f;
            var pc = spray.colorOverLifetime; pc.enabled = true; pc.color = FadeOut(Color.white, new Color(0.75f, 0.9f, 1f));
            var pz = spray.sizeOverLifetime; pz.enabled = true; pz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.6f));
            spray.Play();

            LineRenderer body = StreamLine("Tide Stream", C("#5FA8E2"), C("#3D80CC"), 0.85f, 0.5f * s);
            LineRenderer core = StreamLine("Tide Stream Core", C("#F4FCFF"), C("#CDEDFB"), 0.9f, 0.19f * s);
            var pts = new Vector3[StreamPoints];

            ParticleSystem steam = MakeParticles("Douse Steam", IncidentRoot, toonPuffMat, 80);
            var sm = steam.main;
            sm.loop = true; sm.duration = 5f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(8f, 15f);
            sm.startColor = new Color(0.95f, 0.96f, 1f, 0.85f);
            var ss = steam.shape; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = 6f;
            var sz = steam.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var sc = steam.colorOverLifetime; sc.enabled = true; sc.color = FadeOut(Color.white, new Color(0.9f, 0.9f, 0.95f));
            var se = steam.emission; se.rateOverTime = 0f;
            steam.transform.position = spot + Vector3.up * 4f;
            steam.Play();
            PlayBlast(2, BlastClip(3), spot, 0.55f, 200f, Mathf.Min(Vector3.Distance(spot, ListenerPos) / 343f, MaxBoomDelay) + StreamFlight, 1f); // lands after its arc

            var ep = new ParticleSystem.EmitParams();
            float dropAcc = 0f, sprayAcc = 0f, total = Mathf.Max(3f, hoverSec - 1f);
            const float endFade = 0.5f;
            if (fig) fig.Thrust = 0.15f; // hardly any foot jet while he sprays: the water must read as coming from his hands
            TideStreamActive = true;
            for (float t = 0f; t < total && hero; t += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                Vector3 to = spot + Vector3.up * 2f;
                Vector3 from = fig ? fig.PalmsMid : hero.position + Vector3.up * (1.2f * s);
                Vector3 v0 = (to - from) / StreamFlight - 0.5f * StreamFlight * gravity;
                Vector3 dir = v0.normalized;
                if (fig) { fig.Pose = HeroPose.Spray; fig.Aim = dir; }
                // the front runs out to the fire in its flight time; at the end the stream leaves the palms first
                float head = Mathf.Clamp01(t / StreamFlight), tail = Mathf.Clamp01((t - (total - endFade)) / endFade);
                Vector3 side = Vector3.Cross(dir, Vector3.up);
                side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
                Vector3 lift = Vector3.Cross(side, dir);
                for (int i = 0; i < StreamPoints; i++)
                {
                    float u = Mathf.Lerp(tail, head, i / (StreamPoints - 1f)), tt = u * StreamFlight;
                    Vector3 p = from + v0 * tt + 0.5f * tt * tt * gravity;
                    float amp = (0.05f + 0.55f * u) * s; // tight at the palms, looser further out
                    p += side * (Mathf.Sin(u * 13f - t * 17f) * amp * 0.5f + Mathf.Sin(u * 29f + t * 9f) * amp * 0.18f)
                       + lift * (Mathf.Sin(u * 11f - t * 13f + 1.3f) * amp * 0.35f);
                    pts[i] = p;
                }
                body.SetPositions(pts);
                core.SetPositions(pts);
                TideStreamStart = pts[0];
                TideStreamPalmGap = fig ? Vector3.Distance(pts[0], fig.PalmsMid) : -1f;
                if (t < total - endFade)
                {
                    dropAcc += 110f * dt; // droplets along the same arc
                    for (; dropAcc >= 1f; dropAcc -= 1f)
                    {
                        ep.position = from + Random.insideUnitSphere * (0.15f * s);
                        ep.velocity = v0 + Random.insideUnitSphere * (v0.magnitude * 0.045f);
                        water.Emit(ep, 1);
                    }
                    sprayAcc += 60f * dt; // the splash at the palms: the stream visibly starts there
                    for (; sprayAcc >= 1f; sprayAcc -= 1f)
                    {
                        ep.position = from;
                        ep.velocity = (dir * Random.Range(0.4f, 1f) + Random.insideUnitSphere * 0.55f) * (6f * s);
                        spray.Emit(ep, 1);
                    }
                }
                se.rateOverTime = head >= 1f ? 6f * Mathf.Max(0.2f, IncidentFire) : 0f;
                yield return null;
            }
            TideStreamActive = false;
            if (body) Destroy(body.gameObject);
            if (core) Destroy(core.gameObject);
            se.rateOverTime = 0f;
            if (fig) { fig.Pose = HeroPose.Help; fig.Thrust = 1f; }
        }

        LineRenderer StreamLine(string name, Color a, Color b, float alpha, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(IncidentRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = HeroTrailMat();
            lr.useWorldSpace = true;
            lr.positionCount = StreamPoints;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.12f, 0.6f), new Keyframe(1f, 1f));
            lr.widthMultiplier = width;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, 0.8f), new GradientAlphaKey(alpha * 0.55f, 1f) });
            lr.colorGradient = g;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        // =====================================================================
        // "KRA-KOOM!" comic burst
        // =====================================================================

        /// <summary>A comic starburst with our own word above the fireball: pops in with an overshoot, shakes, fades.</summary>
        IEnumerator Kaboom(Transform root, Vector3 at, float dist)
        {
            yield return new WaitForSeconds(0.1f);
            if (!root || !burstMat) yield break;
            TMP_FontAsset font = UI.ComicTheme.Display;

            var holder = new GameObject("Kaboom").transform;
            holder.SetParent(root, false);
            var quad = new GameObject("Burst");
            quad.transform.SetParent(holder, false);
            quad.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            var qr = quad.AddComponent<MeshRenderer>();
            qr.sharedMaterial = burstMat;
            qr.shadowCastingMode = ShadowCastingMode.Off;
            qr.receiveShadows = false;

            TextMeshPro word = null;
            if (font)
            {
                var tgo = new GameObject("Word");
                tgo.transform.SetParent(holder, false);
                word = tgo.AddComponent<TextMeshPro>();
                word.font = font;
                if (!wordMat)
                {
                    wordMat = new Material(UI.ComicTheme.TitleMaterial) { name = "WorldFx_KaboomWord" };
                    wordMat.SetFloat("unity_GUIZTestMode", (float)CompareFunction.LessEqual); // hidden behind the HQ walls like the rest
                    wordMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.78f, 0.16f, 0.2f));
                }
                word.fontSharedMaterial = wordMat;
                word.text = KaboomWord;
                word.fontSize = 10f;
                word.alignment = TextAlignmentOptions.Center;
                word.textWrappingMode = TextWrappingModes.NoWrap;
                word.color = new Color(1f, 0.9f, 0.3f);
                word.rectTransform.sizeDelta = new Vector2(60f, 12f);
                word.ForceMeshUpdate();
            }
            float wordW = word ? Mathf.Max(1f, word.textBounds.size.x) : 1f;

            float width = dist * 0.15f;                        // ~8 % of the view wide at any distance
            float tilt = Random.Range(-9f, 9f);
            Camera cam = Camera.main;
            const float popIn = 0.28f, hold = 1.5f, popOut = 0.45f;
            for (float t = 0f; t < popIn + hold + popOut && holder; t += Time.deltaTime)
            {
                float s, a = 1f;
                if (t < popIn) s = Mathf.LerpUnclamped(0.2f, 1f, EaseOutBackKaboom(t / popIn));
                else if (t < popIn + hold) s = 1f + 0.04f * Mathf.Sin((t - popIn) * 30f) * (1f - (t - popIn) / hold);
                else { float k = (t - popIn - hold) / popOut; s = 1f + 0.15f * k; a = 1f - k; }
                if (!cam) cam = Camera.main;
                Vector3 eye = cam ? cam.transform.position : ListenerPos;
                Vector3 pos = at + Vector3.up * (width * 0.5f + 8f + 4f * Mathf.Min(t, 2f));
                Vector3 toEye = (eye - pos).normalized;
                holder.SetPositionAndRotation(pos, Quaternion.LookRotation(-toEye, Vector3.up) * Quaternion.Euler(0f, 0f, tilt));
                quad.transform.localScale = new Vector3(width * 1.25f, width * 0.78f, 1f) * s;
                quad.transform.localPosition = new Vector3(0f, 0f, 1.5f); // just behind the word
                if (word)
                {
                    word.transform.localScale = Vector3.one * (width * 0.92f / wordW) * s;
                    word.alpha = a;
                }
                qr.GetPropertyBlock(kaboomBlock ??= new MaterialPropertyBlock());
                kaboomBlock.SetColor("_BaseColor", new Color(1f, 1f, 1f, a));
                qr.SetPropertyBlock(kaboomBlock);
                yield return null;
            }
            if (holder) Destroy(holder.gameObject);
        }

        MaterialPropertyBlock kaboomBlock;
        static Mesh quadMesh;

        static Mesh QuadMesh()
        {
            if (quadMesh) return quadMesh;
            quadMesh = new Mesh { name = "WorldFx_Quad" };
            quadMesh.SetVertices(new List<Vector3> { new(-0.5f, -0.5f, 0f), new(0.5f, -0.5f, 0f), new(0.5f, 0.5f, 0f), new(-0.5f, 0.5f, 0f) });
            quadMesh.SetUVs(0, new List<Vector2> { new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f) });
            quadMesh.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            quadMesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }, 0); // both faces
            quadMesh.RecalculateBounds();
            return quadMesh;
        }

        static float EaseOutBackKaboom(float x)
        {
            const float c1 = 2.4f, c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        static Gradient FadeOut(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>Alpha flickers on and off over the lifetime (glass glints, embers).</summary>
        static Gradient Twinkle()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.15f, 0.14f), new GradientAlphaKey(1f, 0.28f), new GradientAlphaKey(0.2f, 0.42f),
                              new GradientAlphaKey(0.95f, 0.56f), new GradientAlphaKey(0.15f, 0.72f), new GradientAlphaKey(0.7f, 0.86f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        // =====================================================================
        // Procedural textures (flat comic shapes with a hue-darkened rim; painted once per launch)
        // =====================================================================

        static Texture2D toonPuffTex, flameTex, chunkTex, glintTex, burstTex;

        static Texture2D NewTex(string name, int size) =>
            new(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };

        /// <summary>Cel puff: lumpy round blob, light top-left lobe, mid body, shadow crescent bottom-right, darker rim line.</summary>
        static Texture2D ToonPuffTexture()
        {
            if (toonPuffTex) return toonPuffTex;
            const int size = 128;
            var tex = NewTex("ToonPuff", size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v);
                float edge = 0.82f + 0.07f * Mathf.Sin(a * 5f + 0.7f) + 0.04f * Mathf.Sin(a * 9f + 2.1f);
                float alpha = Mathf.Clamp01((edge - r) * size * 0.5f);
                float rim = Mathf.Clamp01((edge - r) * size * 0.5f - 3f);         // rim line ~3 px inside the edge
                float hl = Mathf.Sqrt((u + 0.28f) * (u + 0.28f) + (v - 0.3f) * (v - 0.3f));
                float sh = Mathf.Sqrt((u - 0.2f) * (u - 0.2f) + (v + 0.22f) * (v + 0.22f));
                float shade = hl < 0.36f ? 1f : (sh > 0.62f && u + -v > 0.2f ? 0.66f : 0.84f);
                shade = Mathf.Lerp(0.5f, shade, rim);
                byte s = (byte)(shade * 255f);
                px[y * size + x] = new Color32(s, s, s, (byte)(alpha * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return toonPuffTex = tex;
        }

        /// <summary>Flame tongue: pointed teardrop, yellow core, orange body, red rim line (colors baked; tint stays white).</summary>
        static Texture2D FlameTexture()
        {
            if (flameTex) return flameTex;
            const int size = 64;
            var tex = NewTex("FlameTongue", size);
            var px = new Color32[size * size];
            Color core = new(1f, 0.93f, 0.5f), body = new(1f, 0.6f, 0.17f), rim = new(0.85f, 0.27f, 0.16f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size;     // v 0 bottom .. 1 tip
                // half width: round bottom, pointed tip, a slight wave
                float w = v < 0.3f ? Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((0.3f - v) / 0.3f, 2f))) * 0.82f
                                   : 0.82f * Mathf.Pow(Mathf.Max(0f, 1f - (v - 0.3f) / 0.68f), 1.25f);
                float uu = u + 0.08f * Mathf.Sin(v * 7f);
                float d = w - Mathf.Abs(uu);
                float alpha = Mathf.Clamp01(d * size * 0.5f);
                float inner = d / Mathf.Max(w, 0.001f);
                Color c = inner > 0.55f && v < 0.6f ? core : body;
                if (d * size * 0.5f < 2.5f) c = rim;
                px[y * size + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(alpha * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return flameTex = tex;
        }

        /// <summary>Debris chunk: an irregular six-sided slab with a light top face and a darker rim.</summary>
        static Texture2D ChunkTexture()
        {
            if (chunkTex) return chunkTex;
            const int size = 32;
            var tex = NewTex("DebrisChunk", size);
            var px = new Color32[size * size];
            float[] rad = { 0.85f, 0.62f, 0.8f, 0.7f, 0.9f, 0.58f };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Repeat(Mathf.Atan2(v, u) / (Mathf.PI * 2f), 1f) * 6f;
                int i = (int)a;
                float edge = Mathf.Lerp(rad[i % 6], rad[(i + 1) % 6], a - i);
                float r = Mathf.Sqrt(u * u + v * v);
                float alpha = Mathf.Clamp01((edge - r) * size * 0.5f);
                float shade = (edge - r) * size * 0.5f < 1.6f ? 0.45f : (v > 0.1f ? 1f : 0.75f);
                byte s = (byte)(shade * 255f);
                px[y * size + x] = new Color32(s, s, s, (byte)(alpha * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return chunkTex = tex;
        }

        /// <summary>Four-point glint star (additive).</summary>
        static Texture2D GlintTexture()
        {
            if (glintTex) return glintTex;
            const int size = 32;
            var tex = NewTex("GlassGlint", size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / size * 2f - 1f), v = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                float star = Mathf.Clamp01(1f - (Mathf.Sqrt(u) + Mathf.Sqrt(v)) * 0.9f) * 2.2f;
                float dot = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) * 3.2f);
                float a = Mathf.Clamp01(star + dot);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return glintTex = tex;
        }

        /// <summary>Comic starburst behind the word: red-orange outer spikes, yellow inner star, ink rims (colors baked).</summary>
        static Texture2D BurstTexture()
        {
            if (burstTex) return burstTex;
            const int size = 256;
            var tex = NewTex("KaboomBurst", size);
            var px = new Color32[size * size];
            Color ink = new(0.13f, 0.1f, 0.24f), outer = new(0.9f, 0.3f, 0.2f), inner = new(1f, 0.85f, 0.3f), dots = new(1f, 0.62f, 0.25f);
            var rng = new System.Random(88);
            const int spikes = 15;
            var len = new float[spikes];
            for (int i = 0; i < spikes; i++) len[i] = 0.84f + (float)rng.NextDouble() * 0.16f;
            float Star(float a, float valley, float scale, float phase)
            {
                float f = Mathf.Repeat(a / (Mathf.PI * 2f) * spikes + phase, spikes);
                int i = (int)f;
                float k = f - i, tri = 1f - Mathf.Abs(k * 2f - 1f);                 // 0 at valleys, 1 at the tip
                return Mathf.Lerp(valley, len[i], tri) * scale;
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v);
                float px1 = size * 0.5f;
                float eo = Star(a, 0.58f, 1f, 0f), ei = Star(a, 0.42f, 0.74f, 0.5f);
                float dOut = (eo - r) * px1, dIn = (ei - r) * px1;
                Color c;
                float alpha = Mathf.Clamp01(dOut);
                if (dOut < 4f) c = ink;
                else if (dIn < 0f) { int hx = x % 10 - 5, hy = y % 10 - 5; c = hx * hx + hy * hy < 7 && dIn < -6f ? dots : outer; }
                else if (dIn < 3f) c = ink;
                else c = inner;
                px[y * size + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(alpha * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return burstTex = tex;
        }
    }
}
