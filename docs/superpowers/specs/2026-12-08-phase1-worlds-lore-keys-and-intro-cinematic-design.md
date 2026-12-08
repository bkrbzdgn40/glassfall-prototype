# Glassfall — Faz 1 Tasarım Dokümanı: Bağımsız 3 Dünya, 6 Aşamalı Sefer, Sinematik Damla Doğuşu, Sembolik Anahtarlar & Lore

**Tarih:** 2026-12-08  
**Yol Haritası Referansı:** `docs/superpowers/specs/2026-12-08-glassfall-3-worlds-roadmap.md`  
**Proje:** Glassfall (`Unity 6000.6.1f1`, URP 2D, New Input System, Türkçe UI)

---

## 1. Amaç & Kapsam

Oyunu tek 9-karşılaşmalık birleşik prototip koşusundan çıkarıp **3 bağımsız, kilitli ilerlemeli Dünya** hâline getirmek:
1. Her Dünya kendi başına **6 aşamalı** tam bir sefer olacak (~8–10 dk yoğun, sıkıcılıktan uzak akış; 3 dünya toplamı ~25–30 dk + Sonsuz Döngü).
2. 1. Dünya (**Sisli Pencere**) başlangıçta açık; 2. Dünya (**Neon Cam**) ve 3. Dünya (**Fırtınalı Kule**) ancak bir önceki dünyanın son Boss’unun düşürdüğü **Sembolik Anahtar Kalıntısı** toplanarak açılacak.
3. Her Dünya seferinin başında **Sinematik Damla Doğuş Girişi** oynayacak: yukarıdan camda kayarak inen minik bir su damlacığı merkezde durur, yavaşça bilinç kazanır (ışık/menisküs titreşimi + kısa lore fısıltısı) ve karakterimiz aniden değil organik biçimde yavaşça ortaya çıkar.
4. Her Dünya’nın kendine özgü kısa **Lore / Cam Anıları** olacak; düşürülen sembolik anahtarlar kalıcı olarak kaydedilip Dünya Seçim ekranında ve Cam Günlüğü’nde sergilenecek.

### Kapsam Dışı (Faz 2 ve Faz 3’e Ayrılanlar)
- Dünyaya özgü yeni düşman sprite’ları & özel mekanik varyantları (**Faz 2**).
- 3 Boss’a tamamen yeni imza saldırı örüntüleri ve tematik saldırı animasyonları (**Faz 3**).

### Anti-Goals (Kırılmaması Gerekenler)
- Mevcut **268 EditMode testinin** tamamı geçmeye devam etmelidir. `MicroRunController`’ın mevcut 3-segmentli test/legacy yapılandırması korunur; yeni **Bağımsız 6 Aşamalı Dünya Seferi** ayrı bir açık API (`ConfigureStandaloneWorldCampaign(WorldCampaignId)`) üzerinden çalışır.
- Sinematik giriş veya sembolik anahtar toplama anı oyunu asla kilitlememelidir: tekrar oynayışta tek tuş/tıkla (`Space`/`Click`/`Esc`) atlanabilir ve `TimeScaleArbiter` katmanlarını temiz bırakır.
- `MetaProgressionProfile`’a eklenen yeni alanlar eski kayıtlarla %100 geriye dönük uyumlu olmalıdır (eski kayıtlarda `BossesDefeatedMask` zaten varsa ilgili Sembolik Anahtarlar ve Dünya kilitleri otomatik senkronize edilir!).

---

## 2. Yaklaşımlar & Mimari Karar

| Yaklaşım | Özet | Artı / Eksi | Karar |
|---|---|---|---|
| **A — Tek Sahne + Bağımsız 6-Aşamalı Dünya Modu + Deterministik Sinematik Yönetmeni** *(Önerilen)* | Mevcut oyun sahnesini (`MicroRunController`, `GlassEnvironmentDirector`, `NeonWindowVideoBackground`) seçilen `WorldCampaignId` (0/1/2) için 6 aşamalı tek dünya seferi olarak yapılandırır; `WorldSelectOverlay` ve `WorldIntroCinematicDirector` (tıpkı `BossEntranceTimeline` gibi saf matematik zaman çizelgesiyle) üstüne oturur. | Sıfır sahne çoğaltma riski, mevcut tüm 268 test + shader + audio + video altyapısı anında çalışır, EditMode’da deterministik test edilebilir. | **Seçilen yaklaşım** |
| **B — 3 Ayrı Unity Sahnesi (`World1.unity`, `World2.unity`, `World3.unity`)** | Her dünya için ayrı Unity sahnesi kopyalayıp sahne yükleme ile geçmek. | Her küçük sistem değişikliğinde 3 sahneyi senkronize tutma maliyeti çok yüksek ve prefab/wiring bozulma riski büyük. | Elendi |

