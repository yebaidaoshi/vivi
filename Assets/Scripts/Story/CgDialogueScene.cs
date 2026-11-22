using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Spine;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// CG 剧情场景控制器：全屏 CG + 点击推进的对话。
///
/// 用法：
/// 1. 新建一个空场景，放一个空 GameObject，挂上本组件；
/// 2. 把 CgDialogueSequence 资产拖到 sequence 字段（或放到 Resources/Story 下用默认路径加载）；
/// 3. 字体用 Assets/Font/&lt;场景名&gt;/ 下的字体，拖到 dialogueFont 字段；
/// 4. 场景加进 Build Settings，就能直接 Play 或从别的场景 LoadScene 进来。
///
/// 本组件会自动搭出 Canvas / CG / 对话框 / 章节标题 / 黑幕，
/// 复用 Cutscene_Stage 那套 DialogueManager（打字机、点击/空格/回车推进、淡入淡出）。
///
/// 图片切换完全由 CgDialogueSequence 里每一句的「cg」决定：
/// 那句拖了图就切过去（交叉淡入），留空就保持上一张不变。
///
/// 如果数据里勾了「开场演出（playPrelude）」，会按 preludes 列表顺序播放多段 Spine 动画，
/// 每段期间按动画事件逐句显示自己的旁白；一段播完自动切下一段，全部播完再进 CG 对话
/// （lines 为空时直接去 nextSceneName）。
/// </summary>
[DisallowMultipleComponent]
public class CgDialogueScene : MonoBehaviour
{
    [Header("剧情数据")]
    [Tooltip("CG 对话序列资产；留空则从下面 Resources 路径加载")]
    public CgDialogueSequence sequence;

    [Tooltip("sequence 为空时的 Resources 路径（不带扩展名）")]
    public string sequenceResourcesPath = "Story/FriendShipDialogue";

    [Header("界面")]
    public int canvasSortingOrder = 100;

    [Header("场景字体（Assets/Font/<场景名>/ 下的字体）")]
    [Tooltip("脚本会用这个字体在运行时生成 TMP 动态 SDF 字体，中文才不会显示成方块")]
    public Font dialogueFont;

    [Tooltip("运行时生成动态 SDF 字体的采样字号（越大越精细、图集占得越多）")]
    [Range(16f, 120f)] public int fontSamplingPointSize = 64;

    [Header("过渡")]
    [Tooltip("开场从黑幕淡入的时间")]
    public float fadeInSeconds = 0.8f;

    [Tooltip("切 CG 的交叉淡入时间")]
    public float cgCrossfadeSeconds = 0.25f;

    [Tooltip("打字机速度（每字秒数）")]
    public float typewriterSpeed = 0.028f;

    [Header("跳过")]
    public bool allowSkip = true;
    public KeyCode skipKey = KeyCode.Escape;

    private static TMP_FontAsset _runtimeFont;

    private CgDialogueUI _ui;
    private DialogueManager _dialogue;
    private List<DialogueLine> _runtimeLines;

    private bool _finished;
    private bool _dialogueStarted;
    private bool _titleRunning;
    private bool _titleSkipped;
    private bool _skipRequested;

    private float _fadeAlpha = 1f;
    private float _titleAlpha;

    // ================= 开场 Spine 演出（多段顺序播放） =================
    private bool _preludeAvailable;
    private bool _preludeRunning;
    private bool _preludeFinished;     // 当前这一段是否播完
    private bool _preludeSkipAll;      // ESC 要跳过全部剩余段落
    private bool _preludeEventSeen;
    private bool _preludeTimerMode;
    private int _preludeLineIndex = -1;
    private int _preludeEntryIndex = -1;
    private float _preludeStartTime;
    private float _preludeAutoFallbackEnd;
    private float[] _preludeAutoTimes;
    private Coroutine _preludeTypeRoutine;

    private SkeletonGraphic _preludeMap;
    private CanvasGroup _preludeMapGroup;
    private CgPreludeAnimation _activePrelude;
    private SkeletonDataAsset _activePreludeData;

    // ==================================================================
    //  生命周期
    // ==================================================================

