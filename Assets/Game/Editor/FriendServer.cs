using System;
using System.Diagnostics;
using System.IO;
using Game;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>Runs the server for matches with friends on this computer, and calls a made-up friend to try them alone.</summary>
[InitializeOnLoad]
public static class FriendServer
{
    const string Menu = "Dünya Savaşı/", ServerKey = "arkadas.sunucu", FriendKey = "arkadas.deneme";

    static string Dotnet => Path.Combine(EditorApplication.applicationContentsPath, "DotNetSdk", Application.platform == RuntimePlatform.WindowsEditor ? "dotnet.exe" : "dotnet");
    static string Out => Path.GetFullPath("Library/Sunucu");
    static string Program => Path.Combine(Out, "sunucu.dll");

    static FriendServer() => EditorApplication.quitting += Close;

    static Process Run(string arguments, bool wait)
    {
        var info = new ProcessStartInfo(Dotnet, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = wait };
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["SAVAS_SUNUCU"] = Online.Server;
        info.Environment["SAVAS_KLASOR"] = Path.GetFullPath("Library/SunucuKayit");
        // There is no signing in with Apple in the Editor.
        info.Environment["SAVAS_HESAP"] = "0";
        return Process.Start(info);
    }

    static Process Living(string key)
    {
        int id = SessionState.GetInt(key, 0);
        if (id == 0) return null;
        try
        {
            var process = Process.GetProcessById(id);
            // Another program may have the same number by now.
            return !process.HasExited && process.ProcessName.StartsWith("dotnet") ? process : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    [MenuItem(Menu + "Arkadaş sunucusunu aç", priority = 1)]
    public static void Open()
    {
        Close();
        EditorUtility.DisplayProgressBar("Arkadaş sunucusu", "Hazırlanıyor…", .5f);
        try
        {
            using var build = Run($"build Server -c Release -v q -nologo -o \"{Out}\" -p:BaseIntermediateOutputPath=\"{Path.GetFullPath("Library/SunucuAra")}/\"", true);
            string text = build.StandardOutput.ReadToEnd();
            build.WaitForExit();
            if (build.ExitCode != 0)
            {
                Debug.LogError("Arkadaş sunucusu hazırlanamadı:\n" + text);
                return;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        using var server = Run($"\"{Program}\"", false);
        SessionState.SetInt(ServerKey, server.Id);
        Debug.Log("Arkadaş sunucusu açık. Oyunu başlatıp ARKADAŞLARLA OYNA'ya bas.");
    }

    [MenuItem(Menu + "Odama deneme arkadaşı çağır", priority = 2)]
    public static void Call()
    {
        if (Online.Lobby == null)
        {
            Debug.LogWarning("Önce oyunda bir oda kur.");
            return;
        }
        using var friend = Run($"\"{Program}\" arkadas {Online.Lobby.code} Deniz", false);
        SessionState.SetInt(FriendKey, friend.Id);
    }

    [MenuItem(Menu + "Odama deneme arkadaşı çağır", true)]
    static bool CanCall() => Application.isPlaying && File.Exists(Program);

    [MenuItem(Menu + "Arkadaş sunucusunu kapat", priority = 3)]
    public static void Close()
    {
        foreach (string key in new[] { FriendKey, ServerKey })
        {
            using var process = Living(key);
            SessionState.EraseInt(key);
            if (process == null) continue;
            process.Kill();
            process.WaitForExit(3000);
        }
    }

    [MenuItem(Menu + "Arkadaş sunucusunu kapat", true)]
    static bool CanClose() => Living(ServerKey) != null;
}
