using System;
using UnityEngine;

namespace TidyHero.World
{
    /// <summary>
    /// Which skinned figure a <see cref="HeroFigure"/> wears over its pose rig: none = the built body; Villain = the owner's
    /// Tripo model "Dreadcrown"; every other kind is one of our heroes modelled in Blender by code
    /// (<c>Modeling/Blender/heroes/</c>): Brightbolt (Hero), Solvane (Caped) and the five team heroes.
    /// </summary>
    public enum TripoKind { None = 0, Hero = 1, Villain = 2, Caped = 3, Ember = 4, Tide = 5, Grove = 6, Spark = 7, Team = 8 }

    /// <summary>
    /// The skinned hero / villain figures baked by the Editor menu TidyHero → Build Tripo Figures
    /// (<c>Editor/TripoFigureBuilder.cs</c>): the Tripo villain Dreadcrown (FBX + albedo) and the seven Blender heroes
    /// (<c>Models/Characters/Heroes/*.glb.bytes</c> + palette PNG). Per figure: its whole transform hierarchy (names,
    /// parents, rest TRS), one skinned mesh (smoothed outline normals in the tangents) and a
    /// <c>Shaders/TripoFigure.shader</c> material. The runtime (<see cref="TripoSkin"/>) rebuilds the hierarchy under a
    /// <see cref="HeroFigure"/> and drives the Mixamo-named bones from the figure's 23-bone pose rig.
    /// Never edited by hand.
    /// </summary>
    public class TripoFigureData : ScriptableObject
    {
        public const string ResourcePath = "HeroFigures/TripoFigures";

        [Serializable]
        public class Entry
        {
            public TripoKind kind;
            public string displayName;
            public Mesh mesh;
            public Material material;
            public string[] names;
            public int[] parents;            // -1 = child of the model root
            public Vector3[] localPos;
            public Quaternion[] localRot;
            public Vector3[] localScale;
            public int rendererNode;         // the node that carries the SkinnedMeshRenderer
            public int[] bones;              // SkinnedMeshRenderer.bones as node indices
            public int rootBone;
            public float restMinY, restHeight;
            public Vector3 restHips;         // hips position in model-root space at rest
            [Tooltip("Height the figure is shown at (before the HeroFigure scale), m.")]
            public float height = 1.85f;
        }

        public Entry[] figures;

        public Entry Get(TripoKind kind)
        {
            if (figures == null) return null;
            foreach (Entry e in figures) if (e != null && e.kind == kind && e.mesh && e.material) return e;
            return null;
        }
    }
}
