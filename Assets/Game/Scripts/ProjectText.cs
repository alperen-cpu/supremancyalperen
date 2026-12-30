using Game.Rules;

namespace Game
{
    /// <summary>Names and pictures of the great works.</summary>
    public static class ProjectText
    {
        static readonly string[] Names = { "Nükleer santral", "Mega liman", "Uzay üssü" };
        static readonly string[] Orders = { "NÜKLEER SANTRALİ KUR", "MEGA LİMANI KUR", "UZAY ÜSSÜNÜ KUR" };

        public static string Name(Project k) => Names[(int)k];
        public static string Order(Project k) => Orders[(int)k];
        /// <summary>What it brings besides the points.</summary>
        public static string Gain(Project k) => k == Project.Space ? "Uydu bütün orduları gösterir" : $"Gelir +%{Balance.ProjectGain * 100:0}" + (k == Project.Port ? " · kıyı şehrine" : "");

        /// <summary>Its picture in the towns, see Tools/Art/proje.py.</summary>
        public static string Picture(Project k, bool built) => k == Project.Reactor ? "proje-santral" : k == Project.Port ? "proje-liman" : built ? "proje-uzay2" : "proje-uzay1";

        /// <summary>Share of the work that is done.</summary>
        public static float Share(World w, int country)
        {
            var now = w.ProjectOf(country);
            return now.Active ? UnityEngine.Mathf.Clamp01((float)((w.Time - now.start) / (now.end - now.start))) : 0;
        }

        public static string Left(World w, int country) => System.Math.Ceiling(System.Math.Max(0, w.ProjectOf(country).end - w.Time) / World.Hour - 1e-6).ToString("0") + " sa";
    }
}
