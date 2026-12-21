using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 让旧版 UI Text 直接使用系统中文字体，省去创建 TMP 字体资源的步骤。
/// 同时把 Segoe UI Symbol 作为后备，保证 ♥ 等符号能显示。
/// </summary>
public static class UIFontHelper
{
    static Font cachedFont;

    public static Font CreateChineseFont()
    {
        if (cachedFont != null)
            return cachedFont;

        cachedFont = Font.CreateDynamicFontFromOSFont(
            new[]
            {
                "Microsoft YaHei",
                "Microsoft YaHei UI",
                "SimHei",
                "Segoe UI Symbol",
                "Arial"
            }, 32);
        return cachedFont;
    }

    /// <summary>
    /// 只替换仍在使用默认 Arial / LegacyRuntime 字体的 Text，
    /// 不会覆盖你在 Inspector 里手动指定的字体资源。
    /// </summary>
    public static void ApplyChineseFontToAllTexts()
    {
        Font font = CreateChineseFont();
        if (font == null)
            return;

        foreach (Text text in Object.FindObjectsOfType<Text>(true))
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
