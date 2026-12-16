using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace TidyHero.EditorTools
{
    /// <summary>
    /// Creates the Audio Mixer asset (Master → Music, SFX, Ambience) with each group's volume exposed
    /// as MusicVol / SFXVol / AmbienceVol. Unity has no public API for this, so it uses the editor's
    /// own (internal) AudioMixerController through reflection. If the asset already exists it is kept.
    /// </summary>
    public static class MixerMaker
    {
        public static readonly string[] Groups = { "Music", "SFX", "Ambience" };

        public static AudioMixer Ensure(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
            if (existing != null && existing.FindMatchingGroups("Ambience").Length > 0) return existing;
            if (existing != null) AssetDatabase.DeleteAsset(path);

            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var asm = typeof(Editor).Assembly;
            var ctlType = asm.GetType("UnityEditor.Audio.AudioMixerController");
            var groupType = asm.GetType("UnityEditor.Audio.AudioMixerGroupController");
            var pathType = asm.GetType("UnityEditor.Audio.AudioGroupParameterPath");
            if (ctlType == null || groupType == null || pathType == null)
                throw new Exception("Audio mixer editor types not found in this Unity version.");

            var create = ctlType.GetMethod("CreateMixerControllerAtPath", F);
            object ctl = create.Invoke(null, new object[] { path });
            object master = ctlType.GetProperty("masterGroup", F).GetValue(ctl);

            var createGroup = ctlType.GetMethod("CreateNewGroup", F);
            var addChild = ctlType.GetMethod("AddChildToParent", F);
            var addToView = ctlType.GetMethod("AddGroupToCurrentView", F);
            var getVolGuid = groupType.GetMethod("GetGUIDForVolume", F);
            var addExposed = ctlType.GetMethod("AddExposedParameter", F);
            var exposedProp = ctlType.GetProperty("exposedParameters", F);

            foreach (var name in Groups)
            {
                object g = createGroup.Invoke(ctl, new object[] { name, false });
                addChild.Invoke(ctl, new[] { g, master });
                try { addToView?.Invoke(ctl, new[] { g }); } catch (TargetInvocationException) { } // new mixers have no view yet: the Mixer window makes one

                object guid = getVolGuid.Invoke(g, null);
                object paramPath = Activator.CreateInstance(pathType, g, guid);
                addExposed.Invoke(ctl, new[] { paramPath });

                // The new exposed parameter gets a default name: rename the one with this GUID.
                var arr = (Array)exposedProp.GetValue(ctl);
                for (int i = 0; i < arr.Length; i++)
                {
                    object e = arr.GetValue(i);
                    var guidField = e.GetType().GetField("guid", F);
                    var nameField = e.GetType().GetField("name", F);
                    if (guidField.GetValue(e).Equals(guid))
                    {
                        nameField.SetValue(e, name + "Vol");
                        arr.SetValue(e, i);
                    }
                }
                exposedProp.SetValue(ctl, arr);
            }

            // One "View" that shows every group in the Audio Mixer window.
            try
            {
                var viewType = asm.GetType("UnityEditor.Audio.MixerGroupView");
                var viewsProp = ctlType.GetProperty("views", F);
                var guidsField = viewType.GetField("guids", F);
                var idProp = groupType.GetProperty("groupID", F);
                var ids = new System.Collections.Generic.List<object>();
                foreach (var g in (System.Collections.IEnumerable)ctlType.GetMethod("GetAllAudioGroupsSlow", F).Invoke(ctl, null))
                    ids.Add(idProp.GetValue(g));
                var guids = Array.CreateInstance(guidsField.FieldType.GetElementType(), ids.Count);
                for (int i = 0; i < ids.Count; i++) guids.SetValue(ids[i], i);
                object view = Activator.CreateInstance(viewType);
                guidsField.SetValue(view, guids);
                viewType.GetField("name", F).SetValue(view, "View");
                var views = Array.CreateInstance(viewType, 1);
                views.SetValue(view, 0);
                viewsProp.SetValue(ctl, views);
            }
            catch (Exception e) { Debug.LogWarning("[TidyHero] Could not add the mixer view: " + e.Message); }

            EditorUtility.SetDirty((UnityEngine.Object)ctl);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
            Debug.Log("[TidyHero] Audio Mixer created: " + path);
            return mixer;
        }
    }
}
