using System;
using System.Collections.Generic;
using System.IO;

namespace Game.Rules
{
    /// <summary>
    /// Writes or reads a match with the same code, so the two can never drift apart: every call returns what it was given
    /// while saving and what the file holds while loading.
    /// </summary>
    internal sealed class Archive
    {
        readonly BinaryWriter writer;
        readonly BinaryReader reader;

        /// <summary>Of the file being read or written.</summary>
        public int Version { get; }

        public Archive(BinaryWriter writer, int version) => (this.writer, Version) = (writer, version);
        public Archive(BinaryReader reader, int version) => (this.reader, Version) = (reader, version);

        public bool Loading => reader != null;

        public int Int(int value)
        {
            if (Loading) return reader.ReadInt32();
            writer.Write(value);
            return value;
        }

        public ulong Bits(ulong value)
        {
            if (Loading) return reader.ReadUInt64();
            writer.Write(value);
            return value;
        }

        public double Number(double value)
        {
            if (Loading) return reader.ReadDouble();
            writer.Write(value);
            return value;
        }

        public bool Flag(bool value)
        {
            if (Loading) return reader.ReadBoolean();
            writer.Write(value);
            return value;
        }

        public void All(int[] values) { for (int i = 0; i < values.Length; i++) values[i] = Int(values[i]); }
        public void All(double[] values) { for (int i = 0; i < values.Length; i++) values[i] = Number(values[i]); }
        public void All(bool[] values) { for (int i = 0; i < values.Length; i++) values[i] = Flag(values[i]); }

        public void All(int[,] values)
        {
            for (int i = 0; i < values.GetLength(0); i++)
                for (int k = 0; k < values.GetLength(1); k++) values[i, k] = Int(values[i, k]);
        }

        public void All(double[,] values)
        {
            for (int i = 0; i < values.GetLength(0); i++)
                for (int k = 0; k < values.GetLength(1); k++) values[i, k] = Number(values[i, k]);
        }

        /// <summary>A list of any length; <paramref name="item"/> gets the default value while loading.</summary>
        public void List<T>(List<T> list, Func<T, T> item)
        {
            int n = Int(list.Count);
            if (Loading)
            {
                list.Clear();
                for (int i = 0; i < n; i++) list.Add(item(default));
            }
            else foreach (var x in list) item(x);
        }
    }

    /// <summary>A whole match as bytes. A loaded match goes on exactly as the saved one would have.</summary>
    public static class Snapshot
    {
        /// <summary>Raise it whenever something is added to the file, and either read older files with <see cref="Archive.Version"/> or raise Oldest too.</summary>
        internal const int Version = 16;
        const int Oldest = 1;
        const int Magic = 0x33575753, HeaderSize = 5 * 4;

        public static byte[] Save(World world, Bots bots, int player, Difficulty difficulty)
        {
            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            writer.Write(Magic);
            writer.Write(Version);
            writer.Write(0);
            writer.Write(player);
            writer.Write((int)difficulty);
            var archive = new Archive(writer, Version);
            archive.Int(world.Fingerprint);
            world.Sync(archive);
            bots.Sync(archive);
            writer.Flush();
            var data = stream.ToArray();
            BitConverter.GetBytes(Sum(data)).CopyTo(data, 8);
            return data;
        }

        /// <summary>False when the bytes are damaged or come from another version of the game.</summary>
        public static bool Check(byte[] data, out int player, out Difficulty difficulty)
        {
            player = 0;
            difficulty = Difficulty.Normal;
            if (data == null || data.Length < HeaderSize + 4) return false;
            if (BitConverter.ToInt32(data, 0) != Magic || BitConverter.ToInt32(data, 4) < Oldest || BitConverter.ToInt32(data, 4) > Version || BitConverter.ToInt32(data, 8) != Sum(data)) return false;
            player = BitConverter.ToInt32(data, 12);
            difficulty = (Difficulty)BitConverter.ToInt32(data, 16);
            return true;
        }

        /// <summary>Whether the match was played on the map of this world.</summary>
        public static bool Fits(byte[] data, World world) => Fits(data, world.Fingerprint);
        internal static bool Fits(byte[] data, int fingerprint) => BitConverter.ToInt32(data, HeaderSize) == fingerprint;

        /// <summary>Puts a checked match into a new world and new bots made for the same map, player and difficulty.</summary>
        public static void Load(byte[] data, World world, Bots bots)
        {
            var archive = new Archive(new BinaryReader(new MemoryStream(data, HeaderSize + 4, data.Length - HeaderSize - 4)), BitConverter.ToInt32(data, 4));
            world.Sync(archive);
            bots.Sync(archive);
        }

        static int Sum(byte[] data)
        {
            uint sum = 2166136261;
            // The place of the sum itself is left out.
            for (int i = 0; i < data.Length; i++) if (i < 8 || i >= 12) sum = (sum ^ data[i]) * 16777619;
            return (int)sum;
        }
    }

    /// <summary>Random numbers whose state fits in a save, unlike those of <see cref="Random"/>.</summary>
    internal sealed class Dice
    {
        ulong state;

        public Dice(int seed) => state = (ulong)(uint)seed * 0x9E3779B97F4A7C15;

        public void Sync(Archive archive) => state = archive.Bits(state);

        ulong Roll()
        {
            ulong z = state += 0x9E3779B97F4A7C15;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }

        /// <summary>From 0 up to but not including 1.</summary>
        public double NextDouble() => (Roll() >> 11) * (1.0 / (1UL << 53));
        public int Next(int below) => (int)(NextDouble() * below);
        public int Next(int from, int below) => from + Next(below - from);
    }
}
