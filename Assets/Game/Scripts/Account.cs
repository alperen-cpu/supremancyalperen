using System;
using System.Threading.Tasks;
using Game.Rules;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The player's account and the copies of their matches and medals in the cloud. Guests have none: until someone signs in no save leaves the device. Summaries of matches are another matter, see <see cref="MatchReports"/>.
    /// </summary>
    public static class Account
    {
        public enum State { Guest, Working, SignedIn }

        /// <summary>The saves as the cloud sees them. The scene behind it may be gone; then it does nothing.</summary>
        public interface ISaves
        {
            /// <summary>Null when there is none.</summary>
            byte[] Read(int slot);
            /// <summary>The cloud's match belongs here instead of <paramref name="old"/>. False when that one has gone on meanwhile.</summary>
            bool Take(int slot, byte[] old, byte[] data);
            /// <summary>Another device has deleted the match.</summary>
            bool Remove(int slot, byte[] old);
        }

        // The first save has the names from when there was only one.
        static string Numbered(string name, int slot) => slot == 0 ? name : name + (slot + 1);

        sealed class Notes : ICloudNotes
        {
            readonly string mark, synced, pending;
            public Notes(int slot) => (mark, synced, pending) = (Numbered("bulut.isaret", slot), Numbered("bulut.ayni", slot), Numbered("bulut.yolda", slot));
            public string Mark { get => PlayerPrefs.GetString(mark); set => PlayerPrefs.SetString(mark, value); }
            public string Synced { get => PlayerPrefs.GetString(synced); set => PlayerPrefs.SetString(synced, value); }
            public string Pending { get => PlayerPrefs.GetString(pending); set => PlayerPrefs.SetString(pending, value); }
            public void Clear() => Mark = Synced = Pending = "";
        }

        sealed class PlayerFile : ICloudFile
        {
            readonly string Key;
            public PlayerFile(string key) => Key = key;

            public async Task<string> Look()
            {
                foreach (var f in await CloudSaveService.Instance.Files.Player.ListAllAsync())
                    if (f.Key == Key) return f.WriteLock;
                return null;
            }

            public Task<byte[]> Load() => CloudSaveService.Instance.Files.Player.LoadBytesAsync(Key);

            public async Task<string> Save(byte[] data, string mark)
            {
                try
                {
                    await CloudSaveService.Instance.Files.Player.SaveAsync(Key, data, new SaveOptions { WriteLock = mark });
                }
                catch (CloudSaveException e) when (e.Reason == CloudSaveExceptionReason.Conflict)
                {
                    return null;
                }
                return await Look();
            }

            public async Task Delete()
            {
                if (await Look() != null) await CloudSaveService.Instance.Files.Player.DeleteAsync(Key);
            }
        }

        static readonly Notes[] notes = new Notes[SaveFile.Slots];
        static readonly PlayerFile[] files = new PlayerFile[SaveFile.Slots];
        static readonly CloudSync[] syncs = new CloudSync[SaveFile.Slots];
        static PlayerFile medalFile;
        static MedalSync medals;
        const int MostRounds = 3;
        static bool busy;
        /// <summary>Asked for while one was running, which may have looked before the other device wrote.</summary>
        static bool again;

        /// <summary>Whether this version of the game can go on with a match.</summary>
        public static Func<byte[], bool> CanRead { get; set; } = _ => false;

        /// <summary>Something the account page shows has changed.</summary>
        public static event Action Changed;
        public static State Now { get; private set; }
        /// <summary>Shows the game's own server whose account this is, or null for guests. Good for an hour; Unity renews it.</summary>
        public static string Pass => Now == State.SignedIn ? AuthenticationService.Instance.AccessToken : null;
        /// <summary>What went wrong last, or null.</summary>
        public static string Problem { get; private set; }
        /// <summary>The saves are being compared right now.</summary>
        public static bool Busy => busy;
        /// <summary>When the cloud last held the same match as this device.</summary>
        public static DateTime? Safe { get; private set; }
        /// <summary>The cloud's match while the player has to choose between two, or null.</summary>
        public static byte[] Other { get; private set; }
        /// <summary>The save that is about.</summary>
        public static int OtherSlot { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Changed = null;
            Now = State.Guest;
            Problem = null;
            Safe = null;
            Other = null;
            busy = again = false;
            medals = new MedalSync(medalFile = new PlayerFile("madalya"));
            for (int i = 0; i < SaveFile.Slots; i++)
                syncs[i] = new CloudSync(files[i] = new PlayerFile(Numbered("mac", i)), notes[i] = new Notes(i), data => CanRead(data));
        }

        /// <summary>Goes on with the account of the last time, if there was one.</summary>
        public static async Task Resume()
        {
            if (Now != State.Guest || PlayerPrefs.GetInt("hesap") == 0) return;
            await SignIn(async () =>
            {
                if (!AuthenticationService.Instance.SessionTokenExists) return false;
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
                return true;
            });
        }

        public static Task SignInWithApple() => SignIn(async () =>
        {
            var proof = await AppleSignIn.Ask();
            if (proof == null) return false;
            await AuthenticationService.Instance.SignInWithAppleAsync(proof.token);
            return true;
        });

        static async Task SignIn(Func<Task<bool>> how)
        {
            if (Now != State.Guest) return;
            Now = State.Working;
            Problem = null;
            Tell();
            bool done = false;
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
                done = AuthenticationService.Instance.IsSignedIn || await how();
                if (done) PlayerPrefs.SetInt("hesap", 1);
            }
            catch (AuthenticationException e) when (e.ErrorCode == AuthenticationErrorCodes.InvalidSessionToken)
            {
                Problem = "Oturumun kapanmış, yeniden giriş yap.";
                PlayerPrefs.SetInt("hesap", 0);
            }
            catch (Exception e)
            {
                Fail(e, "Giriş yapılamadı");
            }
            Now = done ? State.SignedIn : State.Guest;
            Tell();
        }

        /// <summary>Brings the saves here and in the cloud in line. Waits for the player while <see cref="Other"/> is set.</summary>
        public static async Task Sync(ISaves saves)
        {
            if (Now != State.SignedIn || Other != null) return;
            if (busy)
            {
                again = true;
                return;
            }
            for (int round = 0; round < MostRounds; round++)
            {
                again = false;
                await Compare(saves);
                if (!again || Now != State.SignedIn || Other != null || busy) return;
            }
        }

        static async Task Compare(ISaves saves)
        {
            busy = true;
            string problem = null;
            try
            {
                for (int slot = 0; slot < SaveFile.Slots && Other == null; slot++)
                {
                    var sync = syncs[slot];
                    var local = saves.Read(slot);
                    switch (await sync.Run(local, SaveFile.Deleted(slot)))
                    {
                        case SyncOutcome.Restore:
                            // Saved again meanwhile: the next round sees a match that went on, and asks.
                            if (saves.Take(slot, local, sync.Cloud)) sync.Take(); else again = true;
                            break;
                        case SyncOutcome.Removed:
                            if (saves.Remove(slot, local)) sync.Gone();
                            break;
                        case SyncOutcome.Ask: (Other, OtherSlot) = (sync.Cloud, slot); break;
                        case SyncOutcome.Unreadable: problem = "Buluttaki maç oyunun daha yeni bir sürümünden. Oyunu güncelle."; break;
                        default:
                            if (local == null) SaveFile.ForgetDeleted(slot);
                            break;
                    }
                }
                // Also while the player has to choose between two matches.
                if (await medals.Run(MedalBox.Mine)) MedalBox.Keep(false);
                Problem = problem;
                if (problem == null && Other == null) Safe = DateTime.Now;
            }
            catch (Exception e)
            {
                Fail(e, "Buluta kaydedilemedi");
            }
            finally
            {
                busy = false;
                PlayerPrefs.Save();
                Tell();
            }
        }

        /// <summary>The cloud's match goes on this device.</summary>
        public static byte[] TakeOther()
        {
            var data = syncs[OtherSlot].Take();
            Other = null;
            Safe = DateTime.Now;
            PlayerPrefs.Save();
            return data;
        }

        /// <summary>The match of this device replaces the one in the cloud.</summary>
        public static async Task KeepOwn(byte[] local)
        {
            if (busy) return;
            busy = true;
            try
            {
                // If the cloud changed while the player was choosing, the next round asks again.
                if (await syncs[OtherSlot].Keep(local)) Safe = DateTime.Now;
                Other = null;
            }
            catch (Exception e)
            {
                Fail(e, "Buluta kaydedilemedi");
            }
            finally
            {
                busy = false;
                PlayerPrefs.Save();
                Tell();
            }
        }

        public static void SignOut()
        {
            if (Now != State.SignedIn || busy) return;
            AuthenticationService.Instance.SignOut(true);
            Forget();
        }

        /// <summary>Removes the account and everything the cloud and the game's own server know about the player. Apple asks once more who it is. The matches and medals on this device stay.</summary>
        public static async Task Delete()
        {
            if (Now != State.SignedIn || busy) return;
            busy = true;
            Now = State.Working;
            Tell();
            try
            {
                AppleSignIn.Proof proof = null;
                if (AppleSignIn.Available)
                {
                    bool asked = true;
                    try
                    {
                        proof = await AppleSignIn.Ask();
                    }
                    catch (Exception e)
                    {
                        // Apple being out of order is no reason to keep the account.
                        asked = false;
                        Debug.LogWarning(e.Message);
                    }
                    if (asked && proof == null)
                    {
                        Now = State.SignedIn;
                        Tell();
                        return;
                    }
                }
                bool revoked = await Online.Erase(proof?.code);
                foreach (var file in files) await file.Delete();
                await medalFile.Delete();
                await AuthenticationService.Instance.DeleteAccountAsync();
                Forget();
                if (revoked || !AppleSignIn.Available) return;
                Problem = "Hesabın silindi. Apple'daki izin kalmış olabilir: iPhone'da Ayarlar, adın, Apple ile Giriş Yap bölümünden kaldırabilirsin.";
                Tell();
            }
            catch (Exception e)
            {
                Now = State.SignedIn;
                Fail(e, "Hesap silinemedi");
                Tell();
            }
            finally
            {
                busy = false;
            }
        }

        /// <summary>For guests: has the game's own server forget them. Nothing else knows them.</summary>
        public static async Task EraseOnline()
        {
            if (Now != State.Guest || busy) return;
            busy = true;
            Now = State.Working;
            Problem = null;
            Tell();
            try
            {
                await Online.Erase(null);
                Now = State.Guest;
                Problem = "Çevrimiçi bilgilerin silindi.";
            }
            catch (Exception e)
            {
                Now = State.Guest;
                Fail(e, "Bilgilerin silinemedi");
            }
            finally
            {
                busy = false;
                Tell();
            }
        }

        static void Forget()
        {
            foreach (var n in notes) n.Clear();
            medals.Forget();
            PlayerPrefs.SetInt("hesap", 0);
            PlayerPrefs.Save();
            Now = State.Guest;
            Other = null;
            Safe = null;
            Problem = null;
            Tell();
        }

        static void Fail(Exception e, string what)
        {
            bool offline = Application.internetReachability == NetworkReachability.NotReachable;
            Problem = what + (offline ? ": internet yok." : ". Biraz sonra yeniden dene.");
            Debug.LogWarning($"{what}: {e.GetType().Name} {e.Message}");
        }

        static void Tell() => Changed?.Invoke();
    }
}
