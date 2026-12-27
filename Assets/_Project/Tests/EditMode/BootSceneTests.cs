using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Oyun <c>Boot</c> sahnesinden açılır ve oradan <c>SectorFlight</c>'a geçer.</summary>
    public sealed class BootSceneTests
    {
        private static string Root([CallerFilePath] string testPath = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(testPath), "..", "..", "..", ".."));

        [Test]
        public void BuildSettings_ListBootFirst_ThenSectorFlight()
        {
            string settings = File.ReadAllText(Path.Combine(Root(), "ProjectSettings", "EditorBuildSettings.asset"));
            int boot = settings.IndexOf("Scenes/Boot.unity", System.StringComparison.Ordinal);
            int game = settings.IndexOf("Scenes/SectorFlight.unity", System.StringComparison.Ordinal);

            Assert.That(boot >= 0, Is.True, "Boot sahnesi derleme listesinde yok.");
            Assert.That(game > boot, Is.True, "Boot ilk sırada olmalı.");
        }

        [Test]
        public void BootScene_HasLoaderThatOpensSectorFlight()
        {
            string assets = Path.Combine(Root(), "Assets", "_Project");
            string scene = File.ReadAllText(Path.Combine(assets, "Scenes", "Boot.unity"));
            string meta = File.ReadAllText(Path.Combine(assets, "Scripts", "Runtime", "BootLoader.cs.meta"));
            string guid = meta.Substring(meta.IndexOf("guid: ", System.StringComparison.Ordinal) + 6, 32);

            Assert.That(scene.Contains(guid), Is.True);
            Assert.That(scene.Contains("gameScene: SectorFlight"), Is.True);
        }
    }
}
