using TidyHero.Audio;
using TidyHero.Feedback;
using TidyHero.Tidy;
using TidyHero.UI;
using UnityEngine;

namespace TidyHero.Upgrades
{
    // ------------------------------------------------------------------------------------------------
    // Super Vision (X): with an item in the hands, a few seconds of X-ray. The world drains to a cool lavender-blue
    // with bolder navy ink (ComicFullscreen's _TH_XRay grade, no extra scene render), a scan ring sweeps out over the
    // floor from the player, and the held item's free spot shows through every wall, rack and the heap: a hero-colored
    // ghost of the item at its exact slot pose (TidyHero/XRayGhost, ZTest Always) and the target rack's glowing X-ray
    // silhouette. Only that glow shows the way (owner: no line/path to the spot, no distance in meters, no HUD ring).
    // The spot is the same one placement and Lightning use (PlayerInteractor.Target = TidySpot.TargetFor), so it never
    // points where the item can't go; R (next carried item) retargets it. The up-close beacon sparkle (TargetBeacon) is
    // on while it lasts. Placing the item (by hand or Lightning) or X again ends it early; the recharge starts when it
    // ends. Nothing here blocks movement or allocates per frame.
    // Our own look and words (SEE-THRU!): card blue + pale sky, never red/blue beams from the eyes.
    // ------------------------------------------------------------------------------------------------
    public partial class HeroPowers
    {
        static readonly Color XRayTint = new(0.52f, 0.66f, 1f);         // cool blue (the grade keeps each pixel's value)
        static readonly Color XRayInk = new(0.17f, 0.2f, 0.42f);        // navy ink

        const float VisionIn = 0.25f, VisionOut = 0.3f;
        const float ScanSeconds = 2.7f, ScanReach = 38f; // ~14 m/s: a band you can watch go by
        const float GhostNear = 1.6f, GhostFar = 3.2f; // the normal placement ghost takes over up close
        const float GhostMinScreen = 0.085f, GhostMaxScale = 8f;
        const float RackMinScreen = 0.16f, RackMaxScale = 5f; // the target rack's X-ray silhouette, far away

        static readonly int XRayId = Shader.PropertyToID("_TH_XRay");
        static readonly int XRayPulseId = Shader.PropertyToID("_TH_XRayPulse");
        static readonly int XRayPulseAmtId = Shader.PropertyToID("_TH_XRayPulseAmt");
        static readonly int XRayTintId = Shader.PropertyToID("_TH_XRayTint");
        static readonly int XRayInkId = Shader.PropertyToID("_TH_XRayInk");
        static readonly int GhostColorId = Shader.PropertyToID("_Color");
        static readonly int GhostAlphaId = Shader.PropertyToID("_Alpha");
        static readonly int GhostPulseId = Shader.PropertyToID("_Pulse");
        static readonly int GhostRimId = Shader.PropertyToID("_RimColor");

        TargetBeacon visionBeacon;

        bool visionOn;
        int visionLevel;
        float visionUntil, visionLength = 1f, visionAmount, sentXRay = -1f;
        float scanT = 99f;
        bool scanSent;
        Vector3 scanOrigin;

        Material ghostMat, fixtureMat;
        GameObject ghostRoot, fixtureRoot;
        DisplayFixture fixtureShown;
        bool fixtureVisible;
        float fixtureRadius;        // world radius of the target rack
        Vector3 fixtureCenter;
        TidyItemDefinition ghostDef;
        bool ghostShown;
        TidySpot visionSpot;

        AudioSource humSource;
        AudioClip scanClip, visionEndClip, humClip, blipClip;

        /// <summary>The X-ray is on right now.</summary>
        public bool VisionActive => visionOn;
        /// <summary>Seconds of X-ray left (0 when off).</summary>
        public float VisionLeft => visionOn ? Mathf.Max(0f, visionUntil - Time.time) : 0f;
        /// <summary>0..1 eased strength of the grade (ramps in 0.25 s, out 0.3 s).</summary>
        public float VisionAmount => visionAmount;
        /// <summary>The ghost is drawn this frame, and where (tests).</summary>
        public bool VisionGhostShown => ghostShown;
        public Vector3 VisionGhostPosition => ghostRoot ? ghostRoot.transform.position : Vector3.zero;
        /// <summary>The target rack's X-ray silhouette is drawn this frame (tests).</summary>
        public bool VisionFixtureShown => fixtureVisible;
        /// <summary>The spot the X-ray shows (tests).</summary>
        public TidySpot VisionSpot => visionSpot;
        /// <summary>Times the X-ray ended early because the item was placed (tests).</summary>
        public int VisionEndedByPlace { get; private set; }