    private void Awake()
    {
        if (sequence == null && !string.IsNullOrEmpty(sequenceResourcesPath))
            sequence = Resources.Load<CgDialogueSequence>(sequenceResourcesPath);

        if (sequence == null)
        {
            Debug.LogError("[CgDialogueScene] 找不到 CG 对话数据（sequence 为空且 Resources 路径无效）：" + sequenceResourcesPath);
            return;
        }

        BuildRuntimeLines();
        BuildUI();
        BuildDialogueManager();
        TryBuildPrelude();
    }

    private void Start()
    {
        if (sequence == null) return;
        StartCoroutine(PlayRoutine());
    }

    private void Update()
    {
        if (sequence == null || _finished) return;

        // 开场 Spine 演出：只响应 ESC 跳过（点击不跳过，避免点游戏窗口时误触）
        // 默认 ESC = 跳过当前这一段，继续播下一段；最后一段或勾了 skipWholePreludeOnEsc 时跳过全部
        if (_preludeRunning)
        {
            if (allowSkip && Input.GetKeyDown(skipKey))
                SkipCurrentPrelude();
            return;
        }

        // 标题阶段：点一下/按空格可以直接跳过标题
        if (!_dialogueStarted)
        {
            if (_titleRunning &&
                (Input.GetMouseButtonDown(0) ||
                 Input.GetKeyDown(KeyCode.Space) ||
                 Input.GetKeyDown(KeyCode.Return)))
            {
                _titleSkipped = true;
            }
            return;
        }

        if (_dialogue == null || !_dialogue.IsActive) return;

        UpdateHintPulse();

        if (allowSkip && Input.GetKeyDown(skipKey))
            SkipScene();
    }

    // ==================================================================
    //  搭建
    // ==================================================================

    /// <summary>把 CgDialogueLine 转成 DialogueManager 用的 DialogueLine（说话人/文本），序号一一对应。</summary>
    private void BuildRuntimeLines()
    {
        _runtimeLines = new List<DialogueLine>();
        if (sequence.lines == null) return;

        for (int i = 0; i < sequence.lines.Count; i++)
        {
            CgDialogueLine src = sequence.lines[i];
            DialogueLine line = new DialogueLine();
            if (src != null)
            {
                line.speakerName = src.speakerName;
                line.text = src.text;
            }
            _runtimeLines.Add(line);
        }
    }

    private void BuildUI()
    {
        _ui = CgDialogueUI.Create(sequence.dialogueBoxSprite, canvasSortingOrder, sequence.layout);

        TMP_FontAsset font = ResolveDialogueFont();
        if (font != null) _ui.ApplyFont(font);

        if (sequence.initialCg != null)
        {
            _ui.SetSpriteInstant(sequence.initialCg);
            _ui.SetCgAlpha(1f);
        }
        else
        {
            // 没有初始 CG 时必须隐藏 CG 层：RawImage 空贴图在 UGUI 里会画成纯白块（白屏）
            _ui.SetCgLayerActive(false);
            _ui.SetCgAlpha(0f);
        }

        if (!string.IsNullOrEmpty(sequence.chapterTitle))
            _ui.SetTitleText(sequence.chapterTitle);

        _ui.SetTitleAlpha(0f);
        _ui.SetSkipVisible(false);
        _ui.SetFadeAlpha(1f);
        _fadeAlpha = 1f;
        _titleAlpha = 0f;
    }

    private void BuildDialogueManager()
    {
        _dialogue = _ui.gameObject.AddComponent<DialogueManager>();

        _dialogue.dialogueRoot = _ui.dialogueRoot;
        _dialogue.speakerNameText = _ui.speakerText;
        _dialogue.dialogueText = _ui.dialogueText;
        _dialogue.continueHint = _ui.continueHint.gameObject;
        _dialogue.clickCatcher = null;
        _dialogue.dialogueCanvasGroup = _ui.dialogueGroup;
        _dialogue.fadeDuration = 0.3f;
        _dialogue.dimBackgroundSprite = null;
        _dialogue.useTypewriter = true;
        _dialogue.typewriterSpeed = typewriterSpeed;
        _dialogue.enableLive2D = false;
        _dialogue.live2DActors.Clear();
        _dialogue.onLineShown = HandleLineShown;
    }

    // ==================================================================
    //  开场 Spine 演出
    // ==================================================================

