using System;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Game.Rules
{
    /// <summary>A saved match somewhere on the net. Every write gives the file a new mark.</summary>
    public interface ICloudFile
    {
        /// <summary>The mark of the file, or null when there is none.</summary>
        Task<string> Look();
        Task<byte[]> Load();
        /// <summary>Writes only if the file still carries <paramref name="mark"/> and returns the new mark; null when it does not.</summary>
        Task<string> Save(byte[] data, string mark);
    }

    /// <summary>What this device remembers between two starts of the game.</summary>
    public interface ICloudNotes
    {
        /// <summary>Mark of the file when it last equalled the match on this device.</summary>
        string Mark { get; set; }
        /// <summary>The match that was equal then.</summary>
        string Synced { get; set; }
        /// <summary>A match on its way up, in case the answer never arrived.</summary>
        string Pending { get; set; }
    }

    public enum SyncOutcome
    {
        /// <summary>Both sides hold the same match.</summary>
        Same,
        /// <summary>The match of this device went up.</summary>
        Uploaded,
        /// <summary>The match of the cloud belongs on this device; hand it to <see cref="CloudSync.Take"/>.</summary>
        Restore,
        /// <summary>Both have gone on since they were last equal: the player decides.</summary>
        Ask,
        /// <summary>The cloud holds a match that this version of the game cannot read. It is left alone.</summary>
        Unreadable
    }

    /// <summary>Keeps the match on this device and the one in the cloud equal and never throws progress away without asking.</summary>
    public sealed class CloudSync
    {
        readonly ICloudFile file;
        readonly ICloudNotes notes;
        readonly Func<byte[], bool> readable;
        string seen;

        public CloudSync(ICloudFile file, ICloudNotes notes, Func<byte[], bool> readable) => (this.file, this.notes, this.readable) = (file, notes, readable);

        /// <summary>The cloud's match after <see cref="SyncOutcome.Restore"/> or <see cref="SyncOutcome.Ask"/>.</summary>
        public byte[] Cloud { get; private set; }

        public async Task<SyncOutcome> Run(byte[] local)
        {
            // A second round when another device wrote in between.
            for (int round = 0; round < 3; round++)
            {
                Cloud = null;
                seen = await file.Look();
                string mine = local == null ? null : Sum(local);
                if (seen != null && (seen != notes.Mark || local == null))
                {
                    var data = await file.Load();
                    string sum = Sum(data);
                    if (local != null && (sum == mine || sum == notes.Synced || sum == notes.Pending)) Agree(seen, sum);
                    else if (!readable(data)) return SyncOutcome.Unreadable;
                    else
                    {
                        Cloud = data;
                        return local == null || mine == notes.Synced ? SyncOutcome.Restore : SyncOutcome.Ask;
                    }
                }
                if (local == null || seen != null && mine == notes.Synced) return SyncOutcome.Same;
                if (await Upload(local, mine)) return SyncOutcome.Uploaded;
            }
            throw new InvalidOperationException("Bulut kaydı sürekli değişiyor");
        }

        /// <summary>The player keeps the match of this device; the one just shown is replaced. False when the cloud changed meanwhile.</summary>
        public Task<bool> Keep(byte[] local) => Upload(local, Sum(local));

        /// <summary>The cloud's match is now the one on this device.</summary>
        public byte[] Take()
        {
            Agree(seen, Sum(Cloud));
            return Cloud;
        }

        async Task<bool> Upload(byte[] local, string sum)
        {
            notes.Pending = sum;
            string mark = await file.Save(local, seen);
            if (mark == null) return false;
            Agree(mark, sum);
            return true;
        }

        void Agree(string mark, string sum) => (notes.Mark, notes.Synced, notes.Pending) = (mark, sum, "");

        static string Sum(byte[] data)
        {
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(data));
        }
    }
}
