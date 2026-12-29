using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 一键生成主菜单场景（标题、开始/游戏介绍/退出按钮、游戏介绍弹窗）。
/// 菜单：Tools > 主菜单 > 一键生成主菜单场景
/// </summary>
public static class MainMenuSceneBuilder
{
    const string ScenePath = "Assets/Scenes/MainMenu.scene";
    const string GameScenePath = "Assets/Scenes/GameLevel1.scene";
    const string BackgroundPath = "Assets/UI/MenuBackground.png";

    const string IntroText =
        "<color=#F5D37A><b>冒险目标</b></color>\n" +
        "收集 3 颗魔法水晶，穿过险境，打开终点的宝箱。\n\n" +
        "<color=#F5D37A><b>两条寻宝路线</b></color>\n" +
        "<color=#F5D37A>危险山谷</color>：跨过断桥与悬空石块，打开金色宝箱，\n" +
        "获得「山谷探险者」称号。\n" +
        "<color=#8FD3FF>神秘森林</color>：穿过森林迷宫与隐藏陷阱，找到蓝色宝箱，\n" +
        "获得「森林探索者」称号。\n\n" +
        "<color=#F5D37A><b>操作方法</b></color>\n" +
        "WASD / 方向键　移动　　SPACE　跳跃\n" +
        "SHIFT　奔跑　　ESC　暂停游戏\n\n" +
        "<color=#F5D37A><b>冒险提示</b></color>\n" +
        "陷阱、木箱和河水会扣除生命，生命归零则挑战失败。";

    [MenuItem("Tools/主菜单/一键生成主菜单场景")]
    public static void BuildMainMenuScene()
    {
        BuildMainMenuSceneInternal(false);
    }

    /// <summary>
    /// 不弹任何确认对话框的版本，供编辑器内的自动化脚本调用。
    /// 调用前请自行确认当前场景没有未保存的修改。
    /// </summary>
    public static void BuildMainMenuSceneSilent()
    {
        BuildMainMenuSceneInternal(true);
    }