    /// <summary>搭好 SkeletonGraphic（不显示，等演出开始再亮）。Spine 资产来自 CgDialogueSequence 的引用。</summary>
    private void TryBuildPrelude()
    {
        _preludeAvailable = false;
        if (sequence == null || !sequence.playPrelude) return;
        if (sequence.preludes == null || sequence.preludes.Count == 0) return;

        int usable = 0;
        for (int i = 0; i < sequence.preludes.Count; i++)
        {
            if (IsPreludeEntryUsable(sequence.preludes[i])) usable++;
            else if (sequence.preludes[i] != null)
                Debug.LogWarning("[CgDialogueScene] 第 " + (i + 1) + " 段开场数据不可用（SkeletonData 或动画名没填），会跳过这一段");
        }
        _preludeAvailable = usable > 0;
    }

    /// <summary>这一段能不能播：SkeletonData 能解析、动画名存在。</summary>
    private bool IsPreludeEntryUsable(CgPreludeAnimation entry)
    {
        if (entry == null || entry.skeletonData == null) return false;
        if (string.IsNullOrEmpty(entry.animationName)) return false;
        SkeletonData data = entry.skeletonData.GetSkeletonData(false);
        if (data == null) return false;
        return data.FindAnimation(entry.animationName) != null;
    }

    /// <summary>按某一段配置创建 SkeletonGraphic（切段时重建，互不影响）。</summary>
    private SkeletonGraphic BuildPreludeMap(CgPreludeAnimation entry, SkeletonData data)
    {
        Material graphic = entry.graphicMaterial != null ? entry.graphicMaterial : sequence.preludeDefaultGraphicMaterial;
        Material additive = entry.additiveMaterial != null ? entry.additiveMaterial : sequence.preludeDefaultAdditiveMaterial;
        Material multiply = entry.multiplyMaterial != null ? entry.multiplyMaterial : sequence.preludeDefaultMultiplyMaterial;
        Material screen = entry.screenMaterial != null ? entry.screenMaterial : sequence.preludeDefaultScreenMaterial;

        if (graphic == null)
            Debug.LogWarning("[CgDialogueScene] 开场材质 preludeGraphicMaterial 没填（应为 SkeletonGraphicDefault 的 straight-alpha 版本），这段可能不可见");

        SkeletonGraphic map = SkeletonGraphic.NewSkeletonGraphicGameObject(entry.skeletonData, _ui.canvas.transform, graphic);
        if (map == null) return null;

        map.raycastTarget = false;
        map.allowMultipleCanvasRenderers = true; // 支持 multiply 混合（地图暗角等）
        map.additiveMaterial = additive;
        map.multiplyMaterial = multiply;
        map.screenMaterial = screen;

        RectTransform mapRect = map.rectTransform;
        mapRect.SetSiblingIndex(1); // 在背景之上、对话框之下
        mapRect.anchorMin = new Vector2(0.5f, 0.5f);
        mapRect.anchorMax = new Vector2(0.5f, 0.5f);
        mapRect.pivot = new Vector2(0.5f, 0.5f);
        mapRect.anchoredPosition = Vector2.zero;
        mapRect.sizeDelta = new Vector2(2048f, 1154f);
        mapRect.localScale = Vector3.one;

        CanvasGroup group = map.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        map.Initialize(true);
        if (map.AnimationState == null)
        {
            Destroy(map.gameObject);
            return null;
        }

        ApplyPreludeMapScale(map, entry, data);
        map.gameObject.SetActive(false);
        return map;
    }

    /// <summary>把这一段 Spine 画面按“刚好放进屏幕”缩放（不同分辨率都不会只显示一点）。</summary>
    private void ApplyPreludeMapScale(SkeletonGraphic map, CgPreludeAnimation entry, SkeletonData data)
    {
        if (map == null || entry == null || data == null) return;

        RectTransform canvasRect = _ui.canvas != null ? _ui.canvas.transform as RectTransform : null;
        float canvasW = 1920f, canvasH = 1080f;
        if (canvasRect != null && canvasRect.rect.width > 1f)
        {
            canvasW = canvasRect.rect.width;
            canvasH = canvasRect.rect.height;
        }

        float meshScale = (_ui.canvas != null) ? Mathf.Max(1f, _ui.canvas.referencePixelsPerUnit) : 100f;
        // 有的 Spine 资产 SkeletonDataAsset.scale = 0.01，网格实际是 data.Width × scale × meshScale，
        // 少乘 scale 会把画面缩成几个像素的小点。
        float dataScale = (entry.skeletonData != null) ? Mathf.Max(0.000001f, entry.skeletonData.scale) : 1f;
        float contentW = Mathf.Max(1f, data.Width * dataScale * meshScale);
        float contentH = Mathf.Max(1f, data.Height * dataScale * meshScale);
        float fill = Mathf.Max(0.2f, entry.mapFill);
        float mapScale = Mathf.Min(canvasW * fill / contentW, canvasH * fill / contentH);

        map.rectTransform.localScale = new Vector3(mapScale, mapScale, 1f);
    }

