using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class DialogueManager : MonoBehaviour
{
    [Header("UI 引用")]
    public GameObject dialogueRoot;
    public TextMeshProUGUI speakerNameText;
    public TextMeshProUGUI dialogueText;
    public GameObject continueHint;
    public Button clickCatcher;

    [Header("对话框淡入淡出")]
    public CanvasGroup dialogueCanvasGroup;
    public float fadeDuration = 0.3f;

    [Header("背景变暗（2D Sprite）")]
    public SpriteRenderer dimBackgroundSprite;
    public float dimAlpha = 0.6f;
    [Tooltip("实际压暗上限。旧场景里 dimAlpha 被设成 0.8（几乎全黑），这里用上限限制成只暗一点；想更暗就调大，想更亮就调小。")]
    [Range(0f, 1f)] public float dimAlphaLimit = 0.4f;
    public float dimFadeSpeed = 3f;

    [Header("打字机效果")]
    public bool useTypewriter = true;
    public float typewriterSpeed = 0.03f;

    [Header("玩家输入")]
    [Tooltip("关掉 = 不响应鼠标/空格/回车推进，只能由脚本调用 AdvanceExternal（游戏内自动对话用）")]
    public bool acceptPlayerInput = true;

    [Header("Live2D 功能")]
    public bool enableLive2D = true;
    public List<Live2DActor> live2DActors = new List<Live2DActor>();

    [Header("中文字体")]
    [Tooltip("留空则运行时从 Resources/Fonts/hanatotyoutyo 生成动态 TMP 字体，中文不会显示成方框。")]
    public Font dialogueFont;
    public string dialogueFontResourcePath = "Fonts/hanatotyoutyo";

    [Header("逐句回调（运行时绑定，不需要在面板里填）")]
    [Tooltip("每显示新的一句时回调（当前句, 行索引从 0 开始）。CG 剧情场景用来切换背景/嘴型。")]
    public System.Action<DialogueLine, int> onLineShown;

    // 内部状态
    private bool isDialogueActive = false;
    private bool isTyping = false;
    private bool waitingForClick = false;
    private Queue<DialogueLine> dialogueQueue = new Queue<DialogueLine>();
    private Coroutine typewriterCoroutine;
    private Coroutine fadeCoroutine;
    private float currentLineStartTime;
    private string currentFullText = "";
    private System.Action onDialogueComplete;
    
    private float currentDimAlpha = 0f;
    private int _lineIndex = -1;
    private int _lastInputFrame = -1;

    // 中文 TMP 字体（整个工程共用一个运行时生成的字库）
    private static TMP_FontAsset _runtimeFont;
    private static bool _runtimeFontTried;
    private TMP_FontAsset _fontAsset;

    // ★ 新增：Awake 时就关掉所有 Live2D 物体，不依赖 SetState
    void Awake()
    {
        SetLive2DObjectsActive(false);
        ApplyDialogueFont();
    }

    /// <summary>把说话人 / 正文 / 继续提示换成中文动态字体，避免 LiberationSans 缺字形显示成方框。</summary>
    private void ApplyDialogueFont()
    {
        Font source = dialogueFont;
        if (source == null && !string.IsNullOrEmpty(dialogueFontResourcePath))
            source = Resources.Load<Font>(dialogueFontResourcePath);

        if (source == null)
        {
            Debug.LogWarning("[DialogueManager] 没找到中文字体 Resources/" + dialogueFontResourcePath);
            return;
        }

        _fontAsset = GetRuntimeFontAsset(source);
        if (_fontAsset == null) return;

        ApplyFontTo(speakerNameText);
        ApplyFontTo(dialogueText);
        if (continueHint != null)
            ApplyFontTo(continueHint.GetComponentInChildren<TextMeshProUGUI>(true));
    }

    private void ApplyFontTo(TextMeshProUGUI text)
    {
        if (text == null) return;
        text.font = _fontAsset;
        if (_fontAsset.material != null) text.fontSharedMaterial = _fontAsset.material;
    }

    /// <summary>运行时用 TTF 生成动态 TMP 字体资源（整套对话统一用这一个）。</summary>
    private static TMP_FontAsset GetRuntimeFontAsset(Font font)
    {
        if (font == null) return null;
        if (_runtimeFontTried) return _runtimeFont;
        _runtimeFontTried = true;
        try
        {
            _runtimeFont = TMP_FontAsset.CreateFontAsset(font);
            if (_runtimeFont != null) _runtimeFont.name = font.name + " (Runtime)";
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[DialogueManager] 运行时生成 TMP 中文字体失败: " + e.Message);
        }
        return _runtimeFont;
    }

    void Start()
    {
        if (dialogueRoot != null) dialogueRoot.SetActive(false);
        if (continueHint != null) continueHint.SetActive(false);
        
        if (dialogueCanvasGroup != null)
            dialogueCanvasGroup.alpha = 0f;

        if (clickCatcher != null)
        {
            clickCatcher.onClick.RemoveListener(OnClick);
            clickCatcher.onClick.AddListener(OnClick);
        }

        if (dimBackgroundSprite != null)
        {
            Color c = dimBackgroundSprite.color;
            c.a = 0f;
            dimBackgroundSprite.color = c;
            dimBackgroundSprite.gameObject.SetActive(false);
        }
    }

    // ★ 新增：直接开关 Live2D 物体的激活状态（不依赖 SetState 实现）
    public void SetLive2DObjectsActive(bool active)
    {
        if (live2DActors == null) return;
        foreach (var a in live2DActors)
            if (a != null) a.gameObject.SetActive(active);
    }

    // ★ 新增：说话时才打开 Live2D，等一帧再播动作（让 Cubism 先初始化）
    private IEnumerator ShowLive2DAndPlay(DialogueLine line)
    {
        if (!enableLive2D) yield break;
        bool opened = false;
        foreach (var a in live2DActors)
            if (a != null && !a.gameObject.activeSelf) { a.gameObject.SetActive(true); opened = true; }
        if (opened) yield return null;
        HandleLive2D(line);
    }

    void Update()
    {
        // 点击 / 空格 / 回车推进：
        // - 打字过程中按 = 立刻显示整句
        // - 已显示完 = 下一句
        // 用 _lastInputFrame 防止「ClickCatcher 按钮 OnClick」和这里的 Update 在同一帧重复推进。
        if (isDialogueActive && acceptPlayerInput)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
                HandleAdvanceInput();
        }

        if (dimBackgroundSprite != null)
        {
            float target = isDialogueActive ? Mathf.Min(dimAlpha, dimAlphaLimit) : 0f;
            currentDimAlpha = Mathf.MoveTowards(currentDimAlpha, target, Time.unscaledDeltaTime * dimFadeSpeed);
            
            Color c = dimBackgroundSprite.color;
            c.a = currentDimAlpha;
            dimBackgroundSprite.color = c;

            if (currentDimAlpha <= 0.01f && dimBackgroundSprite.gameObject.activeSelf)
                dimBackgroundSprite.gameObject.SetActive(false);
            else if (currentDimAlpha > 0.01f && !dimBackgroundSprite.gameObject.activeSelf)
                dimBackgroundSprite.gameObject.SetActive(true);
        }
    }

    public void StartDialogue(List<DialogueLine> lines, System.Action onComplete = null)
    {
        if (lines == null || lines.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        dialogueQueue.Clear();
        foreach (var line in lines) dialogueQueue.Enqueue(line);

        _lineIndex = -1;
        _lastInputFrame = -1;
        onDialogueComplete = onComplete;
        isDialogueActive = true;

        if (dialogueRoot != null) dialogueRoot.SetActive(true);
        if (dialogueCanvasGroup != null)
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCanvasGroup(0f, 1f, fadeDuration));
        }

        ShowNextLine();
    }

    private void ShowNextLine()
    {
        if (dialogueQueue.Count == 0)
        {
            EndDialogue();
            return;
        }

        DialogueLine line = dialogueQueue.Dequeue();
        currentLineStartTime = Time.unscaledTime;
        currentFullText = line.text;

        if (speakerNameText != null) speakerNameText.text = line.speakerName;
        if (continueHint != null) continueHint.SetActive(false);

        // ★ 改为协程：先确保 Live2D 已激活，再等一帧播动作
        StartCoroutine(ShowLive2DAndPlay(line));

        _lineIndex++;
        CurrentLine = line;
        if (onLineShown != null) onLineShown(line, _lineIndex);

        if (typewriterCoroutine != null) StopCoroutine(typewriterCoroutine);

        if (useTypewriter)
        {
            typewriterCoroutine = StartCoroutine(TypewriterRoutine(line.text));
        }
        else
        {
            if (dialogueText != null) dialogueText.text = line.text;
            isTyping = false;
            waitingForClick = true;
            if (continueHint != null) continueHint.SetActive(true);
        }
    }

    private IEnumerator TypewriterRoutine(string fullText)
    {
        isTyping = true;
        waitingForClick = false;
        if (dialogueText != null) dialogueText.text = "";

        for (int i = 0; i < fullText.Length; i++)
        {
            if (dialogueText != null) dialogueText.text += fullText[i];
            yield return new WaitForSecondsRealtime(typewriterSpeed);
        }

        isTyping = false;
        waitingForClick = true;
        if (continueHint != null) continueHint.SetActive(true);
    }

    private void SkipTypewriter()
    {
        if (typewriterCoroutine != null) StopCoroutine(typewriterCoroutine);
        if (dialogueText != null) dialogueText.text = currentFullText;
        isTyping = false;
        waitingForClick = true;
        if (continueHint != null) continueHint.SetActive(true);
    }

    public void OnClick()
    {
        HandleAdvanceInput();
    }

    /// <summary>外部推进（自动对话的定时器用）：打字中就显示整句，已显示完就下一句。</summary>
    public void AdvanceExternal()
    {
        HandleAdvanceInput();
    }

    /// <summary>
    /// 统一的推进入口：打字中 = 跳过打字，已显示完 = 下一句。
    /// Update 里的键盘/鼠标和 ClickCatcher 按钮的 OnClick 都走这里，同一帧只生效一次。
    /// </summary>
    private void HandleAdvanceInput()
    {
        if (!isDialogueActive) return;
        if (_lastInputFrame == Time.frameCount) return;

        if (isTyping)
        {
            _lastInputFrame = Time.frameCount;
            SkipTypewriter();
            return;
        }

        if (!waitingForClick) return;
        if (Time.unscaledTime - currentLineStartTime < 0.1f) return;

        _lastInputFrame = Time.frameCount;
        ShowNextLine();
    }

    private void EndDialogue()
    {
        isDialogueActive = false;
        waitingForClick = false;
        isTyping = false;

        // ★ 对话结束直接关闭 Live2D 物体
        SetLive2DObjectsActive(false);

        if (dialogueCanvasGroup != null)
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCanvasGroup(1f, 0f, fadeDuration, () => {
                if (dialogueRoot != null) dialogueRoot.SetActive(false);
                var callback = onDialogueComplete;
                onDialogueComplete = null;
                callback?.Invoke();
            }));
        }
        else
        {
            if (dialogueRoot != null) dialogueRoot.SetActive(false);
            var callback = onDialogueComplete;
            onDialogueComplete = null;
            callback?.Invoke();
        }
    }

    private IEnumerator FadeCanvasGroup(float start, float end, float duration, System.Action onComplete = null)
    {
        float elapsed = 0f;
        dialogueCanvasGroup.alpha = start;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            dialogueCanvasGroup.alpha = Mathf.Lerp(start, end, elapsed / duration);
            yield return null;
        }
        dialogueCanvasGroup.alpha = end;
        onComplete?.Invoke();
    }

    private void HandleLive2D(DialogueLine line)
    {
        if (!enableLive2D) return;

        foreach (var actor in live2DActors)
        {
            if (actor == null) continue;

            if (actor.actorId == line.actorId)
            {
                actor.SetState(Live2DActor.ActorState.Talking);
                
                // ★ 核心：传入后续动作
                if (!string.IsNullOrEmpty(line.motion)) 
                    actor.PlayMotion(line.motion, line.loopMotion, line.postMotion);
            }
            else
            {
                actor.SetState(Live2DActor.ActorState.Listening);
            }
        }

        if (line.extraActions != null && line.extraActions.Count > 0)
        {
            foreach (var extra in line.extraActions)
            {
                var targetActor = live2DActors.Find(a => a != null && a.actorId == extra.actorId);
                if (targetActor != null)
                {
                    // ★ 核心：传入后续动作
                    if (!string.IsNullOrEmpty(extra.motion))
                        targetActor.PlayMotion(extra.motion, extra.loopMotion, extra.postMotion);
                }
            }
        }
    }

    public bool IsActive => isDialogueActive;
    public bool IsTyping => isTyping;
    public bool IsWaitingForClick => waitingForClick;
    public DialogueLine CurrentLine { get; private set; }

    /// <summary>跳过整段对话（清空队列，仍会走正常的结束淡出和 onComplete 回调）。</summary>
    public void SkipToEnd()
    {
        if (!isDialogueActive) return;

        dialogueQueue.Clear();
        if (typewriterCoroutine != null)
        {
            StopCoroutine(typewriterCoroutine);
            typewriterCoroutine = null;
        }
        isTyping = false;
        waitingForClick = false;

        EndDialogue();
    }
}