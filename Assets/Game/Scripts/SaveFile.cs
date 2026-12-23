using System;
using System.IO;
using UnityEngine;

namespace Game
{
    /// <summary>The one running match on this device.</summary>
    public static class SaveFile
    {
        static string Path => System.IO.Path.Combine(Application.persistentDataPath, "mac.kayit");

        /// <summary>Null when there is none or it cannot be read.</summary>
        public static byte[] Read()
        {
            try
            {
                return File.Exists(Path) ? File.ReadAllBytes(Path) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Kayıt okunamadı: " + e.Message);
                return null;
            }
        }

        public static void Write(byte[] data)
        {
            try
            {
                // Written next to the old one first: if the phone dies halfway the old match is still there.
                string fresh = Path + ".yeni";
                File.WriteAllBytes(fresh, data);
                if (File.Exists(Path)) File.Replace(fresh, Path, null);
                else File.Move(fresh, Path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Maç kaydedilemedi: " + e.Message);
            }
        }

        public static void Delete()
        {
            try
            {
                File.Delete(Path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Kayıt silinemedi: " + e.Message);
            }
        }
    }
}
