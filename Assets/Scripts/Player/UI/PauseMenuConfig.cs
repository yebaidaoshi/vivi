using UnityEngine;

/// <summary>
/// 暂停菜单（ESC）配置。放在 Assets/Resources/UI/Pause/PauseMenuConfig.asset。
/// 布局数值来自原作 UIMaster/Canvas/UIs/Menu/Menu1（1280x720 参考分辨率，1920x1080 下正好 1.5 倍）。
/// 贴图 / 字体 / 音效留空时，运行时自动从 Resources 下兜底加载同名资源。
/// </summary>
[CreateAssetMenu(menuName = "Vivi/UI/暂停菜单配置", fileName = "PauseMenuConfig")]
public class PauseMenuConfig : ScriptableObject
{
    [Header("贴图（可留空：自动读 Resources/UI/Pause）")]
    [Tooltip("Paper2 —— 全屏粗糙牛皮纸（不透明）")]
    public Sprite paper2;
    [Tooltip("Paper2_2 —— 撕边纸边框（只有边缘不透明），叠在 Paper2 上")]
    public Sprite paperEdge;
    [Tooltip("Paper3 —— 另一张纸，原作暂停界面里是隐藏层，留作以后用")]
    public Sprite paper3;
    [Tooltip("Paper_0 —— 设置页全屏压暗用的羊皮纸")]
    public Sprite paperPlain;
    [Tooltip("UIband —— 顶部暗红色横幅")]
    public Sprite band;
    [Tooltip("UI_Config —— 设置页竖条羊皮纸")]
    public Sprite settingsPanel;

    [Header("字体（留空自动读 Resources/Fonts/hanatotyoutyo）")]
    public Font font;

    [Header("布局（1280x720 参考分辨率）")]
    public float referenceWidth = 1280f;
    public float referenceHeight = 720f;
    [Tooltip("左侧菜单栏宽度（原作 425）")]
    public float columnWidth = 425f;
    public float paperWidth = 1280f;
    public float paperHeight = 720f;
    [Tooltip("Paper2 中心相对菜单栏中心的横向偏移（原作 428）")]
    public float paperCenterX = 428f;
    [Tooltip("顶部横幅中心 Y（相对屏幕中心，原作 250）")]
    public float bandY = 250f;
    public float bandHeight = 100f;
    [Tooltip("左侧压暗块高度（原作 600）")]
    public float leftPanelHeight = 600f;
    public float itemWidth = 600f;
    public float itemHeight = 60f;
    [Tooltip("每项文字中心 Y：继续 / 从检查点重新开始 / 设置 / 返回标题（原作 100 / 50 / 0 / -55）")]
    public float[] itemY = { 100f, 50f, 0f, -55f };
    [Tooltip("每项字号：继续 / 从检查点重新开始 / 设置 / 返回标题（原作 50 / 45 / 50 / 50）")]
    public float[] itemFontSize = { 50f, 45f, 50f, 50f };
    public float clickWidth = 400f;
    public float clickHeight = 30f;

    [Header("颜色")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.42f);
    [Tooltip("Paper2 着色。默认 alpha 0.8：约八成遮住游戏画面、留一点背景透出来（按需求不做全黑）。想看原作那种半透就填 (1,1,1,0.353)，想完全不透就把 a 改成 1。")]
    public Color paperColor = new Color(0.44f, 0.46f, 0.47f, 0.8f);
    public Color paperEdgeColor = new Color(0.5882353f, 0.5882353f, 0.5882353f, 0.7058824f);
    [Tooltip("左侧压暗块（原作 0.384；我们现在是 Linear 颜色空间，需要更大 alpha 才能得到原作的观感）")]
    public Color leftPanelColor = new Color(0f, 0f, 0f, 0.62f);
    public Color normalColor = Color.white;
    public Color selectedColor = new Color(0.95f, 0.18f, 0.2f, 1f);
    public Color disabledColor = new Color(0.509434f, 0.509434f, 0.509434f, 1f);
    public Color settingsDimColor = new Color(0.27450982f, 0.27450982f, 0.27450982f, 0.7372549f);
    [Tooltip("设置页竖条羊皮纸的着色（原作是原色，一般不用改）")]
    public Color settingsPanelColor = Color.white;
    public Color settingsTextColor = new Color(0.22f, 0.19f, 0.16f, 1f);

    [Header("文字")]
    public string[] labels = { "继续", "从检查点重新开始", "设置", "返回标题" };
    public string settingsTitle = "设置";
    public string volumeLabel = "音量";
    public string fullscreenLabel = "全屏";
    public string resolutionLabel = "分辨率";
    public string backLabel = "返回";

    [Header("音效（留空自动读 Resources/UI/Pause/PaperUI 与 PaperUI2）")]
    public AudioClip hoverClip;
    public AudioClip clickClip;

    [Header("场景")]
    public string titleSceneName = "MainMenu";

    // ---- 兜底加载（配置里没填时用） ----
    public Sprite Paper2Sprite { get { return paper2 != null ? paper2 : Resources.Load<Sprite>("UI/Pause/Paper2"); } }
    public Sprite PaperEdgeSprite { get { return paperEdge != null ? paperEdge : Resources.Load<Sprite>("UI/Pause/Paper2_2"); } }
    public Sprite Paper3Sprite { get { return paper3 != null ? paper3 : Resources.Load<Sprite>("UI/Pause/Paper3"); } }
    public Sprite PaperPlainSprite { get { return paperPlain != null ? paperPlain : Resources.Load<Sprite>("UI/Pause/Paper_0"); } }
    public Sprite BandSprite { get { return band != null ? band : Resources.Load<Sprite>("UI/Pause/UIband"); } }
    public Sprite SettingsPanelSprite { get { return settingsPanel != null ? settingsPanel : Resources.Load<Sprite>("UI/Pause/UI_Config"); } }
    public Font ResolveFont { get { return font != null ? font : Resources.Load<Font>("Fonts/hanatotyoutyo"); } }
    public AudioClip HoverClip { get { return hoverClip != null ? hoverClip : Resources.Load<AudioClip>("UI/Pause/PaperUI"); } }
    public AudioClip ClickClip { get { return clickClip != null ? clickClip : Resources.Load<AudioClip>("UI/Pause/PaperUI2"); } }

    /// <summary>取第 i 项的字号，数组不够长时回落到 50。</summary>
    public float GetItemFontSize(int index)
    {
        if (itemFontSize == null || index < 0 || index >= itemFontSize.Length) return 50f;
        return itemFontSize[index];
    }

    /// <summary>取第 i 项的文字中心 Y，数组不够长时按 50 递减。</summary>
    public float GetItemY(int index)
    {
        if (itemY == null || index < 0 || index >= itemY.Length) return 100f - 50f * index;
        return itemY[index];
    }

    /// <summary>取第 i 项的文字，数组不够长时返回空串。</summary>
    public string GetLabel(int index)
    {
        if (labels == null || index < 0 || index >= labels.Length) return string.Empty;
        return labels[index];
    }
}
