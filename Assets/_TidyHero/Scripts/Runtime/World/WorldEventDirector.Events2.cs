using System.Collections;
using System.Collections.Generic;
using TidyHero.Environment;
using TidyHero.Tidy;
using UnityEngine;

namespace TidyHero.World
{
    public partial class WorldEventDirector
    {
        // Battle, flying heroes and the waving hero: WorldEventDirector.HeroFigures.cs (owner: HEROES).

        // =====================================================================
        // Giant creature gliding through the distant haze: fallback when the baked Hexfin Leviathan
        // (WorldEventDirector.Creature.cs) is missing
        // =====================================================================

        IEnumerator CreatureBlobEvent(EventContext ctx)
        {
            Vector3 side = ctx.side;
            float dir = Random.value < 0.5f ? -1f : 1f;
            float dist = Random.Range(700f, 900f), alt = Random.Range(150f, 240f);
            var path = new PathCurve(
                SectorPoint(side, dist, -0.85f * dir, alt),
                SectorPoint(side, dist - 120f, 0f, alt + Random.Range(-20f, 30f)),
                SectorPoint(side, dist + Random.Range(-100f, 100f), 0.85f * dir, alt + Random.Range(-30f, 40f)));
            const float speed = 22f, spacing = 22f;
            const int segments = 18;

            var root = new GameObject("Creature").transform;
            var body = new Transform[segments];
            for (int i = 0; i < segments; i++)
            {
                float k = i / (float)(segments - 1);
                float girth = Mathf.Lerp(58f, 9f, Mathf.Pow(k, 0.8f)) * (i == 0 ? 0.9f : 1f);
                body[i] = Blob(root, new Vector3(girth, girth * 0.75f, spacing * 1.7f));
            }
            Transform finL = Blob(body[3], new Vector3(1.9f, 0.08f, 0.8f)), finR = Blob(body[3], new Vector3(1.9f, 0.08f, 0.8f));
            finL.localPosition = new Vector3(-1.1f, -0.1f, 0f);
            finR.localPosition = new Vector3(1.1f, -0.1f, 0f);
            Transform fluke = Blob(body[segments - 1], new Vector3(6f, 0.25f, 2.2f));

            float duration = (path.Length + segments * spacing) / speed;
            bool shadowDone = false, groan1 = false, groan2 = false;
            float baseSun = sunNominal;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float head = t * speed;
                for (int i = 0; i < segments; i++)
                {
                    float d = head - i * spacing;
                    Vector3 p = path.At(d) + Vector3.up * Mathf.Sin(t * 0.55f - i * 0.42f) * (6f + i * 0.6f);
                    Vector3 next = path.At(d + 4f) + Vector3.up * Mathf.Sin(t * 0.55f - i * 0.42f + 0.2f) * (6f + i * 0.6f);
                    body[i].SetPositionAndRotation(p, Quaternion.LookRotation(next - p + Vector3.forward * 1e-4f));
                }
                float flap = Mathf.Sin(t * 0.8f) * 18f;
                finL.localRotation = Quaternion.Euler(0f, 0f, flap);
                finR.localRotation = Quaternion.Euler(0f, 0f, -flap);
                fluke.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 20f, 0f, 0f);

                float k = head / path.Length;
                if (!groan1 && k > 0.2f) { groan1 = true; PlayAt(ctx, groanClip, body[0].position, 1.4f, 450f, 9000f, Random.Range(0.85f, 1f), 0f, 8f); }
                if (!groan2 && k > 0.62f) { groan2 = true; PlayAt(ctx, groanClip, body[0].position, 1.2f, 450f, 9000f, Random.Range(0.7f, 0.85f), 0f, 8f); }

