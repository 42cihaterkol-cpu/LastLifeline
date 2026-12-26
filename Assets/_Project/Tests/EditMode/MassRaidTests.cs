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
    /// Katman: <c>Game.Tests.EditMode</c>. Korsanların dayanıklılığı (taret sayısından bağımsız üç mermi) ve TOPLU BASKIN:
    /// nerede, ne sıklıkta, kaç gemiyle geldiği, uyarısı ve koparma sınırı.
    /// </summary>
    public sealed class MassRaidTests
    {
        private const float Dt = 0.02f;
        private const float Cruise = 5f;
        private const float LegLength = 200f;
        private const float StationDistance = 60f;

        private static ShipChain CreateTrain(int turrets, int freights = 2)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            for (int i = 0; i < turrets + freights; i++)
            {
                chain.AddModuleLast(new ModuleSpec(
                    1, i < turrets ? ModuleKind.Turret : ModuleKind.Freight, 10f, 20, maxIntegrity: 5000f));
            }

            return chain;
        }

        private static CorridorCombatSimulation CreateCombat(Action<RaiderSettingsBox> change = null)
        {
            var box = new RaiderSettingsBox { Value = RaiderSettings.Default };
            box.Value.HeavyMaxSpeed = Cruise * 1.15f;
            box.Value.HunterMaxSpeed = Cruise * 1.9f;
            box.Value.HitsToDetach = 1000; // bu testlerde tren kopmasın
            change?.Invoke(box);
            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7f, turretDamage: 30f, turretFireInterval: 0.45f);
            combat.ConfigureRaiders(in box.Value);
            return combat;
        }

        private sealed class RaiderSettingsBox
        {
            public RaiderSettings Value;
        }

        private static void Step(CorridorCombatSimulation combat, ShipChain chain, ref float x)
        {
            x += Cruise * Dt;
            chain.UpdateFollow(new FlightVector2(x, 0f), MathF.PI * 0.5f, x);
            combat.Step(chain, Dt);
        }

        // ------------------------------------------------------------------ Üç mermi

        [TestCase(1, RaiderType.Hunter)]
        [TestCase(1, RaiderType.Heavy)]
        [TestCase(3, RaiderType.Hunter)]
        [TestCase(8, RaiderType.Hunter)]
        [TestCase(8, RaiderType.Heavy)]
        public void Raider_DiesOnTheThirdHit_AfterFiringAtLeastTwice(int turrets, RaiderType type)
        {
            ShipChain chain = CreateTrain(turrets);
            CorridorCombatSimulation combat = CreateCombat();
            int hits = 0;
            int hitsWhenKilled = 0;
            int raiderShots = 0;
            combat.TurretFired += shot =>
            {
                hits++;
                hitsWhenKilled = shot.TargetDestroyed ? hits : hitsWhenKilled;
            };
            combat.RaiderFired += _ => raiderShots++;

            float x = 0f;
            combat.SpawnRaider(chain, type, ThreatSide.Top, 0f);
            for (int i = 0; i < 1000 && combat.CountRaiders() > 0; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(hitsWhenKilled, Is.EqualTo(3));
            Assert.That(hits, Is.EqualTo(3), "Boşa mermi harcanmamalı.");
            Assert.That(raiderShots, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void Raider_IsNotShotWhileApproaching()
        {
            ShipChain chain = CreateTrain(6);
            CorridorCombatSimulation combat = CreateCombat();
            int early = 0;
            float x = 0f;
            int id = combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            combat.SetFocusTarget(id);
            combat.TurretFired += _ => early += StageOf(combat, id) == RaiderStage.Approach ? 1 : 0;
            for (int i = 0; i < 500; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(early, Is.EqualTo(0));
            Assert.That(combat.CountRaiders(), Is.EqualTo(0));
        }

        private static RaiderStage StageOf(CorridorCombatSimulation combat, int id)
        {
            for (int i = 0; i < combat.MaxThreats; i++)
            {
                if (combat.GetThreatSlot(i).ThreatId == id)
                {
                    return combat.GetThreatSlot(i).Stage;
                }
            }

            return RaiderStage.Withdraw;
        }

        [TestCase(1)]
        [TestCase(5)]
        public void HitsToKill_ComeFromTheSettings_NotFromTurretDamage(int hitsToKill)
        {
            ShipChain chain = CreateTrain(4);
            CorridorCombatSimulation combat = CreateCombat(s => s.Value.TurretHitsToKill = hitsToKill);
            int hits = 0;
            combat.TurretFired += _ => hits++;
            float x = 0f;
            combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            for (int i = 0; i < 1000 && combat.CountRaiders() > 0; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(hits, Is.EqualTo(hitsToKill));
        }

        [Test]
        public void Asteroids_StillTakeTheFullTurretDamage_WithoutAPause()
        {
            ShipChain chain = CreateTrain(2);
            CorridorCombatSimulation combat = CreateCombat();
            float damage = 0f;
            int destroyed = 0;
            combat.TurretFired += shot =>
            {
                damage += shot.Damage;
                destroyed += shot.TargetDestroyed ? 1 : 0;
            };
            float x = 0f;
            Step(combat, chain, ref x);
            FlightVector2 turret = chain.Hull.Next.Value.Position;
            combat.SpawnSideThreat(ThreatKind.SingleAsteroid, ThreatSide.Top, new FlightVector2(turret.X, turret.Z + 5f),
                default, 0f, 10f, hitPoints: 60f, damage: 10f);
            Step(combat, chain, ref x);

            Assert.That(destroyed, Is.EqualTo(1), "İki taret aynı adımda 60 canı bitirmeli.");
            Assert.That(damage, Is.EqualTo(60f));
        }

        [Test]
        public void ProtectedFocusTarget_LetsTurretsShootSomethingElse()
        {
            ShipChain chain = CreateTrain(1);
            CorridorCombatSimulation combat = CreateCombat(s => s.Value.HitPauseSeconds = 5f);
            int target = 0;
            combat.TurretFired += shot => target = shot.TargetThreatId;
            float x = 0f;
            int raider = combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            combat.SetFocusTarget(raider);
            for (int i = 0; i < 500 && target != raider; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(target, Is.EqualTo(raider));
            FlightVector2 turret = chain.Hull.Next.Value.Position;
            int asteroid = combat.SpawnSideThreat(ThreatKind.SingleAsteroid, ThreatSide.Bottom,
                new FlightVector2(turret.X + 2f, turret.Z - 5f), default, 0f, 10f, hitPoints: 60f, damage: 10f);
            for (int i = 0; i < 30; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(target, Is.EqualTo(asteroid));
        }

        // ------------------------------------------------------------------ TOPLU BASKIN kararı

        private static RaidSettings Raids() => new RaidSettings
        {
            SafeChance = 0.1f, ShortcutChance = 0.4f, MaxShips = 2, HeavyShare = 0.7f, GraceSeconds = 2.5f,
            StationMargin = 10f, WarningSeconds = 1.2f, ShipStaggerSeconds = 0.6f, MassChance = 0.3f, MassShips = 3,
        };

        private static bool Start(RaidSchedule raids, bool shortcut, bool storm, in RaidSettings settings)
        {
            raids.BeginLeg(shortcut, in settings);
            return raids.TryStart(100f, LegLength, StationDistance, 60f, false, in settings, isDangerousLine: shortcut || storm);
        }

        [Test]
        public void MassRaid_NeverComesOnACalmSafeLine()
        {
            RaidSettings settings = Raids();
            settings.SafeChance = 1f;
            settings.MassChance = 1f;
            var raids = new RaidSchedule(5u);
            for (int i = 0; i < 500; i++)
            {
                Assert.That(Start(raids, shortcut: false, storm: false, in settings), Is.True);
                Assert.That(raids.IsMassRaid, Is.False);
            }

            Assert.That(Start(raids, shortcut: false, storm: true, in settings), Is.True);
            Assert.That(raids.IsMassRaid, Is.True, "Fırtınalı güvenli hatta çıkabilmeli.");
            raids.BeginLeg(false, in settings);
            Assert.That(raids.IsMassRaid, Is.False, "Yeni etap eski baskını taşımamalı.");
        }

        [Test]
        public void MassRaids_AreAboutAQuarterOfAllRaids()
        {
            // Güvenli ve kestirme etaplar yarı yarıya, fırtına yok
            RaidSettings settings = Raids();
            var raids = new RaidSchedule(11u);
            int all = 0;
            int mass = 0;
            for (int i = 0; i < 40000; i++)
            {
                if (Start(raids, shortcut: i % 2 == 0, storm: false, in settings))
                {
                    all++;
                    mass += raids.IsMassRaid ? 1 : 0;
                }
            }

            Assert.That((float)mass / all, Is.EqualTo(0.25f).Within(0.03f));
        }

        [Test]
        public void MassRaid_HasThreeShips_AndNormalRaidsAtMostTwo()
        {
            RaidSettings settings = Raids();
            settings.ShortcutChance = 1f;
            var raids = new RaidSchedule(7u);
            int massSeen = 0;
            for (int i = 0; i < 400; i++)
            {
                Start(raids, shortcut: true, storm: false, in settings);
                int ships = 0;
                while (raids.TryNextShip(in settings, out _))
                {
                    ships++;
                }

                Assert.That(ships, Is.InRange(raids.IsMassRaid ? 3 : 1, raids.IsMassRaid ? 3 : 2));
                massSeen += raids.IsMassRaid ? 1 : 0;
            }

            Assert.That(massSeen, Is.GreaterThan(50));
        }

        /// <summary>Toplu baskın kararı eski rastgele sayı sırasını değiştirmez: normal baskınlar aynı gemilerle gelir.</summary>
        [Test]
        public void MassDecision_DoesNotDisturbTheOldRandomOrder()
        {
            RaidSettings settings = Raids();
            settings.ShortcutChance = 1f;
            settings.MassChance = 0f;
            var plain = new RaidSchedule(21u);
            var checkedLine = new RaidSchedule(21u);
            for (int i = 0; i < 300; i++)
            {
                plain.BeginLeg(true, in settings);
                plain.TryStart(100f, LegLength, StationDistance, 60f, false, in settings);
                Start(checkedLine, shortcut: true, storm: false, in settings);
                bool more;
                do
                {
                    more = plain.TryNextShip(in settings, out RaidOrder a);
                    Assert.That(checkedLine.TryNextShip(in settings, out RaidOrder b), Is.EqualTo(more));
                    Assert.That(b.Type, Is.EqualTo(a.Type));
                    Assert.That(b.Side, Is.EqualTo(a.Side));
                }
                while (more);
            }
        }

        // ------------------------------------------------------------------ Sahadaki toplu baskın

        [Test]
        public void ThreeShips_ComeThroughTheQueue_AndDoNotOverlap()
        {
            ShipChain chain = CreateTrain(0, freights: 5);
            CorridorCombatSimulation combat = CreateCombat(s => s.Value.MaxShips = 3);
            combat.QueueRaider(RaiderType.Hunter, ThreatSide.Top, 0.5f, 0f);
            combat.QueueRaider(RaiderType.Hunter, ThreatSide.Bottom, 0.5f, 0.6f);
            combat.QueueRaider(RaiderType.Hunter, ThreatSide.Top, 0.5f, 0.6f);
            int shots = 0;
            var shooters = new System.Collections.Generic.HashSet<int>();
            combat.RaiderFired += shot =>
            {
                shots++;
                shooters.Add(shot.ThreatId);
            };

            float x = 0f;
            int most = 0;
            float closest = float.MaxValue;
            for (int i = 0; i < 900; i++)
            {
                Step(combat, chain, ref x);
                most = Math.Max(most, combat.CountRaiders());
                closest = Math.Min(closest, ClosestEscorts(combat));
            }

            Assert.That(most, Is.EqualTo(3));
            Assert.That(shooters.Count, Is.EqualTo(3), "Üç gemi de ateş edebilmeli.");
            Assert.That(closest, Is.GreaterThan(1.2f), "Aynı yandaki iki gemi üst üste binmemeli.");
        }

        private static float ClosestEscorts(CorridorCombatSimulation combat)
        {
            float closest = float.MaxValue;
            for (int i = 0; i < combat.MaxThreats; i++)
            {
                SideThreatState a = combat.GetThreatSlot(i);
                for (int j = i + 1; j < combat.MaxThreats && a.IsActive && a.Stage == RaiderStage.Escort; j++)
                {
                    SideThreatState b = combat.GetThreatSlot(j);
                    if (b.IsActive && b.Stage == RaiderStage.Escort)
                    {
                        float dx = a.Position.X - b.Position.X;
                        float dz = a.Position.Z - b.Position.Z;
                        closest = MathF.Min(closest, MathF.Sqrt((dx * dx) + (dz * dz)));
                    }
                }
            }

            return closest;
        }

        [Test]
        public void MassRaid_CutsOnTheFourthHit_AndWarnsOnTheThird()
        {
            ShipChain chain = CreateTrain(0, freights: 1);
            var alerts = new SystemAlerts();
            CorridorCombatSimulation combat = CreateCombat(s => s.Value.HitsToDetach = 4);
            int shots = 0;
            int cutAt = 0;
            int warnedAt = 0;
            combat.RaiderFired += shot =>
            {
                shots++;
                cutAt = shot.SegmentDetached ? shots : cutAt;
                alerts.Evaluate(chain, 80f, 100f, Dt);
                if (warnedAt == 0 && alerts.VisibleCount > 0 && alerts.GetVisible(0).Kind == SystemAlertKind.CouplingAtRisk)
                {
                    warnedAt = shots;
                }
            };
            float x = 0f;
            combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            for (int i = 0; i < 1000 && cutAt == 0; i++)
            {
                Step(combat, chain, ref x);
            }

            Assert.That(warnedAt, Is.EqualTo(3));
            Assert.That(cutAt, Is.EqualTo(4));
        }

        // ------------------------------------------------------------------ Uyarı ve asset

        [Test]
        public void Alert_ShowsTheNameForSixSeconds_WithOneSound()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            var alerts = new SystemAlerts();
            alerts.NotifyMassRaid();
            Assert.That(alerts.Evaluate(chain, 10f, 100f, Dt), Is.True);
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.MassRaid), "En üstte olmalı.");
            Assert.That(alerts.VisibleCount, Is.EqualTo(2)); // yakıt uyarısı altta
            Assert.That(alerts.Evaluate(chain, 10f, 100f, 5f), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(2));
            alerts.Evaluate(chain, 10f, 100f, 1f);
            Assert.That(alerts.VisibleCount, Is.EqualTo(1));

            var alert = new SystemAlertEntry(SystemAlertKind.MassRaid, -1, ModuleKind.Hull, 0);
            Assert.That(new AlertBanners(new[] { "Kokpit" }).TextOf(in alert), Is.EqualTo("TOPLU BASKIN: Korsan filosu yaklaşıyor!"));
        }

        [Test]
        public void Alert_IsForgottenOnRewind()
        {
            var alerts = new SystemAlerts();
            alerts.NotifyMassRaid();
            alerts.Clear();
            Assert.That(alerts.Evaluate(new ShipChain(ModuleSpec.CreateHull()), 80f, 100f, Dt), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));
        }

        [Test]
        public void WaveAsset_HoldsTheNumbers()
        {
            var asset = AssetDatabase.LoadAssetAtPath<RaiderWaveDefinition>("Assets/_Project/Data/RaiderWaveDef.asset");
            Assert.That(asset != null, Is.True);
            Assert.That(asset.TurretHitsToKill, Is.EqualTo(3));
            Assert.That(asset.HitPauseSeconds, Is.EqualTo(1.3f));
            Assert.That(asset.LaneGap, Is.EqualTo(1.6f));
            Assert.That(asset.MassRaidChance, Is.EqualTo(0.3f));
            Assert.That(asset.MassRaidShips, Is.EqualTo(3));

            RaiderSettings normal = asset.ToSettings(1f);
            RaiderSettings mass = asset.ToSettings(1f, massRaid: true);
            Assert.That(normal.HitsToDetach, Is.EqualTo(3));
            Assert.That(normal.MaxShips, Is.EqualTo(2));
            Assert.That(mass.HitsToDetach, Is.EqualTo(4));
            Assert.That(mass.MaxShips, Is.EqualTo(3));
        }

        [Test]
        public void ImpossibleSettings_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateCombat(s => s.Value.TurretHitsToKill = 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateCombat(s => s.Value.HitPauseSeconds = -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateCombat(s => s.Value.LaneGap = -1f));
        }

        [Test]
        public void MassRaid_DoesNotAllocate()
        {
            ShipChain chain = CreateTrain(3);
            CorridorCombatSimulation combat = CreateCombat(s => s.Value.MaxShips = 3);
            var raids = new RaidSchedule(3u);
            var alerts = new SystemAlerts();
            RaidSettings settings = Raids();
            settings.ShortcutChance = 1f;
            settings.MassChance = 1f;
            float x = 0f;
            TestDelegate raid = () =>
            {
                Start(raids, shortcut: true, storm: false, in settings);
                alerts.NotifyMassRaid();
                while (raids.TryNextShip(in settings, out RaidOrder ship))
                {
                    combat.QueueRaider(ship.Type, ship.Side, ship.WarningSeconds, ship.DelaySeconds);
                }

                for (int i = 0; i < 1500; i++)
                {
                    Step(combat, chain, ref x);
                    alerts.Evaluate(chain, 80f, 100f, Dt);
                }
            };

            raid();
            Assert.That(raid, Is.Not.AllocatingGCMemory());
        }
    }
}
