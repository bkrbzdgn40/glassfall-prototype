using System.IO;
using Glassfall.Gameplay.Builds;
using Glassfall.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Glassfall.Editor
{
    [InitializeOnLoad]
    public static class MainMenuCanvasBuilder
    {
        private const string UiArtFolder = "Assets/Glassfall/Art/UI";
        private const string DropletBodyPath = UiArtFolder + "/MenuDropletBody.png";
        private const string DropletHighlightPath = UiArtFolder + "/MenuDropletHighlight.png";
        private const string WaterRipplePath = UiArtFolder + "/MenuWaterRipple.png";
        private const string SoftGlowPath = UiArtFolder + "/MenuSoftGlow.png";
        private const string GlassPanelPath = UiArtFolder + "/MenuGlassPanel.png";
        private const string GlassPillPath = UiArtFolder + "/MenuGlassPill.png";
        private const string KeyArtPath = UiArtFolder + "/MainMenuKeyArt.jpg";

        static MainMenuCanvasBuilder()
        {
            EditorApplication.delayCall += TryAutoBuildInPrototypeScene;
        }

        private static void TryAutoBuildInPrototypeScene()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "Prototype")
                return;

            MainMenuCanvasController existing = Object.FindAnyObjectByType<MainMenuCanvasController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                EnsureKeyArtOnExistingCanvas(existing.transform);
                return;
            }

            BuildOrUpdateMainMenuCanvas(saveScene: true);
        }

        private static void EnsureKeyArtOnExistingCanvas(Transform canvasRoot)
        {
            if (canvasRoot == null || canvasRoot.Find("KeyArtBackground") != null)
                return;
            if (!File.Exists(KeyArtPath))
                return;

            ConfigureSpriteImporter(KeyArtPath, Vector4.zero);
            Sprite keyArtSprite = AssetDatabase.LoadAssetAtPath<Sprite>(KeyArtPath);
            if (keyArtSprite == null)
                return;

            GameObject keyArtGo = CreateStretchChild("KeyArtBackground", canvasRoot);
            keyArtGo.transform.SetAsFirstSibling();
            UnityEngine.UI.Image keyArtImg = keyArtGo.AddComponent<UnityEngine.UI.Image>();
            keyArtImg.sprite = keyArtSprite;
            keyArtImg.color = new Color(0.88f, 0.94f, 1f, 0.96f);
            keyArtImg.raycastTarget = false;

            Transform backdrop = canvasRoot.Find("Backdrop");
            if (backdrop != null)
            {
                UnityEngine.UI.Image bdImg = backdrop.GetComponent<UnityEngine.UI.Image>();
                if (bdImg != null)
                    bdImg.color = new Color(0.012f, 0.028f, 0.055f, 0.42f);
            }

            EditorUtility.SetDirty(canvasRoot.gameObject);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Glassfall/Setup/Build Main Menu Canvas")]
        public static void BuildFromMenu()
        {
            BuildOrUpdateMainMenuCanvas(saveScene: true);
        }

        public static void BuildOrUpdateMainMenuCanvas(bool saveScene)
        {
            EnsureSpritesGenerated();

            Sprite bodySprite = AssetDatabase.LoadAssetAtPath<Sprite>(DropletBodyPath);
            Sprite highlightSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DropletHighlightPath);
            Sprite rippleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WaterRipplePath);
            Sprite glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SoftGlowPath);
            Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GlassPanelPath);
            Sprite pillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GlassPillPath);
            Sprite keyArtSprite = AssetDatabase.LoadAssetAtPath<Sprite>(KeyArtPath);

            EnsureEventSystem();

            // Remove old MainMenuCanvas only when explicitly rebuilding via menu
            MainMenuCanvasController existing = Object.FindAnyObjectByType<MainMenuCanvasController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Root Canvas
            GameObject canvasGo = new GameObject(
                "MainMenuCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler),
                typeof(UnityEngine.UI.GraphicRaycaster),
                typeof(CanvasGroup),
                typeof(MainMenuCanvasController));
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create MainMenuCanvas");

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            UnityEngine.UI.CanvasScaler scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            CanvasGroup canvasGroup = canvasGo.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            // 0. Key Art pixel-art background behind dark rain-glass veil
            if (keyArtSprite != null)
            {
                GameObject keyArtGo = CreateStretchChild("KeyArtBackground", canvasGo.transform);
                UnityEngine.UI.Image keyArtImg = keyArtGo.AddComponent<UnityEngine.UI.Image>();
                keyArtImg.sprite = keyArtSprite;
                keyArtImg.color = new Color(0.88f, 0.94f, 1f, 0.96f);
                keyArtImg.raycastTarget = false;
            }

            // 1. Backdrop (dark translucent rain-glass veil + empty-glass ripple click catcher)
            GameObject backdropGo = CreateStretchChild("Backdrop", canvasGo.transform);
            UnityEngine.UI.Image backdropImg = backdropGo.AddComponent<UnityEngine.UI.Image>();
            backdropImg.color = new Color(0.012f, 0.028f, 0.055f, keyArtSprite != null ? 0.42f : 0.66f);
            backdropImg.raycastTarget = true;
            UnityEngine.UI.Button backdropBtn = backdropGo.AddComponent<UnityEngine.UI.Button>();
            backdropBtn.transition = UnityEngine.UI.Selectable.Transition.None;

            // 2. Ambient center glow
            GameObject bgGlowGo = CreateCenteredChild("AmbientGlow", canvasGo.transform, new Vector2(1040f, 1040f), new Vector2(0f, 40f));
            UnityEngine.UI.Image bgGlowImg = bgGlowGo.AddComponent<UnityEngine.UI.Image>();
            bgGlowImg.sprite = glowSprite;
            bgGlowImg.color = new Color(0.10f, 0.68f, 0.84f, 0.16f);
            bgGlowImg.raycastTarget = false;

            // 3. AmbientDropletLayer (runtime playable droplets spawn here)
            GameObject ambientLayerGo = CreateStretchChild("AmbientDropletLayer", canvasGo.transform);
            RectTransform ambientLayerRect = ambientLayerGo.GetComponent<RectTransform>();

            // 4. EffectsLayer (ripples + splash micro-droplets)
            GameObject effectsLayerGo = CreateStretchChild("EffectsLayer", canvasGo.transform);
            RectTransform effectsLayerRect = effectsLayerGo.GetComponent<RectTransform>();

            // 5. Header (Title + Subtitle)
            GameObject headerGo = CreateAnchoredChild(
                "Header",
                canvasGo.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(960f, 160f),
                new Vector2(0f, -74f));

            GameObject titleGlowGo = CreateCenteredChild("TitleGlow", headerGo.transform, new Vector2(680f, 150f), new Vector2(0f, 12f));
            UnityEngine.UI.Image titleGlowImg = titleGlowGo.AddComponent<UnityEngine.UI.Image>();
            titleGlowImg.sprite = glowSprite;
            titleGlowImg.color = new Color(0.18f, 0.92f, 0.95f, 0.22f);
            titleGlowImg.raycastTarget = false;

            CreateTextChild(
                "TitleText",
                headerGo.transform,
                uiFont,
                "GLASSFALL",
                84,
                FontStyle.Bold,
                new Color(0.95f, 0.99f, 1f, 1f),
                new Vector2(900f, 100f),
                new Vector2(0f, 18f),
                addShadow: true);

            CreateTextChild(
                "SubtitleText",
                headerGo.transform,
                uiFont,
                "CAM ÜZERİNDE YAŞAYAN SUYUN AKIŞI",
                20,
                FontStyle.Bold,
                new Color(0.56f, 0.90f, 0.98f, 0.90f),
                new Vector2(760f, 36f),
                new Vector2(0f, -44f),
                addShadow: false);

            // 6. MenuButtons container
            GameObject buttonsRoot = CreateStretchChild("MenuButtons", canvasGo.transform);

            UnityEngine.UI.Button playBtn = CreateDropletButton(
                "PlayDropletButton",
                buttonsRoot.transform,
                uiFont,
                "BAŞLA",
                36,
                250f,
                new Vector2(0f, -40f),
                new Color(0.18f, 0.96f, 0.86f, 1f),
                bodySprite,
                highlightSprite,
                glowSprite);

            UnityEngine.UI.Button howToBtn = CreateDropletButton(
                "HowToPlayDropletButton",
                buttonsRoot.transform,
                uiFont,
                "NASIL\nOYNANIR",
                24,
                200f,
                new Vector2(-360f, -120f),
                new Color(0.36f, 0.76f, 1f, 1f),
                bodySprite,
                highlightSprite,
                glowSprite);

            UnityEngine.UI.Button quitBtn = CreateDropletButton(
                "QuitDropletButton",
                buttonsRoot.transform,
                uiFont,
                "ÇIKIŞ",
                26,
                184f,
                new Vector2(360f, -120f),
                new Color(1f, 0.56f, 0.42f, 1f),
                bodySprite,
                highlightSprite,
                glowSprite);

            // 7. Popped Counter Badge (top-right, hidden until first ambient droplet pop)
            GameObject counterGo = CreateAnchoredChild(
                "PoppedCounterBadge",
                canvasGo.transform,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(228f, 44f),
                new Vector2(-32f, -28f));
            UnityEngine.UI.Image counterImg = counterGo.AddComponent<UnityEngine.UI.Image>();
            counterImg.sprite = pillSprite;
            counterImg.type = UnityEngine.UI.Image.Type.Sliced;
            counterImg.color = new Color(0.18f, 0.88f, 0.96f, 0.24f);
            counterImg.raycastTarget = false;

            UnityEngine.UI.Text counterText = CreateStretchTextChild(
                "CounterText",
                counterGo.transform,
                uiFont,
                "DAĞITILAN: 0",
                18,
                FontStyle.Bold,
                new Color(0.82f, 0.98f, 1f, 0.95f),
                TextAnchor.MiddleCenter);
            counterGo.SetActive(false);

            // 8. Bottom hint
            GameObject hintGo = CreateAnchoredChild(
                "BottomHintText",
                canvasGo.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(820f, 42f),
                new Vector2(0f, 28f));
            UnityEngine.UI.Text hintText = hintGo.AddComponent<UnityEngine.UI.Text>();
            hintText.font = uiFont;
            hintText.text = "Boş su damlacıklarına tıklayıp onları dağıtabilirsin";
            hintText.fontSize = 20;
            hintText.alignment = TextAnchor.MiddleCenter;
            hintText.color = new Color(0.74f, 0.88f, 0.96f, 0.82f);
            hintText.raycastTarget = false;

            // 9. How To Play Modal (starts inactive, easy to toggle & edit in Hierarchy)
            GameObject modalRoot = CreateStretchChild("HowToPlayModal", canvasGo.transform);
            UnityEngine.UI.Image modalDim = modalRoot.AddComponent<UnityEngine.UI.Image>();
            modalDim.color = new Color(0.01f, 0.02f, 0.05f, 0.72f);
            modalDim.raycastTarget = true;

            GameObject modalCard = CreateCenteredChild("ModalCard", modalRoot.transform, new Vector2(880f, 580f), Vector2.zero);
            UnityEngine.UI.Image modalCardImg = modalCard.AddComponent<UnityEngine.UI.Image>();
            modalCardImg.sprite = panelSprite;
            modalCardImg.type = UnityEngine.UI.Image.Type.Sliced;
            modalCardImg.color = Color.white;
            modalCardImg.raycastTarget = true;

            CreateTextChild(
                "ModalTitle",
                modalCard.transform,
                uiFont,
                "NASIL OYNANIR",
                36,
                FontStyle.Bold,
                new Color(0.88f, 0.98f, 1f, 1f),
                new Vector2(760f, 54f),
                new Vector2(0f, 224f),
                addShadow: true);

            string instructions =
                "<color=#3DF5E0><b>HAREKET & ISLAK İZ  (WASD / Ok Tuşları)</b></color>\n" +
                "Cam üzerinde kayarak arkanda ıslak iz bırak. Islak zeminden geçen arklar çok daha güçlü vurur.\n\n" +
                "<color=#6BCCFF><b>BÖLÜN & IŞIK ARKI  (SPACE / Sol Tık)</b></color>\n" +
                "İkiye bölündüğünde iki damla arasında elektrik-su arkı oluşur; düşmanları bu ark ile kes.\n\n" +
                "<color=#FFD65C><b>SNAP-MERGE PATLAMASI  (Hızlı Birleşme)</b></color>\n" +
                "Bölünmüş damlaları hızlıca birleştirerek çevrendeki tehditleri iten şok dalgası patlat.\n\n" +
                "<color=#ADEBFF><b>KÜTLE & SAFLIK  (Yağmur Damlaları)</b></color>\n" +
                "Nötr ve yağmur damlalarını toplayarak büyü, kirlilikten arın ve her karşılaşma sonrası kart seç.";

            GameObject bodyGo = CreateCenteredChild("InstructionsText", modalCard.transform, new Vector2(760f, 340f), new Vector2(0f, 8f));
            UnityEngine.UI.Text bodyText = bodyGo.AddComponent<UnityEngine.UI.Text>();
            bodyText.font = uiFont;
            bodyText.supportRichText = true;
            bodyText.text = instructions;
            bodyText.fontSize = 21;
            bodyText.lineSpacing = 1.15f;
            bodyText.alignment = TextAnchor.UpperLeft;
            bodyText.color = new Color(0.84f, 0.92f, 0.98f, 0.96f);
            bodyText.raycastTarget = false;

            GameObject backBtnGo = CreateCenteredChild("BackButton", modalCard.transform, new Vector2(240f, 54f), new Vector2(0f, -220f));
            UnityEngine.UI.Image backBtnImg = backBtnGo.AddComponent<UnityEngine.UI.Image>();
            backBtnImg.sprite = pillSprite;
            backBtnImg.type = UnityEngine.UI.Image.Type.Sliced;
            backBtnImg.color = new Color(0.20f, 0.86f, 0.96f, 0.30f);
            UnityEngine.UI.Button backBtn = backBtnGo.AddComponent<UnityEngine.UI.Button>();
            UnityEngine.UI.ColorBlock cb = backBtn.colors;
            cb.normalColor = new Color(0.85f, 0.96f, 1f, 1f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.65f, 0.90f, 1f, 1f);
            backBtn.colors = cb;

            CreateStretchTextChild(
                "Label",
                backBtnGo.transform,
                uiFont,
                "GERİ DÖN",
                21,
                FontStyle.Bold,
                Color.white,
                TextAnchor.MiddleCenter);

            modalRoot.SetActive(false);

            // Wire MainMenuCanvasController references
            MicroBuildChoiceController buildCtrl = Object.FindAnyObjectByType<MicroBuildChoiceController>();
            MainMenuCanvasController controller = canvasGo.GetComponent<MainMenuCanvasController>();
            controller.ConfigureReferences(
                buildCtrl,
                canvasGroup,
                playBtn,
                howToBtn,
                quitBtn,
                backdropBtn,
                modalRoot,
                backBtn,
                ambientLayerRect,
                effectsLayerRect,
                counterGo,
                counterText,
                bodySprite,
                highlightSprite,
                rippleSprite);

            EditorUtility.SetDirty(canvasGo);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (saveScene)
            {
                EditorSceneManager.SaveOpenScenes();
            }

            Debug.Log("[Glassfall] MainMenuCanvas created and wired in Hierarchy.");
        }

        private static UnityEngine.UI.Button CreateDropletButton(
            string name,
            Transform parent,
            Font font,
            string label,
            int fontSize,
            float diameter,
            Vector2 anchoredPos,
            Color accent,
            Sprite bodySprite,
            Sprite highlightSprite,
            Sprite glowSprite)
        {
            GameObject btnGo = CreateCenteredChild(name, parent, new Vector2(diameter, diameter), anchoredPos);

            // Ambient halo behind droplet
            GameObject haloGo = CreateCenteredChild("Halo", btnGo.transform, new Vector2(diameter * 1.75f, diameter * 1.75f), Vector2.zero);
            UnityEngine.UI.Image haloImg = haloGo.AddComponent<UnityEngine.UI.Image>();
            haloImg.sprite = glowSprite;
            haloImg.color = new Color(accent.r, accent.g, accent.b, 0.28f);
            haloImg.raycastTarget = false;

            // Main clickable droplet body
            UnityEngine.UI.Image bodyImg = btnGo.AddComponent<UnityEngine.UI.Image>();
            bodyImg.sprite = bodySprite;
            bodyImg.color = new Color(accent.r, accent.g, accent.b, 0.94f);
            bodyImg.raycastTarget = true;

            UnityEngine.UI.Button btn = btnGo.AddComponent<UnityEngine.UI.Button>();
            btn.transition = UnityEngine.UI.Selectable.Transition.None;

            // Glossy specular highlight overlay
            GameObject hiGo = CreateStretchChild("Highlight", btnGo.transform);
            UnityEngine.UI.Image hiImg = hiGo.AddComponent<UnityEngine.UI.Image>();
            hiImg.sprite = highlightSprite;
            hiImg.color = new Color(1f, 1f, 1f, 0.70f);
            hiImg.raycastTarget = false;

            // Centered readable label with drop shadow
            UnityEngine.UI.Text labelText = CreateStretchTextChild(
                "Label",
                btnGo.transform,
                font,
                label,
                fontSize,
                FontStyle.Bold,
                Color.white,
                TextAnchor.MiddleCenter);
            UnityEngine.UI.Shadow shadow = labelText.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0.04f, 0.10f, 0.78f);
            shadow.effectDistance = new Vector2(0f, -2.5f);

            return btn;
        }

        private static void EnsureEventSystem()
        {
            EventSystem existing = Object.FindAnyObjectByType<EventSystem>();
            if (existing != null)
            {
                if (existing.GetComponent<InputSystemUIInputModule>() == null)
                {
                    StandaloneInputModule legacy = existing.GetComponent<StandaloneInputModule>();
                    if (legacy != null)
                        Undo.DestroyObjectImmediate(legacy);

                    InputSystemUIInputModule module = Undo.AddComponent<InputSystemUIInputModule>(existing.gameObject);
                    module.AssignDefaultActions();
                }

                return;
            }

            GameObject esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
            esGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private static GameObject CreateStretchChild(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private static GameObject CreateCenteredChild(string name, Transform parent, Vector2 size, Vector2 pos)
        {
            return CreateAnchoredChild(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), size, pos);
        }

        private static GameObject CreateAnchoredChild(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 size,
            Vector2 anchoredPos)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            return go;
        }

        private static UnityEngine.UI.Text CreateTextChild(
            string name,
            Transform parent,
            Font font,
            string content,
            int fontSize,
            FontStyle style,
            Color color,
            Vector2 size,
            Vector2 pos,
            bool addShadow)
        {
            GameObject go = CreateCenteredChild(name, parent, size, pos);
            UnityEngine.UI.Text txt = go.AddComponent<UnityEngine.UI.Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.raycastTarget = false;

            if (addShadow)
            {
                UnityEngine.UI.Shadow shadow = go.AddComponent<UnityEngine.UI.Shadow>();
                shadow.effectColor = new Color(0f, 0.03f, 0.08f, 0.80f);
                shadow.effectDistance = new Vector2(0f, -3f);
            }

            return txt;
        }

        private static UnityEngine.UI.Text CreateStretchTextChild(
            string name,
            Transform parent,
            Font font,
            string content,
            int fontSize,
            FontStyle style,
            Color color,
            TextAnchor alignment)
        {
            GameObject go = CreateStretchChild(name, parent);
            UnityEngine.UI.Text txt = go.AddComponent<UnityEngine.UI.Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = alignment;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static void EnsureSpritesGenerated()
        {
            if (!Directory.Exists(UiArtFolder))
                Directory.CreateDirectory(UiArtFolder);

            bool anyWritten = false;
            anyWritten |= WriteDropletSpritesIfMissing();
            anyWritten |= WriteRippleSpriteIfMissing();
            anyWritten |= WriteSoftGlowSpriteIfMissing();
            anyWritten |= WriteRoundedPanelSpriteIfMissing(GlassPanelPath, 256, 256, 26f, new Vector4(36f, 36f, 36f, 36f));
            anyWritten |= WriteRoundedPanelSpriteIfMissing(GlassPillPath, 128, 48, 20f, new Vector4(24f, 12f, 24f, 12f));

            if (anyWritten)
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureSpriteImporter(DropletBodyPath, Vector4.zero);
            ConfigureSpriteImporter(DropletHighlightPath, Vector4.zero);
            ConfigureSpriteImporter(WaterRipplePath, Vector4.zero);
            ConfigureSpriteImporter(SoftGlowPath, Vector4.zero);
            ConfigureSpriteImporter(GlassPanelPath, new Vector4(36f, 36f, 36f, 36f));
            ConfigureSpriteImporter(GlassPillPath, new Vector4(24f, 12f, 24f, 12f));
            if (File.Exists(KeyArtPath))
                ConfigureSpriteImporter(KeyArtPath, Vector4.zero);
        }

        private static bool WriteDropletSpritesIfMissing()
        {
            if (File.Exists(DropletBodyPath) && File.Exists(DropletHighlightPath))
                return false;

            const int size = 128;
            Texture2D bodyTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Texture2D hiTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] body = new Color[size * size];
            Color[] hi = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    int idx = y * size + x;

                    float mask = 1f - SmoothStep01(0.88f, 0.94f, dist);
                    if (mask <= 0.001f)
                    {
                        body[idx] = Color.clear;
                        hi[idx] = Color.clear;
                        continue;
                    }

                    float fresnel = Mathf.Pow(Mathf.Clamp01(dist / 0.90f), 2.3f);
                    float innerDepth = 0.24f + fresnel * 0.70f;
                    float rimLine = Mathf.Exp(-Mathf.Pow((dist - 0.87f) * 24f, 2f)) * 0.72f;
                    float causticDist = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.24f, -0.36f));
                    float caustic = Mathf.Exp(-causticDist * causticDist * 4.5f) * 0.42f;

                    float bLum = Mathf.Clamp01(0.40f + fresnel * 0.52f + caustic * 0.45f + rimLine * 0.30f);
                    body[idx] = new Color(bLum, bLum, bLum, Mathf.Clamp01(innerDepth + rimLine * 0.4f) * mask);

                    float spec1 = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.34f, 0.36f)) * 4.6f, 2f)) * 0.92f;
                    float spec2 = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.14f, 0.52f)) * 9.5f, 2f)) * 0.55f;
                    float bottomRimGlint = Mathf.Exp(-Mathf.Pow((dist - 0.78f) * 18f, 2f)) *
                        SmoothStep01(0.05f, 0.75f, -ny + nx * 0.4f) * 0.55f;

                    hi[idx] = new Color(1f, 1f, 1f, Mathf.Clamp01(spec1 + spec2 + bottomRimGlint) * mask);
                }
            }

            bodyTex.SetPixels(body);
            bodyTex.Apply();
            File.WriteAllBytes(DropletBodyPath, bodyTex.EncodeToPNG());
            Object.DestroyImmediate(bodyTex);

            hiTex.SetPixels(hi);
            hiTex.Apply();
            File.WriteAllBytes(DropletHighlightPath, hiTex.EncodeToPNG());
            Object.DestroyImmediate(hiTex);
            return true;
        }

        private static bool WriteRippleSpriteIfMissing()
        {
            if (File.Exists(WaterRipplePath))
                return false;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float ring = Mathf.Exp(-Mathf.Pow((dist - 0.84f) * 16f, 2f));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, ring);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(WaterRipplePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return true;
        }

        private static bool WriteSoftGlowSpriteIfMissing()
        {
            if (File.Exists(SoftGlowPath))
                return false;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float a = Mathf.Exp(-r2 * 4.2f) * (1f - SmoothStep01(0.75f, 1f, Mathf.Sqrt(r2)));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(SoftGlowPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return true;
        }

        private static bool WriteRoundedPanelSpriteIfMissing(string path, int w, int h, float radius, Vector4 border)
        {
            if (File.Exists(path))
                return false;

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[w * h];
            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float px = x - w * 0.5f + 0.5f;
                    float qx = Mathf.Abs(px) - (halfW - radius);
                    float qy = Mathf.Abs(py) - (halfH - radius);
                    float sd = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                        + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;

                    float mask = 1f - SmoothStep01(-1.2f, 1.0f, sd);
                    if (mask <= 0.001f)
                    {
                        pixels[y * w + x] = Color.clear;
                        continue;
                    }

                    float rim = SmoothStep01(-2.6f, -0.8f, sd) * (1f - SmoothStep01(-0.4f, 0.9f, sd));
                    Color body = Color.Lerp(
                        new Color(0.032f, 0.064f, 0.118f, 0.95f),
                        new Color(0.078f, 0.145f, 0.235f, 0.93f),
                        v);
                    pixels[y * w + x] = new Color(
                        Mathf.Clamp01(body.r + rim * 0.38f),
                        Mathf.Clamp01(body.g + rim * 0.62f),
                        Mathf.Clamp01(body.b + rim * 0.78f),
                        body.a * mask);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return true;
        }

        private static void ConfigureSpriteImporter(string path, Vector4 border)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (importer.alphaIsTransparency != true)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (importer.spriteBorder != border)
            {
                importer.spriteBorder = border;
                dirty = true;
            }

            if (dirty)
                importer.SaveAndReimport();
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
