using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.PlayMode
{
    /// <summary>Korsan gemileri hiç ters dönmez, iki tür ayrı modeldir; mermi ve patlama kutuyla çizilmez.</summary>
    public sealed class ThreatModelPlayTests : SectorFlightFixture
    {
        [TestCase(true)]
        [TestCase(false)]
        public void RaiderRotation_KeepsTheTopUp_AndPointsTheNose(bool noseIsBackward)
        {
            Vector3 nose = noseIsBackward ? Vector3.left : Vector3.right;
            var headings = new[]
            {
                new Vector3(8f, 0f, 0f), new Vector3(8f, 0f, 1e-6f), new Vector3(8f, 0f, -1e-6f), new Vector3(8f, 0f, 0.01f),
                new Vector3(8f, 0f, 12f), new Vector3(8f, 0f, -12f), new Vector3(-8f, 0f, 0f), new Vector3(0f, 0f, 5f),
            };
            foreach (Vector3 heading in headings)
            {
                Quaternion rotation = SectorPoolManager.RaiderRotation(heading, noseIsBackward);
                Assert.That(Vector3.Dot(rotation * Vector3.up, Vector3.up), Is.GreaterThan(0.999f), "Ters döndü: " + heading);
                Assert.That(Vector3.Dot(rotation * nose, heading.normalized), Is.GreaterThan(0.999f), "Burun yanlış: " + heading);
            }
        }

        [UnityTest]
        public IEnumerator Raiders_StayUpright_AndUseTheirOwnModel()
        {
            yield return LoadGame();
            var pools = Object.FindAnyObjectByType<SectorPoolManager>();
            Depart(threats: true);

            // Taretler korsanı düşürmesin: yanımızda uzun süre düz uçmaları gerekir
            TurretSpec blind = TurretSpec.Default;
            blind.Range = 0.01f;
            Defense.ConfigureTurrets(blind);
            Assert.That(Defense.Combat.SpawnRaider(Chain, RaiderType.Heavy, ThreatSide.Top, 0f), Is.Not.EqualTo(0));
            Assert.That(Defense.Combat.SpawnRaider(Chain, RaiderType.Hunter, ThreatSide.Bottom, 0f), Is.Not.EqualTo(0));

            bool heavySeen = false;
            bool hunterSeen = false;
            float end = Time.time + 12f;
            while (Time.time < end)
            {
                yield return null;
                foreach (MeshFilter part in pools.GetComponentsInChildren<MeshFilter>(false))
                {
                    bool heavy = part.sharedMesh != null && part.sharedMesh.name == "Enemy_Raider";
                    bool hunter = part.sharedMesh != null && part.sharedMesh.name == "Enemy_Hunter";
                    if (!heavy && !hunter)
                    {
                        continue;
                    }

                    heavySeen |= heavy;
                    hunterSeen |= hunter;
                    Transform holder = part.transform;
                    while (holder.name != "ThreatModel")
                    {
                        holder = holder.parent;
                    }

                    Assert.That(holder.up.y, Is.GreaterThan(0.999f), part.sharedMesh.name + " ters döndü.");
                }
            }

            Assert.That(heavySeen, Is.True, "Ağır akıncı kendi modeliyle görünmeli.");
            Assert.That(hunterSeen, Is.True, "Hızlı avcı kendi modeliyle görünmeli.");
        }

        [UnityTest]
        public IEnumerator Debris_ComesFromThePool_Vanishes_AndDoesNotAllocate()
        {
            yield return LoadGame();
            var pools = Object.FindAnyObjectByType<SectorPoolManager>();
            DebrisSettings settings = DebrisSettings.Rock;
            uint seed = 1u;
            TestDelegate bursts = () =>
            {
                pools.SpawnDebris(DebrisKind.Rock, Vector3.zero, Vector3.zero, in settings, seed++);
                pools.SpawnDebris(DebrisKind.Metal, Vector3.zero, Vector3.right, in settings, seed++);
            };

            bursts();
            Assert.That(pools.ActiveDebrisCount, Is.EqualTo(settings.Pieces * 2));
            Assert.That(bursts, Is.Not.AllocatingGCMemory());

            for (int i = 0; i < 40; i++)
            {
                bursts();
            }

            Assert.That(pools.ActiveDebrisCount, Is.EqualTo(pools.DebrisPoolSize), "Havuz dolunca yeni nesne üretilmemeli.");
            yield return new WaitForSeconds(settings.LifetimeMax + 0.3f);
            Assert.That(pools.ActiveDebrisCount, Is.EqualTo(0), "Parçalar kaybolup havuza dönmeli.");
        }

        [UnityTest]
        public IEnumerator Shots_AreNotDrawnAsBoxes()
        {
            yield return LoadGame();
            var pools = Object.FindAnyObjectByType<SectorPoolManager>();
            PooledEntity shot = pools.SpawnProjectile(Vector3.zero, Quaternion.identity, Vector3.forward, 1f);
            int visible = 0;
            foreach (MeshRenderer part in shot.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (part.enabled)
                {
                    visible++;
                    Assert.That(part.GetComponent<MeshFilter>().sharedMesh.name, Is.EqualTo("Shot_Turret"));
                }
            }

            Assert.That(visible, Is.EqualTo(1));
        }
    }
}
