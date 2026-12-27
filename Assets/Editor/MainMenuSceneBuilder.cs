using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 一键生成主菜单场景（标题、开始/退出按钮、操作说明）。
/// 菜单：Tools > 主菜单 > 一键生成主菜单场景
/// </summary>
public static class MainMenuSceneBuilder
{
    const string ScenePath = "Assets/Scenes/MainMenu.scene";
    const string GameScenePath = "Assets/Scenes/GameLevel1.scene";
    const string BackgroundPath = "Assets/UI/MenuBackground.png";

    [MenuItem("Tools/主菜单/一键生成主菜单场景")]
    public static void BuildMainMenuScene()
    {
        if (!Application.isBatchMode && File.Exists(ScenePath))
        {
            if (!EditorUtility.DisplayDialog("重新生成主菜单",
                    "MainMenu.scene 已存在，继续会覆盖它。\n确定要重新生成吗？", "重新生成", "取消"))
            {
                return;
            }
        }

        if (!Application.isBatchMode &&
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
        Color panelColor = new Color(0.045f, 0.13f, 0.09f, 0.94f);
        Color startGreen = new Color(0.20f, 0.52f, 0.28f, 1f);
        Color quitBrown = new Color(0.42f, 0.27f, 0.14f, 1f);

        // 背景
        Image background = CreateImage(canvasObject.transform, "Background",
            backgroundSprite, backgroundSprite != null
                ? Color.white
                : new Color(0.035f, 0.09f, 0.06f, 1f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, false);
        background.transform.SetAsFirstSibling();

        // 背景上的低对比度装饰
        Image glowTop = CreateImage(canvasObject.transform, "GlowTopRight", rounded,
            new Color(0.18f, 0.40f, 0.25f, 0.16f),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-80f, 90f), new Vector2(900f, 900f), false, true);
        glowTop.transform.SetSiblingIndex(1);

        Image glowBottom = CreateImage(canvasObject.transform, "GlowBottomLeft", rounded,
            new Color(0.15f, 0.34f, 0.22f, 0.14f),
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(-200f, -260f), new Vector2(900f, 900f), false, true);
        glowBottom.transform.SetSiblingIndex(2);

        // 左上：标题区域
        CreateText(canvasObject.transform, "Kicker",
            "F O R E S T   A D V E N T U R E", 22, FontStyle.Bold, TextAnchor.MiddleLeft,
            new Color(0.95f, 0.80f, 0.45f, 0.88f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(150f, -104f), new Vector2(900f, 40f));

        CreateText(canvasObject.transform, "Title",
            "森林寻宝", 132, FontStyle.Bold, TextAnchor.MiddleLeft,
            gold,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(144f, -148f), new Vector2(900f, 170f));

        CreateText(canvasObject.transform, "Subtitle",
            "穿过林地，找回失落的宝藏", 34, FontStyle.Normal, TextAnchor.MiddleLeft,
            cream,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(150f, -332f), new Vector2(1000f, 56f));

        // 标题下的金色细线
        CreateImage(canvasObject.transform, "TitleAccent", null,
            new Color(1f, 0.82f, 0.40f, 0.62f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(150f, -400f), new Vector2(620f, 3f), false);

        // 按钮
        Button startButton = CreateButton(canvasObject.transform, "StartButton", "开始游戏",
            new Vector2(150f, -470f), new Vector2(420f, 94f), 38,
            startGreen, Color.white, rounded, font);

        Button quitButton = CreateButton(canvasObject.transform, "QuitButton", "退出游戏",
            new Vector2(150f, -588f), new Vector2(420f, 76f), 30,
            quitBrown, Color.white, rounded, font);

        CreateText(canvasObject.transform, "StartHint",
            "点击按钮，或按 Enter 开始游戏", 24, FontStyle.Normal, TextAnchor.MiddleLeft,
            muted,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(154f, -700f), new Vector2(800f, 40f));

        // 右侧信息卡片
        Image card = CreateImage(canvasObject.transform, "GuideCard",
            rounded, panelColor,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-120f, -108f), new Vector2(650f, 840f), false, true);

        CreateText(card.transform, "GuideTitle",
            "冒险指南", 46, FontStyle.Bold, TextAnchor.MiddleLeft,
            gold,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(42f, -38f), new Vector2(560f, 64f));

        CreateImage(card.transform, "GuideDivider", null,
            new Color(1f, 0.82f, 0.40f, 0.35f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(42f, -112f), new Vector2(566f, 2f), false);

        CreateText(card.transform, "GuideBody",
            "<color=#F5D37A><b>冒险目标</b></color>\n" +
            "① 收集 3 颗魔法水晶\n" +
            "② 穿过木桥与森林\n" +
            "③ 打开森林深处的宝箱\n\n" +
            "<color=#F5D37A><b>操作说明</b></color>\n" +
            "WASD / 方向键　移动\n" +
            "SPACE　跳跃\n" +
            "SHIFT　奔跑\n\n" +
            "<color=#F5D37A><b>提示</b></color>\n" +
            "陷阱、木箱和河水会扣除生命\n" +
            "树木和木牌会挡住去路",
            28, FontStyle.Normal, TextAnchor.UpperLeft,
            cream,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(42f, -140f), new Vector2(566f, 620f),
            true, 1.25f);

        CreateText(card.transform, "GuideFooter",
            "生命 3 颗 · 生命归零后挑战失败", 23, FontStyle.Normal, TextAnchor.MiddleLeft,
            muted,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(42f, 34f), new Vector2(566f, 40f));

        // 底部信息
        CreateText(canvasObject.transform, "FooterLeft",
            "森林寻宝 · 冒险原型", 22, FontStyle.Normal, TextAnchor.MiddleLeft,
            muted,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(150f, 46f), new Vector2(600f, 36f));

        CreateText(canvasObject.transform, "FooterRight",
            "探索 · 收集 · 挑战", 22, FontStyle.Normal, TextAnchor.MiddleRight,
            muted,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-120f, 46f), new Vector2(600f, 36f));

        // 控制器
        GameObject controllerObject = new GameObject("MainMenuController");
        MainMenuController controller = controllerObject.AddComponent<MainMenuController>();
        controller.gameSceneName = "GameLevel1";
        controller.startButton = startButton;
        controller.quitButton = quitButton;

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
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("主菜单已生成",
                "已生成 Assets/Scenes/MainMenu.scene，并加入 Build Settings。\n" +
                "现在可以直接按 Play 测试主菜单。", "好的");
        }
    }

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
        bool richText = false, float lineSpacing = 1f)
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
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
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

