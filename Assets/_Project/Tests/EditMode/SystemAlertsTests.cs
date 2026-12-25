using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="SystemAlerts"/> saf C# sistem uyarı kuralları:
    /// tüm 6 eşik, vagon kimliği, durum düzelene kadar tek ses, aciliyet sıralaması, en fazla 3 satır ve Zero-GC.
    /// </summary>
    public class SystemAlertsTests
    {
        private static ModuleSpec BioSpec(float decaySeconds = 60f)
            => new ModuleSpec(1, ModuleKind.BioCargo, 12f, 20, maxIntegrity: 100f, baseDecaySeconds: decaySeconds);

        private static ModuleSpec TurretSpec()
            => new ModuleSpec(4, ModuleKind.Turret, 15f, 0, maxIntegrity: 100f);

        private static ModuleSpec FreightSpec()
            => new ModuleSpec(3, ModuleKind.Freight, 25f, 40, maxIntegrity: 140f);

        [Test]
        public void Thresholds_DetectFuelBioAmmoHealthDetachedAndDestroyed_WithWagonIdentity()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioSpec(decaySeconds: 40f));
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec());
            DLNode<ShipModuleState> freight = chain.AddModuleLast(FreightSpec());

            var alerts = new SystemAlerts();

            // Sağlıklı trende uyarı yok
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));

            // 1) Yakıt %25 altı
            Assert.That(alerts.Evaluate(chain, fuel: 24f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.VisibleCount, Is.EqualTo(1));
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.FuelLow));

            // 2) Boş biyo vagon 20 sn altı uyarısı vermez; yüklüyken 19 sn'de verir
            bio.Value.RemainingDecaySeconds = 15f;
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));

            chain.LoadPayload(bio, 10);
            bio.Value.RemainingDecaySeconds = 19f;
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.BioCargoExpiring));
            Assert.That(alerts.GetVisible(0).ModuleId, Is.EqualTo(bio.Value.ModuleId));
            Assert.That(alerts.GetVisible(0).ModuleKind, Is.EqualTo(ModuleKind.BioCargo));
            Assert.That(alerts.GetVisible(0).WagonIndex, Is.EqualTo(1));

            // 3) Taret mermisi %20 altı (< 12 / 60)
            bio.Value.RemainingDecaySeconds = 35f;
            turret.Value.ShotsFired = ShipModuleState.TurretAmmoCapacity - 12; // tam %20 -> uyarı yok
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));

            turret.Value.ShotsFired = ShipModuleState.TurretAmmoCapacity - 11; // %18.3 -> uyarı var
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.TurretAmmoLow));
            Assert.That(alerts.GetVisible(0).ModuleId, Is.EqualTo(turret.Value.ModuleId));
            Assert.That(alerts.GetVisible(0).WagonIndex, Is.EqualTo(2));

            // 4) Vagon canı %30 altı (<= %30)
            turret.Value.ShotsFired = 0;
            chain.ApplyDamage(freight, 98f); // 42/140 = %30
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.WagonHealthCritical));
            Assert.That(alerts.GetVisible(0).ModuleId, Is.EqualTo(freight.Value.ModuleId));
            Assert.That(alerts.GetVisible(0).ModuleKind, Is.EqualTo(ModuleKind.Freight));
            Assert.That(alerts.GetVisible(0).WagonIndex, Is.EqualTo(3));

            // 5) Vagon koptu (enkazlar kopuk vagon uyarısı vermez)
            chain.RepairModuleFull(freight);
            chain.SpawnDerelictWagon(BioSpec(), new FlightVector2(-10f, 0f), 0f, DerelictRevealOutcome.None);
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));

            Assert.That(chain.TryBreakAfter(turret), Is.True);
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.WagonDetached));
            Assert.That(alerts.GetVisible(0).ModuleKind, Is.EqualTo(ModuleKind.Freight));

            // 6) Vagon patladı (süresi dolunca kaybolur)
            chain.AbandonDetached();
            alerts.NotifyWagonDestroyed(moduleId: 99, ModuleKind.Turret);
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.WagonDestroyed));
            Assert.That(alerts.GetVisible(0).ModuleKind, Is.EqualTo(ModuleKind.Turret));

            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: SystemAlerts.DestroyedAlertDurationSeconds), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));
        }

        [Test]
        public void AlertSound_PlaysOnceUntilConditionRecovers_ThenReArms()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            var alerts = new SystemAlerts();

            // Yakıt %25 altına inince ilk karede ses çalar, sonraki karelerde tekrarlamaz
            Assert.That(alerts.Evaluate(chain, fuel: 20f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.Evaluate(chain, fuel: 18f, maxFuel: 100f, deltaTime: 0.02f), Is.False);
            Assert.That(alerts.Evaluate(chain, fuel: 15f, maxFuel: 100f, deltaTime: 0.02f), Is.False);

            // Yakıt düzelince (%25+) uyarı kalkar
            Assert.That(alerts.Evaluate(chain, fuel: 50f, maxFuel: 100f, deltaTime: 0.02f), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));

            // Tekrar %25 altına düşünce yeniden bir kez ses çalar
            Assert.That(alerts.Evaluate(chain, fuel: 24f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.Evaluate(chain, fuel: 23f, maxFuel: 100f, deltaTime: 0.02f), Is.False);
        }

        [Test]
        public void MultipleAlerts_SortedByUrgency_AndCappedAtThreeRows()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioSpec(decaySeconds: 40f));
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec());
            DLNode<ShipModuleState> freight = chain.AddModuleLast(FreightSpec());

            chain.LoadPayload(bio, 10);
            bio.Value.RemainingDecaySeconds = 12f; // BioCargoExpiring (4)
            turret.Value.ShotsFired = ShipModuleState.TurretAmmoCapacity - 5; // TurretAmmoLow (5)
            chain.ApplyDamage(bio, 75f); // WagonHealthCritical (3)
            chain.TryBreakAfter(turret); // WagonDetached (1)

            var alerts = new SystemAlerts();
            alerts.NotifyWagonDestroyed(moduleId: 77, ModuleKind.Passenger); // WagonDestroyed (0)

            // 6 uyarı birden aktif: en acil ilk 3 görünmeli (Patladı -> Koptu -> Yakıt)
            Assert.That(alerts.Evaluate(chain, fuel: 10f, maxFuel: 100f, deltaTime: 0.02f), Is.True);
            Assert.That(alerts.VisibleCount, Is.EqualTo(SystemAlerts.MaxVisibleAlerts));
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.WagonDestroyed));
            Assert.That(alerts.GetVisible(1).Kind, Is.EqualTo(SystemAlertKind.WagonDetached));
            Assert.That(alerts.GetVisible(2).Kind, Is.EqualTo(SystemAlertKind.FuelLow));

            // Üstteki 3 düzelince alttaki 3 (Can %30 altı -> Biyo 20 sn altı -> Taret mermisi %20 altı) öne çıkmalı
            chain.AbandonDetached();
            Assert.That(alerts.Evaluate(chain, fuel: 80f, maxFuel: 100f, deltaTime: SystemAlerts.DestroyedAlertDurationSeconds), Is.False);
            Assert.That(alerts.VisibleCount, Is.EqualTo(3));
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.WagonHealthCritical));
            Assert.That(alerts.GetVisible(1).Kind, Is.EqualTo(SystemAlertKind.BioCargoExpiring));
            Assert.That(alerts.GetVisible(2).Kind, Is.EqualTo(SystemAlertKind.TurretAmmoLow));
        }

        [Test]
        public void EvaluateAndNotify_AllocateZeroGCMemory()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioSpec(decaySeconds: 40f));
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec());
            chain.LoadPayload(bio, 10);
            bio.Value.RemainingDecaySeconds = 10f;
            turret.Value.ShotsFired = ShipModuleState.TurretAmmoCapacity - 3;
            chain.ApplyDamage(bio, 75f);

            var alerts = new SystemAlerts();

            TestDelegate hotPath = () =>
            {
                alerts.NotifyWagonDestroyed(55, ModuleKind.Freight);
                _ = alerts.Evaluate(chain, fuel: 15f, maxFuel: 100f, deltaTime: 0.02f);
                for (int i = 0; i < alerts.VisibleCount; i++)
                {
                    _ = alerts.GetVisible(i);
                }

                alerts.Clear();
            };

            hotPath(); // JIT ısınması
            Assert.That(hotPath, Is.Not.AllocatingGCMemory());
        }
    }
}
