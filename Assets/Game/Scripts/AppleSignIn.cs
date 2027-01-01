using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace Game
{
    /// <summary>The "Sign in with Apple" sheet of iOS. Everywhere else it is not there.</summary>
    public static class AppleSignIn
    {
        /// <summary>Who the player is, and a code with which the server can take the permission back; that one is good once, for five minutes.</summary>
        public sealed class Proof { public string token, code; }

#if UNITY_IOS && !UNITY_EDITOR
        const int Cancelled = 1001;
        delegate void Done(string token, string code, int error);
        static TaskCompletionSource<Proof> waiting;

        [DllImport("__Internal")] static extern void GameAppleStart(Done done);
        [DllImport("__Internal")] static extern int GameAppleLogo(int size, out IntPtr png);
        [DllImport("__Internal")] static extern void GameAppleFree(IntPtr memory);

        public static bool Available => true;

        [AOT.MonoPInvokeCallback(typeof(Done))]
        static void OnDone(string token, string code, int error)
        {
            var job = waiting;
            waiting = null;
            if (token != null) job.SetResult(new Proof { token = token, code = code });
            else if (error == Cancelled) job.SetResult(null);
            else job.SetException(new Exception("Apple girişi: " + error));
        }

        /// <summary>Null when the player closed the sheet.</summary>
        public static Task<Proof> Ask()
        {
            if (waiting != null) return Task.FromResult<Proof>(null);
            waiting = new TaskCompletionSource<Proof>(TaskCreationOptions.RunContinuationsAsynchronously);
            var job = waiting.Task;
            GameAppleStart(OnDone);
            return job;
        }

        public static Texture2D Logo()
        {
            int length = GameAppleLogo(64, out var memory);
            if (length == 0) return null;
            var png = new byte[length];
            Marshal.Copy(memory, png, 0, length);
            GameAppleFree(memory);
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            picture.LoadImage(png, true);
            return picture;
        }
#else
        public static bool Available => false;
        public static Task<Proof> Ask() => Task.FromResult<Proof>(null);
        public static Texture2D Logo() => null;
#endif
    }
}
