using System.Collections;
using System.Collections.Generic;
using TidyHero.Tidy;
using UnityEngine;
using UnityEngine.AI;

namespace TidyHero.Upgrades
{
    /// <summary>
    /// The runtime floor navmesh (Freckles walks on it). The walkable floor is baked once at runtime (core AI module, no
    /// package) from the static colliders inside the rooms; items and the player are left out. The name is historical:
    /// it used to draw Super Vision Lv 3's dotted floor trail, which the owner removed (Super Vision only shows the glow
    /// of the item's spot now).
    /// </summary>
    public class VisionTrail : MonoBehaviour
    {
        Transform player;
        TidyProgressTracker tracker;

        /// <summary>The runtime floor navmesh exists (shared with Freckles).</summary>
        public bool Baked => baked;

        /// <summary>Starts the one-time floor bake if nobody asked for it yet.</summary>
        public void EnsureBaked()
        {
            if (!baked && !baking) StartCoroutine(Bake());
        }

        NavMeshDataInstance navInstance;
        NavMeshData navData;
        bool baked, baking;

        public void Init(Transform player, TidyProgressTracker tracker)
        {
            this.player = player;
            this.tracker = tracker;
        }

        void OnDestroy()
        {
            if (navInstance.valid) navInstance.Remove();
        }

        /// <summary>Bakes the floor's walkable area from static colliders inside the rooms (once, async).</summary>
        IEnumerator Bake()
        {
            baking = true;
            Bounds area = default;
            bool any = false;
            if (tracker)
                foreach (RoomZone r in tracker.Rooms)
                {
                    if (!r) continue;
                    if (!any) { area = r.Bounds; any = true; } else area.Encapsulate(r.Bounds);
                }
            if (!any) area = new Bounds(player ? player.position : Vector3.zero, new Vector3(80f, 10f, 80f));
            area.Expand(new Vector3(6f, 4f, 6f));

            int mask = ~((1 << ItemPhysics.ItemLayer) | (1 << ItemPhysics.PlayerLayer) | (1 << 31));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(area, mask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            // Moving things (elevator cab, drawers, held items) don't belong in a one-time bake.
            sources.RemoveAll(s => s.component && s.component.GetComponentInParent<Rigidbody>() is Rigidbody rb && !rb.isKinematic);
            // The blast door opens by itself for whoever walks the path: its shut leaves are no wall.
            sources.RemoveAll(s => s.component && s.component.GetComponentInParent<Rigidbody>() is Rigidbody rb && rb.GetComponentInParent<TidyHero.Environment.BlastDoor>());

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.3f;
            settings.agentHeight = 1.6f;
            settings.agentClimb = 0.3f;
            settings.agentSlope = 30f;
            navData = new NavMeshData(settings.agentTypeID);
            navInstance = NavMesh.AddNavMeshData(navData);
            float t0 = Time.realtimeSinceStartup;
            AsyncOperation op = NavMeshBuilder.UpdateNavMeshDataAsync(navData, settings, sources, area);
            while (!op.isDone) yield return null;
            baked = true;
            baking = false;
            Debug.Log($"[TidyHero] Floor navmesh baked from {sources.Count} colliders in {Time.realtimeSinceStartup - t0:0.0} s");
        }
    }
}
