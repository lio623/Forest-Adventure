using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 主菜单：开始游戏 / 游戏介绍 / 退出游戏。
/// 游戏介绍使用同一场景里的弹出面板，不切换场景。
/// 挂在主菜单场景里的空物体上，并指定按钮和介绍面板。
/// </summary>
public class MainMenuController : MonoBehaviour
{
    public string gameSceneName = "GameLevel1";
    public Button startButton;
    public Button introButton;
    public Button quitButton;

    [Header("游戏介绍面板")]
    public GameObject introPanel;
    public Button closeIntroButton;

    bool starting;

    public bool IsIntroOpen
    {
        get { return introPanel != null && introPanel.activeSelf; }
    }

    void Awake()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

        if (startButton != null)
            startButton.onClick.AddListener(StartGame);
        if (introButton != null)
            introButton.onClick.AddListener(OpenIntro);
        if (quitButton != null)
            quitButton.onClick.AddListener(QuitGame);
        if (closeIntroButton != null)
            closeIntroButton.onClick.AddListener(CloseIntro);

        if (introPanel != null)
            introPanel.SetActive(false);

        UIFontHelper.ApplyChineseFontToAllTexts();
    }

    void Update()
    {
        // 介绍面板打开时，ESC 关闭它，Enter 不再直接开始游戏
        if (IsIntroOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                CloseIntro();
            return;
        }

        if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter))
            return;

        // 方向键/鼠标选中了“游戏介绍”或“退出游戏”时，Enter 交给按钮自己处理
        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;
        if (selected == null || startButton == null || selected == startButton.gameObject)
            StartGame();
    }

    public void OpenIntro()
    {
        if (starting || introPanel == null)
            return;

        introPanel.SetActive(true);
        SelectObject(closeIntroButton != null ? closeIntroButton.gameObject : null);
    }

    public void CloseIntro()
    {
        if (introPanel == null || !introPanel.activeSelf)
            return;

        introPanel.SetActive(false);
        SelectObject(introButton != null
            ? introButton.gameObject
            : (startButton != null ? startButton.gameObject : null));
    }

    public void StartGame()
    {
        if (starting)
            return;
        starting = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameSceneName);
    }

    public void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    static void SelectObject(GameObject target)
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(target);
    }
}
