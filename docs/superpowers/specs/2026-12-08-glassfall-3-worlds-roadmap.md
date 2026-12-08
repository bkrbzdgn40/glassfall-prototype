# Glassfall — 3 Bağımsız Dünya, Lore ve Boss Dönüşümü Yol Haritası

**Tarih:** 2026-12-08  
**Hedef:** Glassfall’ı tek 9-aşama prototip akışından çıkarıp; her biri kendi hikâyesine, 6 aşamalı sefer yapısına, sinematik damla doğuş girişine, dünyaya özgü düşman kadrosuna, benzersiz boss saldırı örüntülerine ve sembolik anahtarlarla açılan ilerleme sistemine sahip **3 Bağımsız Dünyalı** tam bir oyuna dönüştürmek.

---

## Evren & Lore Omurgası ("Pencerenin Hafızası")

Cam yalnızca dış dünyayı ayıran bir yüzey değil — üzerindeki her yağmur damlası bir anının tortusu. Bilincini kazanan damla (*Glassfall*), terk edilmiş gökdelenin üç katmanlı camından yükselerek fırtınanın kaynağındaki çatlağı mühürlemeye çalışır:

| Dünya | Adı & Atmosfer | Aşama | Son Boss | Düşürdüğü Sembolik Anahtar (Kalıntı) | Kilidini Açtığı İçerik |
|---|---|---|---|---|---|
| **1. Dünya** | **SİSLİ PENCERE** *(Normal Yağmurlu Dünya — Soğuk Şafak, Buğu & İlk Yağmur)* | 6 Aşama | **SİS MUHAFIZI** *(Fog Warden)* | **`İLK YAĞMUR ÇEKİRDEĞİ`** — Sisin içinde donmadan kalan ilk saf damla kalbi | **2. Dünya (Neon Cam)** kilidini kırar + Cam Anısı #1 |
| **2. Dünya** | **NEON CAM** *(Gece Şehri — Yağmurda Kırılan Pembe/Camgöbeği Işıklar)* | 6 Aşama | **NEON HÜKÜMDAR** *(Neon Sovereign)* | **`KIRIK NEON PRİZMASI`** — Şehrin tüm ışığını tek eksende büken mercek | **3. Dünya (Fırtınalı Kule)** kilidini kırar + Cam Anısı #2 |
| **3. Dünya** | **FIRTINALI KULE** *(Gökdelenin Zirvesi — Şimşek, Kırık Camlar & Kasırga)* | 6 Aşama | **FIRTINA ZİRVESİ** *(Storm Apex)* | **`KULE PARATONER MÜHRÜ`** — Gökyüzünün basıncını tutan son kristal çivi | **Sonsuz Fırtına Döngüsü (Tüm Dünyalar)** + Final Cam Anısı #3 |

---

## 3 Fazlı Uygulama Yol Haritası

### FAZ 1 — Bağımsız 3 Dünya, 6 Aşamalı Sefer, Sinematik Damla Doğuşu, Sembolik Anahtarlar & Lore
*Odak: Oyunun iskeletini, hikâye akışını ve bölüm hissini baştan kurmak.*
- **Dünya Seçim Ekranı (`WorldSelectOverlay`):** Ana menüden `OYNA` deyince 3 cam pencere kartı açılır. 1. Dünya açık, 2. ve 3. Dünya mühürlüdür. Her kartta dünya atmosferi, 2 cümlelik lore, tamamlanma durumu, toplanan sembolik anahtar ve **Cam Günlüğü** (okunabilir anı kayıtları) yer alır.
- **Sinematik Damla Doğuş Girişi (`WorldIntroCinematicDirector`):** Her dünyanın/bölümün başında oyuncu aniden ışınlanmaz:
  1. Kamera camın üst kısmına odaklanır; yağmur sesi derinleşir, kısa 1 cümlelik dünya lore fısıltısı belirir.
  2. Yukarıdan minik, yarı saydam bir su damlacığı camda kıvrılarak aşağı kayar (ıslak iz bırakarak).
  3. Merkezde yavaşlayıp durur; yüzey gerilimi titrer, içinden bilinç parıltısı (menisküs halkası + kristal yankı sesi) yayılır.
  4. Damla organik olarak büyüyüp gerçek karakterimize dönüşür, kontrol pürüzsüzce oyuncuya geçer! (Tekrar oynayışta `[SPACE / TIKLA]` ile anında atlanabilir.)
