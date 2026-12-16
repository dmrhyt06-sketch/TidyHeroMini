using UnityEngine;

namespace TidyHero.Tidy
{
    /// <summary>
    /// Builds tidy items (and their ghost previews) from a definition's meshes and materials,
    /// so any catalog item can be spawned at runtime or by the editor scene builder.
    /// </summary>
    public static class ItemFactory
    {
        /// <summary>Just the visible parts (no physics). Pivot = the item's bottom-center.</summary>
        public static GameObject CreateVisual(TidyItemDefinition def, string name, Transform parent, Material overrideMaterial = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            if (def == null || !def.HasModel) return root;
            for (int i = 0; i < def.meshes.Length; i++)
            {
                if (!def.meshes[i]) continue;
                var part = new GameObject(def.meshes[i].name);
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = def.meshes[i];
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterial = overrideMaterial ? overrideMaterial
                    : (def.materials != null && i < def.materials.Length ? def.materials[i] : null);
            }
            return root;
        }

        /// <summary>A loose, grabbable item with one convex collider per part and a rigidbody, on the Item layer.</summary>
        public static TidyItem Create(TidyItemDefinition def, Vector3 position, Quaternion rotation, Transform parent)
        {
            GameObject go = CreateVisual(def, $"Item_{def.itemId}", parent);
            go.transform.SetPositionAndRotation(position, rotation);

            ItemPhysics.AddPartColliders(go, def.bounds, def.family);
            ItemPhysics.SetItemLayer(go);
            FloatingChunks.Attach(go, def); // animated parts move onto child renderers; colliders stay at rest
            GloopCritter.Attach(go, def);   // the goo critter inside the Gloop jar: rendering only, no collider
            GloopCritter.AddGlassShadow(go, def);   // clear glass parts (jars, flasks, test tubes) get a shadow-only copy
            ColorBlindAid.Register(go);             // patterned hero paint while the COLOUR-BLIND AID is on

            var body = go.AddComponent<Rigidbody>();
            Vector3 s = def.bounds.size;
            body.mass = Mathf.Clamp(s.x * s.y * s.z * 250f, 0.3f, 4f);
            body.interpolation = RigidbodyInterpolation.None; // only while held (see TidyItem)
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearDamping = 0.2f;
            body.angularDamping = 0.6f;

            var item = go.AddComponent<TidyItem>();
            item.Init(def);
            return item;
        }
    }
}