    /// <summary>多段开场：一段接一段播，播完上一段自动切下一段；全部播完再回去走对话/切场景。</summary>
    private IEnumerator PreludeRoutine()
    {
        _preludeRunning = true;
        _preludeSkipAll = false;

        // 开场时先藏 CG，避免 Spine 透明区域露出后面的 CG
        _ui.SetCgAlpha(0f);
        _ui.SetSkipVisible(allowSkip);
        if (_ui.skipHint != null) _ui.skipHint.text = "ESC 跳过本段";
        _ui.SetHintAlpha(0f);
        _ui.dialogueRoot.SetActive(false);
        _ui.dialogueGroup.alpha = 0f;

        Canvas.ForceUpdateCanvases();

        int total = sequence.preludes != null ? sequence.preludes.Count : 0;
        for (int i = 0; i < total && !_preludeSkipAll; i++)
        {
            CgPreludeAnimation entry = sequence.preludes[i];
            if (!IsPreludeEntryUsable(entry)) continue;
            _preludeEntryIndex = i;
            yield return PlayPreludeEntry(entry);
        }

        // 全部演完
        _ui.SetSkipVisible(false);
        if (_ui.skipHint != null) _ui.skipHint.text = "ESC 跳过";
        StopPreludeTyping();
        _ui.dialogueRoot.SetActive(false);
        _ui.dialogueGroup.alpha = 0f;
        _preludeRunning = false;
    }