    static Sprite CreateBackgroundSprite()
    {
        Directory.CreateDirectory("Assets/UI");

        const int width = 1024;
        const int height = 576;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color top = new Color(0.030f, 0.070f, 0.080f, 1f);
        Color bottom = new Color(0.038f, 0.115f, 0.072f, 1f);

        for (int y = 0; y < height; y++)
        {
            float ty = y / (height - 1f);
            for (int x = 0; x < width; x++)
            {
                float tx = x / (width - 1f);
                Color color = Color.Lerp(bottom, top, ty);

                // 右上角柔和的绿色光晕
                float dx = tx - 0.72f;
                float dy = ty - 0.68f;
                float glow = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(
                    Mathf.Sqrt(dx * dx + dy * dy) / 0.55f)) * 0.10f;
                color.r += 0.14f * glow;
                color.g += 0.38f * glow;
                color.b += 0.22f * glow;

                // 轻微暗角
                float edge = Mathf.Min(Mathf.Min(tx, 1f - tx),
                    Mathf.Min(ty, 1f - ty));
                float vignette = Mathf.SmoothStep(0f, 0.26f, edge);
                float dim = Mathf.Lerp(0.78f, 1f, vignette);
                color.r *= dim;
                color.g *= dim;
                color.b *= dim;
                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
        }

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
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        for (int i = 0; i < go.transform.childCount; i++)
            SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
    }
}