        /// <summary>Remaining share of the active effect for the HUD badge (0 = not active).</summary>
        public float Active01(PowerKind kind) =>
            kind == PowerKind.Vision && visionOn ? Mathf.Clamp01(VisionLeft / Mathf.Max(0.01f, visionLength)) : 0f;

        /// <summary>The up-close beacon sparkle only runs while the X-ray is on.</summary>
        public void SetVisionBeacon(TargetBeacon beacon)
        {
            visionBeacon = beacon;
            ApplyVisionHelpers();
        }

        void ApplyVisionHelpers()
        {
            if (visionBeacon) visionBeacon.Active = visionOn;
        }

        void InitVision()
        {
            Shader shader = Resources.Load<Shader>("Shaders/XRayGhost");
            if (shader)
            {
                // The item at its slot: full hero color, white rim, drawn after (over) the rack.
                ghostMat = new Material(shader) { name = "XRay Ghost", renderQueue = 3061 };
                ghostMat.SetFloat("_StencilBit", 64f);
                ghostMat.SetFloat("_FillVisible", 0.92f);
                ghostMat.SetFloat("_FillHidden", 0.86f);
                ghostMat.SetFloat("_Scan", 0f);
                ghostMat.SetColor(GhostRimId, Color.white);
                // The whole target rack: soft fill + bright rim + scanlines where it is behind something, a faint rim
                // where it is in plain sight (it never covers a rack you can already see).
                fixtureMat = new Material(shader) { name = "XRay Fixture", renderQueue = 3059 };
                fixtureMat.SetFloat("_StencilBit", 128f);
                fixtureMat.SetFloat("_FillVisible", 0f);
                fixtureMat.SetFloat("_FillHidden", 0.42f);
                fixtureMat.SetFloat("_RimVisible", 0.22f);
                fixtureMat.SetFloat("_Scan", 1f);
                fixtureMat.SetFloat("_ScanPeriod", 0.07f);
            }
            else Debug.LogWarning("[TidyHero] Super Vision: Resources/Shaders/XRayGhost missing, no X-ray ghost.");

            Shader.SetGlobalColor(XRayTintId, XRayTint);
            Shader.SetGlobalColor(XRayInkId, XRayInk);
            SendXRay(0f);
            Shader.SetGlobalFloat(XRayPulseAmtId, 0f);

            humSource = gameObject.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(humSource, TidyHero.Audio.GameAudio.Bus.Sfx);
            humSource.playOnAwake = false;
            humSource.loop = true;
            humSource.spatialBlend = 0f;
            scanClip = ScanSound();
            visionEndClip = VisionEndSound();
            humClip = HumSound();
            blipClip = BlipSound();
            humSource.clip = humClip;
        }

        // ---------------- Use ----------------

        bool TryVision(int level)
        {
            if (visionOn)
            {
                EndVision(false); // X again: off now, recharge starts
                return false;
            }
            TidyItem held = interactor.Held;
            if (!held || !held.Definition)
            {
                Play(notReadyClip, 0.5f, 1f);
                Toast($"{ComicKit.Key("X")} SUPER VISION: GRAB SOMETHING FIRST!");
                return false;
            }
            if (!interactor.Target)
            {
                Fizzle("Nowhere left for this one!", PowerKind.Vision);
                return false;
            }

            visionOn = true;
            visionLevel = level;
            visionLength = UpgradeCatalog.VisionDuration[level];
            visionUntil = Time.time + visionLength;
            scanT = 0f;
            scanOrigin = player.transform.position;
            visionSpot = TidySpot.None;
            ApplyVisionHelpers();

            Play(scanClip, 0.8f, 1f);
            if (humClip && !humSource.isPlaying) { humSource.volume = 0f; humSource.Play(); }
            Transform ct = cam.transform;
            Word("SEE-THRU!", ComicPopFx.StyleVision, ct.position + ct.forward * 2.3f - ct.right * 0.9f + ct.up * 0.45f);
            KickFov(-2.5f, 0.4f); // a short "focus" squeeze, not a lurch
            return true;
        }