---

## 3. Detaylı Sistem Tasarımı

### 3.1 Dünya Tanımları, Sembolik Anahtarlar & Lore (`WorldCampaignRules.cs`)

Dosya: `Assets/Glassfall/Gameplay/Meta/WorldCampaignRules.cs`

- `public enum WorldCampaignId { MistyWindow = 0, NeonPane = 1, StormSpire = 2 }`
- `public enum SymbolicKeyId { None = 0, FirstRainCore = 1, ShatteredNeonPrism = 2, SpireLightningSeal = 3 }`
- `public readonly struct WorldCampaignSpec`:
  - `Id` (`WorldCampaignId`), `WorldIndex` (`0..2`), `StageCount = 6`
  - `DisplayNameTr`, `SubtitleTr`, `AccentColor`, `SecondaryColor`
  - `RequiredKeyToUnlock` (`SymbolicKeyId` — W0: `None`, W1: `FirstRainCore`, W2: `ShatteredNeonPrism`)
  - `DroppedSymbolicKey` (`SymbolicKeyId` — W0: `FirstRainCore`, W1: `ShatteredNeonPrism`, W2: `SpireLightningSeal`)
  - `KeyDisplayNameTr`, `KeySymbolGlyph`, `KeyLoreSnippetTr`
  - `IntroWhisperTr` (Sinematik damla doğuşu sırasında ekranda beliren 1 cümlelik atmosferik açılış)
  - `WorldDescriptionTr` (Dünya seçim kartında 2 cümlelik atmosfer özeti)
  - `GlassMemoryTitleTr`, `GlassMemoryBodyTr` (Boss yenilip sembolik anahtar alındığında açılan 3–4 satırlık Cam Anısı lore kaydı)

**Exact Turkish Lore & Symbolic Keys:**
1. **1. Dünya — `SİSLİ PENCERE`** (`MistyWindow`)
   - *Açılış Fısıltısı:* `"İlk yağmur soğuk cama değdiğinde, bir damla ilk kez aşağı düşmeyi reddetti..."`
   - *Özet:* `"Şafak öncesi buğulu pencere. Sessiz yoğuşma akıntıları ve Sis Muhafızı’nın donmuş nöbeti."`
   - *Düşen Sembolik Anahtar:* **`◈ İLK YAĞMUR ÇEKİRDEĞİ`** — *"Sisin içinde donmadan kalan ilk saf damla kalbi. Neon şehrin karanlık camına giden mührü açar."*
   - *Cam Anısı #1 (`İLK UYANIŞ`):* `"Yüzlerce damla cama vurup iz bırakmadan kaydı. Yalnız biri yüzey gerilimini hissedip durdu; soğuk camın ardındaki şehrin nabzı ilk kez o an duyuldu."`
2. **2. Dünya — `NEON CAM`** (`NeonPane`, Kilit: `FirstRainCore`)
   - *Açılış Fısıltısı:* `"Şehrin pembe ve camgöbeği ışıkları yağmurun içinden kırılırken, yansımalar canlanmaya başladı..."`
   - *Özet:* `"Gece şehrinin parlak vitrin camı. Prizma nişancıları, bölünen parazitler ve Neon Hükümdar."`
   - *Düşen Sembolik Anahtar:* **`❖ KIRIK NEON PRİZMASI`** — *"Şehrin tüm ışığını tek eksende büken mercek. Fırtınalı Kule’nin yüksek voltajlı mührünü kırar."*
   - *Cam Anısı #2 (`IŞIĞIN KIRILMASI`):* `"Neon tabelaların altında hiçbir damla tek başına kalmaz. Işık her bölünmede ikiye katlandı; gökyüzündeki kulenin fırtınası tam bu kırılmadan besleniyordu."`
