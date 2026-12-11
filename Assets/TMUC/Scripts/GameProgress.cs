using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TMUC
{
    // Checkpoints are saved on room entry. Returning to a checkpoint resets that room's objects.
    public static class GameProgress
    {
        [Serializable] public class SaveData
        {
            public int version = 1;
            public string checkpoint = "Corridor_00_Intro";
            public List<string> recoveredRooms = new List<string>();
            public bool finished;
            public string ending;
        }
        public static SaveData Current { get; private set; } = new SaveData();
        public static bool SaveEnabled = true;
        public static string SavePathOverride;
        public static readonly string[] Scenes = { "Corridor_00_Intro", "PoolHall_L1", "Corridor_01_Clean", "PoolHall_L2", "Corridor_02_Damp", "PoolHall_L3", "Corridor_03_Overgrown", "Ending_Closed", "Ending_Bloom" };
        public static string PathOnDisk => SavePathOverride ?? Path.Combine(Application.persistentDataPath, "tmuc_checkpoint_v1.json");
        public static int RecoveredCount => Current.recoveredRooms.Count;
        public static bool HasCheckpoint => ReadSave() != null;
        public static bool IsGameScene(string name) => Array.IndexOf(Scenes, name) >= 0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Current = new SaveData(); SaveEnabled = true; SavePathOverride = null; }
        static SaveData ReadSave()
        {
            if (!SaveEnabled || !File.Exists(PathOnDisk)) return null;
            try
            {
                var save = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathOnDisk));
                if (save == null || save.version != 1 || save.finished || !IsGameScene(save.checkpoint)) return null;
                save.recoveredRooms ??= new List<string>();
                save.recoveredRooms.RemoveAll(s => s != "PoolHall_L1" && s != "PoolHall_L2" && s != "PoolHall_L3");
                save.recoveredRooms = new List<string>(new HashSet<string>(save.recoveredRooms));
                return save;
            }
            catch (Exception e) { Debug.LogWarning("[TMUC] Checkpoint could not be read: " + e.Message); return null; }
        }
        public static bool Continue()
        {
            var save = ReadSave(); if (save == null) return false; Current = save; return true;
        }
        public static void NewGame() { Current = new SaveData(); Save(); }
        public static void RecordRoom(string room, bool recovered)
        {
            if (recovered && !Current.recoveredRooms.Contains(room) && (room == "PoolHall_L1" || room == "PoolHall_L2" || room == "PoolHall_L3")) Current.recoveredRooms.Add(room);
        }
        public static void Checkpoint(string scene)
        {
            if (!IsGameScene(scene)) return;
            Current.checkpoint = scene;
            Current.finished = scene.StartsWith("Ending_");
            if (Current.finished) Current.ending = scene;
            Save();
        }
        static void Save()
        {
            if (!SaveEnabled) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PathOnDisk));
                string temporary = PathOnDisk + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(Current, true));
                if (File.Exists(PathOnDisk)) File.Replace(temporary, PathOnDisk, PathOnDisk + ".bak");
                else File.Move(temporary, PathOnDisk);
            }
            catch (Exception e) { Debug.LogWarning("[TMUC] Could not save checkpoint: " + e.Message); }
        }
    }
}