        /// <summary>Ends the X-ray (fades out over 0.3 s) and starts its recharge.</summary>
        void EndVision(bool placed)
        {
            if (!visionOn) return;
            visionOn = false;
            StartCooldown(PowerKind.Vision, UpgradeCatalog.VisionCooldown[Mathf.Clamp(visionLevel, 0, UpgradeCatalog.VisionCooldown.Length - 1)]);
            Play(visionEndClip, 0.45f, 1f);
            if (placed) VisionEndedByPlace++;
            ApplyVisionHelpers();
        }

        // ---------------- Per frame ----------------

        void UpdateVision(float dt)
        {
            if (visionOn && (Time.time >= visionUntil || RunSession.FinishScreenOpen)) EndVision(false);

            visionAmount = Mathf.MoveTowards(visionAmount, visionOn ? 1f : 0f, dt / (visionOn ? VisionIn : VisionOut));
            float k = visionAmount * visionAmount * (3f - 2f * visionAmount);
            SendXRay(k);

            // Scan ring: out over the floor from where the player stood, easing out, fading as it goes.
            if (scanT < ScanSeconds)
            {
                scanT += dt;
                float s = Mathf.Clamp01(scanT / ScanSeconds);
                float r = ScanReach * s;
                Shader.SetGlobalVector(XRayPulseId, new Vector4(scanOrigin.x, scanOrigin.y, scanOrigin.z, r));
                Shader.SetGlobalFloat(XRayPulseAmtId, Mathf.Clamp01((1f - s) / 0.35f) * Mathf.Clamp01(scanT / 0.08f) * TidyHero.Player.Comfort.FlashScale);
                scanSent = true;
            }
            else if (scanSent)
            {
                Shader.SetGlobalFloat(XRayPulseAmtId, 0f);
                scanSent = false;
            }

            if (humSource && humSource.isPlaying)
            {
                if (k <= 0f) humSource.Stop();
                else humSource.volume = GameAudio.Effects * 0.2f * k;
            }

            TidyItem held = interactor ? interactor.Held : null;
            TidySpot spot = k > 0.001f && held && held.Definition && InGameplay ? interactor.Target : TidySpot.None;
            if (spot && !spot.IsFree) spot = TidySpot.None;
            if (!spot)
            {
                HideGhost();
                HideFixture();
                return;
            }

            if (!spot.Equals(visionSpot))
            {
                if (visionSpot && visionOn) Play(blipClip, 0.4f, 1f); // R swap or a new nearest rack: a soft blip
                visionSpot = spot;
            }

            Vector3 pos;
            Quaternion rot;
            if (spot.Fixture) spot.Fixture.PoseFor(spot.Index, held.LocalBounds, out pos, out rot);
            else
            {
                Transform st = spot.Slot.transform;
                pos = st.position;
                rot = st.rotation;
            }
            Bounds lb = held.LocalBounds;
            Vector3 center = pos + rot * lb.center;
            Color hue = HeroInfo.Color(held.Definition.owner);
            float dist = Vector3.Distance(Eye, center);
            float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float viewH = 2f * dist * tanHalf;
            float near = Mathf.InverseLerp(GhostNear, GhostFar, dist);

            DisplayFixture f = fixtureMat ? spot.Fixture : null;
            if (f)
            {
                if (!fixtureRoot || fixtureShown != f) BuildFixtureGhost(f);
                // Far away the rack and the item on it grow TOGETHER around the rack's center to at least
                // RackMinScreen of the view height, so the slot keeps its place on the rack; true size up close.
                float rackDist = Vector3.Distance(Eye, fixtureCenter);
                float rackViewH = 2f * rackDist * tanHalf;
                float s = Mathf.Clamp(RackMinScreen * rackViewH / Mathf.Max(0.2f, 2f * fixtureRadius), 1f, RackMaxScale);
                Transform ft = f.transform;
                fixtureRoot.transform.SetPositionAndRotation(fixtureCenter + (ft.position - fixtureCenter) * s, ft.rotation);
                fixtureRoot.transform.localScale = ft.lossyScale * s;
                ShowFixture(hue, k * Mathf.InverseLerp(2f, 4.5f, dist));

                Vector3 c2 = fixtureCenter + (center - fixtureCenter) * s;
                float itemScale = Mathf.Max(s, Mathf.Clamp(GhostMinScreen * 0.6f * viewH / Mathf.Max(0.05f, lb.size.magnitude), 1f, GhostMaxScale));
                ShowGhost(held.Definition, c2 - rot * (lb.center * itemScale), rot, itemScale, hue, k * Mathf.Lerp(0.3f, 1f, near));
            }
            else
            {
                HideFixture(); // suit capsules: the ghost only
                // The ghost grows around its own center to at least ~GhostMinScreen of the view height.
                float scale = Mathf.Clamp(GhostMinScreen * viewH / Mathf.Max(0.05f, lb.size.magnitude), 1f, GhostMaxScale);
                ShowGhost(held.Definition, center - rot * (lb.center * scale), rot, scale, hue, k * Mathf.Lerp(0.3f, 1f, near));
            }
        }

