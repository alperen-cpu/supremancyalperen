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
    /// The player's account and the copy of their match in the cloud. Guests have none: until someone signs in nothing leaves the device.
    /// </summary>
    public static class Account
    {
        public enum State { Guest, Working, SignedIn }

        sealed class Notes : ICloudNotes
        {
            public string Mark { get => PlayerPrefs.GetString("bulut.isaret"); set => PlayerPrefs.SetString("bulut.isaret", value); }
            public string Synced { get => PlayerPrefs.GetString("bulut.ayni"); set => PlayerPrefs.SetString("bulut.ayni", value); }
            public string Pending { get => PlayerPrefs.GetString("bulut.yolda"); set => PlayerPrefs.SetString("bulut.yolda", value); }
            public void Clear() => Mark = Synced = Pending = "";
        }

        sealed class PlayerFile : ICloudFile
        {
            const string Key = "mac";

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

        static readonly Notes notes = new();
        static readonly PlayerFile file = new();
        static CloudSync sync;
        static bool busy;

        /// <summary>Whether this version of the game can go on with a match.</summary>
        public static Func<byte[], bool> CanRead { get; set; } = _ => false;

        /// <summary>Something the account page shows has changed.</summary>
        public static event Action Changed;
        public static State Now { get; private set; }
        /// <summary>What went wrong last, or null.</summary>
        public static string Problem { get; private set; }
        /// <summary>When the cloud last held the same match as this device.</summary>
        public static DateTime? Safe { get; private set; }
        /// <summary>The cloud's match while the player has to choose between two, or null.</summary>
        public static byte[] Other { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Changed = null;
            Now = State.Guest;
            Problem = null;
            Safe = null;
            Other = null;
            busy = false;
            sync = new CloudSync(file, notes, data => CanRead(data));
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
            string token = await AppleSignIn.Ask();
            if (token == null) return false;
            await AuthenticationService.Instance.SignInWithAppleAsync(token);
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

        /// <summary>
        /// Brings both copies in line. Returns the cloud's match when it belongs on this device; the caller hands it to the game after
        /// <see cref="TakeOther"/>. Waits for the player while <see cref="Other"/> is set.
        /// </summary>
        public static async Task<byte[]> Sync(byte[] local)
        {
            if (Now != State.SignedIn || busy || Other != null) return null;
            busy = true;
            try
            {
                switch (await sync.Run(local))
                {
                    case SyncOutcome.Restore: return sync.Cloud;
                    case SyncOutcome.Ask: Other = sync.Cloud; break;
                    case SyncOutcome.Unreadable: Problem = "Buluttaki maç oyunun daha yeni bir sürümünden. Oyunu güncelle."; break;
                    default:
                        Problem = null;
                        Safe = DateTime.Now;
                        break;
                }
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
            return null;
        }

        /// <summary>The cloud's match goes on this device.</summary>
        public static byte[] TakeOther()
        {
            var data = sync.Take();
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
                if (await sync.Keep(local)) Safe = DateTime.Now;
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

        /// <summary>Removes the account and everything the cloud knows about the player. The match on this device stays.</summary>
        public static async Task Delete()
        {
            if (Now != State.SignedIn || busy) return;
            busy = true;
            Now = State.Working;
            Tell();
            try
            {
                await file.Delete();
                await AuthenticationService.Instance.DeleteAccountAsync();
                Forget();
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

        static void Forget()
        {
            notes.Clear();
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
