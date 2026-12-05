using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 把「hana 手写体」（<c>Resources/Fonts/hanatotyoutyo</c>）注册成 **TMP 全局 fallback**。
///
/// 这样场景里任何一个 TextMeshPro / TextMeshProUGUI，只要它自己的字体（默认是 LiberationSans SDF）
/// 里没有这个字，就会自动从这里取字 → **菜单、按钮、标题、对话全都不用逐个换字体也不会出方框**。
///
/// 原理（TMP 3.0.7）：
/// - <c>TMP_Settings.fallbackFontAssets</c> 是全局 fallback 列表，TextMeshPro 生成网格时
///   （<c>TMP_Text</c> → <c>TMP_FontAssetUtilities.GetCharacterFromFontAssets(..., TMP_Settings.fallbackFontAssets, ...)</c>）
///   会逐个查；
/// - 用 <c>TMP_FontAsset.CreateFontAsset(Font)</c> 生成的字体是 **Dynamic** 图集：用到哪个字才往图集里加哪个字，
///   图集满了会自动开新的图集贴图，所以中文字库（2 万多字）不需要预先烘。
///
/// 注意：这是**运行期**字体。编辑器里（非 Play）TMP 组件 Inspector 里显示的仍是 LiberationSans，
/// Scene 视图里中文可能还是方框，**进 Play 才生效**；想要编辑器里也正常，需要用 Font Asset Creator 做静态字体资产。
/// </summary>
public static class TMPChineseFont
{
    /// <summary>TTF 在 Resources 下的路径（不带扩展名）。</summary>
    public const string ResourcePath = "Fonts/hanatotyoutyo";

    private static TMP_FontAsset _font;
    private static bool _tried;
    private static bool _registeredInSettings;

    /// <summary>运行期生成的中文字体（第一次访问时生成）。可能为 null（找不到 TTF 时）。</summary>
    public static TMP_FontAsset Font
    {
        get
        {
            EnsureFont();
            return _font;
        }
    }

    /// <summary>
    /// 生成字体并挂到 TMP 全局 fallback。重复调用安全；在 Play 开始时自动调用一次。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Bootstrap()
    {
        RegisterAsGlobalFallback();
    }

    /// <summary>把中文字体挂进 <c>TMP_Settings.fallbackFontAssets</c>（全局 fallback）。</summary>
    public static TMP_FontAsset RegisterAsGlobalFallback()
    {
        EnsureFont();
        if (_font == null || _registeredInSettings) return _font;

        try
        {
            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null)
            {
                Debug.LogWarning("[TMPChineseFont] TMP Settings 里没有 fallback 列表，中文仍可能显示成方框。");
                return _font;
            }

            for (int i = 0; i < fallbacks.Count; i++)
            {
                if (fallbacks[i] == _font) { _registeredInSettings = true; return _font; }
            }

            fallbacks.Add(_font);
            _registeredInSettings = true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[TMPChineseFont] 注册 TMP 全局 fallback 失败：" + e.Message);
        }

        return _font;
    }

    /// <summary>直接把这个字体设给某个 TMP 文本（对话 / 菜单这类需要统一字形的场合用）。</summary>
    public static void ApplyTo(TMP_Text text)
    {
        if (text == null) return;
        TMP_FontAsset font = Font;
        if (font == null) return;

        text.font = font;
        if (font.material != null) text.fontSharedMaterial = font.material;
    }

    private static void EnsureFont()
    {
        if (_tried) return;
        _tried = true;

        try
        {
            Font source = Resources.Load<Font>(ResourcePath);
            if (source == null)
            {
                Debug.LogWarning("[TMPChineseFont] 找不到 Resources/" + ResourcePath + "（.ttf），中文会显示成方框。");
                return;
            }

            // 90 号采样、9 像素 padding、1024×1024 图集：中文小字号也清楚，图集不够会自动开新页。
            _font = TMP_FontAsset.CreateFontAsset(
                source,
                90,
                9,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            if (_font == null)
            {
                Debug.LogWarning("[TMPChineseFont] 用 " + source.name + " 生成 TMP 字体失败。");
                return;
            }

            _font.name = source.name + " (Runtime Fallback)";
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[TMPChineseFont] 生成 TMP 中文字体出错：" + e.Message);
            _font = null;
        }
    }
}
