using System;
using NUnit.Framework;
using Game.Simulation;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Onarılan vagon satırının yanıp sönen çerçevesi.</summary>
    public sealed class RepairFlashTests
    {
        [Test]
        public void Frame_BlinksTwice_ThenGoesOut()
        {
            var flash = new RepairFlash(4, 1.2f, 2);
            Assert.That(flash.AlphaAt(7, 10f), Is.EqualTo(0f));
            flash.Show(7, 10f);
            Assert.That(flash.AlphaAt(7, 10.3f), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(flash.AlphaAt(7, 10.6f), Is.EqualTo(0f).Within(1e-3f), "İki yanış arasında sönmeli.");
            Assert.That(flash.AlphaAt(7, 10.9f), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(flash.AlphaAt(7, 11.2f), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(flash.AlphaAt(7, 11.5f), Is.EqualTo(0f), "Süre bitince bir daha yanmamalı.");
            Assert.That(flash.AlphaAt(8, 10.3f), Is.EqualTo(0f), "Onarılmayan vagon yanmamalı.");
        }

        [Test]
        public void EveryRepairedWagon_FlashesTogether()
        {
            var flash = new RepairFlash(ShipChain.MaxChainLength, 1.2f, 2);
            for (int id = 0; id < ShipChain.MaxChainLength; id++)
            {
                flash.Show(id, 5f);
            }

            for (int id = 0; id < ShipChain.MaxChainLength; id++)
            {
                Assert.That(flash.AlphaAt(id, 5.3f), Is.EqualTo(1f).Within(1e-3f), "Vagon " + id);
            }
        }

        [Test]
        public void RepairedAgain_StartsOver_AndFullListReplacesTheOldest()
        {
            var flash = new RepairFlash(2, 1.2f, 1);
            flash.Show(1, 0f);
            flash.Show(2, 0.1f);
            flash.Show(1, 0.6f);
            flash.Show(3, 0.7f);
            Assert.That(flash.AlphaAt(2, 0.8f), Is.EqualTo(0f), "En eski satır yerini bırakmalı.");
            Assert.That(flash.AlphaAt(1, 1.2f), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(flash.AlphaAt(3, 1.3f), Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void SameWagonTwice_DoesNotPutOutItsNeighbour()
        {
            var flash = new RepairFlash(2, 1.2f, 1);
            flash.Show(1, 0f);
            flash.Show(2, 0.1f);
            flash.Show(2, 0.2f);
            Assert.That(flash.AlphaAt(1, 0.6f), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(flash.AlphaAt(2, 0.8f), Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void RepairAll_FlashesOnlyTheWagonsThatWerePaidFor()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < 3; i++)
            {
                chain.ApplyDamage(chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, 100f)), i == 1 ? 10f : 80f);
            }

            var flash = new RepairFlash(ShipChain.MaxChainLength, 1.2f, 2);
            chain.ModuleRepaired += node => flash.Show(node.Value.ModuleId, 0f);
            StationServices.RepairAllMalfunctioning(
                true, new CreditWallet(1000), chain, new ReputationModel(80f), out int repaired, out _);
            Assert.That(repaired, Is.EqualTo(2));
            Assert.That(flash.AlphaAt(chain.Hull.Next.Value.ModuleId, 0.3f), Is.GreaterThan(0.9f));
            Assert.That(flash.AlphaAt(chain.Hull.Next.Next.Value.ModuleId, 0.3f), Is.EqualTo(0f));
            Assert.That(flash.AlphaAt(chain.Attached.Tail.Value.ModuleId, 0.3f), Is.GreaterThan(0.9f));
        }

        [Test]
        public void ZeroSeconds_ShowsNothing_AndBadValuesAreRejected()
        {
            var flash = new RepairFlash(2, 0f, 2);
            flash.Show(1, 0f);
            Assert.That(flash.AlphaAt(1, 0f), Is.EqualTo(0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RepairFlash(0, 1f, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RepairFlash(1, float.NaN, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RepairFlash(1, 1f, 0));
        }

        [Test]
        public void Flash_AllocatesNothing()
        {
            var flash = new RepairFlash(12, 1.2f, 2);
            Assert.That(() =>
            {
                flash.Show(3, 1f);
                flash.AlphaAt(3, 1.1f);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
