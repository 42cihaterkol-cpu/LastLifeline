# S5-06: Taktiksel Diz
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
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
