using System;
using System.Threading.Tasks;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class CloudTests
    {
        class File : ICloudFile
        {
            public byte[] Data;
            public bool LoseAnswer;
            public Action BeforeSave;
            int mark;
            public Task<string> Look() => Task.FromResult(Data == null ? null : "m" + mark);
            public Task<byte[]> Load() => Task.FromResult(Data);
            public Task<string> Save(byte[] data, string expected)
            {
                var act = BeforeSave;
                BeforeSave = null;
                act?.Invoke();
                if (Data != null && expected != "m" + mark) return Task.FromResult<string>(null);
                Data = data;
                mark++;
                if (LoseAnswer) { LoseAnswer = false; throw new Exception("bağlantı koptu"); }
                return Task.FromResult("m" + mark);
            }
        }

        class Notes : ICloudNotes
        {
            public string Mark { get; set; } = "";
            public string Synced { get; set; } = "";
            public string Pending { get; set; } = "";
        }

        class Device
        {
            public byte[] Match;
            public readonly CloudSync Sync;
            public Device(File file) => Sync = new CloudSync(file, new Notes(), data => Snapshot.Check(data, out _, out _));
            public bool Deleted;
            public SyncOutcome Run() => Sync.Run(Match, Deleted).GetAwaiter().GetResult();
        }

        static byte[] Match(double hours)
        {
            var w = BotTests.New(3);
            var bots = new Bots(w, BotTests.Playable, c => c == 0, Difficulty.Normal, 3);
            bots.Advance(World.Hour * hours);
            return Snapshot.Save(w, bots, 0, Difficulty.Normal);
        }

        static readonly byte[] Early = Match(5), Later = Match(20), Other = Match(33);

        [Test]
        public void ANewPhoneGetsTheMatchBack()
        {
            var file = new File();
            var a = new Device(file) { Match = Early };
            Assert.AreEqual(SyncOutcome.Uploaded, a.Run());
            Assert.AreEqual(SyncOutcome.Same, a.Run());
            var b = new Device(file);
            Assert.AreEqual(SyncOutcome.Restore, b.Run());
            CollectionAssert.AreEqual(Early, b.Match = b.Sync.Take());
            Assert.AreEqual(SyncOutcome.Same, b.Run());
        }

        [Test]
        public void ProgressMovesBetweenTwoDevices()
        {
            var file = new File();
            var a = new Device(file) { Match = Early };
            a.Run();
            var b = new Device(file);
            b.Run();
            b.Sync.Take();
            b.Match = Later;
            Assert.AreEqual(SyncOutcome.Uploaded, b.Run());
            // Birinci cihazda bir şey değişmedi: sormadan yenisi gelir.
            Assert.AreEqual(SyncOutcome.Restore, a.Run());
            CollectionAssert.AreEqual(Later, a.Sync.Take());
        }

        [Test]
        public void TwoDifferentMatchesAreNeverMixedWithoutAsking([Values] bool keep)
        {
            var file = new File();
            new Device(file) { Match = Early }.Run();
            var b = new Device(file) { Match = Other };
            Assert.AreEqual(SyncOutcome.Ask, b.Run());
            CollectionAssert.AreEqual(Early, file.Data);
            if (keep) Assert.IsTrue(b.Sync.Keep(b.Match).GetAwaiter().GetResult());
            else b.Match = b.Sync.Take();
            CollectionAssert.AreEqual(keep ? Other : Early, file.Data);
            CollectionAssert.AreEqual(file.Data, b.Match);
            Assert.AreEqual(SyncOutcome.Same, b.Run());
        }

        [Test]
        public void ALostAnswerIsNotAConflict()
        {
            var file = new File();
            var a = new Device(file) { Match = Early };
            a.Run();
            a.Match = Later;
            file.LoseAnswer = true;
            Assert.Throws<Exception>(() => a.Run());
            a.Match = Other;
            Assert.AreEqual(SyncOutcome.Uploaded, a.Run());
            CollectionAssert.AreEqual(Other, file.Data);
        }

        [Test]
        public void AWriteInBetweenIsNoticed()
        {
            var file = new File();
            var a = new Device(file) { Match = Early };
            a.Run();
            var b = new Device(file);
            b.Run();
            b.Sync.Take();
            a.Match = Later;
            b.Match = Other;
            file.BeforeSave = () => b.Run();
            Assert.AreEqual(SyncOutcome.Ask, a.Run());
            CollectionAssert.AreEqual(Other, file.Data);
            // Seçim ekranı açıkken yine değişirse eskisinin üstüne yazılmaz.
            b.Match = Early;
            b.Run();
            Assert.IsFalse(a.Sync.Keep(a.Match).GetAwaiter().GetResult());
            CollectionAssert.AreEqual(Early, file.Data);
        }

        [Test]
        public void AMatchFromANewerGameIsLeftAlone()
        {
            var file = new File();
            var strange = (byte[])Later.Clone();
            strange[4] = 99;
            file.Data = strange;
            Assert.AreEqual(SyncOutcome.Unreadable, new Device(file) { Match = Early }.Run());
            Assert.AreEqual(SyncOutcome.Unreadable, new Device(file).Run());
            Assert.AreSame(strange, file.Data);
        }

        [Test]
        public void ADeletedMatchIsGoneOnTheOtherDeviceToo([Values] bool wentOn)
        {
            var file = new File();
            var a = new Device(file) { Match = Early };
            a.Run();
            var b = new Device(file);
            b.Run();
            b.Match = b.Sync.Take();
            if (wentOn) b.Match = Later;
            (a.Match, a.Deleted) = (null, true);
            Assert.AreEqual(SyncOutcome.Same, a.Run());
            // Yeni bir cihaz da silineni geri getirmez.
            Assert.AreEqual(SyncOutcome.Same, new Device(file).Run());
            // Öbür cihazda oynanmaya devam edildiyse o maç kalır.
            Assert.AreEqual(wentOn ? SyncOutcome.Uploaded : SyncOutcome.Removed, b.Run());
            if (wentOn) return;
            b.Sync.Gone();
            b.Match = null;
            Assert.AreEqual(SyncOutcome.Same, b.Run());
            b.Match = Other;
            Assert.AreEqual(SyncOutcome.Uploaded, b.Run());
            CollectionAssert.AreEqual(Other, file.Data);
        }

        [Test]
        public void ANewerMatchOfAnotherDeviceIsNotDeleted()
        {
            var file = new File();
            var a = new Device(file) { Match = Early };
            a.Run();
            var b = new Device(file);
            b.Run();
            b.Sync.Take();
            b.Match = Later;
            b.Run();
            (a.Match, a.Deleted) = (null, true);
            Assert.AreEqual(SyncOutcome.Restore, a.Run());
            CollectionAssert.AreEqual(Later, a.Sync.Take());
        }

        [Test]
        public void AnOrderGoesUpSoonButNotEveryTime()
        {
            var clock = new CloudClock();
            Assert.IsTrue(clock.Due(0));
            Assert.IsFalse(clock.Due(59));
            Assert.IsTrue(clock.Due(60));
            clock.Ordered(90);
            Assert.IsFalse(clock.Due(92));
            Assert.IsTrue(clock.Due(93));
            clock.Ordered(94);
            Assert.IsFalse(clock.Due(100));
            Assert.IsTrue(clock.Due(113));
            Assert.IsFalse(clock.Due(140));
            Assert.IsTrue(clock.Due(173));
        }

        [Test]
        public void NothingToKeepIsFine() => Assert.AreEqual(SyncOutcome.Same, new Device(new File()).Run());
    }
}
