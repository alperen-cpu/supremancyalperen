using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A match that runs on the server, as this player may see it. Here only the clock runs; everything else is shown when the
    /// server says so.
    /// </summary>
    public class OnlineMatch
    {
        /// <summary>Real seconds the picture stays behind the server, so that a late message does not make it stumble.</summary>
        const double Behind = .3;

        public readonly World World;
        public readonly int Country, Room;
        /// <summary>Game seconds per real second.</summary>
        public readonly double Rate;
        readonly Queue<byte[]> views = new Queue<byte[]>();
        /// <summary>The latest moment the server has told about.</summary>
        double upTo;

        public OnlineMatch(World world, double rate, int country, int room)
        {
            World = world;
            Rate = rate;
            Country = country;
            Room = room;
            upTo = world.Time;
        }

        public static byte[] Unpack(string packed)
        {
            using var zip = new GZipStream(new MemoryStream(System.Convert.FromBase64String(packed)), CompressionMode.Decompress);
            var stream = new MemoryStream();
            zip.CopyTo(stream);
            return stream.ToArray();
        }

        /// <summary>After a gap the server shows everything once more.</summary>
        public void Resume(byte[] view)
        {
            views.Clear();
            upTo = World.MomentOf(view);
            Show(view);
        }

        public void Hear(RunData run)
        {
            var view = Unpack(run.view);
            views.Enqueue(view);
            upTo = System.Math.Max(upTo, World.MomentOf(view));
        }

        /// <param name="budget">Milliseconds of this picture it may take.</param>
        public void Advance(double seconds, double budget)
        {
            double left = (upTo - World.Time) / Rate;
            // Hurries when it has fallen behind and slows down a little when it comes too close.
            double pace = left > 3 ? double.MaxValue : left > Behind * 2.5 ? 1.25 : left < Behind ? .85 : 1;
            double to = pace == double.MaxValue ? upTo : System.Math.Min(upTo, World.Time + seconds * Rate * pace);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (views.Count > 0 && World.MomentOf(views.Peek()) <= to)
            {
                if (watch.Elapsed.TotalMilliseconds >= budget) return;
                var view = views.Dequeue();
                World.Follow(World.MomentOf(view));
                if (!Show(view)) return;
            }
            World.Follow(to);
        }

        bool Show(byte[] view)
        {
            try
            {
                World.Show(view);
                return true;
            }
            catch (System.Exception e) when (e is IOException or InvalidDataException)
            {
                Debug.LogWarning("Sunucunun gösterdiği anlaşılmadı, yeniden isteniyor: " + e.Message);
                views.Clear();
                Online.Again();
                return false;
            }
        }
    }
}
