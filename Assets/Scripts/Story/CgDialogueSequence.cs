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
/// 一段开场 Spine 演出：播一个 Spine 动画，期间按动画事件逐句显示旁白。
/// 在 CgDialogueSequence.preludes 列表里可以放多段，按顺序播放。
/// </summary>
[Serializable]
public class CgPreludeAnimation
{
    [Tooltip("备注名（只用于 Inspector 里辨认，不影响播放）")]
    public string label = "";

    [Tooltip("这段演出用的 SkeletonData（Assets/TextAsset/<名字>/<名字>_SkeletonData.asset）")]
    public SkeletonDataAsset skeletonData;

    [Tooltip("要播的动画名（例如原作地图开场叫 Epilogue）")]
    public string animationName = "Epilogue";

    [Tooltip("铺满屏幕的倍数（1 = 刚好放进 1920×1080；>1 放大裁切）")]
    [Range(0.2f, 2f)] public float mapFill = 1f;

    [Header("材质（留空则用序列资产里的默认材质）")]
    public Material graphicMaterial;
    public Material additiveMaterial;
    public Material multiplyMaterial;
    public Material screenMaterial;

    [Header("旁白")]
    [Tooltip("按动画事件逐句显示（只用到说话人/文本；图片字段不用）")]
    public List<CgDialogueLine> lines = new List<CgDialogueLine>();

    [Tooltip("动画事件名（事件 String 参数 1..N 对应第几句；EventCut = 结束本段）")]
    public string eventName = "SendEvent";

    [Tooltip("如果没收到动画事件，用这些时间点兜底显示旁白（秒）；留空则按动画时长自动均分")]
    public float[] fallbackTimes = new float[0];

    [Tooltip("兜底模式下的结束时间（秒）；<=0 则用动画时长")]
    public float fallbackEnd = 0f;

    [Header("播放")]
    [Tooltip("循环播放（需要事件或 fallbackEnd 来结束这一段）")]
    public bool loop = false;

    [Tooltip("这一段淡入时间（秒）")]
    public float fadeInSeconds = 0.6f;

    [Tooltip("这一段淡出时间（秒）")]
    public float fadeOutSeconds = 0.6f;

    [Tooltip("这段播完后停多久再切下一段（秒）")]
    public float holdAfterFinish = 0.2f;
}

/// <summary>
/// CG 对话序列数据：
/// 一个全屏 CG 背景 + 一段点击推进的对话。
/// 图片切换完全由你在 Inspector 里逐句配置：每句的「cg」拖一张图进去，留空就不换图。
///
/// 也可以勾选「开场演出（playPrelude）」：在 preludes 列表里放任意多段 Spine 动画，
/// 按顺序播放；每段期间按动画事件逐句显示自己的旁白，播完自动切下一段，
/// 全部播完后再进 CG 对话（lines 为空时直接去 nextSceneName）。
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

    [Header("开场演出（可选）：多段 Spine 动画顺序播放")]
    [Tooltip("勾上后，对话开始前按顺序播放下面 preludes 里的每一段 Spine 动画")]
    public bool playPrelude = false;

    [Tooltip("按 ESC 时：勾上 = 跳过全部剩余开场；不勾 = 只跳过当前这一段，继续下一段")]
    public bool skipWholePreludeOnEsc = false;

    [Tooltip("开场动画列表：从上到下依次播放，全部播完再进对话 / nextSceneName")]
    public List<CgPreludeAnimation> preludes = new List<CgPreludeAnimation>();

    [Header("开场默认材质（每段没单独指定时使用）")]
    public Material preludeDefaultGraphicMaterial;
    public Material preludeDefaultAdditiveMaterial;
    public Material preludeDefaultMultiplyMaterial;
    public Material preludeDefaultScreenMaterial;

    [Header("章节标题（可选）")]
    public bool showChapterTitle = true;

    [Tooltip("在对话开始前淡入淡出的章节标题，例如「序章 · 重返魔法之岛」")]
    public string chapterTitle = "";

    [Tooltip("标题停留时间（秒）")]
    [Min(0f)] public float chapterTitleHold = 1.6f;

    [Header("结束")]
    [Tooltip("全部播完后要加载的场景名（留空则停在当前场景）")]
    public string nextSceneName = "";

    [Tooltip("最后一句结束后停顿多久再黑幕（秒）")]
    [Min(0f)] public float endHoldSeconds = 0.6f;

    [Tooltip("结束黑幕时长（秒）")]
    [Min(0f)] public float endFadeSeconds = 0.8f;
}
