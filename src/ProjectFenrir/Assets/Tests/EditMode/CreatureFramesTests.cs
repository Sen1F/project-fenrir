using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Presentation;
using Fenrir.Run;

namespace Fenrir.Tests.EditMode
{
    public class CreatureFramesTests
    {
        private static string ArtFolder([CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "_Project", "Resources", "Art");

        [Test]
        public void EveryEnemyOnThePath_HasEveryFrameItsDuelAsksFor()
        {
            IEnumerable<string> enemies = RunPath.Build().SelectMany(s => s.Options).SelectMany(n => n.EnemyIds).Distinct();

            var missing = new List<string>();
            foreach (string name in CreatureFrames.For(enemies))
            {
                // Only the boss plunges; every other creature never asks for these.
                if (name.Contains("_plunge") && !name.StartsWith(RunPath.BossId)) continue;
                if (!File.Exists(Path.Combine(ArtFolder(), name + ".png"))) missing.Add(name);
            }

            Assert.AreEqual("", string.Join(", ", missing));
        }

        [Test]
        public void Pack_ListsEachImageOnce()
        {
            List<string> one  = CreatureFrames.For(new[] { RunPath.WolfId });
            List<string> pack = CreatureFrames.For(new[] { RunPath.WolfId, RunPath.WolfId, RunPath.WolfId });

            Assert.AreEqual(one.Count, pack.Count);
            Assert.AreEqual(pack.Count, pack.Distinct().Count());
        }

        [Test]
        public void NoEnemies_NeedNoImages()
            => Assert.AreEqual(0, CreatureFrames.For(new string[0]).Count);
    }
}
