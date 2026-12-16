using System.Collections.Generic;
using TidyHero.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TidyHero.EditorTools
{
    /// <summary>The automatic blast door between the armory and the training hall (models blast_door.scad) and the wall clocks.</summary>
    public static partial class BlockoutBuilder
    {
        /// <summary>Opening x -26..-20 in the wall z 15 (0.2 m thick): the leaves slide 3.24 m into the wall on both sides.</summary>
        static void BuildBlastDoor(Transform arch)
        {
            Transform root = Child(arch, "Otomatik Kapı");
            root.position = new Vector3(-23f, 0f, 15f);

            // Slot liner, floor track (armory steel) and the training side's surround; the armory side keeps arm_door_trim_6.
            GameObject frame = Furn("arm_blast_frame", root, root.position, collider: false);
            if (frame) ArmoryPaint(frame);
            GameObject trim = Furn("tr_blast_trim", root, root.position + new Vector3(0f, 0f, WallThickness * 0.5f - 0.001f), 180f);
            if (trim) TrainPaint(trim);

            // Leaves: west = armory left slab + training right slab (turned round), east the other two.
            Transform Leaf(string name, string arm, string tr, float side)
            {
                Transform leaf = Child(root, name);
                GameObject a = Furn(arm, leaf, root.position, 0f, collider: false, isStatic: false);
                if (a) ArmoryPaint(a);
                GameObject t = Furn(tr, leaf, root.position, 180f, collider: false, isStatic: false);
                if (t) TrainPaint(t);
                var box = leaf.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(side * 1.52f, 1.31f, 0f);
                box.size = new Vector3(3.06f, 2.64f, 0.19f);
                var body = leaf.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                return leaf;
            }
            Transform west = Leaf("Kanat Batı", "arm_blast_l", "tr_blast_r", -1f);
            Transform east = Leaf("Kanat Doğu", "arm_blast_r", "tr_blast_l", 1f);

            Object Ring(Transform leaf, string id, float yaw)
            {
                GameObject go = Furn(id, leaf, root.position + Vector3.up * 1.38f, yaw, collider: false, isStatic: false);
                if (!go) return null;
                if (yaw == 0f) ArmoryPaint(go); else TrainPaint(go);
                return go.transform;
            }
            Object[] rings =
            {
                Ring(west, "arm_blast_ring_l", 0f), Ring(east, "arm_blast_ring_r", 0f),
                Ring(east, "tr_blast_ring_l", 180f), Ring(west, "tr_blast_ring_r", 180f),
            };

            var lights = new List<Object>();
            foreach (Transform leaf in new[] { west, east })
                foreach (MeshRenderer mr in leaf.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.lightProbeUsage = LightProbeUsage.Off;
                    if (mr.name == "ledCyan") lights.Add(mr);
                }

            // Light runners on the light bars over the opening (armory bar face z 14.778, training bar face z 15.205).
            Material runner = EmissiveMat("Door_LightRunner", new Color(0.5f, 0.95f, 1f), new Color(0.42f, 1f, 1f) * 3f);
            var sweeps = new List<Object>();
            foreach (float z in new[] { -0.222f, 0.205f })
                foreach (float side in new[] { -1f, 1f })
                    sweeps.Add(NoShadows(Box("Işık Koşucusu", root, new Vector3(side * 0.5f, 2.65f, z), new Vector3(0.4f, 0.046f, 0.015f), runner, collider: false, isStatic: false)).transform);

            var door = root.gameObject.AddComponent<BlastDoor>();
            Wire(door, ("leafWest", west), ("leafEast", east), ("particleMaterial", M.particles));
            WireList(door, "rings", rings);
            WireList(door, "lights", lights.ToArray());
            WireList(door, "sweeps", sweeps.ToArray());
        }

        static void WireList(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void TrainPaint(GameObject go)
        {
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                Material paint = RoomDecorMaterial("training", mr.name);
                if (!paint) continue;
                // No hatching: this side is in shade all day, the lines covered the whole door.
                mr.sharedMaterials = new[] { paint };

            }
        }

        /// <summary>A wall clock with live hands (face model tr_clock / lb_clock, middle at 0.4 m; hands tr_clock_*).</summary>
        static GameObject LiveClock(Room r, Transform parent, string faceId, float x, float y, float z, float yaw)
        {
            GameObject face = Deco(r, parent, faceId, x, y, z, yaw, DecoKind.Wall);
            if (!face) return null;
            Transform Hand(string id)
            {
                // A pivot that carries the wall's yaw: the component turns the hand model under it.
                Transform pivot = Child(face.transform, id + "_pivot");
                pivot.SetPositionAndRotation(new Vector3(x, y + 0.4f, z), Quaternion.Euler(0f, yaw, 0f));
                GameObject go = Deco(r, pivot, id, x, y + 0.4f, z, yaw, DecoKind.Wall);
                foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>()) GameObjectUtility.SetStaticEditorFlags(mr.gameObject, 0);
                return go.transform;
            }
            var clock = face.AddComponent<WallClock>();
            Wire(clock, ("hour", Hand("tr_clock_hour")), ("minute", Hand("tr_clock_minute")), ("second", Hand("tr_clock_second")),
                 ("face", face.transform.Find("cream").GetComponent<MeshRenderer>()));
            return face;
        }
    }
}