    private IEnumerator PlayPreludeEntry(CgPreludeAnimation entry)
    {
        _activePrelude = entry;
        _activePreludeData = entry.skeletonData;
        _preludeFinished = false;
        _preludeEventSeen = false;
        _preludeTimerMode = false;
        _preludeLineIndex = -1;

        SkeletonData data = entry.skeletonData.GetSkeletonData(false);
        if (data == null) yield break;

        _preludeMap = BuildPreludeMap(entry, data);
        if (_preludeMap == null)
        {
            Debug.LogWarning("[CgDialogueScene] 开场 SkeletonGraphic 创建失败，跳过这一段：" + entry.label);
            yield break;
        }
        _preludeMapGroup = _preludeMap.GetComponent<CanvasGroup>();
        _preludeMap.gameObject.SetActive(true);

        // 兜底时间：没填 fallbackTimes 时按动画时长给旁白均分
        float duration = data.FindAnimation(entry.animationName) != null ? data.FindAnimation(entry.animationName).Duration : 1f;
        _preludeAutoFallbackEnd = entry.fallbackEnd > 0f ? entry.fallbackEnd : duration + 0.5f;
        _preludeAutoTimes = null;
        if ((entry.fallbackTimes == null || entry.fallbackTimes.Length == 0) &&
            entry.lines != null && entry.lines.Count > 0)
        {
            int count = entry.lines.Count;
            _preludeAutoTimes = new float[count];
            for (int i = 0; i < count; i++)
                _preludeAutoTimes[i] = duration * (i + 1f) / (count + 1f);
        }

        // 先让 Canvas 布局好，再算一次缩放
        _ui.dialogueGroup.alpha = 0f;
        _ui.dialogueRoot.SetActive(false);
        Canvas.ForceUpdateCanvases();
        ApplyPreludeMapScale(_preludeMap, entry, data);

        _preludeMap.AnimationState.Event += HandlePreludeEvent;
        _preludeMap.AnimationState.Complete += HandlePreludeComplete;
        _preludeMap.AnimationState.SetAnimation(0, entry.animationName, entry.loop);
        _preludeStartTime = Time.unscaledTime;

        // 淡入
        float fadeIn = Mathf.Max(0.01f, entry.fadeInSeconds);
        float t = 0f;
        while (t < fadeIn)
        {
            t += Time.unscaledDeltaTime;
            if (_preludeMapGroup != null) _preludeMapGroup.alpha = Mathf.Clamp01(t / fadeIn);
            yield return null;
        }
        if (_preludeMapGroup != null) _preludeMapGroup.alpha = 1f;

        // 等这一段结束（动画事件 / Complete / 兜底时间 / 安保超时）
        while (!_preludeFinished)
        {
            float elapsed = Time.unscaledTime - _preludeStartTime;

            if (!_preludeEventSeen)
            {
                float waitLimit = 3f;
                if (entry.fallbackTimes != null && entry.fallbackTimes.Length > 0)
                    waitLimit = Mathf.Max(2f, entry.fallbackTimes[0] + 1.5f);
                else if (_preludeAutoTimes != null && _preludeAutoTimes.Length > 0)
                    waitLimit = 2f;
                else if (entry.lines == null || entry.lines.Count == 0)
                    waitLimit = 0.5f;
                if (elapsed > waitLimit) _preludeTimerMode = true;
            }

            if (_preludeTimerMode)
                TickPreludeFallback(elapsed);

            // 安保：非循环且远超动画时长时强制结束
            if (!entry.loop && elapsed > duration + 3f)
                FinishPrelude();

            yield return null;
        }

        if (_preludeMap != null && _preludeMap.AnimationState != null)
        {
            _preludeMap.AnimationState.Event -= HandlePreludeEvent;
            _preludeMap.AnimationState.Complete -= HandlePreludeComplete;
        }

        // 停一下再淡出，切换到下一段
        if (entry.holdAfterFinish > 0f)
            yield return new WaitForSecondsRealtime(entry.holdAfterFinish);

        StopPreludeTyping();
        _ui.dialogueRoot.SetActive(false);
        _ui.dialogueGroup.alpha = 0f;

        float fadeOut = Mathf.Max(0.01f, entry.fadeOutSeconds);
        float f = 0f;
        while (f < fadeOut)
        {
            f += Time.unscaledDeltaTime;
            if (_preludeMapGroup != null) _preludeMapGroup.alpha = 1f - Mathf.Clamp01(f / fadeOut);
            yield return null;
        }

        if (_preludeMap != null) Destroy(_preludeMap.gameObject);
        _preludeMap = null;
        _preludeMapGroup = null;
        _activePrelude = null;
        _activePreludeData = null;
    }

    private void HandlePreludeEvent(TrackEntry trackEntry, Spine.Event e)
    {
        if (!_preludeRunning || _activePrelude == null || e == null || e.Data == null) return;
        if (e.Data.Name != _activePrelude.eventName) return;

        _preludeEventSeen = true;

        // 原作动画的结束事件是 SendEvent + String("EventCut")
        if (e.String == "EventCut")
        {
            FinishPrelude();
            return;
        }

        int index;
        if (int.TryParse(e.String, out index))
            ShowPreludeLine(index - 1);
    }

    private void HandlePreludeComplete(TrackEntry trackEntry)
    {
        if (_preludeRunning) FinishPrelude();
    }

    private void TickPreludeFallback(float elapsed)
    {
        if (_activePrelude == null) return;

        float[] times = _preludeAutoTimes;
        if (_activePrelude.fallbackTimes != null && _activePrelude.fallbackTimes.Length > 0)
            times = _activePrelude.fallbackTimes;

        int lineCount = _activePrelude.lines != null ? _activePrelude.lines.Count : 0;
        while (times != null &&
               _preludeLineIndex + 1 < lineCount &&
               _preludeLineIndex + 1 < times.Length &&
               elapsed >= times[_preludeLineIndex + 1])
        {
            ShowPreludeLine(_preludeLineIndex + 1);
        }

        if (elapsed >= _preludeAutoFallbackEnd)
            FinishPrelude();
    }

    private void ShowPreludeLine(int index)
    {
        if (_preludeFinished) return;
        if (_activePrelude == null || _activePrelude.lines == null) return;
        if (index < 0 || index >= _activePrelude.lines.Count) return;

        _preludeLineIndex = index;
        CgDialogueLine line = _activePrelude.lines[index];
        if (line == null) return;

        _ui.dialogueRoot.SetActive(true);
        _ui.dialogueGroup.alpha = 1f;
        if (_ui.speakerText != null) _ui.speakerText.text = line.speakerName;
        if (_ui.continueHint != null) _ui.continueHint.gameObject.SetActive(false);

        StopPreludeTyping();
        _preludeTypeRoutine = StartCoroutine(TypePreludeLine(line.text));
    }