                // Its shadow sweeps over the HQ: the sunlight dims for a few seconds around the closest pass.
                // (Skipped during a storm: the weather owns the sunlight then.)
                if (sun && !shadowDone && k > 0.45f) { shadowDone = true; if (!IsRunning(EventKind.Weather)) StartCoroutine(SunDip(baseSun)); }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        Transform Blob(Transform parent, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "CreaturePart";
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = creatureMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        IEnumerator SunDip(float baseIntensity)
        {
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) { sun.intensity = Mathf.Lerp(baseIntensity, baseIntensity * 0.45f, t / 2.5f); yield return null; }
            yield return new WaitForSeconds(2f);
            for (float t = 0f; t < 3.5f; t += Time.deltaTime) { sun.intensity = Mathf.Lerp(baseIntensity * 0.45f, baseIntensity, t / 3.5f); yield return null; }
            sun.intensity = baseIntensity;
        }

        // =====================================================================
        // HQ glass helpers (the waving hero and rain on the windows)
        // =====================================================================

        /// <summary>Distance from the listener to the nearest HQ glass wall, with that point and its outward normal.</summary>
        float DistanceToGlass(out Vector3 point, out Vector3 outward)
        {
            point = hqCenter;
            outward = Vector3.forward;
            float best = float.MaxValue;
            Vector3 p = ListenerPos;
            for (int i = 0; i < glassStart.Length && i < glassEnd.Length; i++)
            {
                var a = new Vector3(glassStart[i].x, 0f, glassStart[i].z);
                var b = new Vector3(glassEnd[i].x, 0f, glassEnd[i].z);
                Vector3 ab = b - a;
                float u = Mathf.Clamp01(Vector3.Dot(new Vector3(p.x, 0f, p.z) - a, ab) / ab.sqrMagnitude);
                Vector3 c = a + ab * Mathf.Clamp(u, 0.04f, 0.96f);
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z));
                if (d >= best) continue;
                best = d;
                point = c;
                Vector3 n = new Vector3(ab.z, 0f, -ab.x).normalized;
                if (InsideHq(c + n * 1.5f)) n = -n;
                outward = n;
            }
            return best;
        }

        static bool InsideHq(Vector3 p) =>
            (p.x > -33f && p.x < 33f && p.z > 1f && p.z < 33f) || (p.x > -7f && p.x < 7f && p.z > -9f && p.z <= 1f);

        // =====================================================================
        // Rare weather change: clouds roll in, rain on the glass, thunder, then clearing (maybe a rainbow)
        // =====================================================================

        struct Atmosphere
        {
            public Color zenith, horizon, cloud, cloudShade, ambientSky, ambientEquator, ambientGround, fog, sunColor;
            public float coverage, sunIntensity, fogDensity;

            public static Atmosphere Lerp(Atmosphere a, Atmosphere b, float k) => new()
            {
                zenith = Color.Lerp(a.zenith, b.zenith, k), horizon = Color.Lerp(a.horizon, b.horizon, k),
                cloud = Color.Lerp(a.cloud, b.cloud, k), cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, k),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, k), ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, k),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, k), fog = Color.Lerp(a.fog, b.fog, k),
                sunColor = Color.Lerp(a.sunColor, b.sunColor, k),
                coverage = Mathf.Lerp(a.coverage, b.coverage, k), sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, k),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, k),
            };
        }

        Material skyInstance;
        readonly List<ParticleSystem> rainSystems = new();

        Atmosphere CaptureAtmosphere()
        {
            if (!skyInstance && RenderSettings.skybox)
            {
                skyInstance = new Material(RenderSettings.skybox) { name = "CozySky (runtime)" };
                RenderSettings.skybox = skyInstance;
            }
            Material m = skyInstance;
            return new Atmosphere
            {
                zenith = m ? m.GetColor("_ZenithColor") : Color.blue,
                horizon = m ? m.GetColor("_HorizonColor") : Color.white,
                cloud = m ? m.GetColor("_CloudColor") : Color.white,
                cloudShade = m ? m.GetColor("_CloudShadeColor") : Color.gray,
                coverage = m ? m.GetFloat("_CloudCoverage") : 0.5f,
                ambientSky = RenderSettings.ambientSkyColor,
                ambientEquator = RenderSettings.ambientEquatorColor,
                ambientGround = RenderSettings.ambientGroundColor,
                fog = RenderSettings.fogColor,
                fogDensity = RenderSettings.fogDensity,
                sunColor = sun ? sun.color : Color.white,
                sunIntensity = sunNominal,
            };
        }

        void ApplyAtmosphere(Atmosphere a)
        {
            if (skyInstance)
            {
                skyInstance.SetColor("_ZenithColor", a.zenith);
                skyInstance.SetColor("_HorizonColor", a.horizon);
                skyInstance.SetColor("_CloudColor", a.cloud);
                skyInstance.SetColor("_CloudShadeColor", a.cloudShade);
                skyInstance.SetFloat("_CloudCoverage", a.coverage);
            }
            RenderSettings.ambientSkyColor = a.ambientSky;
            RenderSettings.ambientEquatorColor = a.ambientEquator;
            RenderSettings.ambientGroundColor = a.ambientGround;
            RenderSettings.fogColor = a.fog;
            RenderSettings.fogDensity = a.fogDensity;
            if (sun)
            {
                sun.color = a.sunColor;
                sun.intensity = a.sunIntensity;
            }
        }

        static Atmosphere Stormy(Atmosphere clear) => new()
        {
            zenith = new Color(0.33f, 0.36f, 0.42f), horizon = new Color(0.52f, 0.55f, 0.6f),
            cloud = new Color(0.56f, 0.58f, 0.62f), cloudShade = new Color(0.28f, 0.3f, 0.35f), coverage = 0.08f,
            ambientSky = new Color(0.46f, 0.5f, 0.58f), ambientEquator = new Color(0.48f, 0.47f, 0.47f), ambientGround = new Color(0.3f, 0.29f, 0.28f),
            fog = new Color(0.5f, 0.53f, 0.58f), fogDensity = clear.fogDensity * 3.2f,
            sunColor = new Color(0.8f, 0.85f, 0.95f), sunIntensity = clear.sunIntensity * 0.22f,
        };

        /// <summary>The three weathers: a thunderstorm, a soft drizzle under a light overcast, and a fog bank that
        /// rises out of the streets until the towers stand in a cloud sea (with a far harbor fog horn).</summary>
        public enum WeatherKind { Storm, Drizzle, FogBank }

        /// <summary>The weather playing now (meaningful while the Weather event runs).</summary>
        public WeatherKind CurrentWeather { get; private set; }

        WeatherKind? nextWeather;

        /// <summary>Start a weather event of this kind (developer menu); queued like any other trigger.</summary>
        public void TriggerWeather(WeatherKind kind)
        {
            nextWeather = kind;
            Trigger(EventKind.Weather);
        }

        static WeatherKind RandomWeather()
        {
            float r = Random.value;
            return r < 0.4f ? WeatherKind.Storm : r < 0.72f ? WeatherKind.Drizzle : WeatherKind.FogBank;
        }

        static Atmosphere Drizzly(Atmosphere clear)
        {
            Atmosphere a = Atmosphere.Lerp(clear, Stormy(clear), 0.5f);
            a.coverage = 0.22f;
            a.sunIntensity = clear.sunIntensity * 0.5f;
            a.fogDensity = clear.fogDensity * 2f;
            return a;
        }

        /// <summary>Pale, soft and bright (never gloomy): the sun is a glow through the haze, the city fades out fast.</summary>
        static Atmosphere Foggy(Atmosphere clear) => new()
        {
            zenith = new Color(0.6f, 0.67f, 0.78f), horizon = new Color(0.84f, 0.86f, 0.9f),
            cloud = new Color(0.93f, 0.93f, 0.94f), cloudShade = new Color(0.72f, 0.74f, 0.8f), coverage = 0.3f,
            ambientSky = new Color(0.54f, 0.57f, 0.68f), ambientEquator = new Color(0.56f, 0.55f, 0.62f), ambientGround = clear.ambientGround,
            fog = new Color(0.8f, 0.82f, 0.87f), fogDensity = clear.fogDensity * 5.5f,
            sunColor = Color.Lerp(clear.sunColor, new Color(1f, 0.95f, 0.88f), 0.6f), sunIntensity = clear.sunIntensity * 0.62f,
        };

        /// <summary>Rain sound (owner: "not ear-grating, steady, louder near the glass"): base volume, quieter + muffled
        /// deep inside (x <see cref="RainFarGain"/>, low-pass <see cref="RainCutoffFar"/> Hz from <see cref="RainFarDistance"/> m
        /// off the glass) up to full and brighter at a window (<see cref="RainNearDistance"/> m).</summary>
        public const float RainVolume = 0.45f, RainFarGain = 0.55f, RainNearDistance = 1.5f, RainFarDistance = 12f,
            RainCutoffNear = 6000f, RainCutoffFar = 1500f;
        /// <summary>Test hook: how near the glass the rain sound thinks the listener is (0 deep inside .. 1 at a window).</summary>
        public float RainNear { get; private set; }

        IEnumerator WeatherEvent(EventContext ctx)
        {
            WeatherKind kind = nextWeather ?? RandomWeather();
            nextWeather = null;
            CurrentWeather = kind;

            Atmosphere clear = CaptureAtmosphere();
            Atmosphere peakSky = kind switch { WeatherKind.Storm => Stormy(clear), WeatherKind.Drizzle => Drizzly(clear), _ => Foggy(clear) };
            (float gather, float hold, float clearing) = kind switch
            {
                WeatherKind.Storm => (22f, Random.Range(55f, 80f), 24f),
                WeatherKind.Drizzle => (18f, Random.Range(70f, 110f), 22f),
                _ => (34f, Random.Range(90f, 130f), 36f),
            };
            float rainPeak = kind switch { WeatherKind.Storm => Random.Range(0.75f, 1f), WeatherKind.Drizzle => Random.Range(0.22f, 0.38f), _ => 0f };
            (float mist, float rise) = kind switch { WeatherKind.Storm => (0.72f, 0.3f), WeatherKind.Drizzle => (0.58f, 0.15f), _ => (1f, 1f) };

            // The rain sound: a steady 2D bed on its own child (its low-pass must not touch the other event sounds). Never ducked
            // by other events, no wobble while it rains; only nearness to the wet glass changes it (louder + brighter at a
            // window, softer + muffled deep inside).
            GameObject rainGo = null;
            AudioLowPassFilter rainLp = null;
            LoopSound rainAudio = null;
            float rainNear = -1f;
            if (rainPeak > 0f)
            {
                rainGo = new GameObject("Rain Sound");
                rainGo.transform.SetParent(transform, false);
                rainAudio = StartLoop(ctx, rainGo, rainClip, RainVolume, 1f, 50f, 0f, 1, spatial: false);
                rainAudio.ambient = true;
                rainAudio.fade = 0f;
                rainLp = rainGo.AddComponent<AudioLowPassFilter>();
                rainLp.lowpassResonanceQ = 1f;
                rainLp.cutoffFrequency = RainCutoffFar;
            }

            // The rain itself (glass + falling streaks) follows RainOnGlass, which fades towards this target.
            void SetRain(float amount)
            {
                RainOnGlass.Target = amount;
                if (rainAudio == null) return;
                // floor at the hold's lowest level: the slow drift of the drops on the glass does not reach the sound
                float level = Mathf.Clamp01(Mathf.Min(RainOnGlass.Intensity, rainPeak * 0.82f) * 1.3f);
                float d = RainOnGlass.GlassDistance(ListenerPos);
                float near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RainNearDistance, RainFarDistance, d));
                rainNear = rainNear < 0f ? near : Mathf.MoveTowards(rainNear, near, Time.deltaTime / 1.2f);
                RainNear = rainNear;
                rainAudio.fade = level * Mathf.Lerp(RainFarGain, 1f, rainNear);
                rainLp.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(RainCutoffFar), Mathf.Log(RainCutoffNear), rainNear));
            }

            // The sky turns, the mist in the streets thickens (and rises for a fog bank).
            CityMist.Target = mist;
            CityMist.RiseTarget = rise;
            for (float t = 0f; t < gather; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / gather);
                ApplyAtmosphere(Atmosphere.Lerp(clear, peakSky, k));
                SetRain(Mathf.Clamp01((k - 0.45f) * 2.2f) * rainPeak);
                yield return null;
            }

            // The weather itself: storms rumble, drizzle just patters, fog banks call with a far fog horn.
            float nextBolt = Random.Range(5f, 10f), nextHorn = Random.Range(6f, 14f), nextGust = Random.Range(10f, 20f);
            Vector3 harbor = hqCenter + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 2600f + Vector3.down * 160f;
            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                SetRain(rainPeak * (0.82f + 0.18f * Mathf.PerlinNoise(t * 0.05f, 3.7f))); // the drops drift; the sound stays put
                if (kind == WeatherKind.Storm)
                {
                    nextBolt -= Time.deltaTime;
                    nextGust -= Time.deltaTime;
                    if (nextGust <= 0f)
                    {
                        nextGust = Random.Range(14f, 26f);
                        PlayAt(ctx, windClip, ListenerPos + ViewSide() * 12f, 0.35f, 8f, 200f, Random.Range(0.7f, 0.9f), 0f, 1f);
                    }
                    if (nextBolt <= 0f)
                    {
                        nextBolt = Random.Range(8f, 18f);
                        yield return StartCoroutine(Lightning(ctx, peakSky));
                    }
                }
                else if (kind == WeatherKind.FogBank)
                {
                    nextHorn -= Time.deltaTime;
                    if (nextHorn <= 0f)
                    {
                        nextHorn = Random.Range(22f, 38f);
                        PlayAt(ctx, fogHornClip, harbor, 1.1f, 700f, 9000f, Random.Range(0.96f, 1.03f), 0f, 4f);
                    }
                }
                yield return null;
            }

            // Clearing up.
            CityMist.Target = -1f;
            CityMist.RiseTarget = 0f;
            for (float t = 0f; t < clearing; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / clearing);
                ApplyAtmosphere(Atmosphere.Lerp(peakSky, clear, k));
                SetRain(Mathf.Clamp01(1f - k * 2.2f) * rainPeak);
                yield return null;
            }
            ApplyAtmosphere(clear);
            SetRain(0f);
            if (rainAudio != null)
            {
                rainAudio.source = null; // destroyed with its object: the low-pass depends on it (can't remove it alone)
                StopLoop(rainAudio);
            }
            if (rainGo) Destroy(rainGo);

            // A rainbow after real rain (the sun comes out behind it); a fog bank just burns off.
            if (rainPeak > 0f && Random.value < (kind == WeatherKind.Storm ? 0.7f : 0.45f)) yield return StartCoroutine(Rainbow());
        }

        /// <summary>Test hooks: sky flashes so far (2 per bolt normally, 1 with FLASHES: REDUCED) and the last bolt's sun boost.</summary>
        public int LightningFlashes { get; private set; }
        public float LightningPeakBoost { get; private set; }

        IEnumerator Lightning(EventContext ctx, Atmosphere storm)
        {
            Vector3 boltPos = hqCenter + ViewSide() * Random.Range(1200f, 2600f) + Across(ViewSide()) * Random.Range(-900f, 900f) + Vector3.up * 200f;
            if (Player.Comfort.ReducedFlashes)
            {
                // FLASHES: REDUCED = one soft flash at half the boost, eased out (no double strobe, no hard cut)
                LightningFlashes++;
                LightningPeakBoost = 1.5f;
                const float fade = 0.4f;
                for (float t = 0f; t < fade; t += Time.deltaTime)
                {
                    float k = 1f - t / fade;
                    k *= k;
                    if (sun) sun.intensity = storm.sunIntensity + 1.5f * k;
                    if (skyInstance) skyInstance.SetColor("_HorizonColor", storm.horizon * (1f + 0.4f * k));
                    yield return null;
                }
                if (sun) sun.intensity = storm.sunIntensity;
                if (skyInstance) skyInstance.SetColor("_HorizonColor", storm.horizon);
                PlayAt(ctx, thunderClip, boltPos, 1.5f, 600f, 9000f, Random.Range(0.8f, 1.05f), 0f, 4f);
                yield break;
            }
            LightningPeakBoost = 3f;
            for (int flashes = 0; flashes < 2; flashes++)
            {
                LightningFlashes++;
                if (sun) sun.intensity = storm.sunIntensity + 3f;
                if (skyInstance) skyInstance.SetColor("_HorizonColor", storm.horizon * 1.8f);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.1f));
                if (sun) sun.intensity = storm.sunIntensity;
                if (skyInstance) skyInstance.SetColor("_HorizonColor", storm.horizon);
                yield return new WaitForSeconds(Random.Range(0.06f, 0.18f));
            }
            PlayAt(ctx, thunderClip, boltPos, 1.5f, 600f, 9000f, Random.Range(0.8f, 1.05f), 0f, 4f);
        }

        readonly List<float> rainRates = new();

        /// <summary>
        /// Falling rain follows the shared rain value (RainOnGlass.Intensity), whoever set it: the weather
        /// event or the F9 menu. The drops on the windows and the dome are the RainGlass shader, not particles.
        /// </summary>
        void UpdateRainFx()
        {
            float k = RainOnGlass.Intensity;
            if (rainSystems.Count == 0)
            {
                if (k <= 0.001f || !rainMat) return;
                BuildRain();
            }
            bool on = k > 0.01f;
            for (int i = 0; i < rainSystems.Count; i++)
            {
                ParticleSystem ps = rainSystems[i];
                if (!ps) continue;
                var em = ps.emission;
                em.rateOverTime = rainRates[i] * k;
                if (on && !ps.isEmitting) ps.Play();
                else if (!on && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        void BuildRain()
        {
            var root = new GameObject("Rain").transform;
            root.SetParent(transform, false);
            Vector3 wind = RainOnGlass.Wind;

            // Thin, fast, motion-blurred streaks in boxes around the HQ (never inside it: the boxes keep
            // a margin for the wind drift). Near: fine streaks; far: a denser veil of longer, fainter ones.
            // (min, max, particles, width, velocity stretch, alpha)
            var boxes = new (Vector3 min, Vector3 max, int count, float width, float stretch, float alpha)[]
            {
                (new(-60f, -25f, 37f), new(60f, 30f, 75f), 3000, 0.04f, 0.045f, 0.55f),      // north
                (new(-60f, -25f, -52f), new(60f, 30f, -16f), 3000, 0.04f, 0.045f, 0.55f),    // south
                (new(36f, -25f, -16f), new(75f, 30f, 37f), 2600, 0.04f, 0.045f, 0.55f),      // east
                (new(-75f, -25f, -16f), new(-40f, 30f, 37f), 2600, 0.04f, 0.045f, 0.55f),    // west
                (new(-33f, -25f, -16f), new(-14f, 30f, -4f), 800, 0.04f, 0.045f, 0.55f),     // in front of the armory
                (new(8.5f, -25f, -16f), new(33f, 30f, -4f), 900, 0.04f, 0.045f, 0.55f),      // in front of the lab
                (new(-240f, -160f, 75f), new(240f, 70f, 260f), 3500, 0.25f, 0.11f, 0.22f),   // far veil
                (new(-240f, -160f, -240f), new(240f, 70f, -52f), 3500, 0.25f, 0.11f, 0.22f),
                (new(75f, -160f, -52f), new(260f, 70f, 75f), 2800, 0.25f, 0.11f, 0.22f),
                (new(-260f, -160f, -52f), new(-75f, 70f, 75f), 2800, 0.25f, 0.11f, 0.22f),
            };

            const float fall = 30f;
            foreach (var b in boxes)
            {
                ParticleSystem ps = MakeParticles("RainStreaks", root, rainMat, b.count);
                ps.transform.position = (b.min + b.max) * 0.5f;
                float lifetime = (b.max.y - b.min.y) / fall;
                var main = ps.main;
                main.loop = true;
                main.duration = 5f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; // keep raining while not looking
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(b.width * 0.7f, b.width * 1.2f);
                main.startColor = new Color(0.9f, 0.93f, 1f, b.alpha);
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = b.max - b.min;
                // Constant world velocity: falling + wind (all three curves must share a mode).
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(wind.x * 0.85f, wind.x * 1.15f);
                vel.y = new ParticleSystem.MinMaxCurve(-fall * 0.88f, -fall * 1.12f);
                vel.z = new ParticleSystem.MinMaxCurve(wind.z * 0.85f, wind.z * 1.15f);
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = b.stretch;   // length = speed x stretch: ~1.3 m near, ~3.3 m far
                r.lengthScale = 1f;
                rainSystems.Add(ps);
                rainRates.Add(b.count / lifetime * 0.95f);
            }
        }

        /// <summary>The rainbow's distance scale (same angular size). At 1.0 (1100 m out) the haze washed it out to a white arc
        /// (owner: "I never saw a rainbow"); at 0.4 it sits ~440 m out, in front of the far skyline, with its colours.</summary>
        public const float RainbowScale = 0.4f;
        const float RainbowAlpha = 0.85f;

        IEnumerator Rainbow()
        {
            if (TidyHero.Environment.HallTv.Instance) TidyHero.Environment.HallTv.Instance.RainbowSeen(); // maybe a news break
            Vector3 antiSun = sun ? Vector3.ProjectOnPlane(sun.transform.forward, Vector3.up).normalized : ViewSide();
            var go = new GameObject("Rainbow");
            go.transform.position = hqCenter + (antiSun * 1100f + Vector3.down * 260f) * RainbowScale;
            go.transform.rotation = Quaternion.LookRotation(antiSun);
            RainbowRoot = go.transform; // the news cam points its skyline shot at it (WorldEventDirector.News)
            go.AddComponent<MeshFilter>().sharedMesh = RainbowMesh(950f * RainbowScale, 80f * RainbowScale);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = beamMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();

            const float fadeIn = 10f, hold = 30f, fadeOut = 12f;
            for (float t = 0f; t < fadeIn + hold + fadeOut; t += Time.deltaTime)
            {
                float a = t < fadeIn ? t / fadeIn : t < fadeIn + hold ? 1f : 1f - (t - fadeIn - hold) / fadeOut;
                block.SetColor("_BaseColor", new Color(1f, 1f, 1f, a * RainbowAlpha));
                mr.SetPropertyBlock(block);
                yield return null;
            }
            Destroy(go);
        }

        static Mesh RainbowMesh(float radius, float width)
        {
            Color[] bands =
            {
                new(0.6f, 0.2f, 0.9f), new(0.3f, 0.3f, 1f), new(0.2f, 0.7f, 1f), new(0.3f, 0.9f, 0.3f),
                new(1f, 0.95f, 0.3f), new(1f, 0.6f, 0.15f), new(1f, 0.2f, 0.2f),
            };
            const int arc = 72;
            int rings = bands.Length + 2; // transparent inner and outer edge
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int r = 0; r < rings; r++)
            {
                float rr = radius + width * r / (rings - 1);
                Color c = r == 0 || r == rings - 1 ? new Color(1f, 1f, 1f, 0f) : bands[r - 1];
                for (int i = 0; i <= arc; i++)
                {
                    float ang = Mathf.PI * i / arc;
                    verts.Add(new Vector3(Mathf.Cos(ang) * rr, Mathf.Sin(ang) * rr, 0f));
                    colors.Add(c);
                }
            }
            for (int r = 0; r < rings - 1; r++)
            for (int i = 0; i < arc; i++)
            {
                int a = r * (arc + 1) + i, b = a + arc + 1;
                tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                tris.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); // two-sided
            }
            var mesh = new Mesh { name = "Rainbow" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