        void ShowFixture(Color hue, float alpha)
        {
            if (alpha <= 0.001f) { HideFixture(); return; }
            if (!fixtureRoot.activeSelf) fixtureRoot.SetActive(true);
            fixtureMat.SetColor(GhostColorId, hue);
            fixtureMat.SetColor(GhostRimId, Color.Lerp(hue, Color.white, 0.7f));
            fixtureMat.SetFloat(GhostAlphaId, alpha);
            fixtureMat.SetFloat(GhostPulseId, 0.5f + 0.5f * Mathf.Sin(Time.time * 3f));
            fixtureVisible = true;
        }
        /// <summary>One renderer per drawn part of the rack (shared meshes, one material), built when the target rack changes.</summary>
        void BuildFixtureGhost(DisplayFixture f)
        {
            if (fixtureRoot) Destroy(fixtureRoot);
            fixtureShown = f;
            fixtureRoot = new GameObject("XRay Fixture");
            Transform root = fixtureRoot.transform;
            root.SetParent(transform, false);
            Transform ft = f.transform;
            root.SetPositionAndRotation(ft.position, ft.rotation);
            root.localScale = ft.lossyScale;
            Matrix4x4 toFixture = ft.worldToLocalMatrix;
            Bounds wb = new Bounds(f.AreaCenter, Vector3.zero);
            foreach (MeshFilter mf in f.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh) continue;
                var src = mf.GetComponent<MeshRenderer>();
                if (!src || !src.enabled || mf.GetComponentInParent<TidyItem>()) continue; // placed items are not the rack
                wb.Encapsulate(src.bounds);
                var go = new GameObject(mf.name);
                go.transform.SetParent(root, false);
                Matrix4x4 m = toFixture * mf.transform.localToWorldMatrix;
                go.transform.localPosition = m.GetColumn(3);
                go.transform.localRotation = m.rotation;
                go.transform.localScale = m.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = fixtureMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            fixtureRadius = Mathf.Min(wb.extents.magnitude, 2.2f);
            fixtureCenter = wb.center;
        }

        void HideFixture()
        {
            fixtureVisible = false;
            if (fixtureRoot && fixtureRoot.activeSelf) fixtureRoot.SetActive(false);
        }

        void SendXRay(float k)
        {
            if (Mathf.Approximately(k, sentXRay)) return;
            sentXRay = k;
            Shader.SetGlobalFloat(XRayId, k);
        }