    /// <summary>ESC：跳过当前这一段（最后一段或勾了 skipWholePreludeOnEsc 则跳过全部剩余）。</summary>
    private void SkipCurrentPrelude()
    {
        if (!_preludeRunning) return;

        bool last = true;
        if (sequence.preludes != null)
        {
            for (int i = _preludeEntryIndex + 1; i < sequence.preludes.Count; i++)
            {
                if (IsPreludeEntryUsable(sequence.preludes[i])) { last = false; break; }
            }
        }

        if (sequence.skipWholePreludeOnEsc || last)
            _preludeSkipAll = true;

        FinishPrelude();
    }

    private IEnumerator TypePreludeLine(string text)
    {
        if (_ui.dialogueText != null) _ui.dialogueText.text = "";
        if (string.IsNullOrEmpty(text)) yield break;

        for (int i = 0; i < text.Length; i++)
        {
            if (_ui.dialogueText != null) _ui.dialogueText.text += text[i];
            yield return new WaitForSecondsRealtime(Mathf.Max(0.005f, typewriterSpeed));
        }
        _preludeTypeRoutine = null;
    }

    private void StopPreludeTyping()
    {
        if (_preludeTypeRoutine != null)
        {
            StopCoroutine(_preludeTypeRoutine);
            _preludeTypeRoutine = null;
        }
    }

    private void FinishPrelude()
    {
        if (_preludeFinished) return;
        _preludeFinished = true;
    }

    // ==================================================================
    //  流程
    // ==================================================================

    private IEnumerator PlayRoutine()
    {
        // 1. 开场黑幕淡入
        if (_fadeAlpha > 0.001f)
            yield return FadeOverlayTo(0f, Mathf.Max(0.01f, fadeInSeconds));

        // 2. 章节标题
        if (sequence.showChapterTitle &&
            !string.IsNullOrEmpty(sequence.chapterTitle) &&
            sequence.chapterTitleHold > 0f)
        {
            _titleRunning = true;
            yield return FadeTitleTo(1f, 0.4f);

            float hold = 0f;
            while (hold < sequence.chapterTitleHold && !_titleSkipped)
            {
                hold += Time.unscaledDeltaTime;
                yield return null;
            }

            yield return FadeTitleTo(0f, 0.4f);
            _titleRunning = false;
        }

        // 3. 开场 Spine 演出（可选）
        if (_preludeAvailable)
            yield return PreludeRoutine();

        // 4. 对话（lines 为空时直接结束/进下一场景）
        BeginDialogue();
    }

    private void BeginDialogue()
    {
        if (_dialogueStarted) return;
        _dialogueStarted = true;

        if (_dialogue == null || _runtimeLines == null || _runtimeLines.Count == 0)
        {
            OnDialogueFinished();
            return;
        }

        _ui.SetSkipVisible(allowSkip);
        _ui.SetHintAlpha(1f);
        _dialogue.StartDialogue(_runtimeLines, OnDialogueFinished);
    }

    private void OnDialogueFinished()
    {
        if (_finished) return;
        StartCoroutine(EndRoutine());
    }

    private IEnumerator EndRoutine()
    {
        _finished = true;

        if (_ui != null)
        {
            _ui.SetSkipVisible(false);
            _ui.SetHintAlpha(0f);
        }

        float hold = _skipRequested ? 0.1f : Mathf.Max(0f, sequence.endHoldSeconds);
        if (hold > 0f)
            yield return new WaitForSecondsRealtime(hold);

        yield return FadeOverlayTo(1f, Mathf.Max(0.01f, sequence.endFadeSeconds));

        if (string.IsNullOrEmpty(sequence.nextSceneName))
        {
            Debug.Log("[CgDialogueScene] 剧情结束（nextSceneName 为空，留在当前场景）");
            yield break;
        }

        if (!Application.CanStreamedLevelBeLoaded(sequence.nextSceneName))
        {
            Debug.LogError("[CgDialogueScene] 下一场景 '" + sequence.nextSceneName + "' 不在 Build Settings 里，无法跳转");
            yield break;
        }

        SceneManager.LoadScene(sequence.nextSceneName);
    }

