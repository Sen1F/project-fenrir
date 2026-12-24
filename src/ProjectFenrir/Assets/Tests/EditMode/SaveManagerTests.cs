using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Save;
using UnityEngine;

namespace Fenrir.Tests.EditMode
{
    /// <summary>
    /// Tests SaveManager round-trip: write → read → verify.
    /// Uses a temp file so nothing touches the real save path.
    /// </summary>
    public class SaveManagerTests
    {
        private string      _tempPath;
        private SaveManager _manager;

        [SetUp]
        public void SetUp()
        {
            _tempPath = Path.Combine(Path.GetTempPath(), $"fenrir_test_{System.Guid.NewGuid()}.json");
            _manager  = new SaveManager(overridePath: _tempPath);
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_tempPath)) File.Delete(_tempPath);
            if (File.Exists(_tempPath + ".tmp")) File.Delete(_tempPath + ".tmp");
        }

        [Test]
        public async Task LoadAsync_RecoversTheTempFile_WhenKilledBetweenDeleteAndMove()
        {
            _manager.Current.Character.Name = "Fenrir";
            _manager.MarkDirty();
            await _manager.SaveAsync();
            // The state a kill leaves behind: the old save deleted, the new one not yet moved in.
            File.Move(_tempPath, _tempPath + ".tmp");

            var freshManager = new SaveManager(overridePath: _tempPath);
            bool loaded = await freshManager.LoadAsync();

            Assert.IsTrue(loaded);
            Assert.AreEqual("Fenrir", freshManager.Current.Character.Name);
            Assert.IsTrue(File.Exists(_tempPath), "the recovered save should be back in place");
            Assert.IsFalse(File.Exists(_tempPath + ".tmp"));
        }

        [Test]
        public async Task SaveAsync_CreatesFile()
        {
            _manager.MarkDirty();
            await _manager.SaveAsync();
            Assert.IsTrue(File.Exists(_tempPath), "Save file should exist after SaveAsync.");
        }

        [Test]
        public async Task LoadAsync_ReturnsFalse_WhenNoFile()
        {
            bool loaded = await _manager.LoadAsync();
            Assert.IsFalse(loaded, "LoadAsync should return false when no file exists.");
        }

        [Test]
        public async Task RoundTrip_PreservesCharacterName()
        {
            _manager.Current.Character.Name = "Fenrir";
            _manager.MarkDirty();
            await _manager.SaveAsync();

            var freshManager = new SaveManager(overridePath: _tempPath);
            bool loaded = await freshManager.LoadAsync();

            Assert.IsTrue(loaded);
            Assert.AreEqual("Fenrir", freshManager.Current.Character.Name);
        }

        [Test]
        public async Task RoundTrip_PreservesTraitValue()
        {
            _manager.Current.Character.Traits.Set(Traits.TraitKey.Aggression, 72f);
            _manager.MarkDirty();
            await _manager.SaveAsync();

            var freshManager = new SaveManager(overridePath: _tempPath);
            await freshManager.LoadAsync();

            Assert.AreEqual(72f, freshManager.Current.Character.Traits.Get(Traits.TraitKey.Aggression), 0.001f);
        }

        [Test]
        public async Task RoundTrip_PreservesHasAwakened()
        {
            _manager.Current.Character.HasAwakened = true;
            _manager.MarkDirty();
            await _manager.SaveAsync();

            var freshManager = new SaveManager(overridePath: _tempPath);
            await freshManager.LoadAsync();

            Assert.IsTrue(freshManager.Current.Character.HasAwakened);
        }

        [Test]
        public void SaveAsync_CanBeWaitedOnFromTheMainThread()
        {
            // GameLoop blocks on the save when the app is backgrounded; nothing in it may need
            // the main thread, or this would deadlock.
            _manager.MarkDirty();
            Assert.IsTrue(_manager.SaveAsync().Wait(GameConfig.SaveFlushTimeoutMs));
            Assert.IsTrue(File.Exists(_tempPath));
            Assert.IsFalse(_manager.IsDirty);
        }

        [Test]
        public async Task IsDirty_StaysTrue_WhenAChangeIsMarkedDuringAWrite()
        {
            _manager.MarkDirty();
            Task write = _manager.SaveAsync();
            _manager.MarkDirty();
            await write;
            Assert.IsTrue(_manager.IsDirty, "the second change was not in the snapshot that was written");

            await _manager.SaveAsync();
            Assert.IsFalse(_manager.IsDirty);
        }

        [Test]
        public async Task SaveAsync_WritesTheStateAtTheTimeOfTheCall()
        {
            _manager.Current.Character.Name = "Before";
            Task write = _manager.SaveAsync();
            _manager.Current.Character.Name = "After";
            await write;

            var freshManager = new SaveManager(overridePath: _tempPath);
            await freshManager.LoadAsync();
            Assert.AreEqual("Before", freshManager.Current.Character.Name);
        }

        [Test]
        public async Task SaveVersion_IsPreserved()
        {
            _manager.MarkDirty();
            await _manager.SaveAsync();

            var freshManager = new SaveManager(overridePath: _tempPath);
            await freshManager.LoadAsync();

            Assert.AreEqual(SaveData.CurrentVersion, freshManager.Current.Version);
        }
    }
}
