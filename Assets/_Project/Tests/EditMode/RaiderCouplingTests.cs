using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Korsan isabetlerinin vagon bağlantısını koparması: sayma, kopma, uyarı,
    /// baskın sonunda sıfırlama, geri sarma ve yeniden bağlanma.
    /// </summary>
    public sealed class RaiderCouplingTests
    {
        private const float Dt = 0.02f;
        private const float Cruise = 5f;

        private static ShipChain CreateTrain(int wagons = 3, float integrity = 500f)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            for (int i = 0; i < wagons; i++)
            {
                chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: integrity));
            }

            return chain;
        }

        private static CorridorCombatSimulation CreateCombat(int hitsToDetach = 3)
        {
            var combat = new CorridorCombatSimulation(maxThreats: 16);
            RaiderSettings settings = RaiderSettings.Default;
            settings.HeavyMaxSpeed = Cruise * 1.15f;
            settings.HunterMaxSpeed = Cruise * 1.9f;
            settings.HitsToDetach = hitsToDetach;
            combat.ConfigureRaiders(in settings);
            return combat;
        }

        private static void Step(CorridorCombatSimulation combat, ShipChain chain, ref float x)
        {
            x += Cruise * Dt;
            chain.UpdateFollow(new FlightVector2(x, 0f), MathF.PI * 0.5f, x);
            combat.Step(chain, Dt);
        }

        private static int MostHits(ShipChain chain)
        {
            int most = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                most = Math.Max(most, n.Value.RaiderHits);
            }

            return most;
        }

        /// <summary>Baskını başlatır ve bir vagon <paramref name="hits"/> isabet alana dek ilerletir.</summary>
        private static void RunUntilHits(CorridorCombatSimulation combat, ShipChain chain, ref float x, int hits)
        {
            combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            for (int i = 0; i < 1500 && MostHits(chain) < hits; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(MostHits(chain), Is.EqualTo(hits));
        }

        [Test]
        public void ThirdHitOnSameWagon_DetachesItAndEverythingBehind()
        {
            ShipChain chain = CreateTrain();
            DLNode<ShipModuleState> first = chain.Hull.Next;
            DLNode<ShipModuleState> second = first.Next;
            Assert.That(chain.RegisterRaiderHit(second, 3), Is.False);
            Assert.That(chain.RegisterRaiderHit(second, 3), Is.False);
            Assert.That(chain.AttachedCount, Is.EqualTo(4));

            var drift = new FlightVector2(-1.5f, 0f);
            Assert.That(chain.RegisterRaiderHit(second, 3, drift), Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
            Assert.That(chain.Attached.Tail, Is.SameAs(first));
            Assert.That(chain.TotalDetachedModuleCount, Is.EqualTo(2));
            Assert.That(chain.GetDetachedSegment(0).Head, Is.SameAs(second));
            Assert.That(second.Value.Velocity.X, Is.EqualTo(-1.5f));
            Assert.That(second.Value.RaiderHits, Is.EqualTo(0));
            Assert.That(second.Value.Integrity, Is.EqualTo(500f), "Kopma ayrıca can götürmemeli.");
        }

        [Test]
        public void HitsOnDifferentWagons_AreCountedSeparately()
        {
            ShipChain chain = CreateTrain();
            for (DLNode<ShipModuleState> n = chain.Hull.Next; n != null; n = n.Next)
            {
                Assert.That(chain.RegisterRaiderHit(n, 3), Is.False);
                Assert.That(chain.RegisterRaiderHit(n, 3), Is.False);
            }

            Assert.That(chain.AttachedCount, Is.EqualTo(4));
        }

        [Test]
        public void Cockpit_NeverDetaches_AndNeverWarns()
        {
            ShipChain chain = CreateTrain();
            for (int i = 0; i < 10; i++)
            {
                Assert.That(chain.RegisterRaiderHit(chain.Hull, 3), Is.False);
            }

            Assert.That(chain.AttachedCount, Is.EqualTo(4));
            Assert.That(chain.Hull.Value.RaiderHits, Is.EqualTo(0));
            Assert.That(chain.IsCouplingAtRisk(in chain.Hull.Value), Is.False);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(5)]
        public void HitLimit_ComesFromSettings(int limit)
        {
            ShipChain chain = CreateTrain(wagons: 1); // her isabet aynı vagona gider
            CorridorCombatSimulation combat = CreateCombat(limit);
            float x = 0f;
            int shots = 0;
            int shotsAtCut = 0;
            combat.RaiderFired += shot =>
            {
                shots++;
                if (shot.SegmentDetached)
                {
                    shotsAtCut = shots;
                }
            };

            combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            for (int i = 0; i < 1500 && shotsAtCut == 0; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(shotsAtCut, Is.EqualTo(limit));
            Assert.That(chain.AttachedCount, Is.EqualTo(1));
        }

        [Test]
        public void RaiderSettings_RejectHitLimitBelowOne()
        {
            RaiderSettings settings = RaiderSettings.Default;
            settings.HitsToDetach = 0;
            Assert.Throws<ArgumentOutOfRangeException>(() => new CorridorCombatSimulation().ConfigureRaiders(in settings));
        }

        [Test]
        public void Raid_CutsTheCoupling_AndDamageStaysTheSame()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            int shots = 0;
            int cuts = 0;
            combat.RaiderFired += shot =>
            {
                shots++;
                cuts += shot.SegmentDetached ? 1 : 0;
            };

            float x = 0f;
            combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            for (int i = 0; i < 1500 && cuts == 0; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(cuts, Is.EqualTo(1));
            Assert.That(chain.TotalDetachedModuleCount, Is.GreaterThan(0));
            Assert.That(chain.AttachedCount + chain.TotalDetachedModuleCount, Is.EqualTo(4), "Vagon kaybolmamalı.");
            Assert.That(TotalDamage(chain), Is.EqualTo(shots * 8f).Within(1e-3f));
        }

        private static float TotalDamage(ShipChain chain)
        {
            float lost = 0f;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                lost += n.Value.MaxIntegrity - n.Value.Integrity;
            }

            for (int s = 0; s < chain.MaxDetachedSegmentSlots; s++)
            {
                for (DLNode<ShipModuleState> n = chain.GetDetachedSegment(s).Head; n != null; n = n.Next)
                {
                    lost += n.Value.MaxIntegrity - n.Value.Integrity;
                }
            }

            return lost;
        }

        [Test]
        public void ShotThatDestroysTheWagon_ExplodesAsBefore()
        {
            ShipChain chain = CreateTrain(wagons: 2, integrity: 24f); // 3 x 8 hasar = patlama
            CorridorCombatSimulation combat = CreateCombat();
            int destroyed = 0;
            chain.ModuleDestroyed += _ => destroyed++;
            float x = 0f;
            combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            for (int i = 0; i < 1500 && destroyed == 0 && chain.TotalDetachedModuleCount == 0; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(destroyed, Is.EqualTo(1));
            Assert.That(chain.AttachedCount + chain.TotalDetachedModuleCount, Is.EqualTo(2));
        }

        [Test]
        public void HitCounts_ResetWhenTheLastRaiderIsGone()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            float x = 0f;
            RunUntilHits(combat, chain, ref x, 2);

            combat.WithdrawRaiders();
            Step(combat, chain, ref x);
            Assert.That(combat.CountRaiders(), Is.EqualTo(1));
            Assert.That(MostHits(chain), Is.EqualTo(2), "Gemi hâlâ sahadayken sayı durmalı.");

            for (int i = 0; i < 400 && combat.CountRaiders() > 0; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(combat.CountRaiders(), Is.EqualTo(0));
            Assert.That(MostHits(chain), Is.EqualTo(0));
        }

        [Test]
        public void HitCounts_StayWhileAnotherShipIsQueued()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            chain.RegisterRaiderHit(chain.Hull.Next, 3);
            combat.QueueRaider(RaiderType.Heavy, ThreatSide.Top, 0f, delaySeconds: 1f);
            float x = 0f;
            Step(combat, chain, ref x);
            Assert.That(combat.CountRaiders(), Is.EqualTo(0));
            Assert.That(MostHits(chain), Is.EqualTo(1));
        }

        [Test]
        public void Reset_AlsoClearsDetachedWagons()
        {
            ShipChain chain = CreateTrain();
            DLNode<ShipModuleState> last = chain.Attached.Tail;
            chain.RegisterRaiderHit(last, 3);
            Assert.That(chain.TryBreakAfter(chain.Hull), Is.True);
            Assert.That(last.Value.RaiderHits, Is.EqualTo(1));
            chain.ResetRaiderHits();
            Assert.That(last.Value.RaiderHits, Is.EqualTo(0));
        }

        [Test]
        public void Rewind_RestoresHitCounts_AndTheCutWagons()
        {
            ShipChain chain = CreateTrain();
            DLNode<ShipModuleState> second = chain.Hull.Next.Next;
            var recorder = new BlackBoxRecorder();
            var flight = new ShipFlightState(new FlightVector2(0f, 0f), new FlightVector2(5f, 0f), 1.5f, 0f, 100f, 100f);

            chain.RegisterRaiderHit(second, 3);
            recorder.Record(chain, in flight, 0f); // 1 isabet
            chain.RegisterRaiderHit(second, 3);
            recorder.Record(chain, in flight, 0f); // 2 isabet
            Assert.That(chain.RegisterRaiderHit(second, 3), Is.True);
            recorder.Record(chain, in flight, 0f); // koptu

            Assert.That(recorder.TryRewind(chain, 2, out _, out _), Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(4));
            Assert.That(chain.Hull.Next.Next.Value.RaiderHits, Is.EqualTo(2));
            Assert.That(recorder.TryRewind(chain, 1, out _, out _), Is.True);
            Assert.That(chain.Hull.Next.Next.Value.RaiderHits, Is.EqualTo(1));
        }

        [Test]
        public void CutWagons_CanBeCoupledAgain_AndStartFromZero()
        {
            ShipChain chain = CreateTrain();
            DLNode<ShipModuleState> second = chain.Hull.Next.Next;
            for (int i = 0; i < 3; i++)
            {
                chain.RegisterRaiderHit(second, 3);
            }

            Assert.That(chain.AttachedCount, Is.EqualTo(2));

            // Kopan parça yerinde durur; bekleme süresi dolunca tren ona yanaşıp bağlanır
            bool coupled = false;
            for (int i = 0; i < 1000 && !coupled; i++)
            {
                chain.StepDetached(Dt);
                coupled = chain.TryRecouple();
            }

            Assert.That(coupled, Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(4));
            Assert.That(chain.RegisterRaiderHit(second, 3), Is.False);
            Assert.That(second.Value.RaiderHits, Is.EqualTo(1));
        }

        [Test]
        public void Alert_StartsAtSecondHit_AndEndsWhenCutOrReset()
        {
            ShipChain chain = CreateTrain();
            DLNode<ShipModuleState> second = chain.Hull.Next.Next;
            var alerts = new SystemAlerts();

            chain.RegisterRaiderHit(second, 3);
            Assert.That(alerts.Evaluate(chain, 80f, 100f, Dt), Is.False);
            chain.RegisterRaiderHit(second, 3);
            Assert.That(alerts.Evaluate(chain, 80f, 100f, Dt), Is.True, "Ses 2. isabette çalmalı.");
            Assert.That(alerts.VisibleCount, Is.EqualTo(1));
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.CouplingAtRisk));
            Assert.That(alerts.GetVisible(0).ModuleId, Is.EqualTo(second.Value.ModuleId));
            Assert.That(alerts.GetVisible(0).WagonIndex, Is.EqualTo(2));
            Assert.That(alerts.Evaluate(chain, 80f, 100f, Dt), Is.False, "Aynı uyarı sesi tekrarlamamalı.");

            chain.ResetRaiderHits();
            alerts.Evaluate(chain, 80f, 100f, Dt);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));

            for (int i = 0; i < 3; i++)
            {
                chain.RegisterRaiderHit(second, 3);
            }

            alerts.Evaluate(chain, 80f, 100f, Dt);
            Assert.That(alerts.VisibleCount, Is.EqualTo(1));
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.WagonDetached));
        }

        [Test]
        public void Alert_TextNamesTheWagon()
        {
            string[] kinds = new string[Enum.GetValues(typeof(ModuleKind)).Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                kinds[i] = ((ModuleKind)i).ToString();
            }

            kinds[(int)ModuleKind.Freight] = "Yük";
            var alert = new SystemAlertEntry(SystemAlertKind.CouplingAtRisk, 7, ModuleKind.Freight, 2);
            Assert.That(new AlertBanners(kinds).TextOf(in alert), Is.EqualTo("Bağlantı tehlikede: #2 Yük"));
        }

        [Test]
        public void WaveAsset_HoldsTheHitLimit()
        {
            var asset = AssetDatabase.LoadAssetAtPath<RaiderWaveDefinition>("Assets/_Project/Data/RaiderWaveDef.asset");
            Assert.That(asset != null, Is.True);
            Assert.That(asset.HitsToDetach, Is.EqualTo(3));
            Assert.That(asset.ToSettings(1f).HitsToDetach, Is.EqualTo(3));
        }

        [Test]
        public void HitCutAlertAndReset_DoNotAllocate()
        {
            ShipChain chain = CreateTrain();
            var alerts = new SystemAlerts();
            TestDelegate cutAndCouple = () =>
            {
                DLNode<ShipModuleState> second = chain.Hull.Next.Next;
                chain.RegisterRaiderHit(second, 3);
                chain.RegisterRaiderHit(second, 3);
                alerts.Evaluate(chain, 80f, 100f, Dt);
                chain.RegisterRaiderHit(second, 3);
                chain.ResetRaiderHits();
                for (int i = 0; i < 1000 && !chain.TryRecouple(); i++)
                {
                    chain.StepDetached(Dt);
                }
            };

            cutAndCouple();
            Assert.That(chain.AttachedCount, Is.EqualTo(4));
            Assert.That(cutAndCouple, Is.Not.AllocatingGCMemory());
        }
    }
}
