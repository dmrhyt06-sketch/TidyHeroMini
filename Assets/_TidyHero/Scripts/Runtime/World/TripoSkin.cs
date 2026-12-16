using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.World
{
    /// <summary>
    /// A Tripo-made figure (<see cref="TripoFigureData"/>) worn by a <see cref="HeroFigure"/>: its Mixamo hierarchy is rebuilt
    /// under the figure root, scaled to the figure's height with the feet on the root, and every frame its 17 main bones copy
    /// the pose of the figure's own (hidden) 23-bone rig: rotations as deltas from rest (so twist and spine bends carry over),
    /// then each arm / leg segment is turned to point exactly along the rig's segment (the two rest poses' arm angles differ).
    /// Fingers, clavicles, Spine1 and the toes keep their rest pose (the models' hands are sculpted fists / claws).
    /// Nothing allocated per frame; no lights, no shadows.
    /// </summary>
    public sealed class TripoSkin
    {
        static TripoFigureData data;
        static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { data = null; loaded = false; }

        public static TripoFigureData Data
        {
            get
            {
                if (!loaded) { loaded = true; data = Resources.Load<TripoFigureData>(TripoFigureData.ResourcePath); }
                return data;
            }
        }

        public static bool Available(TripoKind kind) => kind != TripoKind.None && Data && Data.Get(kind) != null;

        /// <summary>The Blender-made figure of one of the five team looks (None for the villain / the young waver).</summary>
        public static TripoKind AuthoredFor(HeroLook look) => look switch
        {
            HeroLook.Ember => TripoKind.Ember, HeroLook.Tide => TripoKind.Tide, HeroLook.Grove => TripoKind.Grove,
            HeroLook.Spark => TripoKind.Spark, HeroLook.Team => TripoKind.Team, _ => TripoKind.None,
        };

        /// <summary>True for our Blender-made heroes (open palm on both hands, cape / scarf chains, palette glow).</summary>
        public static bool IsAuthored(TripoKind kind) => kind != TripoKind.None && kind != TripoKind.Villain;

        // Driver bone index (HeroFigureData) -> Mixamo bone name (without the "mixamorig:" prefix).
        static readonly string[] MapNames =
        {
            "Hips", "Spine", "Spine2", "Neck", "Head",
            "RightArm", "RightForeArm", "RightHand", "LeftArm", "LeftForeArm", "LeftHand",
            "RightUpLeg", "RightLeg", "RightFoot", "LeftUpLeg", "LeftLeg", "LeftFoot",
        };
        static readonly int[] Limbs =
        {
            HeroFigureData.UpperArmR, HeroFigureData.ForeArmR, HeroFigureData.UpperArmL, HeroFigureData.ForeArmL,
            HeroFigureData.ThighR, HeroFigureData.ShinR, HeroFigureData.ThighL, HeroFigureData.ShinL,
        };
        const int Mapped = 17;

        public SkinnedMeshRenderer Renderer { get; private set; }
        public Transform Root { get; private set; }
        public TripoFigureData.Entry Entry { get; private set; }
        /// <summary>Mapped Tripo bones by driver index (17).</summary>
        public readonly Transform[] Bones = new Transform[Mapped];
        /// <summary>Knuckles of the middle finger (beam / charge point), right / left.</summary>
        public Transform KnuckleR, KnuckleL;
        /// <summary>True when the model's "Right" side sat on the rig's left at rest (the mapping was mirrored).</summary>
        public bool Mirrored { get; private set; }

        readonly Quaternion[] deltaRest = new Quaternion[Mapped]; // inverse(rig rest, root space) * Tripo rest (root space)
        readonly Vector3[] axis = new Vector3[Mapped];            // Tripo limb segment in its bone's local space
        Transform[] driver;
        Transform figure;
        MaterialPropertyBlock block;
        static readonly int MiscId = Shader.PropertyToID("_Misc");

        public static TripoSkin Create(HeroFigure fig, Transform[] driverBones, TripoKind kind)
        {
            TripoFigureData.Entry e = Data ? Data.Get(kind) : null;
            if (e == null) return null;
            var s = new TripoSkin();
            s.Build(fig, driverBones, e);
            return s;
        }

        void Build(HeroFigure fig, Transform[] driverBones, TripoFigureData.Entry e)
        {
            Entry = e;
            figure = fig.transform;
            driver = driverBones;
            Root = new GameObject("Tripo " + e.displayName).transform;
            Root.SetParent(figure, false);
            float k = e.height / Mathf.Max(0.1f, e.restHeight);
            Root.localScale = Vector3.one * k;
            Root.localPosition = new Vector3(-e.restHips.x * k, -e.restMinY * k, -e.restHips.z * k);

            int n = e.names.Length;
            var nodes = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var t = new GameObject(e.names[i]).transform;
                t.SetParent(e.parents[i] < 0 ? Root : nodes[e.parents[i]], false);
                t.localPosition = e.localPos[i];
                t.localRotation = e.localRot[i];
                t.localScale = e.localScale[i];
                nodes[i] = t;
            }
            Transform Find(string bone)
            {
                for (int i = 0; i < n; i++)
                {
                    string nm = e.names[i];
                    if (nm.Length >= bone.Length && nm.EndsWith(bone, System.StringComparison.Ordinal)
                        && (nm.Length == bone.Length || nm[nm.Length - bone.Length - 1] == ':')) return nodes[i];
                }
                return null;
            }

            Transform rr = nodes[e.rendererNode];
            Renderer = rr.gameObject.AddComponent<SkinnedMeshRenderer>();
            var bones = new Transform[e.bones.Length];
            for (int i = 0; i < bones.Length; i++) bones[i] = nodes[e.bones[i]];
            Renderer.sharedMesh = e.mesh;
            Renderer.bones = bones;
            Renderer.rootBone = nodes[e.rootBone];
            Renderer.sharedMaterial = e.material;
            Renderer.shadowCastingMode = ShadowCastingMode.Off;
            Renderer.receiveShadows = false;
            Renderer.lightProbeUsage = LightProbeUsage.Off;
            Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            Renderer.skinnedMotionVectors = false;
            Renderer.updateWhenOffscreen = false;
            Renderer.quality = SkinQuality.Bone4;
            // generous fixed bounds around the root bone (poses swing the limbs out; no per-frame bounds update)
            float worldSize = 2.4f * e.height * fig.Scale;
            Renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * (worldSize / Mathf.Max(1e-6f, Renderer.rootBone.lossyScale.x)));

            for (int i = 0; i < Mapped; i++) Bones[i] = Find(MapNames[i]);
            KnuckleR = Find("RightHandMiddle1") ?? Bones[HeroFigureData.HandR];
            KnuckleL = Find("LeftHandMiddle1") ?? Bones[HeroFigureData.HandL];

            // The rig's right side is +X (facing +Z). If the model's "Right" bones sit on the other side, swap the mapping:
            // what matters on screen is that the rig's right arm drives the arm on the same side.
            Vector3 rh = figure.InverseTransformPoint(Bones[HeroFigureData.HandR] ? Bones[HeroFigureData.HandR].position : Vector3.zero);
            Vector3 dh = figure.InverseTransformPoint(driver[HeroFigureData.HandR].position);
            if (rh.x * dh.x < 0f)
            {
                Mirrored = true;
                void Swap(int a, int b) { (Bones[a], Bones[b]) = (Bones[b], Bones[a]); }
                Swap(HeroFigureData.UpperArmR, HeroFigureData.UpperArmL); Swap(HeroFigureData.ForeArmR, HeroFigureData.ForeArmL); Swap(HeroFigureData.HandR, HeroFigureData.HandL);
                Swap(HeroFigureData.ThighR, HeroFigureData.ThighL); Swap(HeroFigureData.ShinR, HeroFigureData.ShinL); Swap(HeroFigureData.FootR, HeroFigureData.FootL);
                (KnuckleR, KnuckleL) = (KnuckleL, KnuckleR);
            }

            // Rest relation (both rigs are at rest now: the figure's bones are all identity until the first Apply).
            Quaternion invRoot = Quaternion.Inverse(figure.rotation);
            for (int i = 0; i < Mapped; i++)
            {
                if (!Bones[i]) continue;
                deltaRest[i] = Quaternion.Inverse(invRoot * driver[i].rotation) * (invRoot * Bones[i].rotation);
            }
            foreach (int i in Limbs)
            {
                Transform t = Bones[i], c = Bones[i + 1];
                if (t && c) axis[i] = t.InverseTransformDirection(c.position - t.position).normalized;
            }

            block = new MaterialPropertyBlock();
            SetFigureScale(fig.Scale);
            handR = BuildHand(Bones[HeroFigureData.HandR], Mirrored ? "L" : "R");
            handL = BuildHand(Bones[HeroFigureData.HandL], Mirrored ? "R" : "L");

            // Cape / scarf chains (Blender heroes): TH_Cape_R0..2 / TH_Cape_L0..2 follow the rig's cape bones, which
            // HeroFigure swings from the figure's own velocity.
            for (int c = 0; c < 3; c++)
            {
                capeBones[c] = Find("TH_Cape_R" + c);
                capeBones[3 + c] = Find("TH_Cape_L" + c);
            }
            HasCape = capeBones[0] && capeBones[3];
            if (HasCape)
                for (int c = 0; c < 6; c++)
                {
                    Transform d = driver[HeroFigureData.CapeR0 + c];
                    capeRest[c] = Quaternion.Inverse(invRoot * d.rotation) * (invRoot * capeBones[c].rotation);
                }
        }

        readonly Transform[] capeBones = new Transform[6];
        readonly Quaternion[] capeRest = new Quaternion[6];
        /// <summary>True when the model has its own cape / scarf chains.</summary>
        public bool HasCape { get; private set; }

        /// <summary>Copies the rig's cape bones onto the model's chains (after HeroFigure swung them).</summary>
        public void RetargetCape()
        {
            if (!HasCape) return;
            Quaternion root = figure.rotation, invRoot = Quaternion.Inverse(root);
            for (int c = 0; c < 6; c++)
                capeBones[c].rotation = root * ((invRoot * driver[HeroFigureData.CapeR0 + c].rotation) * capeRest[c]);
        }

        // ---- Waving hand (round 33, owner: "they must wave properly at us"): the models' hands are sculpted fists (their finger
        // bones only crumple them), so the builder put a second hand into the mesh: our own open palm, fitted to the rig-right
        // fist, on bone "TH_OpenHand_R"; the fist itself is on "TH_Fist_R" (both children of the hand at rest). Opening = the
        // fist shrinks away and the palm grows in (a quick cartoon pop, both collapse into the wrist), and the hand turns about
        // its own axis so the palm faces where the figure looks (the glass). Figures without the bones keep their fists.

        sealed class Hand
        {
            public Transform hand, fist, open, relax;   // relax: the gently curled hand (optional, Blender heroes)
            public Vector3 fwd, palm;          // hand-local, at rest
        }

        Hand handR, handL;
        /// <summary>How open the rig's right / left hand is (0 = fist, 1 = open palm).</summary>
        public float OpenR, OpenL;
        /// <summary>0..1: how much an open right hand turns its palm toward where the figure faces (the wave).</summary>
        public float TwistR;
        /// <summary>0..1: how much an open left hand turns its palm in toward the thigh (relaxed by the side while waving).</summary>
        public float TwistL;
        /// <summary>0..1: share of the left hand's open state shown as the relaxed, gently curled hand instead of the flat palm.</summary>
        public float RelaxL;
        /// <summary>True when the model has the open-palm right hand.</summary>
        public bool HasOpenHand => handR != null;

        static Hand BuildHand(Transform hand, string side)
        {
            if (!hand) return null;
            Transform fist = null, open = null, relax = null;
            foreach (Transform c in hand)
            {
                if (c.name.StartsWith("TH_Fist") || c.name.Contains(":TH_Fist")) fist = c;
                else if (c.name.StartsWith("TH_OpenHand") || c.name.Contains(":TH_OpenHand")) open = c;
                else if (c.name.Contains("TH_RelaxHand")) relax = c;
            }
            if (!fist || !open) return null;
            Vector3 knuckles = Vector3.zero, curl = Vector3.zero;
            int nk = 0;
            foreach (Transform f in hand)
            {
                if (f.name.StartsWith("TH_") || f.name.Contains(":TH_") || f.name.Contains("Thumb")) continue;
                Transform tip = f;
                while (tip.childCount > 0) tip = tip.GetChild(0);
                knuckles += f.position; curl += tip.position - f.position; nk++;
            }
            if (nk == 0) return null;
            Vector3 fwd = (knuckles / nk - hand.position).normalized;
            Vector3 palm = Vector3.ProjectOnPlane(curl, fwd);
            if (palm.sqrMagnitude < 1e-10f) return null;
            var h = new Hand { hand = hand, fist = fist, open = open, relax = relax };
            if (relax) relax.localScale = Vector3.zero;
            h.fwd = hand.InverseTransformDirection(fwd);
            h.palm = hand.InverseTransformDirection(palm.normalized);
            open.localScale = Vector3.zero;
            return h;
        }

        void OpenHand(Hand h, float amount, float twist, Vector3 want, float relaxed = 0f)
        {
            if (h == null) return;
            // fist out over the first half, palm in over the second (eased)
            float f = Mathf.Clamp01(1f - amount * 2f), o = Mathf.Clamp01(amount * 2f - 1f);
            f = f * f * (3f - 2f * f); o = o * o * (3f - 2f * o);
            h.fist.localScale = Vector3.one * f;
            if (h.relax)
            {
                // the open share is split between the flat waving palm and the relaxed, gently curled hand
                h.open.localScale = Vector3.one * (o * (1f - relaxed));
                h.relax.localScale = Vector3.one * (o * relaxed);
            }
            else h.open.localScale = Vector3.one * o;
            if (amount <= 0.001f || twist <= 0.001f) return;
            amount *= twist;
            Transform hand = h.hand;
            Vector3 fwd = hand.TransformDirection(h.fwd);
            Vector3 palmNow = Vector3.ProjectOnPlane(hand.TransformDirection(h.palm), fwd);
            Vector3 palmWant = Vector3.ProjectOnPlane(want, fwd);
            if (palmNow.sqrMagnitude > 1e-8f && palmWant.sqrMagnitude > 1e-8f)
            {
                float ang = Vector3.SignedAngle(palmNow, palmWant, fwd);
                hand.rotation = Quaternion.AngleAxis(ang * amount, fwd) * hand.rotation;
            }
        }

        /// <summary>The outline's pixel cap needs the figure height in world meters.</summary>
        public void SetFigureScale(float scale)
        {
            Vector4 misc = Entry.material.GetVector(MiscId);
            misc.w = Entry.height * scale;
            block.SetVector(MiscId, misc);
            Renderer.SetPropertyBlock(block);
        }

        /// <summary>Copies the rig's pose onto the Tripo bones (after the rig's Apply).</summary>
        public void Retarget()
        {
            Quaternion root = figure.rotation, invRoot = Quaternion.Inverse(root);
            for (int i = 0; i < Mapped; i++)
            {
                Transform t = Bones[i];
                if (!t) continue;
                t.rotation = root * ((invRoot * driver[i].rotation) * deltaRest[i]);
                if (axis[i].sqrMagnitude > 0.5f && IsLimb(i))
                {
                    Vector3 want = driver[i + 1].position - driver[i].position;
                    Vector3 now = t.TransformDirection(axis[i]);
                    if (want.sqrMagnitude > 1e-10f) t.rotation = Quaternion.FromToRotation(now, want) * t.rotation;
                }
            }
            OpenHand(handR, OpenR, TwistR, figure.forward);
            OpenHand(handL, OpenL, TwistL, figure.right, RelaxL);  // the rig-left palm in, toward the body (+x)
        }

        static bool IsLimb(int i) =>
            i == HeroFigureData.UpperArmR || i == HeroFigureData.ForeArmR || i == HeroFigureData.UpperArmL || i == HeroFigureData.ForeArmL ||
            i == HeroFigureData.ThighR || i == HeroFigureData.ShinR || i == HeroFigureData.ThighL || i == HeroFigureData.ShinL;
    }
}
