using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>PDF "Scenes": oyun <c>Boot</c>'tan açılır ve <c>SectorFlight</c> oynanabilir hâlde gelir.</summary>
    public sealed class SceneFlowTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator Boot_OpensSectorFlight_ReadyToPlay()
        {
            var loaded = new List<string>();
            void Remember(Scene scene, LoadSceneMode mode) => loaded.Add(scene.name);

            SceneManager.sceneLoaded += Remember;
            try
            {
                SceneManager.LoadScene(BootScene);
                float deadline = Time.realtimeSinceStartup + 20f;
                while (!loaded.Contains(GameScene) && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }
            }
            finally
            {
                SceneManager.sceneLoaded -= Remember;
            }

            Assert.That(loaded, Is.EqualTo(new[] { BootScene, GameScene }));
            yield return null;
            yield return null;

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameScene));
            FindGameObjects();
            Assert.That(Hud.Plan.IsDocked, Is.True, "Oyun istasyonda başlamalı.");
            Assert.That(Ship.IsDocked, Is.True);
            Assert.That(Hud.IsGameOver, Is.False);
            Assert.That(Chain.AttachedCount, Is.GreaterThan(1), "Başlangıç vagonları bağlanmadı.");
            AssertTrainIsWhole("Açılış");
        }
    }
}
