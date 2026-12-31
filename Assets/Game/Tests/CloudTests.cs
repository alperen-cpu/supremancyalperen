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

        // ---- Madalyalar ----

        static Medals With(int trade, int air = 0)
        {
            var m = new Medals();
            m.Add(Medal.Trade, trade);
            m.Add(Medal.Air, air);
            return m;
        }

        static (int, int) Seen(Medals m) => (m.DoneOf(Medal.Trade), m.DoneOf(Medal.Air));
        static bool Run(MedalSync sync, Medals mine) => sync.Run(mine).GetAwaiter().GetResult();

        [Test]
        public void ANewPhoneGetsTheMedalsBack()
        {
            var file = new File();
            Assert.IsFalse(Run(new MedalSync(file), new Medals()));
            Assert.IsNull(file.Data, "Boş kutu buluta gitmesin");
            Assert.IsFalse(Run(new MedalSync(file), With(12, 3)));
            var fresh = new Medals();
            Assert.IsTrue(Run(new MedalSync(file), fresh));
            Assert.AreEqual((12, 3), Seen(fresh));
        }

        [Test]
        public void TwoDevicesKeepTheBestOfBoth()
        {
            var file = new File();
            Medals a = With(12, 3), b = With(5, 9);
            MedalSync ofA = new MedalSync(file), ofB = new MedalSync(file);
            Run(ofA, a);
            Assert.IsTrue(Run(ofB, b));
            Assert.IsTrue(Run(ofA, a));
            Assert.AreEqual(((12, 9), (12, 9)), (Seen(a), Seen(b)));
            // Nothing new: nobody writes, and nothing grows by itself.
            string mark = file.Look().Result;
            for (int i = 0; i < 3; i++) Assert.IsFalse(Run(ofA, a) || Run(ofB, b));
            Assert.AreEqual(mark, file.Look().Result);
            b.Add(Medal.Trade);
            Run(ofB, b);
            Run(ofA, a);
            Assert.AreEqual((13, 9), Seen(a));
        }

        [Test]
        public void MedalsSurviveABadConnection()
        {
            var file = new File();
            var a = With(4);
            var sync = new MedalSync(file);
            file.LoseAnswer = true;
            Assert.Throws<Exception>(() => Run(sync, a));
            Run(sync, a);
            Assert.AreEqual((4, 0), Seen(a));
            // Another device writes in between.
            a.Add(Medal.Trade);
            file.BeforeSave = () => Run(new MedalSync(file), With(2, 7));
            Assert.IsTrue(Run(sync, a));
            Assert.AreEqual((5, 7), Seen(a));
            Assert.AreEqual((5, 7), Seen(Medals.Of(System.Text.Encoding.ASCII.GetString(file.Data))));
        }

        [Test]
        public void MedalsOfANewerGameAreLeftAlone()
        {
            var file = new File { Data = System.Text.Encoding.ASCII.GetBytes(With(3) + ",42,7") };
            Run(new MedalSync(file), With(8));
            Assert.AreEqual(With(8) + ",42,7", System.Text.Encoding.ASCII.GetString(file.Data));
        }

        [Test]
        public void DamagedMedalsInTheCloudCostNothing()
        {
            var file = new File { Data = new byte[] { 200, 44, 0, 255 } };
            var a = With(8);
            Run(new MedalSync(file), a);
            Assert.AreEqual((8, 0), Seen(a));
        }
    }
}
