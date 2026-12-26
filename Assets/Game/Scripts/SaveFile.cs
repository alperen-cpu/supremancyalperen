using System;
using System.IO;
using UnityEngine;

namespace Game
{
    /// <summary>The three matches against computers on this device. One of them is the current one.</summary>
    public static class SaveFile
    {
        public const int Slots = 3;
        const string SlotKey = "kayit.yuva", GoneKey = "kayit.silindi";

        // The first one has the name from when there was only one.
        static string PathOf(int slot) => Path.Combine(Application.persistentDataPath, slot == 0 ? "mac.kayit" : $"mac{slot + 1}.kayit");

        /// <summary>The match that was played last; new saves go there.</summary>
        public static int Slot
        {
            get
            {
                int slot = Mathf.Clamp(PlayerPrefs.GetInt(SlotKey), 0, Slots - 1);
                return Exists(slot) ? slot : Latest(slot);
            }
            set => PlayerPrefs.SetInt(SlotKey, value);
        }

        static int Latest(int otherwise)
        {
            int best = -1;
            for (int i = 0; i < Slots; i++) if (Exists(i) && (best < 0 || PlayedAt(i) > PlayedAt(best))) best = i;
            return best < 0 ? otherwise : best;
        }

        public static bool Exists(int slot) => File.Exists(PathOf(slot));
        public static DateTime PlayedAt(int slot) => File.GetLastWriteTime(PathOf(slot));

        /// <summary>A place for a new match, or -1.</summary>
        public static int Free()
        {
            for (int i = 0; i < Slots; i++) if (!Exists(i)) return i;
            return -1;
        }

        /// <summary>The player has deleted this match and the cloud does not know it yet.</summary>
        public static bool Deleted(int slot) => PlayerPrefs.HasKey(GoneKey + slot);
        public static void ForgetDeleted(int slot) => PlayerPrefs.DeleteKey(GoneKey + slot);

        /// <summary>Null when there is none or it cannot be read.</summary>
        public static byte[] Read(int slot)
        {
            try
            {
                return Exists(slot) ? File.ReadAllBytes(PathOf(slot)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Kayıt okunamadı: " + e.Message);
                return null;
            }
        }

        public static void Write(int slot, byte[] data)
        {
            try
            {
                // Written next to the old one first: if the phone dies halfway the old match is still there.
                string path = PathOf(slot), fresh = path + ".yeni";
                File.WriteAllBytes(fresh, data);
                if (File.Exists(path)) File.Replace(fresh, path, null);
                else File.Move(fresh, path);
                ForgetDeleted(slot);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Maç kaydedilemedi: " + e.Message);
            }
        }

        public static void Delete(int slot)
        {
            try
            {
                File.Delete(PathOf(slot));
                PlayerPrefs.SetInt(GoneKey + slot, 1);
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Kayıt silinemedi: " + e.Message);
            }
        }
    }
}
