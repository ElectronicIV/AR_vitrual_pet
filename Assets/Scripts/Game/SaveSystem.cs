using System;
using System.Collections.Generic;
using System.IO;
using TetoPet.Simulation;
using UnityEngine;

namespace TetoPet.Game
{
    /// <summary>Everything saved to disk: the pet's state plus what the scene needs to rebuild it.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        [Tooltip("UTC time of the save, used to simulate the time the app was closed.")]
        public long savedUnixSeconds;
        public PetState pet = new PetState();
        [Tooltip("Crumb positions on the rug, in the rug's local space (x, z).")]
        public List<Vector2> crumbs = new List<Vector2>();
    }

    /// <summary>
    /// Saves one JSON file in <see cref="Application.persistentDataPath"/>.
    /// It writes a temporary file and then replaces the save, so a crash while writing never corrupts it.
    /// </summary>
    public static class SaveSystem
    {
        const string FileName = "teto.json";

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static long NowUnixSeconds => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static bool Exists => File.Exists(FilePath);

        public static SaveData Load()
        {
            if (!Exists) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (data == null || data.pet == null) return null;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Save file unreadable, starting over: {e.Message}");
                return null;
            }
        }

        public static void Save(SaveData data)
        {
            data.version = SaveData.CurrentVersion;
            data.savedUnixSeconds = NowUnixSeconds;
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data, prettyPrint: true));
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
            else File.Move(temp, FilePath);
        }

        public static void Delete()
        {
            if (Exists) File.Delete(FilePath);
        }
    }
}
