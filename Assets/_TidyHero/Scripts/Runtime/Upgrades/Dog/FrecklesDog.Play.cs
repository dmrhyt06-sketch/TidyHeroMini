using TidyHero.Audio;
using TidyHero.Player;
using TidyHero.Tidy;
using TidyHero.UI;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace TidyHero.Upgrades.Dog
{
    // ------------------------------------------------------------------------------------------------
    // Playing with him: pet (E, looking at him), call (tap T), stay / go work (hold T), fetch (B). Hearts, comic words,
    // small procedural sounds (rate limited), the HUD status chip and the hover prompt.
    // ------------------------------------------------------------------------------------------------
    public partial class FrecklesDog
    {
        const float PetReach = 3.1f, HoldForStay = 0.45f;

        string KeyPet, KeyCall, KeyBall, promptText, ballPrompt, ballPetPrompt;
        AudioSource voice;
        AudioClip[] barks;
        AudioClip pantClip, squeakClip, pawClip, poofClip, pickClip, whooshClip, zapClip;
        float nextBarkAt, nextPantAt, nextPawAt, nextIdleAt = 8f;
        float tHeldFor;
        bool tDown, tLongDone;

        // Boost ("Good boy!")
        float boostLeft, boostCooldown;
        float BoostScale => boostLeft > 0f ? UpgradeCatalog.DogPetBoost : 1f;
        public bool Boosted => boostLeft > 0f;

        // Ball
        bool ballInMouth, ballActive;
        Mode modeBeforeFetch;

        // FX + HUD
        ParticleSystem hearts, puffs;
        Material heartMat, puffMat;
        Texture2D heartTex;
        GameObject hudRoot;
        ComicShape chip;
        TextMeshProUGUI chipText;
        int shownChip = -1;

        int keyTextsVersion;

        /// <summary>Key hints for the device in use (rebuilt when <see cref="GameInput.Version"/> changes).</summary>
        void RefreshKeyTexts()
        {
            keyTextsVersion = GameInput.Version;
            KeyPet = ComicKit.Key("E");
            KeyCall = ComicKit.Key("T");
            KeyBall = ComicKit.Key("B");
            promptText = $"{KeyPet} PET    {KeyCall} COME    {KeyBall} BALL";
            ballPrompt = $"{ComicKit.Key("LMB")} THROW    {ComicKit.Key("G")} PUT AWAY";
            string petOrb = player && player.Controls != null ? GameInput.Label(player.Controls.PetWithOrb) : KeyPet;
            ballPetPrompt = $"{petOrb} PET    {ballPrompt}";
            giftPrompt = $"{KeyPet} GOOD BOY!";      // same texts as FrecklesDog.Gift's StartGift
            giftHeldPrompt = $"{KeyPet} TAKE GIFT";
        }

        void InitPlay()
        {
            RefreshKeyTexts();

            // On its own child: moving it to his position must not carry anything else parented to this object.
            var voiceGo = new GameObject("Voice");
            voiceGo.transform.SetParent(transform, false);
            voice = voiceGo.AddComponent<AudioSource>();
            TidyHero.Audio.GameAudio.Route(voice, TidyHero.Audio.GameAudio.Bus.Sfx);
            voice.playOnAwake = false;
            voice.spatialBlend = 0.75f;
            voice.minDistance = 2f;
            voice.maxDistance = 22f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            barks = new[]
            {
                FrecklesSounds.Bark(430f, 0.16f, 1), FrecklesSounds.Bark(500f, 0.13f, 2),
                FrecklesSounds.Bark(380f, 0.19f, 3), FrecklesSounds.Bark(560f, 0.11f, 4),
            };
            pantClip = FrecklesSounds.Pant();
            squeakClip = FrecklesSounds.Squeak();
            pawClip = FrecklesSounds.Paw();
            poofClip = FrecklesSounds.Poof();
            pickClip = ProceduralAudio.Pickup();
            whooshClip = FrecklesSounds.Whoosh();
            zapClip = FrecklesSounds.Beam();

            BuildParticles();
        }

        void DestroyPlay()
        {
            if (heartMat) Destroy(heartMat);
            if (puffMat) Destroy(puffMat);
            if (heartTex) Destroy(heartTex);
            if (hudRoot) Destroy(hudRoot);
        }

        void PlayVoice(AudioClip clip, float volume, float pitch)
        {
            if (!clip) return;
            voice.transform.position = root ? root.position : transform.position;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume * GameAudio.Effects);
        }

        void Bark(float volume, bool force = false)
        {
            if (!force && Time.time < nextBarkAt) return;
            nextBarkAt = Time.time + Random.Range(1.4f, 2.6f);
            PlayVoice(barks[Random.Range(0, barks.Length)], 0.5f * volume, Random.Range(0.94f, 1.1f));
        }

        void StepSound(float speed, float dt)
        {
            if (Time.time < nextPawAt) return;
            nextPawAt = Time.time + Mathf.Clamp(0.5f / Mathf.Max(speed, 0.5f), 0.1f, 0.34f);
            if (NearPlayer(9f)) PlayVoice(pawClip, 0.14f, Random.Range(0.9f, 1.2f));
        }

        void Word(string word)
        {
            if (!hud || !NearPlayer(16f)) return;
            hud.ComicPop(rig.HeadCenter + Vector3.up * 0.35f, word, ComicPopFx.StyleDog, 0f);
        }

        // ---------------- Input ----------------

        void UpdatePlayInput(float dt)
        {
            bool gameplay = InGameplay;
            if (keyTextsVersion != GameInput.Version) RefreshKeyTexts();
            bool ballHeld = ballPhase == BallPhase.InHand;
            bool hover = gameplay && !interactor.Held && LookingAtDog();
            // His gift can be taken with full hands too; until it is handed over the grab key must not drop what they hold.
            bool giftHover = gameplay && interactor.Held && (HasGift || pendingGift) && LookingAtDog();
            interactor.HoverBlocked = hover || giftHover || ballHeld; // with the orb in hand a click throws, it never grabs an item
            interactor.ClickBlocked = giftHover;
            if (hud) hud.ExternalPrompt = !gameplay ? null : ballHeld ? (hover && !HasGift ? ballPetPrompt : ballPrompt) : hover ? (HasGift ? giftPrompt : promptText)
                                        : giftHover && HasGift ? giftHeldPrompt : null;
            UpdateChip(gameplay);
            if (!gameplay) { tDown = false; return; }

            PlayerControls c = player.Controls;
            bool petKey = ballHeld ? c.PetWithOrb.WasPressedThisFrame() : c.Grab.WasPressedThisFrame(); // orb in hand: E / pad RB (a click throws)
            if ((hover || (giftHover && HasGift)) && petKey && player.CursorLockedFrame != Time.frameCount) Pet();

            // T: tap = call, hold = stay / back to work.
            if (c.DogCall.WasPressedThisFrame() && player.CursorLockedFrame != Time.frameCount) { tDown = true; tHeldFor = 0f; tLongDone = false; }
            if (tDown)
            {
                if (c.DogCall.IsPressed())
                {
                    tHeldFor += Time.unscaledDeltaTime;
                    if (!tLongDone && tHeldFor >= HoldForStay)
                    {
                        tLongDone = true;
                        ToggleStay();
                    }
                }
                else
                {
                    if (!tLongDone) Call();
                    tDown = false;
                }
            }
            UpdateBallInput();
        }

        bool LookingAtDog()
        {
            Transform t = cam.transform;
            Vector3 chest = rig.Body.position, headC = rig.HeadCenter;
            if ((chest - t.position).sqrMagnitude > (PetReach + 1f) * (PetReach + 1f)) return false;
            // Nearest approach of the view ray to the line chest-head.
            float best = float.MaxValue, along = 0f;
            for (int i = 0; i <= 4; i++)
            {
                float d = RayToPoint(t, Vector3.Lerp(chest, headC, i / 4f), out float a);
                if (d < best) { best = d; along = a; }
            }
            if (best > 0.36f || along < 0f || along > PetReach) return false;
            int mask = ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer) | (1 << 31));
            return !Physics.Raycast(t.position, t.forward, Mathf.Max(0f, along - 0.42f), mask, QueryTriggerInteraction.Ignore);
        }

        static float RayToPoint(Transform ray, Vector3 p, out float along)
        {
            Vector3 to = p - ray.position;
            along = Vector3.Dot(to, ray.forward);
            return along < 0f ? float.MaxValue : (to - ray.forward * along).magnitude;
        }

        // ---------------- Actions (also callable from tests) ----------------

        public void Pet()
        {
            if (!spawned || state == State.Intro) return;
            Pets++;
            // Waiting with a gift: he lets go of it a moment into the cuddle (not this frame: the same E would drop it again).
            bool gift = HasGift || (pendingGift && carried.Count > 0);
            if (ballActive) ReturnBall("petted");
            if (!gift) DropCarried();
            Land();
            Enter(State.Petted);
            pendingGift = gift;
            Hearts(gift ? 16 : 10);
            if (boostCooldown <= 0f)
            {
                boostLeft = UpgradeCatalog.DogPetBoostSeconds;
                boostCooldown = UpgradeCatalog.DogPetCooldown;
                if (hud && !gift) hud.Toast("<b>Good boy!</b> Freckles works faster for a while", 2.6f, HudController.MessageStyle.Caption);
            }
            Word(gift ? "YAY!" : "ARF!");
            Bark(0.8f, true);
            Debug.Log("[TidyHero] Freckles: petted");
        }

        public void Call()
        {
            if (!spawned || state == State.Intro) return;
            // Follow is short (DogFollowSeconds): remember what he was doing to go back to it. Calling again restarts the time.
            if (mode != Mode.Follow)
            {
                modeAfterFollow = mode;
                breakAfterFollow = mode == Mode.Work && (state == State.Break || (IsFunBusy && funReturn == State.Break));
            }
            followLeft = UpgradeCatalog.DogFollowSeconds;
            if (ballActive) ReturnBall("called");
            DropCarried();
            Land();
            mode = Mode.Follow;
            SaveStay();
            idleFollow = false;
            ClearPath();
            Enter(State.ToPlayer);
            Word("WOOF!");
            Bark(1f, true);
            Debug.Log("[TidyHero] Freckles: called");
        }

        public void ToggleStay()
        {
            if (!spawned || state == State.Intro) return;
            if (ballActive) ReturnBall("stay");
            DropCarried();
            Land();
            bool nowStay = mode != Mode.Stay && !(mode == Mode.Follow);
            mode = nowStay ? Mode.Stay : Mode.Work;
            SaveStay();
            Enter(nowStay ? State.Sitting : State.Waiting);
            if (hud) hud.Toast(nowStay ? "Freckles: <b>STAY</b>" : "Freckles: <b>BACK TO WORK</b>", 1.8f, HudController.MessageStyle.Caption);
            Bark(0.7f, true);
            Debug.Log($"[TidyHero] Freckles: {mode}");
        }

        void SaveStay() => HeroProgress.DogStaying = mode == Mode.Stay;

        // ---------------- Follow (a tap on T): 10 s, then back to what he was doing ----------------

        float followLeft;
        Mode modeAfterFollow = Mode.Work;
        bool breakAfterFollow;

        /// <summary>Seconds of following left (0 when not following). The HUD chip counts it down.</summary>
        public float FollowSecondsLeft => mode == Mode.Follow ? Mathf.Max(0f, followLeft) : 0f;
        /// <summary>Tests: how many follows ran out on their own.</summary>
        public int FollowsEnded { get; private set; }

        void UpdateFollow(float dt)
        {
            if (mode != Mode.Follow) return;
            // The time doesn't run while he's playing fetch, being petted or in a fun moment: the follow resumes after it.
            if (ballActive || state == State.Petted || IsFunBusy) return;
            followLeft -= dt;
            if (followLeft > 0f) return;

            FollowsEnded++;
            mode = modeAfterFollow;
            SaveStay();
            ClearPath();
            idleFollow = false;
            if (mode == Mode.Stay) Enter(State.Sitting); // stays right here, beside the player
            else if (breakAfterFollow && breakLeft > 0f && !FloorDone) { breakAct = BreakAct.Pick; Enter(State.Break); }
            else Enter(State.Waiting);
            Debug.Log($"[TidyHero] Freckles: follow over, back to {(mode == Mode.Stay ? "staying" : state == State.Break ? "his break" : "work")}");
        }

        // ---------------- States ----------------

        void UpdateToPlayer(float dt)
        {
            rig.SitTarget = 0f;
            rig.WagTarget = 0.6f;
            rig.PantTarget = 0.3f;
            lookOn = true;
            lookPoint = cam.transform.position;
            if (idleFollow && mode == Mode.Work && Time.time >= nextJobSearch)
            {
                nextJobSearch = Time.time + 1f;
                if (FindJob()) { idleFollow = false; ClearPath(); Enter(State.ToItem); return; }
            }
            if (playerMoving) { PaceWithPlayer(dt); return; }
            // Run / trot with hysteresis: one threshold made him swap gaits every few frames at the edge of it.
            float d = FlatDist(floorPos, PlayerFloor);
            if (d > 4.2f) followRun = true;
            else if (d < 2.6f) followRun = false;
            if (MoveTo(PlayerSpot(), followRun ? UpgradeCatalog.DogRunSpeed : TrotSpeed, 0.42f, dt))
            {
                if (mode == Mode.Follow) followLeft = Mathf.Max(followLeft, 3f); // called from far away: a moment with you anyway
                idleFollow = false;
                Enter(State.Sitting);
            }
        }

        // ---------------- Pacing with a walking player ----------------
        // While the player walks he trails ~1.25 m behind them and matches their speed (a speed controller on the
        // distance along their direction), never stopping to sit until they stop. Before, he aimed for a spot in front of
        // the camera with a fixed arrive radius: arrive, sit, the player walks on, stand up, run, arrive, sit... and his
        // speed jumped between trot and run at 4 m, which is right where a walking player keeps him.

        const float TrailDistance = 1.25f, PlayerMovingOn = 0.9f, PlayerMovingOff = 0.35f;
        Vector3 playerVel, paceLastPlayer;
        bool playerMoving, hasPlayerPos, followRun;

        /// <summary>Tests: the player's smoothed ground speed as he sees it.</summary>
        public float PlayerSpeedSeen => playerVel.magnitude;

        void TrackPlayerMotion(float dt)
        {
            Vector3 p = PlayerFloor;
            Vector3 raw = hasPlayerPos ? (p - paceLastPlayer) / dt : Vector3.zero;
            raw.y = 0f;
            paceLastPlayer = p;
            hasPlayerPos = true;
            if (raw.sqrMagnitude > 20f * 20f) { playerVel = Vector3.zero; playerMoving = false; return; } // a teleport (load)
            playerVel = Vector3.Lerp(playerVel, raw, 1f - Mathf.Exp(-8f * dt));
            float s = playerVel.magnitude;
            if (s > PlayerMovingOn) playerMoving = true;
            else if (s < PlayerMovingOff) playerMoving = false;
        }

        void PaceWithPlayer(float dt)
        {
            float pv = playerVel.magnitude;
            Vector3 dir = pv > 0.05f ? playerVel / pv : Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            Vector3 rel = floorPos - PlayerFloor;
            rel.y = 0f;
            float along = Vector3.Dot(rel, dir);            // < 0: behind the player
            Vector3 lateral = rel - dir * along;
            float maxV = Mathf.Max(UpgradeCatalog.DogRunSpeed, pv * 1.2f + 0.6f); // Super Speed too: he never falls far behind
            // Beside or ahead: keep moving with them (never under their feet); behind: close the gap to the trail spot.
            float floorV = along > -0.7f ? pv * 0.85f : 0f;
            float want = Mathf.Clamp(pv + 2f * (-TrailDistance - along), floorV, maxV);
            // The carrot is always ahead of him along their direction, so his heading follows theirs and never flips round
            // over a target he just passed. Right in their path ahead: he steps aside.
            Vector3 side = lateral * 0.6f;
            if (along > -0.2f && lateral.magnitude < 0.6f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                side = (Vector3.Dot(lateral, right) >= 0f ? right : -right) * 0.9f;
            }
            Vector3 carrot = PlayerFloor + dir * (Mathf.Max(along, -TrailDistance) + 0.8f) + side;
            carrot.y = floorPos.y;
            Vector3 before = floorPos;
            MoveTo(carrot, want, 0f, dt, false);
            // The carrot never gets closer (it moves on with the player): progress is his own steps, not the distance.
            // Blocked for real (a wall edge stopped him), the stuck check still poofs him over.
            if (want < 0.3f || FlatDist(before, floorPos) >= 0.4f * want * dt) { stuckTimer = 0f; lastProgressDist = float.MaxValue; }
        }

        /// <summary>Just in front of the player, where they can look down and see him.</summary>
        Vector3 PlayerSpot()
        {
            Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (f.sqrMagnitude < 0.01f) f = player.transform.forward;
            f.Normalize();
            Vector3 want = PlayerFloor + f * 1.15f;
            return NavMesh.SamplePosition(want, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) ? hit.position : PlayerFloor;
        }

        void UpdateSitting()
        {
            float dt = Time.deltaTime;
            rig.SitTarget = 1f;
            if (Time.time >= idlePantUntil) rig.PantTarget = Mathf.MoveTowards(rig.PantTarget, 0f, dt * 1.5f);
            rig.WagTarget = NearPlayer(3f) ? 0.55f : 0.15f;
            lookOn = NearPlayer(6.5f);
            if (lookOn)
            {
                lookPoint = cam.transform.position;
                if (mode != Mode.Stay && NearPlayer(3f)) FacePlayer(dt);
            }
            if (mode == Mode.Work && !FloorDone && stateTime > 1.4f) { Enter(State.Waiting); return; }
            // Up again once the player walks off (or is far): he then paces with them until they stop.
            float d = FlatDist(floorPos, PlayerFloor);
            if (mode == Mode.Work && FloorDone && (d > 4.5f || playerMoving && d > 2.5f)) { Enter(State.ToPlayer); return; }
            if (mode == Mode.Follow && (d > 3f || playerMoving && d > 1.6f)) Enter(State.ToPlayer);
        }

        void UpdatePetted()
        {
            float dt = Time.deltaTime;
            rig.SitTarget = 1f;
            rig.LeanTarget = 1f;
            rig.HappyTarget = 1f;
            rig.WagTarget = 1f;
            rig.PantTarget = 0.7f;
            lookOn = true;
            lookPoint = cam.transform.position;
            FacePlayer(dt);
            if (pendingGift && stateTime > 0.45f) GiveGift();
            if (Time.time >= nextPantAt)
            {
                nextPantAt = Time.time + 0.7f;
                PlayVoice(pantClip, 0.28f, Random.Range(0.95f, 1.08f));
                Hearts(2);
            }
            if (stateTime < 2.2f) return;
            rig.PantTarget = 0f;
            Enter(mode == Mode.Stay ? State.Sitting : mode == Mode.Follow ? State.Sitting : State.Waiting);
        }

        void UpdateBoost(float dt)
        {
            if (boostLeft > 0f) boostLeft -= dt;
            if (boostCooldown > 0f) boostCooldown -= dt;
        }

        // Small moments when he's just hanging around near the player.
        void UpdateIdleLife(float dt)
        {
            if (state != State.Sitting) { relaxT = 0f; return; }
            if (relaxT > 0f)
            {
                // A happy little hop and spin when the floor is done.
                relaxT = Mathf.Max(0f, relaxT - dt);
                float k = 1f - relaxT / 0.8f;
                rig.Hop = relaxT > 0f ? Mathf.Sin(k * Mathf.PI) * 0.22f : 0f;
                rig.SpinDegrees = relaxT > 0f ? k * 360f : 0f;
            }
            if (!NearPlayer(4.5f)) return;
            nextIdleAt -= dt;
            if (nextIdleAt > 0f) return;
            nextIdleAt = Random.Range(7f, 15f);
            float roll = Random.value;
            if (FloorDone && roll < 0.35f) { relaxT = 0.8f; Bark(0.5f); Hearts(2); }
            else if (roll < 0.6f) { rig.PantTarget = 0.55f; PlayVoice(pantClip, 0.18f, 1f); idlePantUntil = Time.time + 1.6f; }
            else { Bark(0.45f); Hearts(1); }
        }

        float relaxT, idlePantUntil;

        // ---------------- FX ----------------

        void BuildParticles()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            heartTex = HeartTexture();
            heartMat = new Material(sh) { name = "Freckles_Hearts" };
            heartMat.SetTexture("_BaseMap", heartTex);
            heartMat.SetFloat("_Surface", 1f);
            heartMat.SetFloat("_Blend", 0f);
            heartMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            heartMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            heartMat.SetFloat("_ZWrite", 0f);
            heartMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            heartMat.renderQueue = 3000;
            puffMat = new Material(heartMat) { name = "Freckles_Puff" };
            puffMat.SetTexture("_BaseMap", RuntimeSprites.SoftDotTexture(32));

            hearts = MakeSystem("Hearts", heartMat, 0.9f, 1.5f, 0.5f, 1.3f, 0.09f, 0.17f, -0.22f);
            puffs = MakeSystem("Puffs", puffMat, 0.28f, 0.55f, 0.6f, 2.1f, 0.10f, 0.26f, -0.1f);
        }

        ParticleSystem MakeSystem(string name, Material mat, float lifeA, float lifeB, float speedA, float speedB, float sizeA, float sizeB, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeA, lifeB);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedA, speedB);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeA, sizeB);
            main.gravityModifier = gravity;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.18f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Texture2D HeartTexture()
        {
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "FrecklesHeart", wrapMode = TextureWrapMode.Clamp };
            Color ink = new(0.2f, 0.1f, 0.25f), fill = new(0.98f, 0.45f, 0.6f), shine = new(1f, 0.82f, 0.86f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // Exact heart distance (point at the bottom, 0..1 tall).
                float px = Mathf.Abs(((x + 0.5f) / n - 0.5f) * 1.5f), py = (y + 0.5f) / n * 1.5f - 0.24f;
                float d;
                if (py + px > 1f) d = Mathf.Sqrt((px - 0.25f) * (px - 0.25f) + (py - 0.75f) * (py - 0.75f)) - 0.35355f;
                else
                {
                    float m = 0.5f * Mathf.Max(px + py, 0f);
                    float a = px * px + (py - 1f) * (py - 1f), b = (px - m) * (px - m) + (py - m) * (py - m);
                    d = Mathf.Sqrt(Mathf.Min(a, b)) * Mathf.Sign(px - py);
                }
                float aa = 1.5f / n;
                Color c = Color.Lerp(fill, ink, Mathf.Clamp01((d + 0.075f) / aa));
                float sx = (x + 0.5f) / n - 0.34f, sy = (y + 0.5f) / n - 0.66f;
                if (sx * sx + sy * sy < 0.006f && d < -0.09f) c = shine;
                c.a = Mathf.Clamp01(-d / aa);
                tex.SetPixel(x, y, c);
            }
            tex.Apply(true);
            return tex;
        }

        void Hearts(int count)
        {
            if (rig == null) return;
            var p = new ParticleSystem.EmitParams { position = rig.HeadCenter + Vector3.up * 0.17f, applyShapeToPosition = true, startColor = Color.white };
            hearts.Emit(p, count);
        }

        void Puff(Vector3 at, int count)
        {
            var p = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true, startColor = new Color(0.97f, 0.95f, 0.9f, 0.9f) };
            puffs.Emit(p, count);
        }

        void Sparkle(Vector3 at)
        {
            var p = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true, startColor = new Color(0.17f, 0.66f, 0.63f, 0.95f) };
            puffs.Emit(p, 6);
        }

        // ---------------- HUD ----------------

        void BuildHud()
        {
            RectTransform canvas = UiKit.Canvas("Freckles HUD", transform, 11);
            canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false;
            hudRoot = canvas.gameObject;
            (chip, chipText) = ComicKit.HudChip("FrecklesStatus", canvas, new Vector2(0f, 0f), new Vector2(Hud.Margin, Hud.Margin + 92f), new Vector2(0f, 0f)); // above the [U] / [TAB] chips
            BuildEnergyBar(canvas);
        }

        void UpdateChip(bool gameplay)
        {
            if (!chip) return;
            bool show = gameplay && player.HasControl;
            if (chip.gameObject.activeSelf != show) chip.gameObject.SetActive(show);
            UpdateEnergyBar(show);
            if (show) SetChip();
        }

        void SetChip()
        {
            if (!chip) return;
            int id = ballActive ? 3
                : state == State.Nap ? (bedRest ? (napPhase == NapPhase.Sleep ? 10 : 9) : napPhase == NapPhase.Sleep ? 6 : 5)
                : state is State.GiftFetch or State.GiftBring or State.GiftWait ? 7
                : state is State.Cheer or State.Zoomies ? 8
                : mode == Mode.Stay ? 2 : mode == Mode.Follow ? 1 : FloorDone ? 4 : state == State.Break ? 5 : 0;
            // Following counts down whole seconds: the key changes (and the text is rebuilt) at most once a second.
            int secs = id == 1 ? Mathf.CeilToInt(FollowSecondsLeft) : 0;
            int key = id * 100 + secs;
            if (key == shownChip) return;
            shownChip = key;
            string label = id switch
            {
                10 => "SLEEPING IN HIS BED", 9 => "TIRED, OFF TO BED", 8 => "CELEBRATING", 7 => "HAS A GIFT FOR YOU", 6 => "NAPPING", 5 => "ON A BREAK", 4 => "RELAXING",
                3 => "FETCHING", 2 => "STAYING", 1 => $"FOLLOWING  {secs}s", _ => "WORKING",
            };
            ComicKit.SetChip(chip, chipText, $"<color=#1D7F7C>FRECKLES</color>  {label}");
        }
    }
}