3. **3. Dünya — `FIRTINALI KULE`** (`StormSpire`, Kilit: `ShatteredNeonPrism`)
   - *Açılış Fısıltısı:* `"Gökdelenin en üst camı fırtınanın basıncıyla inliyor; artık geriye tek bir çatlak kaldı..."`
   - *Özet:* `"Yıldırım ve kasırganın kalbindeki zirve camı. Tüm arketiplerin son taarruzu ve Fırtına Zirvesi."`
   - *Düşen Sembolik Anahtar:* **`✦ KULE PARATONER MÜHRÜ`** — *"Fırtınanın basıncını mühürleyen son kristal çivi. Tüm dünyalarda Sonsuz Fırtına Döngüsü’nü taçlandırır."*
   - *Cam Anısı #3 (`CAMIN HAFIZASI`):* `"Zirvedeki son mühür kırıldığında yağmur dinmedi; ama cam ilk kez berraklaştı. Artık fırtına damlayı değil, damla fırtınayı yönetiyor."`

**Kalıcı Kayıt & Geriye Dönük Uyumluluk (`MetaProgressionProfile` & `MetaProgressionStore`):**
- `MetaProgressionProfile`’a 2 geriye dönük uyumlu `int` alanı eklenir:
  - `public int SymbolicKeysMask;` (bit `0` = `FirstRainCore`, bit `1` = `ShatteredNeonPrism`, bit `2` = `SpireLightningSeal`)
  - `public int SelectedWorldIndex;` (`0..2`, varsayılan `0`)
- **`EnsureValid()` Otomatik Migrasyon:** Eğer eski bir kayıt dosyasında `BossesDefeatedMask` bit `0/1/2` zaten açıksa `SymbolicKeysMask |= BossesDefeatedMask;` ile otomatik senkronize edilir — böylece daha önce boss kesmiş oyuncuların mevcut ilerlemesi kaybolmaz!
- `MetaProgressionStore` metodları:
  - `HasSymbolicKey(SymbolicKeyId)`, `IsWorldUnlocked(WorldCampaignId)`, `GrantSymbolicKey(SymbolicKeyId)` (yeni anahtar açıldığında `SymbolicKeyGranted` event’i yayınlar + `Save()`), `TrySelectWorld(WorldCampaignId)`.

---

### 3.2 6 Aşamalı Bağımsız Dünya Akışı (`MicroRunController` + `WaveEncounterRules`)

Bağımsız bir Dünya seçildiğinde (`ConfigureStandaloneWorldCampaign(WorldCampaignId worldId)`):
- `EncounterCount = 6` (tek dünya = 6 aşama, 1 dünya segmenti olarak `worldId`’nin teması/müziği/arka planıyla kurulur).
- **6 Aşamanın Ritmi (`WaveEncounterRules.GetProfileForWorldStage(int worldIndex, int stageIndex)`):**
  - **Aşama 1 (Açılış Dalgası — Sadece Dalga):** Temiz ısınma dalgası (`12–16` düşman, max `45–50s`), Mini-Boss yok — dalga temizlenince doğrudan ödül ve oda seçimine geçilir! (Dünya 1: `SparkMite`; Dünya 2: `SparkMite + SplitLeech`; Dünya 3: `SparkMite + FrostShell + SplitLeech`).
  - **Aşama 2 (Taktiksel Dalga — Sadece Dalga):** Dinamik Cam Olayı devreye girer (`16–22` düşman, max `55–60s`), dünya arketipleri açılır; Mini-Boss yok.
  - **Aşama 3 (Ara Doruk — Dünya Öncüsü Mini-Boss):** Ön dalga (`14–20` düşman) + **1 Mutasyonlu Mini-Boss** (`ArcHunter`); yenilince oyuncunun `< 2` yadigârı varsa **kesin 2. Aktif Yadigâr** düşürür!
  - **Aşama 4 (Yoğun Dalga — Sadece Dalga + Akıllı Sinerji Teklifi):** Tam kadro düşman karışımı (`20–28` düşman, max `65–70s`) + Dinamik Cam Olayı; bu aşamanın ödül kartlarında oyuncunun aktif `PrimaryMorph`’u için eşleşen **Sinerji Evrimi kartlarından en az biri garanti sunulur** (henüz alınmadıysa)!
  - **Aşama 5 (Son Sınır — Elit Öncü Mini-Boss):** Yüksek tempolu ön dalga (`18–26` düşman) + **Elit Mini-Boss** (Dünya 2+, Loop 2+ veya `TwinWardens`’ta **Çift Mutasyonlu**; Dünya 1’de güçlendirilmiş tek mutasyonlu Öncü). Aşama 5’ten sonra doğrudan Aşama 6 Boss’una geçilir (oda seçimi açılmaz).
  - **Aşama 6 (Dünya Sonu Boss’u):** `IsCurrentWorldFinalEncounter == true` → 8 aşamalı Boss girişi + Dünya’nın Son Boss’u (`FogWarden` / `NeonSovereign` / `StormApex`)!
