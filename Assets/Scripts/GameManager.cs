using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 游戏总管理器：金币、魔法水晶、生命、检查点、计时、宝箱与胜利界面。
/// 如果 Inspector 里没有给 UI 字段赋值，会自动在运行时生成一套简单 UI。
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    const float DamageGraceSeconds = 0.4f;

    [Header("玩家")]
    public Transform player;
    public int maxHealth = 3;
    public float fallDeathY = -5f;

    [Header("收集目标")]
    public int coins;
    public int crystals;
    public int requiredCrystals = 3;
    public int scorePerCoin = 10;

    [Header("UI（不赋值时自动生成运行时 UI）")]
    public bool autoCreateRuntimeUI = true;
    public Image[] heartIcons;
    public Text coinText;
    public Text crystalText;
    public Text messageText;
    public GameObject victoryPanel;
    public Text resultTitleText;
    public Text victorySummaryText;
    public Button restartButton;
    public Button mainMenuButton;

    [Header("场景切换")]
    public string mainMenuSceneName = "MainMenu";

    [Header("音效（可选）")]
    public AudioSource sfxSource;
    public AudioClip coinClip;
    public AudioClip crystalClip;
    public AudioClip healClip;
    public AudioClip hurtClip;
    public AudioClip victoryClip;

    int health;
    Vector3 checkpoint;
    float startTime;
    int lastDamageFrame = -1;
    float damageGraceUntil;
    bool gameWon;
    bool gameLost;
    bool hasCustomUI;
    Coroutine messageRoutine;
    Font runtimeFont;

    public int Health { get { return health; } }
    public int MaxHealth { get { return maxHealth; } }
    public bool GameWon { get { return gameWon; } }
    public bool GameLost { get { return gameLost; } }
    public bool GameEnded { get { return gameWon || gameLost; } }
    public int Score { get { return coins * Mathf.Max(0, scorePerCoin); } }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Time.timeScale = 1f;
        lastDamageFrame = -1;
        damageGraceUntil = 0f;

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
                player = playerObject.transform;
        }

        health = Mathf.Max(1, maxHealth);
        if (player != null)
            checkpoint = player.position;
        startTime = Time.time;

        hasCustomUI = coinText != null || crystalText != null || messageText != null ||
                      victoryPanel != null || resultTitleText != null || victorySummaryText != null ||
                      restartButton != null || mainMenuButton != null ||
                      (heartIcons != null && heartIcons.Length > 0);

        if (autoCreateRuntimeUI && !hasCustomUI)
            BuildRuntimeUI();

        if (victoryPanel != null)
            victoryPanel.SetActive(false);
        if (messageText != null)
            messageText.gameObject.SetActive(false);

        if (restartButton != null)
            restartButton.onClick.AddListener(RestartGame);
        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(ReturnToMainMenu);
            mainMenuButton.interactable = !string.IsNullOrEmpty(mainMenuSceneName) &&
                                          Application.CanStreamedLevelBeLoaded(mainMenuSceneName);
        }

        ApplyChineseFontIfNeeded();
        RefreshUI();

        Debug.Log("[GameManager] 初始化完成，生命 " + health + "/" + maxHealth +
                  "（第 " + Time.frameCount + " 帧）");
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Update()
    {
        if (GameEnded)
            return;

        if (player != null && player.position.y < fallDeathY)
            HurtAndRespawn(1);
    }

    public void AddCoin(int amount = 1)
    {
        if (GameEnded)
            return;

        coins += Mathf.Max(0, amount);
        RefreshUI();
        PlaySfx(coinClip);
    }

    public void AddCrystal(int amount = 1)
    {
        if (GameEnded)
            return;

        crystals += Mathf.Max(0, amount);
        RefreshUI();
        ShowMessage("获得魔法水晶！ (" + crystals + "/" + requiredCrystals + ")");
        PlaySfx(crystalClip);
    }

    public bool Heal(int amount = 1)
    {
        if (GameEnded || health >= maxHealth)
            return false;

        health = Mathf.Min(maxHealth, health + Mathf.Max(1, amount));
        RefreshUI();
        ShowMessage("恢复生命！");
        PlaySfx(healClip);
        return true;
    }

    public void SetCheckpoint(Vector3 position)
    {
        Vector3 newCheckpoint = position + Vector3.up * 0.1f;
        if ((newCheckpoint - checkpoint).sqrMagnitude < 0.01f)
            return;

        checkpoint = newCheckpoint;
        ShowMessage("检查点已保存");
    }

    /// <summary>
    /// 掉进河里等需要回检查点的危险区域时调用：扣血并回到最近检查点。
    /// 生命归零时进入失败状态，显示“挑战失败”结果界面。
    /// </summary>
    public void HurtAndRespawn(int damage = 1)
    {
        HurtAndRespawnInternal(checkpoint, damage, false);
    }

    /// <summary>
    /// 扣血并回到指定位置。
    /// 用于陷阱：返回踩中陷阱前最后站立的位置，而不是回检查点。
    /// </summary>
    public void HurtAndRespawnAt(Vector3 respawnPosition, int damage = 1)
    {
        HurtAndRespawnInternal(respawnPosition, damage, true);
    }

    void HurtAndRespawnInternal(Vector3 respawnPosition, int damage, bool lockInputOnRespawn)
    {
        if (GameEnded)
            return;

        // 本地陷阱受伤后的短暂保护，防止一次接触被同一陷阱或重叠触发区连续扣血
        if (lockInputOnRespawn && Time.time < damageGraceUntil)
        {
            Debug.Log("[GameManager] 受伤保护期间忽略伤害（第 " + Time.frameCount + " 帧）");
            return;
        }

        // 同一帧内多个触发器同时命中时只扣一次血
        if (lastDamageFrame == Time.frameCount)
            return;
        lastDamageFrame = Time.frameCount;
        if (lockInputOnRespawn)
            damageGraceUntil = Time.time + DamageGraceSeconds;

        health -= Mathf.Max(0, damage);
        RefreshUI();
        PlaySfx(hurtClip);

        if (health <= 0)
        {
            health = 0;
            RefreshUI();
            Debug.Log("[GameManager] 生命耗尽，挑战失败（第 " + Time.frameCount + " 帧）");
            Lose();
            return;
        }

        Debug.Log("[GameManager] 受伤 " + damage + "，剩余生命 " +
                  health + "/" + maxHealth + "（第 " + Time.frameCount + " 帧）");
        ShowMessage("受到伤害！生命 -" + damage + "，剩余 " + health + "/" + maxHealth);
        RespawnAtInternal(respawnPosition, lockInputOnRespawn);
    }

    public void Respawn()
    {
        RespawnAtInternal(checkpoint, false);
    }

    public void RespawnAt(Vector3 respawnPosition)
    {
        RespawnAtInternal(respawnPosition, false);
    }

    void RespawnAtInternal(Vector3 respawnPosition, bool lockInputOnRespawn)
    {
        if (player == null)
            return;

        PlayerMove playerMove = player.GetComponent<PlayerMove>();
        if (playerMove != null)
        {
            playerMove.TeleportTo(respawnPosition);
            if (lockInputOnRespawn)
                playerMove.LockInputUntilReleased(DamageGraceSeconds);
            return;
        }

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null)
            cc.enabled = false;
        player.position = respawnPosition;
        if (cc != null)
            cc.enabled = true;
    }

    public void TryOpenChest()
    {
        if (GameEnded)
            return;

        if (crystals < requiredCrystals)
        {
            ShowMessage("你还没有收集齐全部魔法水晶！");
            return;
        }

        if (health <= 0)
        {
            ShowMessage("生命值不足，无法打开宝箱！");
            return;
        }

        Win();
    }

    void Win()
    {
        gameWon = true;

        if (victoryPanel != null)
            victoryPanel.SetActive(true);
        if (resultTitleText != null)
            resultTitleText.text = "恭喜通关！";

        if (victorySummaryText != null)
        {
            victorySummaryText.text = string.Format(
                "成功找到森林宝藏\n\n金币: {0}\n分数: {1}\n水晶: {2}/{3}\n用时: {4}",
                coins, Score, crystals, requiredCrystals, FormatTime(Time.time - startTime));
        }

        if (messageText != null)
            messageText.gameObject.SetActive(false);

        PlaySfx(victoryClip);
        Time.timeScale = 0f;
    }

    void Lose()
    {
        gameLost = true;

        if (victoryPanel != null)
            victoryPanel.SetActive(true);
        if (resultTitleText != null)
            resultTitleText.text = "挑战失败";

        if (victorySummaryText != null)
        {
            victorySummaryText.text = string.Format(
                "生命值耗尽\n\n金币: {0}\n分数: {1}\n水晶: {2}/{3}\n用时: {4}",
                coins, Score, crystals, requiredCrystals, FormatTime(Time.time - startTime));
        }

        if (messageText != null)
            messageText.gameObject.SetActive(false);

        Time.timeScale = 0f;
    }

    public void ShowMessage(string message, float duration = 2.5f)
    {
        if (messageText == null)
        {
            Debug.Log(message);
            return;
        }

        messageText.text = message;
        messageText.gameObject.SetActive(true);

        if (messageRoutine != null)
            StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(HideMessageAfter(duration));
    }

    IEnumerator HideMessageAfter(float duration)
    {
        yield return new WaitForSecondsRealtime(duration);
        if (messageText != null)
            messageText.gameObject.SetActive(false);
    }

    void RefreshUI()
    {
        RefreshHealth();

        if (coinText != null)
            coinText.text = "金币: " + coins + "    分数: " + Score;
        if (crystalText != null)
            crystalText.text = "水晶: " + crystals + "/" + requiredCrystals;
    }

    void RefreshHealth()
    {
        if (heartIcons == null)
            return;

        for (int i = 0; i < heartIcons.Length; i++)
        {
            if (heartIcons[i] == null)
                continue;

            heartIcons[i].color = i < health
                ? new Color(1f, 0.27f, 0.4f, 1f)
                : new Color(0.18f, 0.18f, 0.18f, 0.75f);
        }
    }

    void PlaySfx(AudioClip clip)
    {
        if (clip != null && sfxSource != null)
            sfxSource.PlayOneShot(clip);
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        Scene current = SceneManager.GetActiveScene();
        if (current.buildIndex >= 0)
        {
            Instance = null;
            SceneManager.LoadScene(current.buildIndex);
            return;
        }

        Debug.LogWarning("[GameManager] 当前场景还没有加入 Build Settings，无法重新加载。");
        if (victorySummaryText != null)
            victorySummaryText.text = "当前场景还没有加入 Build Settings，无法重新开始。";
        else
            ShowMessage("请先把当前场景加入 Build Settings");
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;

        if (!string.IsNullOrEmpty(mainMenuSceneName) &&
            Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            Instance = null;
            SceneManager.LoadScene(mainMenuSceneName);
            return;
        }

        Debug.LogWarning("[GameManager] 没有找到主菜单场景：" + mainMenuSceneName +
                         "。请创建 MainMenu 场景并加入 Build Settings。");
        ShowMessage("主菜单场景还未创建");
    }

    public static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return string.Format("{0:00}:{1:00}", total / 60, total % 60);
    }

    void ApplyChineseFontIfNeeded()
    {
        if (runtimeFont == null)
            runtimeFont = UIFontHelper.CreateChineseFont();
        if (runtimeFont == null)
            return;

        foreach (Text text in FindObjectsOfType<Text>(true))
        {
            if (text == null)
                continue;

            if (text.font == null ||
                text.font.name == "Arial" ||
                text.font.name == "LegacyRuntime")
            {
                text.font = runtimeFont;
            }
        }
    }

    // ---------------------------------------------------------------------
    // 运行时 UI 生成
    // ---------------------------------------------------------------------

    void BuildRuntimeUI()
    {
        runtimeFont = UIFontHelper.CreateChineseFont();

        EnsureEventSystem();

        GameObject canvasObject = new GameObject("GameUI_Canvas", typeof(RectTransform));
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        // 左上角：生命、金币、水晶
        Sprite heartSprite = CreateHeartSprite();
        heartIcons = new Image[Mathf.Max(1, maxHealth)];

        Color heartColor = new Color(1f, 0.27f, 0.4f, 1f);

        for (int i = 0; i < heartIcons.Length; i++)
        {
            Image heart = CreateImage(canvasObject.transform, "Heart_" + (i + 1), heartSprite,
                heartColor, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f + i * 46f, -24f), new Vector2(40f, 40f), false);
            heartIcons[i] = heart;
        }

        coinText = CreateText(canvasObject.transform, "CoinText", "金币: 0", 26,
            TextAnchor.MiddleLeft, Color.white,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -78f), new Vector2(560f, 44f));

        crystalText = CreateText(canvasObject.transform, "CrystalText", "水晶: 0/0", 26,
            TextAnchor.MiddleLeft, Color.white,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -122f), new Vector2(380f, 44f));

        // 右上角：任务目标
        CreateText(canvasObject.transform, "ObjectiveText",
            "任务目标\n收集 " + requiredCrystals + " 颗魔法水晶\n前往森林深处寻找宝藏", 24,
            TextAnchor.UpperRight, Color.white,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-30f, -24f), new Vector2(560f, 150f));

        // 底部：操作提示
        CreateText(canvasObject.transform, "ControlsText",
            "WASD 移动    SPACE 跳跃    SHIFT 奔跑", 24,
            TextAnchor.LowerCenter, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 24f), new Vector2(1200f, 50f));

        // 顶部中央：提示信息
        messageText = CreateText(canvasObject.transform, "MessageText", "", 32,
            TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.4f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -180f), new Vector2(1100f, 70f));

        // 胜利 / 失败共用的结果面板（默认隐藏）
        victoryPanel = new GameObject("VictoryPanel", typeof(RectTransform));
        RectTransform victoryRect = victoryPanel.GetComponent<RectTransform>();
        victoryRect.SetParent(canvasObject.transform, false);
        victoryRect.anchorMin = Vector2.zero;
        victoryRect.anchorMax = Vector2.one;
        victoryRect.offsetMin = Vector2.zero;
        victoryRect.offsetMax = Vector2.zero;

        Image overlay = victoryPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.72f);

        Image card = CreateImage(victoryPanel.transform, "Card", null,
            new Color(0.07f, 0.1f, 0.08f, 0.94f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(760f, 560f), true);

        resultTitleText = CreateText(card.transform, "ResultTitle", "恭喜通关！", 56,
            TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 190f), new Vector2(700f, 90f));

        victorySummaryText = CreateText(card.transform, "VictorySummary", "", 30,
            TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 10f), new Vector2(700f, 250f));

        restartButton = CreateButton(card.transform, "RestartButton", "重新开始",
            new Vector2(-180f, -210f), new Vector2(300f, 74f),
            new Color(0.2f, 0.55f, 0.3f, 1f));

        mainMenuButton = CreateButton(card.transform, "MainMenuButton", "返回主菜单",
            new Vector2(180f, -210f), new Vector2(300f, 74f),
            new Color(0.55f, 0.36f, 0.2f, 1f));

        SetLayerRecursive(canvasObject, 5);
    }

    void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null)
            return;

        GameObject eventSystemObject = new GameObject("EventSystem",
            typeof(EventSystem), typeof(StandaloneInputModule));
        eventSystemObject.transform.SetParent(null);
    }

    Text CreateText(
        Transform parent,
        string objectName,
        string content,
        int fontSize,
        TextAnchor alignment,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 sizeDelta)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Text text = go.AddComponent<Text>();
        text.font = runtimeFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.supportRichText = true;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.text = content;

        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);

        return text;
    }

    Image CreateImage(
        Transform parent,
        string objectName,
        Sprite sprite,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 sizeDelta,
        bool raycastTarget)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycastTarget;

        return image;
    }

    Button CreateButton(
        Transform parent,
        string objectName,
        string label,
        Vector2 anchoredPosition,
        Vector2 sizeDelta,
        Color backgroundColor)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Image image = go.AddComponent<Image>();
        image.color = backgroundColor;

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;

        Text buttonText = CreateText(go.transform, "Label", label, 28,
            TextAnchor.MiddleCenter, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        buttonText.raycastTarget = false;

        return button;
    }

    Sprite CreateHeartSprite()
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / size * 2.4f - 1.2f;
                float fy = (y + 0.5f) / size * 2.4f - 1.2f;
                float a = fx * fx + fy * fy - 1f;
                float value = a * a * a - fx * fx * fy * fy * fy;
                texture.SetPixel(x, y, value <= 0f ? Color.white : new Color(1f, 1f, 1f, 0f));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), 100f);
    }

    void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        for (int i = 0; i < go.transform.childCount; i++)
            SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
    }
}