    static void BuildMainMenuSceneInternal(bool silent)
    {
        if (!silent && !Application.isBatchMode && File.Exists(ScenePath))
        {
            if (!EditorUtility.DisplayDialog("重新生成主菜单",
                    "MainMenu.scene 已存在，继续会覆盖它。\n确定要重新生成吗？", "重新生成", "取消"))
            {
                return;
            }
        }

        if (!silent && !Application.isBatchMode &&
            !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Directory.CreateDirectory("Assets/Scenes");
        Directory.CreateDirectory("Assets/UI");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 相机：只负责清屏，实际画面由 Overlay Canvas 显示
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.035f, 0.075f, 0.055f, 1f);
        camera.orthographic = true;
        cameraObject.AddComponent<AudioListener>();

        // EventSystem
        GameObject eventSystemObject = new GameObject("EventSystem",
            typeof(EventSystem), typeof(StandaloneInputModule));
        EventSystem eventSystem = eventSystemObject.GetComponent<EventSystem>();

        // Canvas
        GameObject canvasObject = new GameObject("MainMenuCanvas", typeof(RectTransform));
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        Sprite rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        Sprite backgroundSprite = CreateBackgroundSprite();

        Color gold = new Color(1f, 0.82f, 0.40f, 1f);
        Color cream = new Color(0.94f, 0.93f, 0.82f, 1f);
        Color muted = new Color(0.78f, 0.83f, 0.76f, 0.78f);
        Color panelColor = new Color(0.040f, 0.105f, 0.080f, 0.97f);
        Color startGreen = new Color(0.20f, 0.52f, 0.28f, 1f);
        Color introGold = new Color(0.48f, 0.36f, 0.15f, 1f);
        Color quitBrown = new Color(0.42f, 0.27f, 0.14f, 1f);

        // 背景：程序绘制的森林夜景（远山、月晕、松树剪影与萤火）
        Image background = CreateImage(canvasObject.transform, "Background",
            backgroundSprite, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, false);
        background.transform.SetAsFirstSibling();

        // 左上：标题区域
        CreateText(canvasObject.transform, "Title",
            "森林寻宝记", 132, FontStyle.Bold, TextAnchor.MiddleLeft,
            gold,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(144f, -108f), new Vector2(1000f, 180f));

        CreateText(canvasObject.transform, "EnglishTitle",
            "F O R E S T   T R E A S U R E   A D V E N T U R E", 24, FontStyle.Bold, TextAnchor.MiddleLeft,
            new Color(0.95f, 0.80f, 0.45f, 0.88f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(150f, -296f), new Vector2(1100f, 38f));

        // 标题下的金色细线
        CreateImage(canvasObject.transform, "TitleAccent", null,
            new Color(1f, 0.82f, 0.40f, 0.62f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(150f, -342f), new Vector2(520f, 3f), false);

        // 按钮：开始游戏 / 游戏介绍 / 退出游戏
        Button startButton = CreateButton(canvasObject.transform, "StartButton", "开始游戏",
            new Vector2(150f, -374f), new Vector2(420f, 90f), 38,
            startGreen, Color.white, rounded, font);

        Button introButton = CreateButton(canvasObject.transform, "IntroButton", "游戏介绍",
            new Vector2(150f, -482f), new Vector2(420f, 76f), 30,
            introGold, Color.white, rounded, font);

        Button quitButton = CreateButton(canvasObject.transform, "QuitButton", "退出游戏",
            new Vector2(150f, -576f), new Vector2(420f, 76f), 30,
            quitBrown, Color.white, rounded, font);

        CreateText(canvasObject.transform, "Tagline",
            "探索森林 · 穿越险境 · 寻找宝藏", 32, FontStyle.Normal, TextAnchor.MiddleLeft,
            cream,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(150f, -690f), new Vector2(1000f, 48f));

        CreateText(canvasObject.transform, "StartHint",
            "点击按钮，或按 Enter 开始游戏", 22, FontStyle.Normal, TextAnchor.MiddleLeft,
            muted,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(154f, -746f), new Vector2(800f, 36f));

        // 底部信息
        CreateText(canvasObject.transform, "FooterLeft",
            "森林寻宝记 · 冒险原型", 22, FontStyle.Normal, TextAnchor.MiddleLeft,
            muted,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(150f, 46f), new Vector2(600f, 36f));

        CreateText(canvasObject.transform, "FooterRight",
            "探索 · 收集 · 挑战", 22, FontStyle.Normal, TextAnchor.MiddleRight,
            muted,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-120f, 46f), new Vector2(600f, 36f));

        // 游戏介绍弹窗（默认隐藏）
        GameObject introPanel;
        Button closeIntroButton;
        BuildIntroPanel(canvasObject.transform, rounded, font, panelColor, gold, cream, muted,
            out introPanel, out closeIntroButton);

        // 控制器
        GameObject controllerObject = new GameObject("MainMenuController");
        MainMenuController controller = controllerObject.AddComponent<MainMenuController>();
        controller.gameSceneName = "GameLevel1";
        controller.startButton = startButton;
        controller.introButton = introButton;
        controller.quitButton = quitButton;
        controller.introPanel = introPanel;
        controller.closeIntroButton = closeIntroButton;

        // 允许键盘操作：默认选中“开始游戏”
        eventSystem.firstSelectedGameObject = startButton.gameObject;

        SetLayerRecursive(canvasObject, 5);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        // 把主菜单放到 Build Settings 的第一个场景
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        if (File.Exists(GameScenePath))
            scenes.Add(new EditorBuildSettingsScene(GameScenePath, true));

        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (existing.path == ScenePath || existing.path == GameScenePath)
                continue;
            scenes.Add(existing);
        }
        EditorBuildSettings.scenes = scenes.ToArray();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[MainMenuSceneBuilder] 主菜单场景已生成并加入 Build Settings：" + ScenePath);
        if (!silent && !Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("主菜单已生成",
                "已生成 Assets/Scenes/MainMenu.scene，并加入 Build Settings。\n" +
                "现在可以直接按 Play 测试主菜单。", "好的");
        }
    }

