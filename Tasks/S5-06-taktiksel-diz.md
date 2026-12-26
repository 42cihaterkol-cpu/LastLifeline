# S5-06: Taktiksel Diz

> **Bugün:** Hedef sıra değişti: vagonlar taret korumasına göre dizilir (`ShipChain.ApplyTacticalOrder`). Aşağıdaki sabit sıra geçerli değildir.

Model: Claude

## Yapılacak
Tek geçişte her vagona `TacticalOrderKey` ata, sonra `SortInPlace`. Kokpit başta kalır
(kokpit sonrası ayrılır, sıralanır, geri eklenir).

Hedef sıra: `Kokpit -> Freight -> Turret -> BioCargo + bitişik FuelCryo + Passenger -> Turret -> Freight`

## Açık karar
GDD `Thruster` için yer belirtmiyor. Varsayım: Passenger ile arka Turret arasında.
Cihat farklı isterse tek satır değişir.

## Kabul
- [ ] Testler: tek Freight, tek Turret, FuelCryo'dan fazla BioCargo, hiç BioCargo, 12 vagon, 0 GC

## Rapor
- `ShipChain.ApplyTacticalOrder()` ve `ModulesReordered` olayı; `ShipModuleData.TacticalOrderKey`; testler ShipChainTests.cs içinde.
- Thruster: Passenger ile arka Turret arasında (Cihat onayladı). Tek sayıda Freight/Turret'te fazlası önde.
- Kriyolar önce dolu BioCargo'ları soğutur; arızalı kriyo aralığın sonuna gider. Tekrar uygulamak dizilimi değiştirmez.
- `IsDocked` denetimi zincirde değil, çağıranda (S5-09).
- Unity EditMode testi bekleniyor.