- **6 Aşamalı Bağımsız Dünya Akışı:**
  - **Aşama 1:** Açılış Dalgası (Dünyanın ritmine ve atmosferine ısınma)
  - **Aşama 2:** Taktiksel Dalga + Dinamik Cam Olayı
  - **Aşama 3:** **Ara Doruk — Dünya Öncüsü (Mini-Boss + Mutasyon)**
  - **Aşama 4:** Yoğun Dalga + Oda Seçimi & Sinerji Kurulumu
  - **Aşama 5:** **Son Sınır — Elit Çifte Baskı (Yüksek Tempo / Çift Mutasyonlu Öncü)**
  - **Aşama 6:** **Dünya Sonu Boss’u** (8 aşamalı sinematik boss girişi + tam boss düellosu)
- **Sembolik Anahtar Düşürme & Kilit Kırma Töreni:**
  - Dünya Boss’u yenildiğinde camın ortasına **fiziksel bir Sembolik Anahtar Kalıntısı** (`İLK YAĞMUR ÇEKİRDEĞİ` / `KIRIK NEON PRİZMASI` / `KULE PARATONER MÜHRÜ`) düşer; damla ona dokununca (veya kısa bir toplama anı sonunda) kristal mühür kırma animasyonu + özel ElevenLabs sesi + açılan **Cam Anısı** lore kartı + bir sonraki dünyanın kilidi kalıcı olarak açılır!
  - Zafer ekranında direkt **"SONRAKİ DÜNYAYA GEÇ"**, **"BU DÜNYADA DÖNGÜ 2 (SONSUZ)"** veya **"DÜNYA SEÇİMİ"** seçenekleri sunulur.

---

### FAZ 2 — Dünyalara Özgü Düşman Kadroları, Piksel-Art Tasarımları & Tema Varyantları
*Odak: 1., 2. ve 3. Dünya’ya girildiğinde bambaşka yaratıklarla savaşma hissi.*
- **1. Dünya (Sisli Pencere) Kadrosu — "Yoğuşma & Buzul":**
  - *Sis Kıvılcımı (Mist Mite)*, *Kırağı Kabuk (FrostShell)*, *Buğu Kurutucu (Condensation Dryer)* + **Yeni Dünya 1 Özel Düşmanı: `BUĞU SÜLÜĞÜ` (Fog Drifter)** — camda kalın sis şeritleri bırakıp görüşü/ıslaklığı örten yavaş süzülen yaratık.
- **2. Dünya (Neon Cam) Kadrosu — "Işık & Kırılma":**
  - *Prizma Nişancı (PrismSniper)*, *Bölünen Sülük (SplitLeech — Neon Krom varyant)* + **Yeni Dünya 2 Özel Düşmanı: `NEON YANSITICI` (Neon Mirror)** — düz bağa çarptığında ışığı 90° kırıp oyuncuya geri yansıtan prizmatik düşman (yan açıdan veya ağır patlamayla kırılır) + **`HOLOGRAM İKİZİ` (Holo Stalker)**.
- **3. Dünya (Fırtınalı Kule) Kadrosu — "Yüksek Voltaj & Kasırga":**
  - *Yüksek Voltaj Kıvılcımı*, *Fırtına Nişancısı*, *Kule Sülüğü* + **Yeni Dünya 3 Özel Düşmanı: `PARATONER DİREĞİ` (Lightning Rod)** — cama çakılıp çevresindeki düşmanlara elektrik kalkanı veren ve periyodik yıldırım çeken sabit kule düşmanı (önce bunu kesmek gerekir!).