    // ---------------------------------------------------------------------
    // 游戏介绍弹窗
    // ---------------------------------------------------------------------

    static void BuildIntroPanel(
        Transform canvas, Sprite rounded, Font font,
        Color panelColor, Color gold, Color cream, Color muted,
        out GameObject panel, out Button closeButton)
    {
        RectTransform panelRect = CreateRect(canvas, "IntroPanel",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        panel = panelRect.gameObject;

        // 半透明黑色遮罩，同时拦截鼠标点击
        CreateImage(panelRect, "IntroDim", null, new Color(0f, 0f, 0f, 0.72f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, true);

        Image card = CreateImage(panelRect, "IntroCard", rounded, panelColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1000f, 820f), true, true);

        CreateText(card.transform, "IntroTitle", "游戏介绍", 52, FontStyle.Bold,
            TextAnchor.MiddleCenter, gold,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -30f), new Vector2(800f, 72f));

        CreateImage(card.transform, "IntroDivider", null,
            new Color(1f, 0.82f, 0.40f, 0.35f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -112f), new Vector2(880f, 2f), false);

        CreateText(card.transform, "IntroHint", "按 ESC 关闭", 20, FontStyle.Normal,
            TextAnchor.MiddleRight, muted,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-46f, -38f), new Vector2(240f, 30f));

        CreateText(card.transform, "IntroBody", IntroText, 23, FontStyle.Normal,
            TextAnchor.UpperLeft, cream,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(60f, -142f), new Vector2(880f, 540f),
            true, 1.10f, true);

        closeButton = CreateButton(card.transform, "CloseIntroButton", "关闭",
            new Vector2(365f, -708f), new Vector2(270f, 68f), 28,
            new Color(0.24f, 0.44f, 0.30f, 1f), Color.white, rounded, font);

