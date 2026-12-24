# S5-07: MarketBoard ve GreedyCargoLoader
Model: Gemini (bitince Claude inceler)

## Yapılacak (Game.Simulation)
- `MarketBoard`: kargo teklifleri (ad, değer, kütle, kriz etiketi); çoklu sütun sıralaması `StableMergeSort` ile,
  tampon önceden ayrılmış. Tekli ekleme `InsertionSort`.
- `GreedyCargoLoader`: azalan değer/kütle oranıyla, vagon kapasitesi ve tipine uyarak yükler (S5-01 API'si).
- `CargoDefinition` ScriptableObject (Runtime) → saf C# struct'a aktarım.

## Kabul
- [ ] Sıralama kararlılığı ve kapasite sınırı testleri, 0 GC

## Rapor
(İşi yapan model doldurur: değişen dosyalar, alınan kararlar, bilinen sorunlar. En fazla 10 satır.)
