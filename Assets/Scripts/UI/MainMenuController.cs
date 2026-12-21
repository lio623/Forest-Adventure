using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 主菜单：开始游戏 / 退出游戏。
/// 挂在主菜单场景里的空物体上，并指定两个按钮。
/// </summary>
public class MainMenuController : MonoBehaviour
{
    public string gameSceneName = "GameLevel1";
    public Button startButton;
    public Button quitButton;

    void Awake()
    {
        Time.timeScale = 1f;

        if (startButton != null)
            startButton.onClick.AddListener(StartGame);
        if (quitButton != null)
            quitButton.onClick.AddListener(QuitGame);

        UIFontHelper.ApplyChineseFontToAllTexts();
    }

    public void StartGame()
    {
        SceneManager.LoadScene(gameSceneName);
    }

    public void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
