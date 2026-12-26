# S5-01: Boş vagonlarda bozulma sayacı çalışmamalı

> **Bugün:** Oyun iki biyo vagon ve bir taretle başlar; yalnız ilk biyo vagon doludur.

Model: Claude

## Sorun
`ShipModuleState.HasDecayTimer` ve `HasCriticalCountdown` yalnızca vagon tipine ve süreye bakıyor.
`CurrentLoad` yalnızca 0 atanıyor, yükleme yapan kod yok. Sonuç: boş `BioCargo` bozuluyor,
boş `Passenger` kritik geri sayıma giriyor. GDD ise `HasPayload == true` şartını istiyor.

## Yapılacak
- `HasPayload => CurrentLoad > 0` ekle; bozulma ve kritik sayaç bu şarta bağlansın.
- `ShipChain` içinde yükleme/boşaltma API'si (kapasite sınırlı). Yüklemede sayaçlar sıfırdan başlar.
- Enkazdan açığa çıkan dolu içerikler için `CurrentLoad` ayarlanmalı.
- Sahnede test edilebilsin diye Runtime tarafında başlangıç yükü verilsin.

## Not
Boş vagonun bozulduğunu varsayan mevcut testler kırılabilir; testler yeni kurala göre güncellenir.

## Kabul
- [ ] Boş vagonda sayaç ilerlemiyor, dolu vagonda ilerliyor (test)

## Rapor
- Değişen: ShipModuleData, ShipChain, ShipChainController, StarMapAndHudController, ShipChainTests.
- `HasPayload`, `LoadPayload`, `UnloadPayload` eklendi; boş vagonda bozulma ve kritik sayaç işlemiyor.
- Açığa çıkan dolu enkaz yüklü sayılıyor. Başlangıç vagonları Play Mode'da dolu (`loadInitialModules`).
- Satın alınan/araya eklenen vagon boş gelir.
- Unity EditMode testi bekleniyor.