- **Aşama 1–4 arası** her aşama sonunda mevcut `MidRunRewardController` (3 kart seçimi) + `BranchRoomChoiceOverlay` (2 cam kapısı) akar; Aşama 5’te 5. pasif kart alınır ve doğrudan Aşama 6 Boss’una geçilir — böylece Boss’a gelirken oyuncu 5 kart + Bağ Formu + Sinerji Evrimi + 2 Aktif Yadigâr ile tam kıvamında bir build kurmuş olur!
- **Sonsuz Fırtına Döngüsü Uyumu:** Bağımsız Dünya modunda 6. aşamayı (Dünya Boss’unu) geçince zafer ekranında:
  - Eğer bu zaferle yeni bir Dünya’nın kilidi açıldıysa: **`✦ YENİ DÜNYA AÇILDI: {NEXT_WORLD} → HEMEN GİR`** birincil altın buton olarak parlar!
  - Altında **`⚡ BU DÜNYADA DÖNGÜ {N+1}`** (Sonsuz Fırtına Döngüsü bu seçili dünya üzerinde 6 aşama + 2. Bağ Formu ile devam eder!), **`DÜNYA SEÇİMİ`** ve **`ANA MENÜ`** yer alır.

---

### 3.3 Sinematik Damla Doğuş Girişi (`WorldIntroCinematicTimeline` & `WorldIntroCinematicDirector`)

Dosyalar:
- `Assets/Glassfall/Gameplay/Run/WorldIntroCinematicTimeline.cs` (saf matematik zaman çizelgesi — EditMode’da %100 deterministik test edilebilir!)
- `Assets/Glassfall/Presentation/WorldIntroCinematicDirector.cs`

**5 Aşamalı Organik Doğuş Akışı (`Toplam ~4.4 saniye`, `[SPACE / TIKLA]` ile anında atlanabilir):**
1. **`DarkGlassHold` (`0.00s → 0.55s`):** Oyuncu damlası henüz görünmez (`DropletVisual` ölçek `0`, girdi kilitli `IsIntroInputLocked = true`). Camın üst kenarında yağmur atmosferi ve hafif karanlık vinyet; ekranda yumuşak harflerle dünyanın adı (`DÜNYA 1 · SİSLİ PENCERE`) ve 1 cümlelik atmosferik **Açılış Fısıltısı** belirir.
2. **`SeedSlideDown` (`0.55s → 2.05s`):** Camın üstünden (`spawnPos + (0, +5.2f)`) minik yarı saydam bir yağmur tohum damlacığı (`scale 0.24 → 0.34`), hafif organik S-kıvrımıyla (`sin(t * 2.5π) * 0.32f`) aşağı kayar, arkasında gerçek `WetnessField.DepositWorld(...)` ile parlayan ince bir **ıslak kayma izi** bırakır ve hafif sürtünmeyle merkezde (`spawnPos`) durur!
3. **`AwakeningPulse` (`2.05s → 3.05s`):** Tohum damla merkezde durur; içinden dünya renginde bir **bilinç titreşimi** yayılır — 2 genişleyen menisküs ışık halkası (`LineRenderer` + `CombatVfxDirector.PlayHitSparks`), özel ElevenLabs **"bilinç uyanışı" kristal su sesi** (`world_intro_awaken.mp3`) çalar.
4. **`DropletManifest` (`3.05s → 3.95s`):** Gerçek oyuncu damlası aniden "pat" diye çıkmaz — `scale 0.28 → 1.00` (elastik menisküs yerleşimi + yumuşak alfa/parıltı geçişi) ile tohum damlanın içinden **yavaşça ve organik olarak** belirir!
5. **`ControlHandoff` (`3.95s → 4.40s`):** Sinematik vinyet ve fısıltı yumuşakça erir, kamera odaklanır, `IsIntroInputLocked = false` olur ve `MicroBuildChoiceOverlay` (veya ilk aşama hazırlığı) akıcı biçimde başlar!

