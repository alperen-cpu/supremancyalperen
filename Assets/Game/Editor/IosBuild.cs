using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace Game.Editor
{
    /// <summary>Writes the Xcode project that GitHub signs and sends to TestFlight. Run by Tools/ios.sh in a copy of the project.</summary>
    public static class IosBuild
    {
        const string Name = "Dünya Savaşı";

        /// <summary>unity -batchmode -buildTarget iOS -executeMethod Game.Editor.IosBuild.Export -cikti klasör -derleme sayı</summary>
        public static void Export()
        {
            // The name also decides where the Editor keeps saved matches, so it only changes in the copy.
            PlayerSettings.productName = Name;
            PlayerSettings.iOS.buildNumber = Argument("-derleme");
            var scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = Argument("-cikti"), target = BuildTarget.iOS });
            Debug.Log($"iOS: {report.summary.result}, {report.summary.totalErrors} hata, {report.summary.totalSize / 1048576} MB");
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        static string Argument(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : throw new ArgumentException(name + " eksik");
        }

#if UNITY_IOS
        [PostProcessBuild]
        static void Finish(BuildTarget target, string folder)
        {
            string path = Path.Combine(folder, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(path);
            // The game encrypts nothing, so Apple need not ask at every upload.
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.root.SetString("CFBundleDisplayName", Name);
            plist.root.SetString("CFBundleDevelopmentRegion", "tr");
            plist.WriteToFile(path);

            // Apple's sign-in sheet. Its permission comes with the provisioning profile, see testflight.yml.
            string projectPath = PBXProject.GetPBXProjectPath(folder);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "AuthenticationServices.framework", false);
            project.WriteToFile(projectPath);
        }
#endif
    }
}
