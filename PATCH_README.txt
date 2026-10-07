GLASSFALL — M25.5B WORLD SEGMENT BOUNDARY PATCH
================================================

BASELINE
--------
Bu patch, kullanicinin 25.5A'yi uygulayip Play Mode'da test ettikten ve scene'i kaydettikten sonra yukledigi GUNCEL Glassfall-handoff-context.zip uzerinden uretildi.

AMAC
----
M26 Neon Window World kodlanmadan once mevcut World 1'in run-global encounter state ile istemeden birbirine bagli kisimlarini kucuk bir world-segment sinirina almak.

Bu patch YENI WORLD EKLEMEZ.
Bu patch WORLD TRANSITION EKLEMEZ.
Bu patch mevcut World 1 gameplay tuning'ini degistirmeyi hedeflemez.

DEGISIKLIKLER
-------------
1) Yeni MicroRunWorldSegment serializable config siniri:
   - world id
   - world-local encounter positions
   - world-local Arc Hunter movement modes

2) MicroRunController:
   - Birden fazla world segmentini setup-time config olarak destekler.
   - Total encounter count segmentlerin toplami olabilir.
   - CurrentWorldSegmentIndex / CurrentWorldId / world-local encounter index/count otomatik turetilir.
   - Encounter spawn position ve movement mode global encounter ordinal yerine ilgili segmentten cozulur.
   - Eski encounterSpawnPositions / encounterMovementModes ve ConfigureWorldProgressScope yolu fallback olarak korunur.
   - ConfigureSingleWorldSegment(), mevcut serialized route/movement tuning'i yeniden hardcode etmeden FOGGED_WINDOW segmentine tasir.
   - Next-area fallback artik current world icindeki bir sonraki encounter targetini kullanir; baska world'e sessizce tasmaz.

3) WorldNavigationOverlay:
   - Route target setinin hangi world segmentine ait oldugunu bilir.
   - World 1 route transformlarini ileride World 2'de yanlislikla kullanmaz.
   - Route transformu yoksa controller'in world-local next encounter targetina duser.

4) FoggedWindowWorldBackground:
   - Progress blur belirli bir world segmentine baglanabilir.
   - FOGGED_WINDOW World 1'e baglandiginda ileride World 2 aktif olursa blur progression yeniden sifirlanmaz.
   - Sonraki world segmentinde World 1 background progress state'i final/late phase'te tutulur; M26 visual transition bu patch'in kapsami degildir.

5) Tests:
   - Legacy single-world route -> world segment capture regression.
   - Global encounter -> world-local progress mapping regression.
   - Fogged background'in World 1 sonrasinda World 2 progressini takip etmemesi regression testi.

KURULUM
-------
1) Bu ZIP'in ICERIGINI proje kokune cikar:
   C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype

2) Unity'nin compile etmesini bekle.

3) Assets/Glassfall/Scenes/Prototype.unity sahnesini ac.

4) Unity menusu:
   Tools > Glassfall > Gameplay V1 > 25.5B - Apply World Segment Boundary

5) Ctrl+S ile scene'i kaydet.

6) EditMode testlerini calistir.

7) Play Mode smoke test yap.

BEKLENEN CURRENT WORLD 1 DAVRANISI
----------------------------------
- 3 encounter olmaya devam etmeli.
- Encounter pozisyonlari degismemeli.
- Arc Hunter movement sirasi Chase / Strafe / WetRoutePressure olarak kalmali.
- WINDOW STABILITY 0/3 -> 3/3 davranisi degismemeli.
- NEXT AREA / NEXT HUNT navigation davranisi degismemeli.
- Fogged background blur progression degismemeli.
- Reward / contamination / conduction / health feedback davranisi degismemeli.
- Run sonunda WINDOW STABILIZED akisi ayni kalmali.

SETUP SONRASI INSPECTOR'DA BEKLENEN
-----------------------------------
MicroRunController > World Segments:
- Size: 1
- Element 0 World Id: FOGGED_WINDOW
- 3 encounter position
- 3 movement mode

WorldNavigationOverlay:
- routeWorldSegmentIndex = 0

FoggedWindowWorldBackground:
- progressWorldSegmentIndex = 0

BILEREK YAPILMAYANLAR
---------------------
- Neon World content yok.
- World transition/coordinator yok.
- Scene YAML elle degistirilmedi.
- Audio pass yok.
- Profiler sonucu olmadan performance rewrite yok.
- ECS/DOTS, DI, event bus, pooling framework yok.
- Existing validated combat yeniden yazilmadi.

VALIDATION SINIRI
-----------------
Patch burada statik olarak kontrol edildi; brace/scope ve patch-integrity kontrolleri PASS.
Unity Editor / Play Mode bu ortamda calistirilamadi. Dolayisiyla runtime PASS iddiasi yoktur.
