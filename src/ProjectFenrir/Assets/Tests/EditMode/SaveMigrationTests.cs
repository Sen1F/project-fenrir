using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Save;

namespace Fenrir.Tests.EditMode
{
    public class SaveMigrationTests
    {
        private static SaveData Save(string version, bool activeRun = true)
        {
            var data = new SaveData { Version = version };
            data.Character.Name           = "Fenrir";
            data.Character.CurrentElement = Element.Water;
            data.Character.HasAwakened    = true;
            data.Character.JournalEntries.Add("line");
            data.Codex.Forms.Add("mirror_surface");
            data.Codex.RunsCompleted      = 4;
            data.Run.Active     = activeRun;
            data.Run.Number     = 5;
            data.Run.StageIndex = 7;
            data.Run.Kills.Add(new EnemyTally { EnemyId = "ash_wolf", Count = 2 });
            return data;
        }

        [Test]
        public void ASaveFromThisVersion_IsUntouched()
        {
            SaveData data = Save(SaveData.CurrentVersion);
            Assert.AreEqual(SaveLoadStatus.Loaded, SaveMigration.Apply(data));
            Assert.IsTrue(data.Run.Active);
            Assert.AreEqual(7, data.Run.StageIndex);
        }

        [Test]
        public void ASaveFromAnyOtherVersion_LosesOnlyItsRun()
        {
            foreach (string version in new[] { "0.0.1", "99.0.0", "", null, "nonsense" })
            {
                SaveData data = Save(version);
                Assert.AreEqual(SaveLoadStatus.RunDropped, SaveMigration.Apply(data), version);

                Assert.IsFalse(data.Run.Active, version);
                Assert.AreEqual(0, data.Run.StageIndex, version);
                Assert.AreEqual(0, data.Run.Kills.Count, version);
                Assert.AreEqual(5, data.Run.Number, "runs keep counting up");
                Assert.AreEqual("Fenrir", data.Character.Name, version);
                Assert.IsTrue(data.Character.HasAwakened, version);
                Assert.AreEqual(1, data.Character.JournalEntries.Count, version);
                Assert.AreEqual(4, data.Codex.RunsCompleted, version);
                Assert.IsTrue(data.Codex.Forms.Contains("mirror_surface"), version);
                Assert.AreEqual(SaveData.CurrentVersion, data.Version, version);
            }
        }

        [Test]
        public void WithNoRunInProgress_ThereIsNothingToTellThePlayer()
            => Assert.AreEqual(SaveLoadStatus.Loaded, SaveMigration.Apply(Save("0.0.1", activeRun: false)));

        [Test]
        public void VersionsCompareByNumber_NotByText()
        {
            Assert.IsTrue(SaveMigration.IsNewer("0.10.0"));
            Assert.IsFalse(SaveMigration.IsNewer(SaveData.CurrentVersion));
            Assert.IsFalse(SaveMigration.IsNewer("0.0.9"));
            Assert.IsFalse(SaveMigration.IsNewer("nonsense"));
        }
    }
}
