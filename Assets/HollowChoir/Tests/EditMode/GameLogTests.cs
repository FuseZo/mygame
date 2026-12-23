using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using HollowChoir.Logging;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    public class GameLogTests
    {
        sealed class MemorySink : ILogSink
        {
            public readonly List<LogEntry> Entries = new List<LogEntry>();

            public string LastText => LogFormatter.Format(Entries.Last());

            public void Write(LogEntry entry)
            {
                lock (Entries) Entries.Add(entry);
            }

            public void Dispose()
            {
            }
        }

        sealed class BrokenSink : ILogSink
        {
            public int Attempts;

            public void Write(LogEntry entry)
            {
                Attempts++;
                throw new IOException("disk full");
            }

            public void Dispose()
            {
            }
        }

        static readonly ModuleLog Log = GameLog.For("WorldGen");

        DateTime _now;
        MemorySink _sink;
        CultureInfo _culture;
        string _directory;

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            _culture = CultureInfo.CurrentCulture;
            _now = new DateTime(2026, 12, 23, 5, 6, 7, 89, DateTimeKind.Utc);
            GameLog.Clock = () => _now;
            _sink = new MemorySink();
            _directory = Path.Combine(Path.GetTempPath(), "hollow-choir-tests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
            GameLog.Clock = () => DateTime.UtcNow;
            CultureInfo.CurrentCulture = _culture;
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        static LogSettings Settings(Action<LogSettingsFile> change = null)
        {
            var file = new LogSettingsFile();
            change?.Invoke(file);
            var problems = new List<string>();
            LogSettings settings = LogSettings.FromFile(file, problems);
            Assert.That(problems, Is.Empty);
            return settings;
        }

        static int CurrentLine([CallerLineNumber] int line = 0)
        {
            return line;
        }

        [Test]
        public void EveryLine_HasTimeLevelModuleFileFunctionAndLine()
        {
            GameLog.Configure(Settings(), _sink);

            Log.Info("hello"); int line = CurrentLine();

            Assert.That(_sink.LastText, Does.StartWith("2026-12-23T05:06:07.089Z | INFO  | WorldGen | "));
            Assert.That(_sink.LastText, Does.Contain("GameLogTests.cs:" + line + " | " +
                nameof(EveryLine_HasTimeLevelModuleFileFunctionAndLine) + " | hello"));
        }

        [Test]
        public void Received_RecordsTheInputValues()
        {
            GameLog.Configure(Settings(), _sink);

            Log.Received("dig", new { x = 5, y = -3 });
            Assert.That(_sink.LastText, Does.Contain("Received dig | input={ x = 5, y = -3 }"));

            Log.Received("tiles", new[] { 1, 2, 3 });
            Assert.That(_sink.LastText, Does.Contain("input=[1, 2, 3]"));

            Log.Received("target", null);
            Assert.That(_sink.LastText, Does.Contain("input=null"));
        }

        [Test]
        public void Error_WithException_HasInputStackSeedAndChunk()
        {
            GameLog.Configure(Settings(), _sink);
            GameLog.SetWorldSeed(42);
            GameLog.SetPeer("client:2");

            try
            {
                ThrowSample();
            }
            catch (InvalidOperationException ex)
            {
                Log.Error("WFC failed", new { attempt = 3 }, ex, new ChunkCoord(3, -2));
            }

            string text = _sink.LastText;
            Assert.That(text, Does.Contain("WFC failed | input={ attempt = 3 } | seed=42 | chunk=(3,-2) | peer=client:2"));
            Assert.That(text, Does.Contain("InvalidOperationException: no tile fits"));
            Assert.That(text, Does.Contain(nameof(ThrowSample)));
        }

        // Unity โหมด Release รวมฟังก์ชันเล็กเข้ากับผู้เรียก ชื่อจึงหายจาก stack trace ถ้าไม่ห้ามไว้
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ThrowSample()
        {
            throw new InvalidOperationException("no tile fits");
        }

        [Test]
        public void Error_WithoutException_StillHasStackAndShowsMissingContext()
        {
            GameLog.Configure(Settings(), _sink);

            Log.Error("bad state", null);

            Assert.That(_sink.LastText, Does.Contain("input=none | seed=none | chunk=none"));
            Assert.That(_sink.LastText, Does.Contain(nameof(Error_WithoutException_StillHasStackAndShowsMissingContext) + " ()")
                .Or.Contain(nameof(Error_WithoutException_StillHasStackAndShowsMissingContext) + "()"));
        }

        [Test]
        public void ModuleLevel_FiltersOnlyThatModule()
        {
            GameLog.Configure(Settings(f => f.modules = new[]
            {
                new LogSettingsFile.ModuleLevel { name = "worldgen", level = "error" }
            }), _sink);

            Log.Warn("hidden");
            GameLog.For("Farming").Debug("visible");
            Log.Error("always visible", null);

            Assert.That(_sink.Entries.Select(e => e.Message), Is.EqualTo(new[] { "visible", "always visible" }));
        }

        [Test]
        public void PerFrameLogs_AreLimitedAndCounted()
        {
            GameLog.Configure(Settings(f => f.maxPerSecondPerCallSite = 20), _sink);

            for (int frame = 0; frame < 500; frame++) Log.Debug("moving", new { frame });
            Log.Debug("another line is not affected");
            Assert.That(_sink.Entries.Count, Is.EqualTo(21));

            _now = _now.AddSeconds(1);
            GameLog.Tick();

            Assert.That(_sink.Entries.Count, Is.EqualTo(22));
            Assert.That(_sink.LastText, Does.Contain("Suppressed 480 repeated logs from this line; last: moving | input={ frame = 499 }"));

            Log.Debug("moving");
            GameLog.Tick();
            Assert.That(_sink.Entries.Count, Is.EqualTo(23));
        }

        [Test]
        public void Shutdown_WritesPendingSummary()
        {
            GameLog.Configure(Settings(f => f.maxPerSecondPerCallSite = 1), _sink);

            for (int i = 0; i < 3; i++) Log.Error("boom", i);
            GameLog.Shutdown();

            Assert.That(_sink.LastText, Does.Contain("Suppressed 2 repeated logs"));
        }

        [Test]
        public void ThaiCalendar_DoesNotChangeTheYear()
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            GameLog.Clock = () => DateTime.UtcNow;
            using (var file = new RollingFileSink(_directory, 1000, 3))
            {
                GameLog.Configure(Settings(), _sink, file);
                Log.Info("สวัสดี");

                string year = DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture);
                Assert.That(_sink.LastText, Does.StartWith(year + "-"));
                Assert.That(Path.GetFileName(file.CurrentPath), Does.StartWith("hollow-choir_" + year));
            }

            Assert.That(File.ReadAllText(Directory.GetFiles(_directory).Single()), Does.Contain("สวัสดี"));
        }

        [Test]
        public void MultilineValues_CannotForgeALogLine()
        {
            GameLog.Configure(Settings(), _sink);

            Log.Received("player name", "Bob\n2026-01-01 | ERROR | fake");

            Assert.That(_sink.LastText, Does.Not.Contain("\n"));
        }

        [Test]
        public void File_RollsBySizeAndKeepsOnlyTheNewest()
        {
            GameLog.Configure(Settings(), new RollingFileSink(_directory, 1000, 3));

            for (int i = 0; i < 100; i++)
            {
                _now = _now.AddSeconds(1);
                Log.Info("line " + i);
            }

            GameLog.Shutdown();

            string[] files = Directory.GetFiles(_directory).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            Assert.That(files.Length, Is.EqualTo(3));
            Assert.That(files.All(f => new FileInfo(f).Length <= 1000));

            // ไฟล์ที่เหลือต้องต่อเนื่องกันจนถึงบรรทัดสุดท้าย ไม่มีบรรทัดหายตอนขึ้นไฟล์ใหม่
            int[] numbers = files.SelectMany(File.ReadAllLines)
                .Select(l => int.Parse(l.Split('|')[5].Replace("line", "").Trim(), CultureInfo.InvariantCulture)).ToArray();
            Assert.That(numbers.Last(), Is.EqualTo(99));
            Assert.That(numbers, Is.EqualTo(Enumerable.Range(numbers[0], numbers.Length)));
        }

        [Test]
        public void TwoGameWindows_CanLogToTheSameFolder()
        {
            using (var host = new RollingFileSink(_directory, 1000, 10))
            using (var client = new RollingFileSink(_directory, 1000, 10))
            {
                Assert.That(host.CurrentPath, Is.Not.EqualTo(client.CurrentPath));
            }
        }

        [Test]
        public void ManyThreads_LoseNothingAndKeepLinesWhole()
        {
            const int threads = 8, perThread = 2000;
            var failures = new List<Exception>();

            // เขียนที่ sink โดยตรงและปล่อยทุก thread พร้อมกัน เพื่อให้ชนกันจริงตอนเขียนและตอนขึ้นไฟล์ใหม่
            using (var sink = new RollingFileSink(_directory, 50000, 1000))
            using (var start = new ManualResetEventSlim())
            {
                Thread[] workers = Enumerable.Range(0, threads).Select(t => new Thread(() =>
                {
                    start.Wait();
                    try
                    {
                        for (int i = 0; i < perThread; i++)
                        {
                            sink.Write(new LogEntry
                            {
                                Module = "Test", File = "Test.cs", Member = "Work", Message = "work", Peer = "solo",
                                Input = (t * perThread + i).ToString(CultureInfo.InvariantCulture)
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        lock (failures) failures.Add(ex);
                    }
                })).ToArray();
                foreach (Thread worker in workers) worker.Start();
                start.Set();
                foreach (Thread worker in workers) worker.Join();
            }

            Assert.That(failures, Is.Empty);
            int[] seen = Directory.GetFiles(_directory).SelectMany(File.ReadAllLines)
                .Select(l => int.Parse(l.Split('|')[6].Replace("input=", "").Trim(), CultureInfo.InvariantCulture))
                .OrderBy(n => n).ToArray();
            Assert.That(seen, Is.EqualTo(Enumerable.Range(0, threads * perThread)));
        }

        [Test]
        public void BrokenSink_IsReportedThenDisabled_AndGameContinues()
        {
            var broken = new BrokenSink();
            GameLog.Configure(Settings(), broken, _sink);

            for (int i = 0; i < 5; i++) Log.Info("event", i);

            Assert.That(broken.Attempts, Is.EqualTo(3));
            Assert.That(_sink.Entries.Count(e => e.Message == "event"), Is.EqualTo(5));
            Assert.That(_sink.Entries.Count(e => e.Level == LogLevel.Error), Is.EqualTo(3));
            Assert.That(_sink.Entries.Last(e => e.Level == LogLevel.Error).Message, Does.EndWith("and was disabled"));
        }

        [Test]
        public void LogsBeforeConfigure_AreKeptWithTheirOriginalTime()
        {
            Log.Info("early");
            _now = _now.AddMinutes(1);
            GameLog.Configure(Settings(), _sink);

            Assert.That(_sink.LastText, Does.StartWith("2026-12-23T05:06:07.089Z").And.Contain("early"));
        }

        [Test]
        public void InvalidSettings_AreReportedAndReplacedByDefaults()
        {
            var problems = new List<string>();
            LogSettings settings = LogSettings.FromFile(new LogSettingsFile
            {
                defaultLevel = "LOUD",
                maxFiles = 0,
                modules = new[] { new LogSettingsFile.ModuleLevel { name = "", level = "INFO" } }
            }, problems);

            Assert.That(problems.Count, Is.EqualTo(3));
            Assert.That(settings.DefaultLevel, Is.EqualTo(LogLevel.Debug));
            Assert.That(settings.MaxFiles, Is.EqualTo(10));
        }

        [TestCase("UnityEngine.Debug:LogError (object)\nHollowChoir.Dig:Hit (int,int) (at Assets/HollowChoir/Dig.cs:12)", "Assets/HollowChoir/Dig.cs", "Hit", 12)]
        [TestCase("HollowChoir.Dig.Hit (System.Int32 x) (at ./Assets/Dig.cs:7)", "Assets/Dig.cs", "Hit", 7)]
        [TestCase("   at HollowChoir.Dig.Hit(Int32 x) in C:\\Users\\Me\\Game\\Assets\\Dig.cs:line 33", "Assets/Dig.cs", "Hit", 33)]
        [TestCase("  at HollowChoir.Dig.Hit (System.Int32 x) [0x00001] in /home/me/game/Assets/Dig.cs:34 ", "Assets/Dig.cs", "Hit", 34)]
        [TestCase("  at HollowChoir.Dig.Hit () [0x00000] in <00000000000000000000000000000000>:0 ", "unknown", "unknown", 0)]
        [TestCase(null, "unknown", "unknown", 0)]
        public void SourceLocation_ReadsUnityAndDotNetStackTraces(string stack, string file, string member, int line)
        {
            SourceLocation location = SourceLocation.FromStackTrace(stack);

            Assert.That(location.File, Is.EqualTo(file));
            Assert.That(location.Member, Is.EqualTo(member));
            Assert.That(location.Line, Is.EqualTo(line));
        }

        [Test]
        public void ShippedSettingsFile_IsValid()
        {
            string json = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config", "logging.json"));
            var problems = new List<string>();

            LogSettings settings = LogSettings.FromFile(JsonUtility.FromJson<LogSettingsFile>(json), problems);

            Assert.That(problems, Is.Empty);
            Assert.That(settings.LevelFor("Unity"), Is.EqualTo(LogLevel.Info));
        }
    }
}
