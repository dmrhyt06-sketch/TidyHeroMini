using System.Collections.Generic;
using TidyHero.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TidyHero.Environment
{
    // ------------------------------------------------------------------------------------------------
    // SKY 88 NEWS CAM: a real camera outside the tower filming the event live while a news break is on air (owner: "put a
    // camera outside and show a video from inside the game"). Cheap by construction: it exists only during a break, renders
    // into a 480x270 RT at CamHz (8 fps) and only while the hall screen is visible, no shadows / post / MSAA / HDR, and it
    // never sees the heap, the player or the album stage (culling mask).
    //
    // OUR TOWER IS NEVER IN THE PICTURE (owner round 30: the unmodelled lower floors "look very bad, don't show it"). The camera
    // is a "chopper rig" around the SUBJECT (azimuth, distance, elevation), first choice on the HQ's side of the subject looking
    // away from it (the city is the background), else round the subject. A rig is only used when the tower's volume
    // (`WorldEventDirector.HqTowerBounds`: top floor + dome + shell down to the street + glass elevator) lies fully outside its
    // view frustum, tested with a widened field of view (sway, push-in, smoothing lag), and no city building stands in the way
    // or around the camera. Every render re-checks the real pose; when the subject moves so that the tower would come in, the
    // camera CUTS (like a TV director) to the best rig that excludes it. No valid rig -> the painted card until one is found.
    //
    // The far plane reaches the street everywhere in the picture (a nearer far plane cut the towers' lower parts off: tops
    // floated in the haze), and the city mist gets a depth texture like the game view's.
    // Battle: the subject is the two FIGHTERS (owner: "follow the fighters"), framed together, or the one still in sight.
    // ------------------------------------------------------------------------------------------------
    public partial class HallTv
    {
        public const int CamW = 480, CamH = 270;
        /// <summary>News-cam renders per second while on air (and the screen is visible).</summary>
        public static float CamHz = 8f;
        /// <summary>Average news-cam cost per frame (ms) the render rate is lowered to, never below <see cref="CamMinHz"/>.</summary>
        public static float CamBudgetMs = 0.6f, CamMinHz = 4f;
        public float CamHzUsed { get; private set; }
        static readonly Vector3 HqCenter = new(0f, 0f, 11.5f);
        const float Aspect = CamW / (float)CamH;
        const float FovMargin = 5f;     // degrees added to the test frustum: sway (+-0.9), roll, smoothing lag
        const float CutMinGap = 1.5f;   // s between cuts made for a better view (a tower cut is always immediate)
        const int MaxSightTests = 6;    // building tests per rig search (each walks the city boxes): bounds a search
        const float RetryGap = 0.5f;    // s between searches while no rig works (the card shows meanwhile)
        const float RecRetryGap = 1f;   // the same while only the replay recorder films (nobody waits for the picture)
        const float StreetY = -172f;    // the city's street level (a little under it)
        const float MaxFar = 2500f;     // = the player camera's far plane: the same city, the same haze
        const float AimSmooth = 0.4f;   // s, critically damped follow of the subject (with the subject's velocity fed forward)
        // battle framing
        const float FighterMinSize = 18f;  // subject "size" for one fighter: ~9 m figure = ~28 % of the picture height
        const float PairMaxGap = 170f;     // fighters further apart (the loser flying off): frame the one near the camera's aim
        const float SightCheckGap = 0.5f;  // s between the fighters' line-of-sight tests

        // perf hooks
        public float CamRenderMs { get; private set; }
        public float CamRenderMaxMs { get; private set; }
        public int CamRenders { get; private set; }
        public bool CamLive => camOn && camPictureLive;
        public RenderTexture CamTexture => camRt;
        /// <summary>Test hooks: cuts made, rig picks without any valid rig, the largest share of the picture our tower
        /// covered (independent check: points on the tower's volume projected through the real camera, only while
        /// <see cref="CamCheckHq"/>), renders checked.</summary>
        public int CamCuts { get; private set; }
        public int CamNoPose { get; private set; }
        public float CamHqShareMax { get; private set; }
        public int CamHqChecked { get; private set; }
        public int CamHqHits { get; private set; }
        public static bool CamCheckHq;
        /// <summary>Slowest rig search so far (ms).</summary>
        public float CamPickMaxMs { get; private set; }
        /// <summary>Battle test hooks (only while <see cref="CamCheckHq"/>): renders during the fight / chase (finale excluded),
        /// those with both fighters' centres in the picture, the same for the chases, fighter height in % of the picture
        /// (smallest / mean of the fighters in the picture), renders that framed one fighter only, far plane used (max).</summary>
        public int CamPairChecked { get; private set; }
        public int CamPairBoth { get; private set; }
        public int CamChaseChecked { get; private set; }
        public int CamChaseBoth { get; private set; }
        public float CamFighterPctMin { get; private set; }
        public float CamFighterPctAvg => fighterPctN > 0 ? fighterPctSum / fighterPctN : 0f;
        public int CamSoloFrames { get; private set; }
        public float CamFarMax { get; private set; }

        /// <summary>Test hook: log this many render times at the start of each break.</summary>
        public static int LogFirstRenders;
        int logRenders;
        Camera newsCam;
        UniversalAdditionalCameraData newsCamData;
        RenderTexture camRt;
        bool camOn, camPictureLive, debugFollow;
        bool camOnAir; // the camera serves the break on air (else it only films for the replay recorder)
        WorldEventDirector.EventKind camKind;
        float camClock, camT, camFov = 30f, camFar = 1200f, lastCut = -99f, clearCheck, nextPick;
        Vector3 camPos, camAim;
        bool camAimed, hasRig;
        float rigAz, rigDs, rigEl; // the chopper rig round the subject (deg, distance scale, deg)
        // critically damped subject follow
        Vector3 camS, camSVel, subjVel, lastSubj;
        float camSize, camSizeVel, lastPlace;
        // battle: the fighters framed (1 or 2), their figure height, line of sight
        Vector3 pairA, pairB;
        int pairCount;
        float figureH = 9f, nextSight;
        bool heroSeen = true, villainSeen = true;
        float fighterPctSum;
        int fighterPctN;
        readonly Plane[] planes = new Plane[6];
        readonly List<(float score, float az, float ds, float el)> rigs = new(128);
        static readonly float[] AzOffsets = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 125f, -125f, 160f, -160f, 180f };
        static readonly float[] DistScales = { 1f, 1.5f, 0.75f, 2.4f };
        // 50 deg only as a last resort (+40 score): over a subject right in front of our facade (hero flyby) nothing lower keeps the
        // tower out now that the far plane reaches the street; it looks straight down the canyons, so never when anything else works
        static readonly float[] Elevations = { 12f, 26f, 4f, 36f, 50f };

        void EnsureNewsCam()
        {
            if (newsCam) return;
            camRt = new RenderTexture(CamW, CamH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "SKY 88 CAM", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
            };
            camRt.Create();
            var go = new GameObject("SKY 88 News Cam");
            go.transform.SetParent(transform, false);
            newsCam = go.AddComponent<Camera>();
            newsCam.enabled = false;
            newsCam.targetTexture = camRt;
            newsCam.nearClipPlane = 1f;
            newsCam.farClipPlane = MaxFar;
            newsCam.allowHDR = false;
            newsCam.allowMSAA = false;
            newsCam.useOcclusionCulling = false;
            // no heap / held items (8), player (9), UI (5), dust motes (2), the album's thumbnail stage (31)
            newsCam.cullingMask = ~((1 << 8) | (1 << 9) | (1 << 5) | (1 << 2) | (1 << 31));
            newsCam.clearFlags = CameraClearFlags.Skybox;
            newsCamData = newsCam.GetUniversalAdditionalCameraData();
            newsCamData.renderShadows = false;
            newsCamData.renderPostProcessing = false;
            newsCamData.antialiasing = AntialiasingMode.None;
            newsCamData.requiresColorOption = CameraOverrideOption.Off;
            newsCamData.requiresDepthOption = CameraOverrideOption.Off;
        }

        /// <summary>Puts the camera on the air for a break about <paramref name="kind"/> (false = nothing to film: the replay or
        /// the painted card). True with <c>camPictureLive</c> false = no view without our tower yet: the replay / card shows
        /// until the camera finds one. A camera already filming that event for the recorder keeps its rig (no jump).</summary>
        bool StartNewsCam(WorldEventDirector.EventKind kind)
        {
            camOnAir = false;
            if (camOn && camKind == kind && newsCam && EventAlive(kind) && hasRig)
            {
                camOnAir = true;
                camT = 0f;
                camClock = 99f;
                logRenders = LogFirstRenders;
                return true;
            }
            if (!BeginRig(kind)) return false;
            camOnAir = true;
            logRenders = LogFirstRenders;
            return true;
        }

        /// <summary>Points the camera's chopper rig at an event (for a live break or for the replay recorder).</summary>
        bool BeginRig(WorldEventDirector.EventKind kind)
        {
            camOn = false;
            camKind = kind;
            camAimed = false;
            heroSeen = villainSeen = true;
            nextSight = 0f;
            if (!director || !Subject(out Vector3 subject, out float size)) return false;
            EnsureNewsCam();
            camT = 0f;
            camClock = 99f;
            hasRig = false;
            nextPick = 0f;
            if (!PickRig(subject, size)) { CamNoPose++; camOn = true; camPictureLive = false; return true; } // keeps looking for a view
            PlaceNewsCam(subject, size, true);
            camOn = true;
            camPictureLive = true;
            return true;
        }

        /// <summary>The break is over (or has no live picture): the camera is free for the recorder (UpdateRecorder decides).</summary>
        void StopNewsCam()
        {
            if (debugFollow) return;
            camOnAir = false;
            if (recKind < 0 || recKind != (int)camKind) camOn = false;
        }

        /// <summary>Test hook: film a running event continuously (no break on air) to measure the framing; stops by itself
        /// when the subject is gone. Resets the tower-share and battle stats.</summary>
        public bool DebugCamFollow(WorldEventDirector.EventKind kind)
        {
            CamHqShareMax = 0f; CamHqChecked = 0; CamHqHits = 0; CamCuts = 0; CamNoPose = 0; CamPickMaxMs = 0f;
            CamPairChecked = CamPairBoth = CamChaseChecked = CamChaseBoth = CamSoloFrames = 0;
            CamFighterPctMin = 0f; fighterPctSum = 0f; fighterPctN = 0; CamFarMax = 0f;
            debugFollow = true;
            bool ok = StartNewsCam(kind);
            camOn = true;
            return ok;
        }

        public void DebugCamStop() { debugFollow = false; camOn = false; camOnAir = false; }

        /// <summary>What to film now: the event's subject, or for a battle the fighters (both, or the one still in sight).</summary>
        bool Subject(out Vector3 subject, out float size)
        {
            pairCount = 0;
            if (camKind == WorldEventDirector.EventKind.Battle
                && director.BattleFighters(out Vector3 h, out Vector3 v, out bool hOn, out bool vOn, out float fig))
            {
                figureH = fig;
                if (camAimed && Time.time >= nextSight)
                {
                    nextSight = Time.time + SightCheckGap;
                    heroSeen = hOn && director.NewsCamClear(camPos, h);
                    villainSeen = vOn && director.NewsCamClear(camPos, v);
                }
                bool useH = hOn, useV = vOn;
                if (useH && useV)
                {
                    if ((h - v).sqrMagnitude > PairMaxGap * PairMaxGap)
                    {
                        // one of them is flying off (the knock toward the sun): stay with the one the camera is on
                        if ((h - camS).sqrMagnitude < (v - camS).sqrMagnitude || !camAimed) useV = false; else useH = false;
                    }
                    else if (heroSeen != villainSeen) { useH = heroSeen; useV = villainSeen; } // one behind a tower: keep the visible one
                }
                if (useH && useV)
                {
                    pairA = h; pairB = v; pairCount = 2;
                    subject = (h + v) * 0.5f;
                    Vector3 d = h - v;
                    float horiz = new Vector2(d.x, d.z).magnitude, vert = Mathf.Abs(d.y);
                    // both fit at any viewing azimuth with a margin (half height = 0.9 x size, see FovFor)
                    size = Mathf.Max(FighterMinSize, (vert * 0.6f + fig * 0.8f) / 0.9f, (horiz * 0.6f + fig) / (0.9f * Aspect));
                }
                else
                {
                    pairA = useH ? h : v; pairCount = 1;
                    subject = pairA; size = FighterMinSize;
                }
                return true;
            }
            return director.NewsSubject(camKind, out subject, out size);
        }

        static float RigDist(float size, float ds) => Mathf.Clamp(size * 2.2f, 70f, 700f) * ds;

        Vector3 RigPos(Vector3 subject, float az, float dist, float el)
        {
            float a = az * Mathf.Deg2Rad, e = el * Mathf.Deg2Rad;
            Vector3 p = subject + new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e)) * dist;
            p.y = Mathf.Max(p.y, -120f); // never down in the street canyons
            return p;
        }

        static float FovFor(float size, float dist) => Mathf.Clamp(2f * Mathf.Atan(size * 0.9f / Mathf.Max(30f, dist)) * Mathf.Rad2Deg, 5f, 60f);

        /// <summary>A far plane that reaches the street under every corner of the (widened) picture: the deepest point any
        /// corner ray needs before it meets the street, or the player camera's far plane when a corner looks at or above the
        /// horizon. (A far plane just past the subject cut the towers off: their tops floated in the haze.)</summary>
        static float FarForView(Vector3 pos, Vector3 aim, float fov)
        {
            Vector3 fwd = aim - pos;
            if (fwd.sqrMagnitude < 1f) return MaxFar;
            Quaternion q = Quaternion.LookRotation(fwd, Vector3.up);
            float tv = Mathf.Tan(Mathf.Min(fov + FovMargin, 120f) * 0.5f * Mathf.Deg2Rad), th = tv * Aspect;
            float far = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = q * new Vector3(i < 2 ? -th : th, (i & 1) == 0 ? -tv : tv, 1f); // view z = 1: the ray parameter is the view depth
                if (d.y > -0.02f) return MaxFar;
                far = Mathf.Max(far, (pos.y - StreetY) / -d.y);
            }
            return Mathf.Clamp(far + 40f, 350f, MaxFar);
        }

        /// <summary>Would a camera at <paramref name="pos"/> looking at <paramref name="aim"/> see any of our tower?</summary>
        bool SeesHq(Vector3 pos, Vector3 aim, float fov, float far)
        {
            Bounds hq = WorldEventDirector.HqTowerBounds;
            Vector3 c = hq.ClosestPoint(pos);
            if ((c - pos).sqrMagnitude < 36f) return true; // inside / against it
            Vector3 fwd = aim - pos;
            if (fwd.sqrMagnitude < 1f) return true;
            Matrix4x4 view = Matrix4x4.Inverse(Matrix4x4.TRS(pos, Quaternion.LookRotation(fwd, Vector3.up), new Vector3(1f, 1f, -1f)));
            Matrix4x4 proj = Matrix4x4.Perspective(Mathf.Min(fov + FovMargin, 120f), Aspect, 1f, far);
            GeometryUtility.CalculateFrustumPlanes(proj * view, planes);
            return GeometryUtility.TestPlanesAABB(planes, hq);
        }

        /// <summary>Chooses the chopper rig: tower outside the (widened) frustum, camera clear of buildings with the subject in
        /// sight; preference = on the HQ's side of the subject looking away, the planned distance, near the current rig.</summary>
        bool PickRig(Vector3 subject, float size)
        {
            float t0 = Time.realtimeSinceStartup;
            bool ok = PickRigInner(subject, size);
            CamPickMaxMs = Mathf.Max(CamPickMaxMs, (Time.realtimeSinceStartup - t0) * 1000f);
            return ok;
        }

        bool PickRigInner(Vector3 subject, float size)
        {
            Vector3 toHq = HqCenter - subject; toHq.y = 0f;
            float baseAz = toHq.sqrMagnitude > 1f ? Mathf.Atan2(toHq.x, toHq.z) * Mathf.Rad2Deg : 0f;
            rigs.Clear();
            foreach (float off in AzOffsets)
            foreach (float ds in DistScales)
            foreach (float el in Elevations)
            {
                float az = baseAz + off;
                float score = Mathf.Abs(off) * 0.25f + Mathf.Abs(Mathf.Log(ds)) * 30f + Mathf.Abs(el - 12f) * 0.4f + (el > 45f ? 40f : 0f);
                if (hasRig) score += Mathf.Abs(Mathf.DeltaAngle(az, rigAz)) * 0.15f;
                rigs.Add((score, az, ds, el));
            }
            rigs.Sort((a, b) => a.score.CompareTo(b.score));
            bool scenery = camKind == WorldEventDirector.EventKind.Weather; // the skyline: no single thing to keep in sight
            Vector3 sightTo = pairCount > 0 ? pairA : subject;              // a battle: a fighter, not the empty air between them
            int sightTests = 0;
            foreach (var r in rigs)
            {
                Vector3 p = RigPos(subject, r.az, RigDist(size, r.ds), r.el);
                float dist = Vector3.Distance(p, subject);
                float fov = Mathf.Max(FovFor(size, dist), pairCount > 0 ? FitFov(p, subject) : 0f);
                if (SeesHq(p, subject, fov, FarForView(p, subject, fov))) continue;
                if (director && !director.NewsCamClear(p, sightTo, !scenery)) { if (++sightTests >= MaxSightTests) return false; continue; }
                hasRig = true; rigAz = r.az; rigDs = r.ds; rigEl = r.el;
                return true;
            }
            return false;
        }

        /// <summary>Vertical field of view that holds the framed fighters (whole figures + a margin) from this pose.</summary>
        float FitFov(Vector3 pos, Vector3 aim)
        {
            Vector3 fwd = aim - pos;
            if (fwd.sqrMagnitude < 1f || pairCount == 0) return 0f;
            Quaternion inv = Quaternion.Inverse(Quaternion.LookRotation(fwd, Vector3.up));
            float tan = 0f;
            for (int i = 0; i < pairCount; i++)
            {
                Vector3 l = inv * ((i == 0 ? pairA : pairB) - pos);
                if (l.z < 5f) return 70f;
                float half = figureH * 0.6f;
                tan = Mathf.Max(tan, (Mathf.Abs(l.y) + half) / l.z, (Mathf.Abs(l.x) + half * 0.7f) / l.z / Aspect);
            }
            return Mathf.Min(70f, 2f * Mathf.Atan(tan * 1.15f) * Mathf.Rad2Deg);
        }

        /// <summary>The rig's pose for the subject's live position: a critically damped follow with the subject's velocity fed
        /// forward (no lag behind a 95 m/s chase, no snapping), unless <paramref name="snap"/> (a cut).</summary>
        void PlaceNewsCam(Vector3 subject, float size, bool snap)
        {
            float now = Time.time;
            snap |= !camAimed;
            if (snap)
            {
                camS = subject; camSVel = subjVel = Vector3.zero; camSize = size; camSizeVel = 0f;
            }
            else
            {
                float dtR = Mathf.Clamp(now - lastPlace, 0.02f, 0.5f);
                subjVel = Vector3.Lerp(subjVel, (subject - lastSubj) / dtR, 0.5f);
                camS = Vector3.SmoothDamp(camS, subject + subjVel * AimSmooth, ref camSVel, AimSmooth, Mathf.Infinity, dtR);
                camSize = Mathf.SmoothDamp(camSize, size, ref camSizeVel, size > camSize ? 0.3f : 0.9f, Mathf.Infinity, dtR);
            }
            lastPlace = now;
            lastSubj = subject;
            camPos = RigPos(camS, rigAz, RigDist(camSize, rigDs), rigEl);
            camAim = camS;
            float dist = Mathf.Max(30f, Vector3.Distance(camPos, camS));
            // the subject fills ~55 % of the picture height, then a slow push-in over the break; fighters always fit
            float fov = Mathf.Max(5f, FovFor(camSize, dist) * (1f - 0.12f * Mathf.Clamp01(camT / NewsHold)));
            if (pairCount > 0) fov = Mathf.Max(fov, FitFov(camPos, camAim));
            camFov = snap ? fov : Mathf.Lerp(camFov, fov, fov > camFov ? 0.6f : 0.25f);
            camFar = FarForView(camPos, camAim, camFov);
            camAimed = true;
        }

        /// <summary>Per frame: follow the subject, render at CamHz while the break is live and the screen is seen, or while the
        /// replay recorder films this event (seen or not); a recorded render is copied into the event's clip.</summary>
        void UpdateNewsCam(float dt, bool screenVisible)
        {
            if (!camOn || !newsCam) return;
            bool liveNeed = debugFollow || camOnAir && screenVisible;
            bool recNeed = !debugFollow && recKind == (int)camKind && Recording(recKind) && Time.timeScale > 0.01f; // paused: nothing moves
            camT += dt;
            camClock += dt;
            clearCheck += dt;
            // CamHz, but slower when renders are expensive, so the average stays near CamBudgetMs per frame (4 Hz floor)
            float hz = CamHz;
            if (CamRenders > 2 && CamRenderMs > 0.01f)
                hz = Mathf.Clamp(CamBudgetMs / Mathf.Max(0.004f, Time.smoothDeltaTime) / CamRenderMs, CamMinHz, CamHz);
            CamHzUsed = hz;
            if ((!liveNeed && !recNeed) || camClock < 1f / hz) return;
            camClock = 0f;
            if (!director || !Subject(out Vector3 subject, out float size))
            {
                if (debugFollow) DebugCamStop();
                else
                {
                    hasRig = false; camAimed = false; SetPictureLive(false); // gone (faded out): the replay / card, a fresh rig if it returns
                    if (!EventAlive(camKind)) { camOnAir = false; camOn = false; } // over: free the camera
                }
                return;
            }
            if (!hasRig)
            {
                if (Time.time < nextPick) return;
                if (!PickRig(subject, size)) { CamNoPose++; nextPick = Time.time + (liveNeed ? RetryGap : RecRetryGap); SetPictureLive(false); return; }
                PlaceNewsCam(subject, size, true);
            }
            else PlaceNewsCam(subject, size, false);

            // the real pose must keep the tower out; a building between camera and subject is checked once a second
            bool bad = SeesHq(camPos, camAim, camFov, camFar);
            bool blocked = !bad && clearCheck >= 1f && Time.time - lastCut >= CutMinGap
                           && !director.NewsCamClear(camPos, pairCount > 0 ? pairA : subject, camKind != WorldEventDirector.EventKind.Weather);
            if (clearCheck >= 1f) clearCheck = 0f;
            if (bad || blocked)
            {
                if (!PickRig(subject, size))
                {
                    CamNoPose++;
                    hasRig = false;
                    nextPick = Time.time + (liveNeed ? RetryGap : RecRetryGap);
                    if (bad) { SetPictureLive(false); return; } // nothing excludes the tower: the painted card until one does
                }
                else
                {
                    PlaceNewsCam(subject, size, true);
                    CamCuts++;
                    lastCut = Time.time;
                    heroSeen = villainSeen = true;
                    nextSight = Time.time + SightCheckGap;
                }
            }
            SetPictureLive(true);

            // handheld / chopper sway: slow, small, never jittery
            float t = Time.time;
            Quaternion look = Quaternion.LookRotation(camAim - camPos, Vector3.up);
            Quaternion sway = Quaternion.Euler((Mathf.PerlinNoise(t * 0.35f, 1.3f) - 0.5f) * 1.6f, (Mathf.PerlinNoise(2.7f, t * 0.3f) - 0.5f) * 1.8f,
                                               (Mathf.PerlinNoise(t * 0.2f, 5.1f) - 0.5f) * 1.2f);
            newsCam.transform.SetPositionAndRotation(camPos, look * sway);
            newsCam.fieldOfView = camFov;
            newsCam.farClipPlane = camFar;
            // the city mist fades against the scene depth: give it this camera's own depth while it is out (as in the game view)
            var depth = CityMist.Amount > 0.001f ? CameraOverrideOption.On : CameraOverrideOption.Off;
            if (newsCamData && newsCamData.requiresDepthOption != depth) newsCamData.requiresDepthOption = depth;
            float r0 = Time.realtimeSinceStartup;
            newsCam.Render();
            float ms = (Time.realtimeSinceStartup - r0) * 1000f;
            CamRenderMs = CamRenders == 0 ? ms : Mathf.Lerp(CamRenderMs, ms, 0.15f);
            if (CamRenders > 2) CamRenderMaxMs = Mathf.Max(CamRenderMaxMs, ms);
            CamRenders++;
            if (!liveNeed) RecRenders++;
            if (recNeed) PushFrame(recKind);
            if (logRenders > 0) { logRenders--; Debug.Log($"[TidyHero] Hall TV news cam: render {ms:0.00} ms ({camKind})"); }
            if (CamCheckHq)
            {
                MeasureHqShare();
                MeasureFighters();
                CamFarMax = Mathf.Max(CamFarMax, camFar);
            }
        }

        void SetPictureLive(bool live)
        {
            if (camPictureLive == live) return;
            camPictureLive = live;
            if (newsActive && camOnAir) RefreshPicture();
        }

        /// <summary>Test: projects a grid of points on the tower volume's faces through the real camera (with its sway) and
        /// records the share of the picture their bounding rectangle covers (0 = the tower is not in the frame).</summary>
        void MeasureHqShare()
        {
            Bounds b = WorldEventDirector.HqTowerBounds;
            Vector3 mn = b.min, mx = b.max;
            float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
            int hits = 0;
            const int N = 14;
            for (int f = 0; f < 6; f++)
                for (int i = 0; i <= N; i++)
                    for (int j = 0; j <= N; j++)
                    {
                        float u = i / (float)N, v = j / (float)N;
                        Vector3 p = f switch
                        {
                            0 => new Vector3(mn.x, Mathf.Lerp(mn.y, mx.y, u), Mathf.Lerp(mn.z, mx.z, v)),
                            1 => new Vector3(mx.x, Mathf.Lerp(mn.y, mx.y, u), Mathf.Lerp(mn.z, mx.z, v)),
                            2 => new Vector3(Mathf.Lerp(mn.x, mx.x, u), mn.y, Mathf.Lerp(mn.z, mx.z, v)),
                            3 => new Vector3(Mathf.Lerp(mn.x, mx.x, u), mx.y, Mathf.Lerp(mn.z, mx.z, v)),
                            4 => new Vector3(Mathf.Lerp(mn.x, mx.x, u), Mathf.Lerp(mn.y, mx.y, v), mn.z),
                            _ => new Vector3(Mathf.Lerp(mn.x, mx.x, u), Mathf.Lerp(mn.y, mx.y, v), mx.z),
                        };
                        Vector3 vp = newsCam.WorldToViewportPoint(p);
                        if (vp.z < newsCam.nearClipPlane || vp.z > newsCam.farClipPlane) continue;
                        if (vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;
                        hits++;
                        x0 = Mathf.Min(x0, vp.x); y0 = Mathf.Min(y0, vp.y); x1 = Mathf.Max(x1, vp.x); y1 = Mathf.Max(y1, vp.y);
                    }
            CamHqChecked++;
            if (hits > 0)
            {
                CamHqHits++;
                CamHqShareMax = Mathf.Max(CamHqShareMax, Mathf.Max(1e-4f, (x1 - x0) * (y1 - y0)));
            }
        }

        /// <summary>Test: are both fighters' centres in this render (fight + chase phases, finale excluded), and how tall.</summary>
        void MeasureFighters()
        {
            if (camKind != WorldEventDirector.EventKind.Battle) return;
            if (!director.BattleFighters(out Vector3 h, out Vector3 v, out bool hOn, out bool vOn, out float fig) || !hOn || !vOn) return;
            string phase = director.BattlePhase;
            bool chase = phase.StartsWith("chase");
            if (!(chase || phase == "fight" || phase == "plan")) return;
            if (pairCount == 1) CamSoloFrames++;
            int inside = 0;
            for (int i = 0; i < 2; i++)
            {
                Vector3 c = i == 0 ? h : v;
                Vector3 vp = newsCam.WorldToViewportPoint(c);
                if (vp.z < 1f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;
                inside++;
                float pct = Mathf.Abs(newsCam.WorldToViewportPoint(c + Vector3.up * fig * 0.5f).y - newsCam.WorldToViewportPoint(c - Vector3.up * fig * 0.5f).y) * 100f;
                CamFighterPctMin = fighterPctN == 0 ? pct : Mathf.Min(CamFighterPctMin, pct);
                fighterPctSum += pct; fighterPctN++;
            }
            CamPairChecked++;
            if (inside == 2) CamPairBoth++;
            if (chase) { CamChaseChecked++; if (inside == 2) CamChaseBoth++; }
        }

        void DestroyNewsCam()
        {
            if (newsCam) newsCam.targetTexture = null;
            if (camRt) { camRt.Release(); Destroy(camRt); }
            DestroyReplay();
        }
    }
}
