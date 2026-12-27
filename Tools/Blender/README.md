# Last Lifeline — Blender 5.1 Blockout Scriptleri

Bu klasör (`Tools/Blender/`, Unity `Assets/` klasörü dışındadır) **Last Lifeline** için manuel vitrin modellemesine temiz, ölçekli ve eksen-uyumlu temel sağlayan modüler `bpy` blockout scriptlerini içerir.

## 1. Script Listesi

| Script | Üretilen Koleksiyonlar / Varlıklar | Hedef FBX Klasörü |
| :--- | :--- | :--- |
| `build_shell_modules.py` | **Oyundaki güncel modüller:** kokpit, 6 modül, kapalı enkaz, kenetlenme bağlantısı ve HUD ikonları | `Assets/_Project/Models/`, `Resources/Wagons/`, `Resources/Hud/` |
| `build_support_ships.py` | **Oyundaki güncel yardım gemileri ve korsanlar** (`build_shell_modules.py` ile aynı klasörde durmalıdır) | `Resources/Wagons/`, `Resources/Threats/` |
| `build_wagon_base_and_modules.py` (eski vagonlar) | 7 vagon koleksiyonu (`01_Hull` – `07_Thruster`), ortak pahlı alt şasi, açık `%20` mekanik kenetlenme çeneleri (`Coupler_Front`, `Coupler_Rear`) ve ayrı yaw pivotlu `Turret_Head` | `Assets/_Project/Models/Wagons/` |
| `build_stations_blockout.py` | `01_Station_BioHub` (`Docking_SideRail` 34m yan iskele + 3 kollu merkez) ve `02_Station_DryDock` (36m arkası açık/klip-güvenli U-kanal + `GuideLight_*` + `Antenna_Outer_*`) | `Assets/_Project/Models/Stations/` |
| `build_asteroids_and_raider.py` | `01_Asteroids` (`Asteroid_Var01` – `Asteroid_Var06`, deterministik seed) ve `02_Raider` (`Raider_Blockout`) | `Assets/_Project/Models/Threats/` |

---

## 2. Eksen ve Ölçek Sözleşmesi (Unity ↔ Blender 5.1)

Tüm scriptler ortak FBX dönüşümü kullanır:
- `axis_forward = '-Z'`
- `axis_up = 'Y'`
- `use_space_transform = True`
- `bake_space_transform = True`
- `apply_scale_options = 'FBX_SCALE_ALL'`

| Varlık Grubu | Blender Modelleme Yönü | Unity Sonuç Yönü | Ölçüler & Kök Pivot |
| :--- | :--- | :--- | :--- |
| **Vagonlar, Kokpit, Korsan** | İleri (Burun) = **`+Y`**, Yukarı = `+Z`, Sağ = `+X` | Lokal İleri (Mavi Ok) = **`+Z`**, Yukarı = `+Y`, Sağ = `+X` | Kök `(0, 0, 0)`; Modül boyu **`2.4m`** (kokpit `2.5m`, `spacing = 2.5m`), gövde W: `1.25m` (kanatlar `1.9–2.1m`), H: `0.8–1.0m`. `build_shell_modules.py` içinde burun `-Y`'dir; ekseni script çevirir |
| **İstasyonlar (`BioHub`, `DryDock`)** | Yanaşma koridoru doğrudan **`+X`**, Yukarı = `+Z` | Dünya koridoru doğrudan **`+X`** (`Rotation = 0, 0, 0` — ek `90°` dönüş gerekmez) | Kök `(0, 0, 0)`; 12 vagon (`~30m`) için `34m` yan ray / `36m` arkası açık U-kanal |
| **Asteroidler (`Var01–06`)** | Kütle merkezi `(0, 0, 0)` | Kütle merkezi `(0, 0, 0)` | Yatay yarıçap `~0.70m` (`1.4m` çap), dikey yarıçap `~0.60m` (`1.2m` yükseklik) |