        panel.SetActive(false);
    }

    // ---------------------------------------------------------------------
    // UI 辅助
    // ---------------------------------------------------------------------

    static Button CreateButton(
        Transform parent, string objectName, string label,
        Vector2 anchoredPosition, Vector2 sizeDelta, int fontSize,
        Color backgroundColor, Color textColor, Sprite rounded, Font font)
    {
        RectTransform rect = CreateRect(parent, objectName,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            anchoredPosition, sizeDelta);

        Image image = rect.gameObject.AddComponent<Image>();
        if (rounded != null)
        {
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
        }
        image.color = backgroundColor;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.94f, 0.78f, 1f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        colors.selectedColor = new Color(1f, 0.94f, 0.78f, 1f);
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.55f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.1f;
        button.colors = colors;

        CreateText(rect, "Label", label, fontSize, FontStyle.Bold,
            TextAnchor.MiddleCenter, textColor,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);

        return button;
    }

    static Text CreateText(
        Transform parent, string objectName, string content,
        int fontSize, FontStyle fontStyle, TextAnchor alignment, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPosition, Vector2 sizeDelta,
        bool richText = false, float lineSpacing = 1f, bool wrap = false)
    {
        RectTransform rect = CreateRect(parent, objectName,
            anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);

        Text text = rect.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (text.font == null)
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.alignment = alignment;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;
        text.supportRichText = richText;
        text.lineSpacing = lineSpacing;
        text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        Shadow shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);

        return text;
    }

    static Image CreateImage(
        Transform parent, string objectName, Sprite sprite, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPosition, Vector2 sizeDelta,
        bool raycastTarget, bool sliced = false)
    {
        RectTransform rect = CreateRect(parent, objectName,
            anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycastTarget;
        if (sliced && sprite != null)
            image.type = Image.Type.Sliced;

        return image;
    }

    static RectTransform CreateRect(
        Transform parent, string objectName,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
        return rect;
    }

    // ---------------------------------------------------------------------
    // 程序生成的主菜单森林夜景
    // ---------------------------------------------------------------------

    static Sprite CreateBackgroundSprite()
    {
        Directory.CreateDirectory("Assets/UI");

        const int width = 1280;
        const int height = 720;
        float aspect = (float)width / height;
        Color[] pixels = new Color[width * height];

        Color skyTop = new Color(0.015f, 0.045f, 0.065f, 1f);
        Color skyBottom = new Color(0.040f, 0.105f, 0.082f, 1f);
        Vector2 moon = new Vector2(0.78f, 0.74f);

        // 夜空渐变 + 月光
        for (int y = 0; y < height; y++)
        {
            float ty = (y + 0.5f) / height;
            for (int x = 0; x < width; x++)
            {
                float tx = (x + 0.5f) / width;
                Color color = Color.Lerp(skyBottom, skyTop, Mathf.SmoothStep(0f, 1f, ty));

                float dx = (tx - moon.x) * aspect;
                float dy = ty - moon.y;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                float glow = Mathf.Exp(-distance * 7.5f) * 0.34f;
                color.r += glow * 0.60f;
                color.g += glow * 0.48f;
                color.b += glow * 0.24f;

                float disc = 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(0.030f, 0.034f, distance));
                if (disc > 0f)
                    color = Color.Lerp(color, new Color(0.98f, 0.89f, 0.63f, 1f), disc * 0.95f);

                color.a = 1f;
                pixels[y * width + x] = color;
            }
        }

        // 星星
        System.Random rng = new System.Random(20261229);
        for (int i = 0; i < 85; i++)
        {
            float sx = (float)rng.NextDouble() * width;
            float sy = height * (0.36f + (float)rng.NextDouble() * 0.62f);
            float radius = 0.55f + (float)rng.NextDouble() * 1.05f;
            float alpha = 0.22f + (float)rng.NextDouble() * 0.55f;

            float ndx = (sx / width - moon.x) * aspect;
            float ndy = sy / height - moon.y;
            if (ndx * ndx + ndy * ndy < 0.058f * 0.058f)
                continue;

            BlendCircle(pixels, width, height, sx, sy, radius,
                new Color(0.84f, 0.94f, 0.82f, alpha));
        }

        // 三层远山
        DrawRidge(pixels, width, height, 0.520f, 0.040f, 4.8f, 0.6f,
            new Color(0.018f, 0.052f, 0.056f, 1f), new Color(0.052f, 0.110f, 0.098f, 1f));
        DrawRidge(pixels, width, height, 0.440f, 0.034f, 6.4f, 2.1f,
            new Color(0.014f, 0.040f, 0.036f, 1f), new Color(0.035f, 0.078f, 0.062f, 1f));
        DrawRidge(pixels, width, height, 0.340f, 0.028f, 8.2f, 4.0f,
            new Color(0.008f, 0.026f, 0.020f, 1f), new Color(0.016f, 0.044f, 0.032f, 1f));

        DrawGround(pixels, width, height, 0.172f, 0.010f, 5.5f, 1.3f,
            new Color(0.004f, 0.014f, 0.010f, 1f));

        // 三层松树剪影（由远到近）
        System.Random treeRng = new System.Random(7319);
        for (int i = 0; i < 46; i++)
        {
            float tx = (i + 0.5f) / 46f + ((float)treeRng.NextDouble() - 0.5f) * 0.016f;
            float treeHeight = 0.095f + (float)treeRng.NextDouble() * 0.085f;
            float baseY = 0.292f + (float)treeRng.NextDouble() * 0.020f;
            DrawPine(pixels, width, height, tx, baseY, treeHeight, treeHeight * 0.29f,
                new Color(0.029f, 0.068f, 0.054f, 1f));
        }

        for (int i = 0; i < 30; i++)
        {
            float tx = (i + 0.5f) / 30f + ((float)treeRng.NextDouble() - 0.5f) * 0.022f;
            float treeHeight = 0.160f + (float)treeRng.NextDouble() * 0.100f;
            float baseY = 0.240f + (float)treeRng.NextDouble() * 0.018f;
            DrawPine(pixels, width, height, tx, baseY, treeHeight, treeHeight * 0.29f,
                new Color(0.016f, 0.043f, 0.032f, 1f));
        }

        for (int i = 0; i < 20; i++)
        {
            float tx = (i + 0.5f) / 20f + ((float)treeRng.NextDouble() - 0.5f) * 0.030f;
            float treeHeight = 0.230f + (float)treeRng.NextDouble() * 0.120f;
            float baseY = 0.188f + (float)treeRng.NextDouble() * 0.018f;
            DrawPine(pixels, width, height, tx, baseY, treeHeight, treeHeight * 0.29f,
                new Color(0.007f, 0.022f, 0.015f, 1f));
        }

        // 两侧前景大树，形成画面边框
        DrawPine(pixels, width, height, 0.945f, 0.135f, 0.600f, 0.180f,
            new Color(0.004f, 0.015f, 0.010f, 1f));
        DrawPine(pixels, width, height, 0.030f, 0.145f, 0.420f, 0.120f,
            new Color(0.005f, 0.017f, 0.012f, 1f));

        // 萤火虫
        System.Random flyRng = new System.Random(20260101);
        for (int i = 0; i < 34; i++)
        {
            float fx = 0.42f + (float)flyRng.NextDouble() * 0.55f;
            float fy = 0.20f + (float)flyRng.NextDouble() * 0.44f;
            float radius = 0.006f + (float)flyRng.NextDouble() * 0.010f;
            float strength = 0.35f + (float)flyRng.NextDouble() * 0.45f;

            AddGlow(pixels, width, height, fx, fy, radius * 2.6f,
                new Color(1f, 0.72f, 0.28f, 1f), strength * 0.55f);
            AddGlow(pixels, width, height, fx, fy, radius,
                new Color(1f, 0.92f, 0.60f, 1f), strength);
        }

        // 左侧压暗 + 暗角，保证标题和按钮清晰
        for (int y = 0; y < height; y++)
        {
            float ty = (y + 0.5f) / height;
            for (int x = 0; x < width; x++)
            {
                float tx = (x + 0.5f) / width;
                int index = y * width + x;
                Color color = pixels[index];

                float leftLight = Mathf.Lerp(0.60f, 1f,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tx / 0.58f)));
                float edge = Mathf.Min(Mathf.Min(tx, 1f - tx), Mathf.Min(ty, 1f - ty));
                float vignette = Mathf.Lerp(0.78f, 1f,
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.20f, edge)));

                color.r = Mathf.Clamp01(color.r * leftLight * vignette);
                color.g = Mathf.Clamp01(color.g * leftLight * vignette);
                color.b = Mathf.Clamp01(color.b * leftLight * vignette);
                color.a = 1f;
                pixels[index] = color;
            }
        }

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.SetPixels(pixels);
        texture.Apply();

        File.WriteAllBytes(BackgroundPath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(BackgroundPath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(BackgroundPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
    }

    static void DrawRidge(
        Color[] buffer, int width, int height,
        float baseHeight, float amplitude, float frequency, float phase,
        Color lowColor, Color highColor)
    {
        for (int x = 0; x < width; x++)
        {
            float tx = (x + 0.5f) / width;
            float ridge = baseHeight + amplitude * (
                Mathf.Sin(tx * frequency + phase) +
                0.42f * Mathf.Sin(tx * frequency * 2.3f + phase * 1.7f) +
                0.18f * Mathf.Sin(tx * frequency * 4.7f + phase * 0.5f));

            int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(ridge * height));
            for (int y = 0; y < maxY; y++)
            {
                float ty = (y + 0.5f) / height;
                float edge = Mathf.Clamp01((ridge - ty) / 0.006f);
                if (edge <= 0f)
                    continue;

                Color mountain = Color.Lerp(lowColor, highColor,
                    Mathf.Clamp01(ty / Mathf.Max(ridge, 0.001f)));
                int index = y * width + x;
                buffer[index] = Color.Lerp(buffer[index], mountain, edge * 0.97f);
            }
        }
    }

    static void DrawGround(
        Color[] buffer, int width, int height,
        float baseHeight, float amplitude, float frequency, float phase, Color color)
    {
        for (int x = 0; x < width; x++)
        {
            float tx = (x + 0.5f) / width;
            float ridge = baseHeight + amplitude * Mathf.Sin(tx * frequency + phase);
            int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(ridge * height));
            for (int y = 0; y < maxY; y++)
            {
                float ty = (y + 0.5f) / height;
                float edge = Mathf.Clamp01((ridge - ty) / 0.008f);
                if (edge <= 0f)
                    continue;

                int index = y * width + x;
                buffer[index] = Color.Lerp(buffer[index], color, edge);
            }
        }
    }

    static void DrawPine(
        Color[] buffer, int width, int height,
        float centerX, float baseY, float treeHeight, float treeWidth, Color color)
    {
        // 坐标都是 0~1 的归一化值；x 方向按宽度换算，y 方向按高度换算。
        int minX = Mathf.Max(0, Mathf.FloorToInt((centerX - treeWidth * 0.5f - 0.002f) * width));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt((centerX + treeWidth * 0.5f + 0.002f) * width));
        int minY = Mathf.Max(0, Mathf.FloorToInt((baseY - 0.002f) * height));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt((baseY + treeHeight * 1.12f + 0.002f) * height));

        for (int y = minY; y <= maxY; y++)
        {
            float ny = (y + 0.5f) / height;
            float relative = (ny - baseY) / treeHeight;
            if (relative < -0.02f || relative > 1.08f)
                continue;

            for (int x = minX; x <= maxX; x++)
            {
                float nx = (x + 0.5f) / width;
                bool inside = false;

                // 树干
                if (relative >= 0f && relative <= 0.14f &&
                    Mathf.Abs(nx - centerX) <= treeWidth * 0.055f)
                {
                    inside = true;
                }

                // 6 层叠放的三角形树冠
                if (!inside)
                {
                    for (int tier = 0; tier < 6; tier++)
                    {
                        float bottom = 0.08f + tier * 0.145f;
                        float top = bottom + 0.30f;
                        if (relative < bottom || relative > top)
                            continue;

                        float u = (relative - bottom) / (top - bottom);
                        float halfWidth = treeWidth * 0.5f * (1f - tier * 0.135f) * (1f - u);
                        if (Mathf.Abs(nx - centerX) <= halfWidth)
                        {
                            inside = true;
                            break;
                        }
                    }
                }

                if (inside)
                    buffer[y * width + x] = color;
            }
        }
    }

    static void BlendCircle(
        Color[] buffer, int width, int height,
        float centerX, float centerY, float radius, Color color)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt(centerX - radius - 1f));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(centerX + radius + 1f));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerY - radius - 1f));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(centerY + radius + 1f));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x + 0.5f - centerX;
                float dy = y + 0.5f - centerY;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01((radius - distance) /
                    Mathf.Max(0.75f, radius * 0.6f)) * color.a;
                if (alpha <= 0f)
                    continue;

                int index = y * width + x;
                Color dst = buffer[index];
                buffer[index] = new Color(
                    Mathf.Lerp(dst.r, color.r, alpha),
                    Mathf.Lerp(dst.g, color.g, alpha),
                    Mathf.Lerp(dst.b, color.b, alpha),
                    1f);
            }
        }
    }

    static void AddGlow(
        Color[] buffer, int width, int height,
        float centerX, float centerY, float radius, Color color, float strength)
    {
        // radius 以画面高度为单位；x 方向按宽高比换算
        int minX = Mathf.Max(0, Mathf.FloorToInt(centerX * width - radius * height));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(centerX * width + radius * height));
        int minY = Mathf.Max(0, Mathf.FloorToInt((centerY - radius) * height));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt((centerY + radius) * height));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = (x + 0.5f - centerX * width) / height;
                float dy = (y + 0.5f) / height - centerY;
                float distance = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                if (distance >= 1f)
                    continue;

                float falloff = (1f - distance) * (1f - distance);
                int index = y * width + x;
                Color pixel = buffer[index];
                pixel.r += color.r * strength * falloff;
                pixel.g += color.g * strength * falloff;
                pixel.b += color.b * strength * falloff;
                buffer[index] = pixel;
            }
        }
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        for (int i = 0; i < go.transform.childCount; i++)
            SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
    }
}