- Her dünya için özel 256×256 piksel-art düşman sprite setleri + ElevenLabs tema SFX’leri + `WaveEncounterRules` dünya-özel spawn tabloları.

---

### FAZ 3 — 3 Boss’a Tamamen Özgün Saldırı Örüntüleri & Tematik Saldırı Animasyonları
*Odak: Kuru kırmızı/sarı geometri göstergelerini çöpe atıp, her boss’u unutulmaz bir görsel ve mekanik şölene dönüştürmek.*
- **Ortak Altyapı — Tematik Saldırı Animasyon Motoru (`BossThematicAttackAnimator`):**
  - Düz `LineRenderer` çemberleri/çizgileri yerine özel shader + animasyonlu prosedürel/sprite parçacık dizileri (çatlayan buz damarları, kırılan neon prizma ışık şeritleri, yoğunlaşan kara şimşek bulutları & kıvılcım sütunları) + Boss gövdesinde **hazırlık (windup) / vuruş (execute) / sersemleme (stagger) animasyon pozları**!
- **Boss 1 — `SİS MUHAFIZI` (Normal Dünya — Buzul & Sis Avcısı):**
  - *İmza 1 — Buzul Çatlak Dalgası:* Cam boyunca organik dallanan **donma çatlakları** yürür, ardından buz kristali dikenleri yükselir.
  - *İmza 2 — Yoğuşma Kapanı:* Boss nefesini içine çeker (sis girdabı animasyonu), etraftaki tüm ıslaklığı dondurup 3 kırılabilir buz sütununa dönüştürür.
  - *İmza 3 — Sis Çığı Hücumu:* Gövdesi buğu içinde yarı saydamlaşır, sadece buz gözleri parlayarak kayma hattını çizer ve ağır buz dalgasıyla hücum eder.
- **Boss 2 — `NEON HÜKÜMDAR` (Neon Dünya — Prizma & Lazer Orkestrası):**
  - *İmza 1 — Prizma Kafes Taraması:* Camın kenarlarına neon prizma düğümleri yansıtır; aralarında dönen **kırılmalı neon ışık perdeleri** açılır (bölünerek veya yörüngeyle boşluktan süzülme).
  - *İmza 2 — Kırılma Klonları:* İki neon hologram yansımasına bölünür; gerçek çekirdek altın-pembe frekansla titreşir, yanlış klonu kesmek şok dalgası tetikler.
  - *İmza 3 — Spektrum Süpürmesi:* İki koldan zıt yönlerde dönen prizma ışınları + ortada güvenli "göz" alanı.
- **Boss 3 — `FIRTINA ZİRVESİ` (Fırtınalı Kule — Gök Gürültüsü & Kırık Cam Tanrısı):**
  - *İmza 1 — Paratoner Sütunları:* Gökyüzünden önce statik kıvılcım iplikçikleri düşer, ardından gök gürültüsüyle **yüksek voltajlı yıldırım direkleri** çakılır; direkler arasında elektrik arkı bağlanır.
  - *İmza 2 — Kasırga Vorteksi:* Kule rüzgârı tüm camı dairesel girdaba çevirir, kırık cam parçaları yörüngede savrulur; oyuncu rüzgâr akıntısını kullanarak Boss’un açık çekirdeğine dalar.
  - *İmza 3 — Gök Çöküşü (Faz 2 Finale):* Camın üst yarısından inen devasa fırtına cephesi — siper sütunlarının arkasında korunup hemen ardından açılan geniş *Punish* penceresinde çekirdeği parçalama!

---

## Önerilen Uygulama Sırası ve Çıktı Hedefi
1. **Faz 1** → Tasarım onayı → Plan → Uygulama → DX12 Test + Kod İncelemesi → Canlı deneme → PR & Merge.
2. **Faz 2** → Tasarım onayı → Plan → Uygulama → DX12 Test + Kod İncelemesi → Canlı deneme → PR & Merge.
3. **Faz 3** → Tasarım onayı → Plan → Uygulama → DX12 Test + Kod İncelemesi → Canlı deneme → PR & Merge.