        void ShowGhost(TidyItemDefinition def, Vector3 pos, Quaternion rot, float scale, Color hue, float alpha)
        {
            if (!ghostMat || !def.HasModel) { HideGhost(); return; }
            if (!ghostRoot || ghostDef != def)
            {
                if (ghostRoot) Destroy(ghostRoot);
                ghostRoot = ItemFactory.CreateVisual(def, "XRay Ghost", transform, ghostMat);
                foreach (Renderer r in ghostRoot.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                }
                ghostDef = def;
            }
            ghostRoot.transform.SetPositionAndRotation(pos, rot);
            ghostRoot.transform.localScale = new Vector3(scale, scale, scale);
            if (!ghostRoot.activeSelf) ghostRoot.SetActive(true);
            ghostMat.SetColor(GhostColorId, hue);
            ghostMat.SetFloat(GhostAlphaId, alpha);
            ghostMat.SetFloat(GhostPulseId, 0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f));
            ghostShown = true;
        }

        void HideGhost()
        {
            ghostShown = false;
            if (ghostRoot && ghostRoot.activeSelf) ghostRoot.SetActive(false);
        }

        void ResetVision()
        {
            visionOn = false;
            visionAmount = 0f;
            scanT = 99f;
            scanSent = false;
            sentXRay = -1f;
            SendXRay(0f);
            Shader.SetGlobalFloat(XRayPulseAmtId, 0f);
            if (humSource) humSource.Stop();
            HideGhost();
            HideFixture();
            ApplyVisionHelpers();
        }

        // ---------------- Sounds (generated once) ----------------

        const int VisionRate = 44100;

        static AudioClip MakeClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, VisionRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Activation: a soft rising air whoosh and a bright two-note ping on top.</summary>
        static AudioClip ScanSound()
        {
            const float len = 0.9f;
            var rng = new System.Random(91);
            var data = new float[(int)(len * VisionRate)];
            float lp = 0f, peak = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)VisionRate;
                float k = Mathf.Clamp01(t / 0.35f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * Mathf.Lerp(0.02f, 0.18f, k);
                float whoosh = lp * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.42f)) * 1.6f;
                float p1 = t - 0.16f, p2 = t - 0.24f;
                float ping = (p1 > 0f ? Mathf.Sin(2f * Mathf.PI * 1760f * p1) * Mathf.Min(1f, p1 / 0.004f) * Mathf.Exp(-p1 * 7f) : 0f) * 0.32f
                           + (p2 > 0f ? Mathf.Sin(2f * Mathf.PI * 2637f * p2) * Mathf.Min(1f, p2 / 0.004f) * Mathf.Exp(-p2 * 8f) : 0f) * 0.22f;
                data[i] = whoosh + ping;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            if (peak > 0f) for (int i = 0; i < data.Length; i++) data[i] *= 0.75f / peak;
            return MakeClip("VisionScan", data);
        }

        /// <summary>Seamless 2 s hum (whole cycles only, so the loop has no click): soft and airy, under everything.</summary>
        static AudioClip HumSound()
        {
            const float len = 2f;
            var data = new float[(int)(len * VisionRate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)VisionRate;
                float s = 0.5f * Mathf.Sin(2f * Mathf.PI * 220f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 330f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 662f * t);
                data[i] = s * (0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 1.5f * t)) * 0.35f;
            }
            return MakeClip("VisionHum", data);
        }

        /// <summary>Fading out: two soft falling notes.</summary>
        static AudioClip VisionEndSound()
        {
            const float len = 0.5f;
            var data = new float[(int)(len * VisionRate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)VisionRate, t2 = t - 0.09f;
                data[i] = 0.3f * Mathf.Sin(2f * Mathf.PI * 1175f * t) * Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 11f)
                        + (t2 > 0f ? 0.26f * Mathf.Sin(2f * Mathf.PI * 880f * t2) * Mathf.Min(1f, t2 / 0.004f) * Mathf.Exp(-t2 * 9f) : 0f);
            }
            return MakeClip("VisionEnd", data);
        }

        /// <summary>The target moved (R swap): one short blip.</summary>
        static AudioClip BlipSound()
        {
            const float len = 0.18f;
            var data = new float[(int)(len * VisionRate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)VisionRate;
                data[i] = 0.3f * Mathf.Sin(2f * Mathf.PI * 1568f * t) * Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 22f);
            }
            return MakeClip("VisionBlip", data);
        }
    }
}