    // ==================================================================
    //  逐句表现：只做一件事——这一句配了图就换图
    // ==================================================================

    private void HandleLineShown(DialogueLine line, int index)
    {
        if (sequence == null || _ui == null) return;
        if (sequence.lines == null || index < 0 || index >= sequence.lines.Count) return;

        CgDialogueLine src = sequence.lines[index];
        if (src == null || src.cg == null) return;

        _ui.CrossfadeToSprite(src.cg, cgCrossfadeSeconds);
    }

    private void UpdateHintPulse()
    {
        if (_ui == null || _ui.continueHint == null) return;
        if (!_ui.continueHint.gameObject.activeSelf) return;

        float a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.6f));
        _ui.SetHintAlpha(a);
    }

    private void SkipScene()
    {
        if (_skipRequested || _finished) return;
        _skipRequested = true;
        if (_dialogue != null) _dialogue.SkipToEnd();
    }

    // ==================================================================
    //  淡入淡出
    // ==================================================================

    private IEnumerator FadeOverlayTo(float target, float duration)
    {
        float start = _fadeAlpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _fadeAlpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
            if (_ui != null) _ui.SetFadeAlpha(_fadeAlpha);
            yield return null;
        }
        _fadeAlpha = target;
        if (_ui != null) _ui.SetFadeAlpha(target);
    }

    private IEnumerator FadeTitleTo(float target, float duration)
    {
        float start = _titleAlpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _titleAlpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
            if (_ui != null) _ui.SetTitleAlpha(_titleAlpha);
            yield return null;
        }
        _titleAlpha = target;
        if (_ui != null) _ui.SetTitleAlpha(target);
    }

    // ==================================================================
    //  字体
    // ==================================================================

    private TMP_FontAsset ResolveDialogueFont()
    {
        if (_runtimeFont != null) return _runtimeFont;

        Font font = dialogueFont;

        // 兜底（正常不应该走到）：老版本工程里 Resources 下有一份同样的字体
        if (font == null)
            font = Resources.Load<Font>("Fonts/hanatotyoutyo");

        if (font == null)
        {
            Debug.LogWarning("[CgDialogueScene] 没有设置 dialogueFont，中文可能显示成方块。请把 Assets/Font/&lt;场景名&gt;/ 下的字体拖进来。");
            return null;
        }

        int sampling = Mathf.Clamp(fontSamplingPointSize, 16, 120);
        _runtimeFont = TMP_FontAsset.CreateFontAsset(
            font,
            sampling,
            5,
            GlyphRenderMode.SDFAA,
            2048,
            2048,
            AtlasPopulationMode.Dynamic,
            true);

        if (_runtimeFont == null)
        {
            Debug.LogError("[CgDialogueScene] 动态 SDF 字体生成失败，检查字体导入设置是否勾了 Include Font Data");
            return null;
        }

        _runtimeFont.name = font.name + " (Runtime SDF)";
        PrewarmFont(_runtimeFont);
        return _runtimeFont;
    }

    private void PrewarmFont(TMP_FontAsset fontAsset)
    {
        if (sequence == null) return;

        StringBuilder sb = new StringBuilder(2048);
        if (sequence.lines != null)
        {
            for (int i = 0; i < sequence.lines.Count; i++)
            {
                CgDialogueLine line = sequence.lines[i];
                if (line == null) continue;
                sb.Append(line.speakerName);
                sb.Append(line.text);
            }
        }
        if (sequence.preludes != null)
        {
            for (int i = 0; i < sequence.preludes.Count; i++)
            {
                CgPreludeAnimation prelude = sequence.preludes[i];
                if (prelude == null || prelude.lines == null) continue;
                for (int j = 0; j < prelude.lines.Count; j++)
                {
                    CgDialogueLine line = prelude.lines[j];
                    if (line == null) continue;
                    sb.Append(line.speakerName);
                    sb.Append(line.text);
                }
            }
        }
        sb.Append(sequence.chapterTitle);
        sb.Append("▼ 点击继续（空格 / 回车）ESC 跳过 跳过开场");

        string missing;
        if (!fontAsset.TryAddCharacters(sb.ToString(), out missing) &&
            !string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning("[CgDialogueScene] 字体缺少 " + missing.Length + " 个字符，可能显示为方块");
        }
    }
}
