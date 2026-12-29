using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 游戏总管理器：金币、魔法水晶、生命、检查点、计时、宝箱、暂停菜单与通关界面。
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

    [Header("暂停菜单（不赋值时自动生成运行时 UI）")]
    public GameObject pausePanel;
    public Button pauseContinueButton;
    public Button pauseRestartButton;
    public Button pauseMainMenuButton;

    [Header("通关 / 失败界面（自动生成时使用）")]
    public Text resultKickerText;
    public Image resultTrophyImage;
    public Text resultTreasureText;
    public Text resultEndingText;
    public Text resultFooterText;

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
    Sprite runtimeRoundedSprite;
    bool isPaused;
    bool runtimeResultLayout;
    TreasureEnding wonEnding = TreasureEnding.Valley;

    public int Health { get { return health; } }
    public int MaxHealth { get { return maxHealth; } }
    public bool GameWon { get { return gameWon; } }
    public bool GameLost { get { return gameLost; } }
    public bool GameEnded { get { return gameWon || gameLost; } }
    public bool IsPaused { get { return isPaused; } }
    public TreasureEnding WonEnding { get { return wonEnding; } }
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
        AudioListener.pause = false;
        isPaused = false;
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
        if (pausePanel != null)
            pausePanel.SetActive(false);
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
        if (pauseContinueButton != null)
            pauseContinueButton.onClick.AddListener(ResumeGame);
        if (pauseRestartButton != null)
            pauseRestartButton.onClick.AddListener(RestartGame);
        if (pauseMainMenuButton != null)
        {
            pauseMainMenuButton.onClick.AddListener(ReturnToMainMenu);
            pauseMainMenuButton.interactable = !string.IsNullOrEmpty(mainMenuSceneName) &&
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

        // ESC 打开 / 关闭暂停菜单。timeScale 为 0 时 Update 仍然会执行。
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            TogglePause();
            return;
        }

        if (isPaused)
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

        int add = Mathf.Max(0, amount);
        if (add == 0)
            return;

        int before = crystals;
        crystals = Mathf.Min(requiredCrystals, crystals + add);
        RefreshUI();
        if (crystals > before)
            ShowMessage("获得魔法水晶！ (" + crystals + "/" + requiredCrystals + ")");
        else
            ShowMessage("魔法水晶已经集满！");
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
        TryOpenChest(TreasureEnding.Valley);
    }

    public void TryOpenChest(TreasureEnding ending)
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

        Win(ending);
    }

    void Win(TreasureEnding ending)
    {
        gameWon = true;
        wonEnding = TreasureEndingInfo.Resolve(ending);
        StopPauseState();
        ShowResultPanel(true);
        PlaySfx(victoryClip);
        Time.timeScale = 0f;
    }

    void Lose()
    {
        gameLost = true;
        StopPauseState();
        ShowResultPanel(false);
        Time.timeScale = 0f;
    }

    void ShowResultPanel(bool win)
    {
        if (victoryPanel != null)
            victoryPanel.SetActive(true);
        if (messageText != null)
            messageText.gameObject.SetActive(false);

        if (resultKickerText != null)
            resultKickerText.text = win ? "T R E A S U R E   F O U N D" : "A D V E N T U R E   F A I L E D";

        if (resultTitleText != null)
        {
            resultTitleText.text = win ? "恭喜你，寻宝成功！" : "挑战失败";
            resultTitleText.color = win
                ? new Color(1f, 0.85f, 0.40f, 1f)
                : new Color(1f, 0.46f, 0.36f, 1f);
        }

        if (resultTrophyImage != null)
            resultTrophyImage.gameObject.SetActive(win);

        if (resultTreasureText != null)
        {
            resultTreasureText.text = win
                ? "你找到了森林宝藏"
                : "生命值耗尽，冒险止步于此";
        }

        if (resultEndingText != null)
        {
            resultEndingText.gameObject.SetActive(win);
            if (win)
            {
                resultEndingText.text = string.Format(
                    "<color=#FFD373>{0}</color>\n获得「{1}」称号",
                    TreasureEndingInfo.GetTreasureName(wonEnding),
                    TreasureEndingInfo.GetExplorerTitle(wonEnding));
            }
        }

        if (victorySummaryText != null)
        {
            victorySummaryText.text = string.Format(
                "金币: {0}    分数: {1}\n水晶: {2}/{3}    用时: {4}",
                coins, Score, crystals, requiredCrystals,
                FormatTime(Time.time - startTime));
        }

        if (resultFooterText != null)
            resultFooterText.text = win ? "本次冒险完成" : "调整状态，再次出发";

        SetResultButtonLabel(restartButton, win ? "重新游玩" : "重新挑战");
        ApplyRuntimeResultLayout(win);
    }

    static void SetResultButtonLabel(Button button, string label)
    {
        if (button == null)
            return;

        Text labelText = button.GetComponentInChildren<Text>(true);
        if (labelText != null)
            labelText.text = label;
    }

    /// <summary>
    /// 自动生成的通关 / 失败界面共用一张卡片；
    /// 失败时隐藏奖杯和结局文字，并重新排布剩余内容。
    /// </summary>
    void ApplyRuntimeResultLayout(bool win)
    {
        if (!runtimeResultLayout)
            return;

        SetRectPosition(resultKickerText != null ? resultKickerText.rectTransform : null,
            win ? 370f : 305f);
        SetRectPosition(resultTitleText != null ? resultTitleText.rectTransform : null,
            win ? 305f : 230f);
        SetRectPosition(resultTrophyImage != null ? resultTrophyImage.rectTransform : null,
            205f);
        SetRectPosition(resultTreasureText != null ? resultTreasureText.rectTransform : null,
            win ? 120f : 130f);
        SetRectPosition(resultEndingText != null ? resultEndingText.rectTransform : null,
            56f);
        SetRectPosition(victorySummaryText != null ? victorySummaryText.rectTransform : null,
            win ? -70f : -5f);
        SetRectPosition(resultFooterText != null ? resultFooterText.rectTransform : null,
            win ? -175f : -140f);
        SetRectY(restartButton != null ? restartButton.GetComponent<RectTransform>() : null,
            win ? -285f : -255f);
        SetRectY(mainMenuButton != null ? mainMenuButton.GetComponent<RectTransform>() : null,
            win ? -285f : -255f);
    }

    static void SetRectPosition(RectTransform rect, float y)
    {
        if (rect != null)
            rect.anchoredPosition = new Vector2(0f, y);
    }

    static void SetRectY(RectTransform rect, float y)
    {
        if (rect == null)
            return;

        Vector2 position = rect.anchoredPosition;
        position.y = y;
        rect.anchoredPosition = position;
    }

    // ---------------------------------------------------------------------
    // 暂停菜单
    // ---------------------------------------------------------------------

    public void TogglePause()
    {
        if (GameEnded)
            return;

        if (isPaused)
            ResumeGame();
        else
            PauseGame();
    }

    public void PauseGame()
    {
        if (GameEnded || isPaused)
            return;

        isPaused = true;
        if (pausePanel != null)
            pausePanel.SetActive(true);

        Time.timeScale = 0f;
        AudioListener.pause = true;

        if (EventSystem.current != null && pauseContinueButton != null)
            EventSystem.current.SetSelectedGameObject(pauseContinueButton.gameObject);
    }

    public void ResumeGame()
    {
        if (!isPaused)
            return;

        isPaused = false;
        if (pausePanel != null)
            pausePanel.SetActive(false);

        Time.timeScale = 1f;
        AudioListener.pause = false;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    void StopPauseState()
    {
        isPaused = false;
        if (pausePanel != null)
            pausePanel.SetActive(false);
        AudioListener.pause = false;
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
        AudioListener.pause = false;
        isPaused = false;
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
        AudioListener.pause = false;
        isPaused = false;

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
        runtimeRoundedSprite = CreateRoundedSprite();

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
            "WASD 移动    SPACE 跳跃    SHIFT 奔跑    ESC 暂停", 24,
            TextAnchor.LowerCenter, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 24f), new Vector2(1500f, 50f));

        // 顶部中央：提示信息
        messageText = CreateText(canvasObject.transform, "MessageText", "", 32,
            TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.4f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -180f), new Vector2(1100f, 70f));

        // 暂停菜单在结果面板之前创建，保证通关界面显示在最上层
        BuildPauseMenu(canvasObject.transform);
        BuildResultPanel(canvasObject.transform);

        SetLayerRecursive(canvasObject, 5);
    }

    void BuildPauseMenu(Transform canvasRoot)
    {
        pausePanel = new GameObject("PausePanel", typeof(RectTransform));
        RectTransform pauseRect = pausePanel.GetComponent<RectTransform>();
        pauseRect.SetParent(canvasRoot, false);
        pauseRect.anchorMin = Vector2.zero;
        pauseRect.anchorMax = Vector2.one;
        pauseRect.offsetMin = Vector2.zero;
        pauseRect.offsetMax = Vector2.zero;

        Image overlay = pausePanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.62f);
        overlay.raycastTarget = true;

        CreateImage(pausePanel.transform, "PauseCard", runtimeRoundedSprite,
            new Color(0.040f, 0.090f, 0.066f, 0.97f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(620f, 560f), true);

        Transform card = pausePanel.transform.Find("PauseCard");

        CreateText(card, "PauseKicker", "A D V E N T U R E   P A U S E D", 18,
            TextAnchor.MiddleCenter, new Color(0.95f, 0.80f, 0.45f, 0.82f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 205f), new Vector2(540f, 30f));

        Text pauseTitle = CreateText(card, "PauseTitle", "游戏暂停", 54,
            TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.40f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 140f), new Vector2(540f, 80f));
        pauseTitle.fontStyle = FontStyle.Bold;

        CreateText(card, "PauseSubtitle", "冒险暂时停下脚步", 24,
            TextAnchor.MiddleCenter, new Color(0.78f, 0.83f, 0.76f, 0.85f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 88f), new Vector2(540f, 36f));

        pauseContinueButton = CreateButton(card, "PauseContinueButton", "继续游戏",
            new Vector2(0f, 12f), new Vector2(320f, 78f),
            new Color(0.20f, 0.52f, 0.30f, 1f));

        pauseRestartButton = CreateButton(card, "PauseRestartButton", "重新开始",
            new Vector2(0f, -78f), new Vector2(320f, 68f),
            new Color(0.38f, 0.40f, 0.18f, 1f));

        pauseMainMenuButton = CreateButton(card, "PauseMainMenuButton", "返回主菜单",
            new Vector2(0f, -160f), new Vector2(320f, 68f),
            new Color(0.42f, 0.27f, 0.14f, 1f));

        CreateText(card, "PauseHint", "按 ESC 继续游戏", 20,
            TextAnchor.MiddleCenter, new Color(0.78f, 0.83f, 0.76f, 0.70f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -235f), new Vector2(540f, 30f));

        pausePanel.SetActive(false);
    }

    void BuildResultPanel(Transform canvasRoot)
    {
        // 通关 / 失败共用的结果面板（默认隐藏）
        runtimeResultLayout = true;
        victoryPanel = new GameObject("VictoryPanel", typeof(RectTransform));
        RectTransform victoryRect = victoryPanel.GetComponent<RectTransform>();
        victoryRect.SetParent(canvasRoot, false);
        victoryRect.anchorMin = Vector2.zero;
        victoryRect.anchorMax = Vector2.one;
        victoryRect.offsetMin = Vector2.zero;
        victoryRect.offsetMax = Vector2.zero;

        Image overlay = victoryPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.76f);
        overlay.raycastTarget = true;

        Image card = CreateImage(victoryPanel.transform, "Card", runtimeRoundedSprite,
            new Color(0.040f, 0.085f, 0.065f, 0.97f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(860f, 820f), true);

        resultKickerText = CreateText(card.transform, "ResultKicker",
            "T R E A S U R E   F O U N D", 20,
            TextAnchor.MiddleCenter, new Color(0.95f, 0.80f, 0.45f, 0.82f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 370f), new Vector2(820f, 30f));

        resultTitleText = CreateText(card.transform, "ResultTitle", "恭喜你，寻宝成功！", 52,
            TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 305f), new Vector2(820f, 80f));
        resultTitleText.fontStyle = FontStyle.Bold;

        resultTrophyImage = CreateImage(card.transform, "ResultTrophy", CreateTrophySprite(),
            Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 200f), new Vector2(112f, 112f), false);

        resultTreasureText = CreateText(card.transform, "ResultTreasure", "你找到了森林宝藏", 32,
            TextAnchor.MiddleCenter, new Color(0.94f, 0.93f, 0.82f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 122f), new Vector2(760f, 44f));

        resultEndingText = CreateText(card.transform, "ResultEnding", "", 28,
            TextAnchor.MiddleCenter, new Color(0.94f, 0.93f, 0.82f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 58f), new Vector2(760f, 84f));

        victorySummaryText = CreateText(card.transform, "VictorySummary", "", 26,
            TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -70f), new Vector2(760f, 90f));

        resultFooterText = CreateText(card.transform, "ResultFooter", "本次冒险完成", 26,
            TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.40f, 0.92f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -175f), new Vector2(760f, 40f));

        restartButton = CreateButton(card.transform, "RestartButton", "重新游玩",
            new Vector2(-190f, -285f), new Vector2(320f, 72f),
            new Color(0.2f, 0.55f, 0.3f, 1f));

        mainMenuButton = CreateButton(card.transform, "MainMenuButton", "返回主菜单",
            new Vector2(190f, -285f), new Vector2(320f, 72f),
            new Color(0.55f, 0.36f, 0.2f, 1f));

        victoryPanel.SetActive(false);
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
        if (sprite != null && sprite == runtimeRoundedSprite)
            image.type = Image.Type.Sliced;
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
        image.sprite = runtimeRoundedSprite;
        if (runtimeRoundedSprite != null)
            image.type = Image.Type.Sliced;
        image.color = backgroundColor;

        Button button = go.AddComponent<Button>();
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

        Text buttonText = CreateText(go.transform, "Label", label, 28,
            TextAnchor.MiddleCenter, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        buttonText.fontStyle = FontStyle.Bold;
        buttonText.raycastTarget = false;

        return button;
    }

    Sprite CreateRoundedSprite()
    {
        const int size = 64;
        const float radius = 18f;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                float qx = Mathf.Abs(px - half) - (half - radius - 1f);
                float qy = Mathf.Abs(py - half) - (half - radius - 1f);
                float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) +
                                           Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                float distance = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float alpha = Mathf.Clamp01(0.5f - distance);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(20f, 20f, 20f, 20f));
    }

    Sprite CreateTrophySprite()
    {
        const int size = 256;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;

                // 两个杯柄
                float leftHandle = Mathf.Sqrt(
                    (u - 0.235f) * (u - 0.235f) + (v - 0.68f) * (v - 0.68f));
                float rightHandle = Mathf.Sqrt(
                    (u - 0.765f) * (u - 0.765f) + (v - 0.68f) * (v - 0.68f));
                bool handle = Mathf.Abs(leftHandle - 0.115f) < 0.024f ||
                              Mathf.Abs(rightHandle - 0.115f) < 0.024f;

                // 杯口与杯身
                bool cupRim = u > 0.30f && u < 0.70f && v > 0.70f && v < 0.80f;
                float cupDistance =
                    ((u - 0.5f) * (u - 0.5f)) / (0.20f * 0.20f) +
                    ((v - 0.68f) * (v - 0.68f)) / (0.17f * 0.17f);
                bool cupBody = cupDistance < 1f;

                bool stem = Mathf.Abs(u - 0.5f) < 0.032f && v > 0.30f && v < 0.53f;
                bool neck = u > 0.33f && u < 0.67f && v > 0.17f && v < 0.26f;
                bool basePlate = u > 0.26f && u < 0.74f && v > 0.09f && v < 0.17f;

                if (!(handle || cupRim || cupBody || stem || neck || basePlate))
                {
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                    continue;
                }

                float shade = Mathf.Clamp01((v - 0.08f) / 0.74f);
                Color gold = Color.Lerp(
                    new Color(0.74f, 0.46f, 0.10f, 1f),
                    new Color(1f, 0.88f, 0.46f, 1f),
                    shade);
                float highlight = Mathf.Clamp01(1f - Mathf.Abs(u - 0.39f) / 0.22f) * 0.22f;
                gold = Color.Lerp(gold, Color.white, highlight);
                texture.SetPixel(x, y, gold);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), 100f);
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