**Önemli Teknik Kurallar:**
- `WorldIntroCinematicDirector.IsIntroActive` statik özelliği (`SubsystemRegistration` resetli) `DropletController.FixedUpdate`, `MicroBuildChoiceController.Update`, `MicroBuildChoiceOverlay.OnGUI` ve `PauseMenuOverlay.Update` tarafından kontrol edilir: sinematik oynarken ne karakter hareket eder ne de kart seçim ekranı erkenden üzerine biner!
- **Tetikleme Zamanı (Builder Call):** Oyuncu `WorldSelectOverlay`’den bir Dünya seçip **`BAŞLA`** dediğinde: Ana Menü kapanır → önce **Sinematik Damla Doğuşu (`4.4s`)** oynar → sinematik bittiği (veya atlandığı) anda **`BAĞ FORMU & REZONANSINI SEÇ`** açılır ve 6 aşamalı Dünya seferi başlar! (Ayrıca `Application.isBatchMode` veya otomatik testlerde sinematik otomatik pas geçilerek mevcut testlerin hiçbiri yavaşlamaz veya bloklanmaz.)

---

### 3.4 Sembolik Anahtar Düşürme & Kilit Kırma Töreni (`SymbolicKeyDropDirector`)

Dosya: `Assets/Glassfall/Presentation/SymbolicKeyDropDirector.cs`

- **Tetikleme & `BossEncounterDirector` / `RunSummaryOverlay` Zamanlama Kuralı (Builder Call):**
  - Sembolik Anahtar düşüş töreni **Loop 1 Aşama 6**’da Boss ölüm animasyonu tamamlandığında oynar (Loop 2+’ta doğrudan Sonsuz Zafer ekranına geçilir).
  - Tören süresince (`SymbolicKeyDropDirector.IsCeremonyActive == true`) `MicroRunController`, `MicroRunPhase.Complete` geçişini bekletir — böylece `RunSummaryOverlay` zamanı dondurmadan önce oyuncu kalıntıyı gerçekten toplar ve `BossEncounterDirector`’ın Boss Core Relic kuşanması da arka planda sorunsuz çalışır!
  - Boss’un dağıldığı merkez noktada **dönen, ışıldayan prizmatik bir Sembolik Anahtar Kalıntısı** (`LineRenderer` kristal silüet + parıltı halkaları + dünya rengi kıvılcımlar) düşer.
  - Damla kalıntıya yaklaştığında (`dist <= 1.25f`) — ya da `3.2s` içinde otomatik manyetik çekimle — kalıntı emilir:
    - Anahtar **ilk kez** açılıyorsa: `MetaProgressionStore.GrantSymbolicKey(spec.DroppedSymbolicKey)` çağrılır, `symbolic_key_unlock.mp3` çalar ve **Cam Anısı + Kilit Açıldı** töreni (`"◈ İLK YAĞMUR ÇEKİRDEĞİ ALINDI · NEON CAM AÇILDI!"`) gösterilip `MicroRunPhase.Complete` → `RunSummaryOverlay`’e geçilir.
    - Anahtar **zaten açıksa** (tekrar oynayış): kısa `1.5s` `"◈ KALINTI REZONANSI · +150 BONUS XP"` parıltısıyla emilip hemen Zafer Ekranı’na geçilir.
  - `MetaProgressionStore.RecordWorldBossDefeated` kontrolünden önce `hadKeyBefore = MetaProgressionStore.HasSymbolicKey(spec.DroppedSymbolicKey)` yakalanır ki otomatik migrasyon ilk açılış bayrağını yutmasın!

---

### 3.5 Dünya Seçim Ekranı & Cam Günlüğü (`WorldSelectOverlay`)

Dosya: `Assets/Glassfall/Presentation/WorldSelectOverlay.cs`

- Ana Menü’de **`OYNA`** butonuna basıldığında doğrudan oyun başlamak yerine (Option B Prism tasarım dilinde) **3 Pencereli Dünya Seçim Ekranı** açılır:
  - Yan yana **3 büyük cam pencere kartı**:
    1. **`1. DÜNYA · SİSLİ PENCERE`** — Her zaman açık.
    2. **`2. DÜNYA · NEON CAM`** — `FirstRainCore` yoksa kilitli görünür (*"KİLİTLİ · 1. Dünya’dan İlk Yağmur Çekirdeği gerekir"*); anahtar varsa parlak neon çerçeveyle açılır!
    3. **`3. DÜNYA · FIRTINALI KULE`** — `ShatteredNeonPrism` yoksa kilitli görünür (*"KİLİTLİ · 2. Dünya’dan Kırık Neon Prizması gerekir"*); anahtar varsa fırtına altın-elektrik çerçevesiyle açılır!
  - Her kartta: Dünya adı, 6 Aşama bilgisi, kısa atmosferik lore, düşürdüğü Sembolik Anahtar durumu (`✓ ALINDI` / `◇ BEKLİYOR`), varsa açılmış **Cam Anısı**’nı okuma sekmesi/kutusu ve **`BU DÜNYAYA GİR`** butonu.
  - Üst barda aktif **Sıvı Formu** ve **Fırtına Sözleşmeleri (Basınç X)** hızlı erişim rozetleri.
  - **Önemli Koruma:** `MainMenuCanvasController`’da `SkipMenuOnNextLoad == true` (yani Zafer/Yenilgi ekranından *"TEKRAR DENE"* veya *"SONRAKİ DÜNYAYA GEÇ"* dendiğinde) Dünya Seçim ekranını tekrar göstermeden doğrudan seçili Dünya’yı ve onun Sinematik Damla Doğuşunu başlatır!

