using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 给世界空间 Canvas 上的中文路牌文字设置可显示中文的系统字体。
/// 挂在路牌 World Space Canvas 的根物体上。
/// </summary>
public class WorldSignTextFont : MonoBehaviour
{
    void Start()
    {
        Font font = UIFontHelper.CreateChineseFont();
        if (font == null)
            return;

        foreach (Text text in GetComponentsInChildren<Text>(true))
        {
            if (text == null)
                continue;

            if (text.font == null ||
                text.font.name == "Arial" ||
                text.font.name == "LegacyRuntime")
            {
                text.font = font;
            }
        }
    }
}
