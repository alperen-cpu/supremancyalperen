using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Sends short summaries of matches against computers to the server, while they are played and at the end. What cannot be sent now waits in files.
    /// There is nothing in them about the player or the device, and the connection is one of its own, on which the game never says who is playing.
    /// The privacy text of the game has to mention it.
    /// </summary>
    public static class MatchReports
    {
        const int MostWaiting = 20, Patience = 10000;

        static bool sending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => sending = false;

        static string Folder => Path.Combine(Application.persistentDataPath, "ozet");

        public static void Add(MatchReport report)
        {
            if (report == null) return;
            try
            {
                Directory.CreateDirectory(Folder);
                // By its number, so that the end of a match replaces what was written when the player fell.
                string going = Path.Combine(Folder, report.id + "-suren.json");
                File.WriteAllText(report.going ? going : Path.Combine(Folder, report.id + ".json"), JsonUtility.ToJson(report));
                // The end says all that was told on the way.
                if (!report.going) File.Delete(going);
                var files = Waiting();
                for (int i = 0; i < files.Length - MostWaiting; i++) File.Delete(files[i]);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Maç özeti yazılamadı: " + e.Message);
            }
            Send();
        }

        /// <summary>The oldest first.</summary>
        static string[] Waiting()
        {
            if (!Directory.Exists(Folder)) return Array.Empty<string>();
            var files = Directory.GetFiles(Folder, "*.json");
            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)));
            return files;
        }

        /// <summary>Tries once; what stays behind goes with the next one or when the game is opened again.</summary>
        public static async void Send()
        {
            if (sending) return;
#if UNITY_EDITOR
            // Matches tried out while making the game would spoil the figures.
            if (!Online.Local) return;
#endif
            sending = true;
            try
            {
                string server = Online.Server;
                int misses = 0;
                foreach (string path in Waiting())
                {
                    if (misses > 1) break;
                    string text = File.ReadAllText(path);
                    if (!await Task.Run(() => Deliver(server, text)))
                    {
                        misses++;
                        continue;
                    }
                    // A newer one may have been written meanwhile.
                    if (File.Exists(path) && File.ReadAllText(path) == text) File.Delete(path);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Maç özeti gönderilemedi: " + e.Message);
            }
            finally
            {
                sending = false;
            }
        }

        static async Task<bool> Deliver(string server, string report)
        {
            using var patience = new CancellationTokenSource(Patience);
            using var socket = new ClientWebSocket();
            try
            {
                await socket.ConnectAsync(new Uri(server), patience.Token).ConfigureAwait(false);
                await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(Wire.Summary + " " + report)), WebSocketMessageType.Text, true, patience.Token).ConfigureAwait(false);
                var answer = new byte[1024];
                var got = await socket.ReceiveAsync(new ArraySegment<byte>(answer), patience.Token).ConfigureAwait(false);
                return got.MessageType == WebSocketMessageType.Text && Encoding.UTF8.GetString(answer, 0, got.Count).StartsWith(Wire.Kept, StringComparison.Ordinal);
            }
            catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException)
            {
                return false;
            }
            finally
            {
                socket.Abort();
            }
        }
    }
}
