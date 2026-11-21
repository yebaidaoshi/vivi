using System;
using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

/// <summary>
/// CG 剧情的一行对话。在 Inspector 里逐句编辑：说话人、文本、这一句用哪张 CG。
/// </summary>
[Serializable]
public class CgDialogueLine
{
    [Tooltip("说话人名字；留空 = 旁白（不显示名字）")]
    public string speakerName = "";

    [TextArea(2, 5)]
    [Tooltip("这一句的台词")]
    public string text = "";

    [Tooltip("这一句显示哪张 CG。留空 = 保持上一张图不变（想在某句不换图就留空）")]
    public Sprite cg;
}

/// <summary>
/// 对话框布局参数（Inspector 可调）。
/// 单位都是 1920×1080 参考分辨率下的像素；名字/文本的 Y 都是从屏幕底部往上算。
/// </summary>
[Serializable]
public class CgDialogueLayout
{
    [Header("对话框底板")]
    [Tooltip("底板高度")]
    public float boxHeight = 320f;

    [Tooltip("底板距离屏幕底部")]
    public float boxBottom = 30f;

    [Tooltip("底板左右留白")]
    public float boxSideMargin = 70f;

    [Header("说话人")]
    public float nameFontSize = 40f;
    public float namePosX = 190f;

    [Tooltip("说话人文字距离屏幕底部（在对话框上方）")]
    public float namePosY = 366f;

    [Header("对话文本")]
    public float textFontSize = 40f;

    [Tooltip("文本左右留白（从屏幕边缘算）")]
    public float textLeftRight = 190f;

    [Tooltip("文本区域距离屏幕底部")]
    public float textBottom = 96f;

    [Tooltip("文本区域高度")]
    public float textHeight = 190f;

    [Header("继续提示")]
    public float hintFontSize = 21f;
    public float hintRight = 230f;
    public float hintBottom = 52f;

    [Header("章节标题")]
    public float titleFontSize = 64f;
}

/// <summary>
/// CG 对话序列数据：
/// 一个全屏 CG 背景 + 一段点击推进的对话。
/// 图片切换完全由你在 Inspector 里逐句配置：每句的「cg」拖一张图进去，留空就不换图。
///
/// 也可以勾选「开场演出（playPrelude）」：先播一段 Spine 动画（例如原作的小岛地图 Epilogue），
/// 期间按动画事件逐句显示旁白，然后才进 CG 对话。
///
/// 新建：右键 Create → Vivi/剧情/CG 对话序列。
/// 场景里的 CgDialogueScene 会自动播放这个资产。
/// </summary>
[CreateAssetMenu(fileName = "CgDialogueSequence", menuName = "Vivi/剧情/CG 对话序列", order = 10)]
public class CgDialogueSequence : ScriptableObject
{
    [Header("界面布局（可调）")]
    public CgDialogueLayout layout = new CgDialogueLayout();

    [Header("背景 CG")]
    [Tooltip("开场显示的 CG；可留空（黑屏）")]
    public Sprite initialCg;

    [Tooltip("对话框底板贴图（可空；留空时用纯色底板）")]
    public Sprite dialogueBoxSprite;

    [Header("对话内容")]
    [Tooltip("按顺序播放，点击/空格/回车推进下一句。每句可以单独指定要显示的 CG。")]
    public List<CgDialogueLine> lines = new List<CgDialogueLine>();

    [Header("开场演出（可选）：Spine 动画 + 逐句旁白")]
    [Tooltip("勾上后，对话开始前先播这段 Spine 动画（原作开场是 Epilogue 小岛地图）")]
    public bool playPrelude = false;

    [Tooltip("开场 Spine 动画的 SkeletonData（Assets/TextAsset/<名字>/<名字>_SkeletonData.asset）")]
    public SkeletonDataAsset preludeSkeletonData;

    [Tooltip("Spine 动画名（原作开场叫 Epilogue）")]
    public string preludeAnimationName = "Epilogue";

    [Tooltip("地图铺满屏幕的倍数（1 = 刚好放进 1920×1080）")]
    [Range(0.2f, 2f)] public float preludeMapFill = 1f;

    [Tooltip("SkeletonGraphic 用的普通材质（一般用 Spine 运行时的 SkeletonGraphicDefault.mat）")]
    public Material preludeGraphicMaterial;

    [Tooltip("SkeletonGraphic 用的 Additive 混合材质（可空）")]
    public Material preludeAdditiveMaterial;

    [Tooltip("SkeletonGraphic 用的 Multiply 混合材质（地图暗角 Focus 会用到）")]
    public Material preludeMultiplyMaterial;

    [Tooltip("SkeletonGraphic 用的 Screen 混合材质（可空）")]
    public Material preludeScreenMaterial;

    [Tooltip("开场旁白：按动画事件逐句显示（只用到说话人/文本；图片字段不用）")]
    public List<CgDialogueLine> preludeLines = new List<CgDialogueLine>();

    [Tooltip("动画事件名（事件 String 参数 1..N 对应第几句；EventCut = 结束）")]
    public string preludeEventName = "SendEvent";

    [Tooltip("如果没收到动画事件，用这些时间点兜底显示旁白（秒）")]
    public float[] preludeFallbackTimes = new float[] { 1.5f, 6.77f, 13.67f, 17.75f, 24.58f };

    [Tooltip("兜底模式下的结束时间（秒）")]
    public float preludeFallbackEnd = 33f;

    [Header("章节标题（可选）")]
    public bool showChapterTitle = true;

    [Tooltip("在对话开始前淡入淡出的章节标题，例如「序章 · 重返魔法之岛」")]
    public string chapterTitle = "";

    [Tooltip("标题停留时间（秒）")]
    [Min(0f)] public float chapterTitleHold = 1.6f;

    [Header("结束")]
    [Tooltip("对话结束后要加载的场景名（留空则停在当前场景）")]
    public string nextSceneName = "";

    [Tooltip("最后一句结束后停顿多久再黑幕（秒）")]
    [Min(0f)] public float endHoldSeconds = 0.6f;

    [Tooltip("结束黑幕时长（秒）")]
    [Min(0f)] public float endFadeSeconds = 0.8f;
}