> **Sarı Panel Yasağı:** `Mat_State_Malfunctioning` parlak sarısı yalnızca `<= %30` arıza durumuna ayrılmıştır; hiçbir blockout gövdesine veya istasyon paneline geniş parlak sarı slotu atanmaz.

---

## 3. Blender 5.1'de Çalıştırma Adımları

### A) Blender Arayüzü (Scripting Sekmesi — Önerilen)
1. Blender 5.1'i açın ve üstten **Scripting** çalışma alanına geçin.
2. **Text -> Open** ile çalıştırmak istediğiniz scripti açın (örn. `Tools/Blender/build_wagon_base_and_modules.py`).
3. **Run Script** (`Alt+P`) düğmesine basın.
4. `Viewport Shading -> Material Preview` veya `Solid` modunda tüm koleksiyonları inceleyin ve manuel parlatma/bevel düzenlemelerinizi yapın.
5. Toplu FBX almak istediğinizde script başındaki `EXPORT_FBX = True` yapıp tekrar çalıştırın (veya manuel olarak her koleksiyonu seçip dışa aktarın).

### B) Komut Satırı (Headless CLI)
Blender 5.1 kurulumunuz `PATH` içindeyse doğrudan sahne üretimi ve (script içinde `EXPORT_FBX = True` ise) toplu FBX aktarımı yapabilirsiniz:

```powershell
blender --background --python Tools/Blender/build_wagon_base_and_modules.py
blender --background --python Tools/Blender/build_stations_blockout.py
blender --background --python Tools/Blender/build_asteroids_and_raider.py
```

---

## 4. Manuel Düzenleme Sonrası Export & Unity Import Kontrol Listesi

1. **Apply Scale / Rotation:** Manuel düzenleme yaptığınız tüm objeleri seçip **`Ctrl+A` → `Rotation & Scale`** uygulayın.
2. **Kök Merkez Kontrolü:** Dışa aktarılacak modül/istasyon/asteroid kökünün `(0, 0, 0)` konumunda olduğunu doğrulayın (`Turret_Head` çocuk objesi hariç; onun pivotu yerel taret yaw merkezinde kalmalıdır).
3. **FBX Export Ayarları (Manuel Export Yapıyorsanız):**
   - `Selected Objects`: Açık
   - `Scale`: `1.0`, `Apply Scalings`: `FBX All`
   - `Forward`: `-Z Forward`, `Up`: `Y Up`
   - `Apply Transform` (`bake_space_transform`): Açık
   - `Bake Animation`: Kapalı
4. **Hedef Klasör:** FBX dosyalarını `Assets/_Project/Models/` altına (`Wagons/`, `Stations/`, `Threats/`) kaydedin.
5. **Unity Import Doğrulaması:**
   - **Lokal Mavi Ok (`+Z`) Kontrolü:** FBX'i sahneye bırakıp Gizmo'yu **Local** moda alın; **lokal mavi ok (`+Z`)** gemi, vagon ve korsan modellerinde doğrudan **burun yönünü** göstermelidir. Kök Transform `Rotation = (0, 0, 0)` ve `Scale = (1, 1, 1)` olmalıdır.
   - **İstasyon Ekseni:** `SM_Station_BioHub` ve `SM_Station_DryDock` `Rotation = (0, 0, 0)` iken yanaşma hattı doğrudan dünya **`+X`** eksenine paralel olmalıdır.
   - **`spacing = 2.5m` Boşluk Kontrolü:** İki vagonu `2.5m` aralıkla yerleştirin; iç içe geçme olmadan `0.1m` boşluk kalmalıdır; oyunda onu `Docking_Link` kapatır.
   - **Materyal Remapping (SRP Batcher):** Unity FBX Inspector → **Materials** sekmesinde `Location: Use External Materials` veya **Remapped Materials** üzerinden tüm `Mat_*` slotlarını doğrudan `Assets/_Project/Materials/Mat_*.mat` paylaşımlı URP materyallerine eşleyin (gömülü kopya materyal bırakmayın).