---

## 4. Yeni Ses Varlıkları (ElevenLabs — `Assets/Glassfall/Audio/Worlds/`)

1. `world_intro_slide.mp3` — cam üzerinde süzülen berrak su damlası kayma ve ince yağmur fısıltısı (`1.5s`)
2. `world_intro_awaken.mp3` — damlanın bilinç kazanması: kristal su rezonansı + yükselen harmonik parıltı (`1.8s`)
3. `symbolic_key_unlock.mp3` — sembolik kalıntının toplanması ve yeni cam dünyanın mührünün kırılması (`2.0s`)

---

## 5. Kısıtlar & Doğrulama

- Tüm 268 mevcut EditMode testi kırılmadan geçmeye devam etmelidir.
- Yeni EditMode test paketi (`WorldCampaignAndIntroCinematicTests.cs`):
  - `WorldCampaignRules` tüm 3 dünya, 6 aşama profilleri, sembolik anahtarlar ve Türkçe lore metinleri.
  - `MetaProgressionProfile` eski JSON’dan `BossesDefeatedMask → SymbolicKeysMask` otomatik migrasyonu ve kilit açma kuralları.
  - `WorldIntroCinematicTimeline` 5 aşama sınırları, kayma eğrisi, organik ölçek eğrisi ve skip/temizlik garantileri.
  - `MicroRunController.ConfigureStandaloneWorldCampaign` 6 aşamalı sefer ilerleyişi, Aşama 6 Dünya Boss’u, Sembolik Anahtar kazanımı ve o dünyada Endless Loop 2 geçişi.
- Final doğrulama: Unity `6000.6.1f1` Direct3D 12 (no `-nographics`), Audio Bank Sync + 100% EditMode pass + bütün-dal kod incelemesi.

---

## 6. Builder Check Kararları (Builder Calls)

1. **Aşama 1, 2, 4 = Sadece Dalga; Aşama 3 & 5 = Mini-Boss Doruğu:** `MicroRunController` bağımsız dünya modunda Aşama 1/2/4’te dalga temizlenince `ArcHunter` çıkarmadan doğrudan aşamayı tamamlar; Aşama 3’te tek mutasyonlu, Aşama 5’te elit (Dünya 2+/Loop 2+’ta çift mutasyonlu) Mini-Boss çıkar.
2. **Sembolik Anahtar Töreni & `RunSummaryOverlay` Sıralaması:** Loop 1 Aşama 6 Boss ölümü sonrası `SymbolicKeyDropDirector` aktifken `MicroRunPhase.Complete` geçişi bekletilir (böylece `RunSummaryOverlay` zamanı erkenden dondurmaz). `hadKeyBefore` bayrağı `RecordWorldBossDefeated` öncesi yakalanır; ilk açılışta tam mühür kırma + Cam Anısı, tekrar oynayışta kısa `+150 XP` kalıntı rezonansı oynar; Loop 2+’ta tören atlanır.
3. **Garanti Build Olgunluğu:** Aşama 3 Mini-Boss’u `< 2` yadigâr varsa 2. Yadigârı garanti verir; Aşama 4 ödül ekranı aktif `PrimaryMorph` için henüz alınmamış bir Sinerji Evrimi kartını garanti olarak 3 seçenekten birine koyar; Aşama 5 sonrası oda seçimi açılmadan doğrudan Aşama 6 Boss’una geçilir.
4. **Tempo Dengesi:** Her aşama `45–70s` yoğun dalga ritminde akar — tek dünya ~8–10 dk (sıfır boşluk/sıkılma), 3 dünyanın toplamı ~25–30 dk + Sonsuz Döngü.
