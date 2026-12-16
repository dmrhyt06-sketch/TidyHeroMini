using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Tool-pegboard "shadow slots" of a lab display fixture: every empty slot shows a painted flat silhouette of its own
    /// variant on the back plate (or the riser behind it), so a player holding an item sees exactly where it goes. Built by
    /// BlockoutBuilder (RackMarkers): one quad per slot in fixture-local space, UVs into one shared atlas
    /// (Generated/Textures/RackMarkers/ShadowSlots.png) and one shared transparent material. The mesh is made here at
    /// load and only its index list changes, on <see cref="DisplayFixture.SlotsChanged"/> (snap finished, save restore,
    /// F10): a slot's silhouette is hidden while an item has settled in it and comes back if the slot is ever empty again.
    /// No Update.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class RackShadowSlots : MonoBehaviour
    {
        [SerializeField] DisplayFixture fixture;
        [Tooltip("4 corners per slot (bottom-left, bottom-right, top-right, top-left), in this object's local space.")]
        [SerializeField] Vector3[] corners = Array.Empty<Vector3>();
        [Tooltip("Atlas rect per slot: uMin, vMin, uMax, vMax.")]
        [SerializeField] Vector4[] uvRects = Array.Empty<Vector4>();

        Mesh mesh;
        readonly List<int> indices = new(25 * 6);
        int shownMask = -1;

        public int SlotCount => uvRects.Length;
        /// <summary>Silhouettes drawn right now (test hook).</summary>
        public int ShownCount { get; private set; }

        void Awake()
        {
            int n = Mathf.Min(uvRects.Length, corners.Length / 4);
            var verts = new Vector3[n * 4];
            var uvs = new Vector2[n * 4];
            var normals = new Vector3[n * 4];
            for (int i = 0; i < n; i++)
            {
                Vector4 r = uvRects[i];
                for (int k = 0; k < 4; k++) { verts[i * 4 + k] = corners[i * 4 + k]; normals[i * 4 + k] = Vector3.back; }
                uvs[i * 4] = new Vector2(r.x, r.y);
                uvs[i * 4 + 1] = new Vector2(r.z, r.y);
                uvs[i * 4 + 2] = new Vector2(r.z, r.w);
                uvs[i * 4 + 3] = new Vector2(r.x, r.w);
            }
            mesh = new Mesh { name = "Rack Shadow Slots" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            if (fixture) fixture.SlotsChanged += OnSlotsChanged;
            Refresh();
        }

        void Start() => Refresh();   // after the save restore of MessGenerator.Start (it raises SlotsChanged too)

        void OnDestroy()
        {
            if (fixture) fixture.SlotsChanged -= OnSlotsChanged;
            if (mesh) Destroy(mesh);
        }

        void OnSlotsChanged(DisplayFixture _) => Refresh();

        /// <summary>Shows the silhouette of every slot that holds no settled item. Rebuilds the index list only when it changed.</summary>
        public void Refresh()
        {
            if (!mesh) return;
            int n = Mathf.Min(uvRects.Length, corners.Length / 4);
            int mask = 0;
            for (int i = 0; i < n && i < 31; i++)
                if (!fixture || !fixture.IsSettled(i)) mask |= 1 << i;
            if (mask == shownMask) return;
            shownMask = mask;
            indices.Clear();
            int shown = 0;
            for (int i = 0; i < n && i < 31; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                int b = i * 4;
                indices.Add(b); indices.Add(b + 2); indices.Add(b + 1);
                indices.Add(b); indices.Add(b + 3); indices.Add(b + 2);
                shown++;
            }
            ShownCount = shown;
            mesh.SetTriangles(indices, 0, true);
        }
    }
}
