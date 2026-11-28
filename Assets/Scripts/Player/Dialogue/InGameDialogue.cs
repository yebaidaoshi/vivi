using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Player;

/// <summary>
/// 游戏内（可玩场景）对话：左边人物图片 + 下方对话框（图片底板），galgame 那种。
/// 特点：
///   · 不用预制体，全部运行时生成；位置/大小按屏幕比例调；
///   · 头像用 Resources/UI/ViviFace 里的 Face_*.png，按每句的 motion 换表情；
///   · 对话框底板用 Resources/UI/TalkUI（原作那张 1280×232 的对话框图）；
///   · 默认"走到某个地点自动触发"，不需要按键。
/// </summary>
[DisallowMultipleComponent]
public class InGameDialogue : MonoBehaviour
{
    public enum TriggerMode
    {
        None,          // 只靠外部调 Play()
        OnStart,       // 场景开始自动播
        OnEnterRange,  // 走到地点（进入半径）自动播
        InteractKey,   // 靠近按 E
        TriggerEnter,  // 走进触发器（需要 Collider + isTrigger）
    }

    [Header("触发方式")]
    public TriggerMode triggerMode = TriggerMode.OnEnterRange;

    [Tooltip("播完后走出去再进来，能不能再触发一次")]
    public bool rearmOnExit = false;

    [Tooltip("TriggerEnter：检测器半径（没有 Collider 时自动加一个圆形触发器）；OnEnterRange 也用它")]
    public float triggerRadius = 3f;

    public KeyCode interactKey = KeyCode.None;

    [Tooltip("TriggerEnter 模式下，除了碰撞体还额外用距离判定兜底（没有 Collider 也能触发）")]
    public bool distanceFallback = true;

    [Tooltip("只比较水平(X)距离：横版 2D 推荐开，避免高度差导致永远触发不到")]
    public bool horizontalOnly = true;

    [Tooltip("不管 Trigger Mode 选的是什么，靠近 Trigger Radius 就触发（推荐开着）")]
    public bool alwaysTriggerByDistance = true;

    [Tooltip("打开后在 Console 打印触发/找不到玩家的信息")]
    public bool debugLog = false;

    [Tooltip("按 E 的距离限制；0 = 不限距离")]
    public float interactRange = 0f;

    [Tooltip("触发器模式下只认这个 Tag；留空 = 任何带 PlayerController 的物体都算")]
    public string requiredTag = "";

    [Tooltip("勾选 = 只播一次")]
    public bool onceOnly = true;

    [Header("对话内容")]
    public List<DialogueLine> lines = new List<DialogueLine>();

    [Header("自动播放（不用玩家按键）")]
    [Tooltip("勾选 = 每句显示完自动切下一句，玩家按键无效")]
    public bool autoAdvance = true;
    [Tooltip("每句显示完后停多少秒再切下一句")]
    public float autoAdvanceSeconds = 2.2f;
    [Tooltip("每个字符额外加多少秒（长句多停一会）")]
    public float autoAdvancePerChar = 0.02f;

    [Header("对话框位置（屏幕比例，直接改这里就能挪）")]
    [Range(0.2f, 1.1f)] public float panelWidth = 0.6f;
    [Range(0.08f, 0.6f)] public float panelHeight = 0.2f;
    [Tooltip("底边离屏幕底部的比例")]
    [Range(0f, 0.5f)] public float panelBottom = 0.1f;
    [Tooltip("整体左右偏移（正值往右）")]
    public float panelOffsetX = 0.1f;

    [Header("对话框底板")]
    [Tooltip("留空则自动读 Resources/UI/TalkUI（原作那张对话框图）")]
    public Sprite panelSprite;
    public string panelSpriteResourcePath = "UI/TalkUI";
    [Tooltip("底板是否九宫格拉伸（图有 border 时有用）")]
    public bool panelSliced = false;

    [Header("文字")]
    [Tooltip("字体：留空则自动读 Resources/Fonts/hanatotyoutyo")]
    public Font textFont;
    public string textFontResourcePath = "Fonts/hanatotyoutyo";
    public float bodyFontSize = 32f;
    public float nameFontSize = 26f;
    public Color bodyColor = new Color(0.96f, 0.95f, 0.93f, 1f);
    public Color nameColor = new Color(0.9607844f, 0.9490197f, 0.9294118f, 1f);

    [Header("文字位置（像素，相对对话框）")]
    [Tooltip("名字相对对话框左上角的偏移（x 往右，y 往上）")]
    public Vector2 nameOffset = new Vector2(64f, 12f);

    [Tooltip("名字框高度")]
    public float nameHeight = -30f;

    [Tooltip("正文四边内缩：x=左, y=上, z=右, w=下")]
    public Vector4 bodyPadding = new Vector4(70f, 70f, 70f, 26f);

    [Tooltip("继续提示（▼）相对右下角的偏移")]
    public Vector2 hintOffset = new Vector2(-40f, 8f);

    [Header("头像（始终盖在对话框上面）")]
    public bool showPortrait = true;

    [Tooltip("单张头像覆盖：留空 = 按每句的 motion 名自动挑表情图")]
    public Texture portraitTexture;

    [Tooltip("表情图文件夹（Resources 相对路径）")]
    public string portraitResourceFolder = "UI/ViviFace";

    [Tooltip("这句没有匹配表情时用的默认图")]
    public string defaultFaceName = "Face_Calm1";

    [Tooltip("头像左下角在屏幕上的比例位置（0,0 = 屏幕左下角）")]
    public Vector2 portraitAnchor = new Vector2(0.17f, 0.1f);

    [Tooltip("头像高度占屏幕的比例（宽度按图片比例自动算）")]
    [Range(0.1f, 1f)] public float portraitHeight = 0.3f;

    public bool portraitKeepAspect = true;
    [Range(0.02f, 1f)] public float portraitWidth = 0.3f;
    public bool portraitFlipX = false;
    public float portraitFadeSeconds = 0.15f;
    [Range(0f, 1f)] public float portraitAlpha = 1f;

    [Header("玩家控制")]
    [Tooltip("勾选 = 对话时锁住玩家（有的对话想让他能走就不勾）")]
    public bool lockPlayer = false;

    [Header("其它")]
    public int canvasSortingOrder = 500;

    // ---------------- 运行时 ----------------
    private Canvas _canvas;
    private GameObject _panel;
    private RawImage _portrait;
    private TextMeshProUGUI _nameText;
    private TextMeshProUGUI _bodyText;
    private RectTransform _nameRt, _bodyRt, _hintRt;
    private DialogueManager _manager;
    private readonly Dictionary<string, Texture2D> _faces = new Dictionary<string, Texture2D>();

    private PlayerController _player;
    private Transform _playerTf;
    private bool _warnedNoPlayer;
    private bool _savedCutsceneMode;
    private bool _locked;
    private bool _isPlaying;
    private bool _used;
    private bool _built;
    private bool _armed = true;
    private Coroutine _portraitFade;
    private Coroutine _autoRoutine;

    public bool IsPlaying => _isPlaying;

    private static TMP_FontAsset _runtimeFont;
    private static bool _fontTried;

    // =====================================================================
    // 生命周期
    // =====================================================================
    private void Awake()
    {
        BuildUI();
        EnsureDetector();
    }

    /// <summary>检测器模式：没挂 Collider 就自动加一个圆形触发器，省得手动摆。</summary>
    private void EnsureDetector()
    {
        if (triggerMode != TriggerMode.TriggerEnter) return;
        if (GetComponent<Collider>() != null || GetComponent<Collider2D>() != null) return;

        var col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = Mathf.Max(0.1f, triggerRadius);
    }

    private void Start()
    {
        if (triggerMode == TriggerMode.OnStart && !_used)
        {
            StartCoroutine(PlayNextFrame());
        }
    }

    private void Update()
    {
        if (_isPlaying || (onceOnly && _used)) return;

        // ★ 兜底：不管 Trigger Mode 存的是什么（老组件可能还是旧值），
        //   只要勾了 Always Trigger By Distance，靠近 Trigger Radius 就一定触发。
        if (alwaysTriggerByDistance)
        {
            if (!_armed)
            {
                if (!PlayerWithin(triggerRadius * 1.25f)) _armed = true;
            }
            else if (PlayerWithin(triggerRadius))
            {
                _armed = false;
                if (debugLog) Debug.Log($"[InGameDialogue] 距离触发：{name} 半径 {triggerRadius}，实际距离 {DistanceToPlayer():0.0}，水平Only={horizontalOnly}，玩家={(_playerTf != null ? _playerTf.name : "null")}");
                Play();
                return;
            }
        }

        switch (triggerMode)
        {
            case TriggerMode.TriggerEnter when distanceFallback:
            case TriggerMode.OnEnterRange:
                // 播完必须走出去才会重新武装，避免站在原地反复触发
                if (!_armed)
                {
                    if (!PlayerWithin(triggerRadius * 1.25f)) _armed = true;
                    break;
                }
                if (PlayerWithin(triggerRadius))
                {
                    _armed = false;
                    Play();
                }
                break;

            case TriggerMode.InteractKey:
                if (!Input.GetKeyDown(interactKey)) return;
                if (interactRange > 0f && !PlayerWithin(interactRange)) return;
                Play();
                break;
        }
    }

    private IEnumerator PlayNextFrame()
    {
        yield return null;
        Play();
    }

    private bool PlayerWithin(float radius)
    {
        if (_playerTf == null)
        {
            if (_player == null) _player = FindObjectOfType<PlayerController>();
            if (_player != null)
            {
                _playerTf = _player.transform;
            }
            else
            {
                try
                {
                    var go = GameObject.FindGameObjectWithTag("Player");
                    if (go != null) _playerTf = go.transform;
                }
                catch { /* 没有 Player 这个 Tag 就算了 */ }
            }
        }

        if (_playerTf == null)
        {
            if (debugLog && !_warnedNoPlayer)
            {
                _warnedNoPlayer = true;
                Debug.LogWarning("[InGameDialogue] 找不到 PlayerController / Tag=Player，距离触发无法生效。");
            }
            return false;
        }

        if (radius <= 0f) return true;
        float d = DistanceToPlayer();
        return d <= radius;
    }

    /// <summary>
    /// 到玩家的距离。默认只比水平(X)距离 —— 横版 2D 里物体和玩家的 Y 常常差很多
    /// （空物体默认 y=0，玩家站在 y=-5 的平台），用直线距离会永远触发不到。
    /// </summary>
    private float DistanceToPlayer()
    {
        if (_playerTf == null) return 9999f;
        if (horizontalOnly)
            return Mathf.Abs(_playerTf.position.x - transform.position.x);
        return Vector2.Distance(_playerTf.position, transform.position);
    }

    // =====================================================================
    // 触发器
    // =====================================================================
    private void OnTriggerEnter(Collider other)
    {
        if (triggerMode != TriggerMode.TriggerEnter) return;
        if (_isPlaying || !_armed) return;
        if (onceOnly && _used) return;
        if (!MatchesTrigger(other.gameObject, other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : null)) return;
        _armed = false;
        Play();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (triggerMode != TriggerMode.TriggerEnter) return;
        if (_isPlaying || !_armed) return;
        if (onceOnly && _used) return;
        if (!MatchesTrigger(other.gameObject, other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : null)) return;
        _armed = false;
        Play();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!rearmOnExit) return;
        _armed = true;
        _used = false;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!rearmOnExit) return;
        _armed = true;
        _used = false;
    }

    private bool MatchesTrigger(GameObject direct, GameObject rigidBodyRoot)
    {
        if (!string.IsNullOrEmpty(requiredTag))
        {
            if (direct != null && direct.CompareTag(requiredTag)) return true;
            if (rigidBodyRoot != null && rigidBodyRoot.CompareTag(requiredTag)) return true;
            return false;
        }
        if (direct != null && direct.GetComponentInParent<PlayerController>() != null) return true;
        if (rigidBodyRoot != null && rigidBodyRoot.GetComponentInParent<PlayerController>() != null) return true;
        return false;
    }

    // =====================================================================
    // 播放
    // =====================================================================
    public void Play()
    {
        if (_isPlaying) return;
        if (onceOnly && _used) return;
        if (lines == null || lines.Count == 0)
        {
            Debug.LogWarning("[InGameDialogue] lines 是空的。");
            return;
        }
        StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        if (!_built) BuildUI();
        yield return null;   // 让 DialogueManager.Start 先跑完（它会把根节点关掉）

        _isPlaying = true;
        _used = true;

        if (lockPlayer) SetPlayerLocked(true);
        SetPortraitVisible(true);
        ApplyTextLayout();

        if (_manager != null)
        {
            _manager.acceptPlayerInput = !autoAdvance;
            _manager.onLineShown = (line, idx) => ApplyFaceForLine(line);
            _manager.StartDialogue(new List<DialogueLine>(lines), OnDialogueFinished);

            // 保险：DialogueManager.Start 晚于这里执行时会把面板关掉 / alpha 清零，隔一帧强制拉回来
            yield return null;
            if (_isPlaying)
            {
                if (_panel != null && !_panel.activeSelf) _panel.SetActive(true);
                if (_manager.dialogueCanvasGroup != null) _manager.dialogueCanvasGroup.alpha = 1f;

                if (debugLog)
                {
                    float a = _manager.dialogueCanvasGroup != null ? _manager.dialogueCanvasGroup.alpha : -1f;
                    Debug.Log($"[InGameDialogue] 播放中 lines={lines.Count} panel={(_panel != null && _panel.activeSelf)} " +
                              $"alpha={a:0.00} active={_manager.IsActive} textLen={(_bodyText != null ? _bodyText.text.Length : -1)} " +
                              $"canvasOrder={(_canvas != null ? _canvas.sortingOrder : -1)}");
                }
            }

            if (autoAdvance)
            {
                if (_autoRoutine != null) StopCoroutine(_autoRoutine);
                _autoRoutine = StartCoroutine(AutoAdvanceRoutine());
            }
        }
        else
        {
            Debug.LogError("[InGameDialogue] 没有生成 DialogueManager。");
            EndState();
        }
    }

    /// <summary>把 Inspector 里的文字位置参数套到三个文本上（参数改完重新触发一次就生效）。</summary>
    public void ApplyTextLayout()
    {
        if (_nameRt != null)
        {
            _nameRt.sizeDelta = new Vector2(0f, nameHeight);
            _nameRt.anchoredPosition = nameOffset;
        }
        if (_bodyRt != null)
        {
            _bodyRt.offsetMin = new Vector2(bodyPadding.x, bodyPadding.w);
            _bodyRt.offsetMax = new Vector2(-bodyPadding.z, -bodyPadding.y);
        }
        if (_hintRt != null)
        {
            _hintRt.offsetMin = new Vector2(0f, hintOffset.y);
            _hintRt.offsetMax = new Vector2(hintOffset.x, -6f);
        }

        if (_nameText != null) _nameText.fontSize = nameFontSize;
        if (_bodyText != null) _bodyText.fontSize = bodyFontSize;
    }

    private void OnDialogueFinished()
    {
        EndState();
    }

    private void EndState()
    {
        _isPlaying = false;
        if (_autoRoutine != null)
        {
            StopCoroutine(_autoRoutine);
            _autoRoutine = null;
        }
        SetPortraitVisible(false);
        if (_locked) SetPlayerLocked(false);
    }

    /// <summary>
    /// 自动播放：等当前句打完字 → 停 autoAdvanceSeconds（长句按字数加权）→ 下一句。
    /// 全程不需要玩家输入。
    /// </summary>
    private IEnumerator AutoAdvanceRoutine()
    {
        while (_isPlaying && _manager != null)
        {
            // 等这一句把字打完、进入"等推进"状态
            while (_isPlaying && (_manager.IsTyping || !_manager.IsWaitingForClick))
                yield return null;

            var line = _manager.CurrentLine;
            float wait = autoAdvanceSeconds;
            if (line != null && !string.IsNullOrEmpty(line.text))
                wait += line.text.Length * autoAdvancePerChar;

            float t = 0f;
            while (t < wait && _isPlaying)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!_isPlaying || _manager == null) break;
            _manager.AdvanceExternal();
        }
        _autoRoutine = null;
    }

    // =====================================================================
    // 玩家锁定（cutsceneMode + Locked + ControlLocomotion 三件套，恢复原值）
    // =====================================================================
    /// <summary>
    /// 只切 cutsceneMode：控制器的 Update 继续跑，玩家会原地待机（还有呼吸/待机动作），
    /// 不会像 Locked / ControlLocomotion 那样把 Update 直接 return 掉（那才是"停在那一帧"的原因）。
    /// </summary>
    private void SetPlayerLocked(bool locked)
    {
        if (_player == null) _player = FindObjectOfType<PlayerController>();
        if (_player == null) return;

        if (locked)
        {
            _savedCutsceneMode = _player.cutsceneMode;
            _player.cutsceneMode = true;
            _locked = true;
        }
        else
        {
            _player.cutsceneMode = _savedCutsceneMode;
            _locked = false;
        }
    }

    private void OnDestroy()
    {
        if (_locked && _player != null) _player.cutsceneMode = _savedCutsceneMode;
    }

    // =====================================================================
    // 头像
    // =====================================================================
    private void SetPortraitVisible(bool visible)
    {
        if (!showPortrait || _portrait == null) return;

        if (visible)
        {
            ApplyPortraitRect();
            _portrait.gameObject.SetActive(true);
            if (_portraitFade != null) StopCoroutine(_portraitFade);
            _portraitFade = StartCoroutine(FadePortrait(0f, portraitAlpha));
        }
        else
        {
            if (_portraitFade != null) StopCoroutine(_portraitFade);
            _portraitFade = StartCoroutine(FadePortrait(_portrait.color.a, 0f, true));
        }
    }

    private IEnumerator FadePortrait(float from, float to, bool deactivateAtEnd = false)
    {
        float el = 0f;
        var c = _portrait.color;
        while (el < portraitFadeSeconds)
        {
            el += Time.unscaledDeltaTime;
            c.a = Mathf.Lerp(from, to, el / Mathf.Max(0.01f, portraitFadeSeconds));
            _portrait.color = c;
            yield return null;
        }
        c.a = to;
        _portrait.color = c;
        if (deactivateAtEnd) _portrait.gameObject.SetActive(false);
    }

    /// <summary>按锚点/高度/比例算头像框（宽度按贴图比例推）。</summary>
    public void ApplyPortraitRect()
    {
        if (_portrait == null) return;
        var rt = _portrait.rectTransform;

        float w = portraitWidth;
        if (portraitKeepAspect && _portrait.texture != null && _portrait.texture.height > 0)
        {
            float texAspect = (float)_portrait.texture.width / _portrait.texture.height;
            float hPixels = Screen.height * portraitHeight;
            float wPixels = hPixels * texAspect;
            w = wPixels / Mathf.Max(1f, Screen.width);
        }

        rt.anchorMin = portraitAnchor;
        rt.anchorMax = new Vector2(portraitAnchor.x + w, portraitAnchor.y + portraitHeight);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        rt.localScale = portraitFlipX ? new Vector3(-1f, 1f, 1f) : Vector3.one;
    }

    // =====================================================================
    // 表情
    // =====================================================================
    private void LoadFaces()
    {
        _faces.Clear();
        if (string.IsNullOrEmpty(portraitResourceFolder)) return;

        var all = Resources.LoadAll<Texture2D>(portraitResourceFolder);
        foreach (var t in all)
        {
            if (t != null) _faces[NormalizeFaceKey(t.name)] = t;
        }
        if (all == null || all.Length == 0)
        {
            Debug.LogWarning($"[InGameDialogue] Resources/{portraitResourceFolder} 里没有表情图。");
        }
    }

    private static string NormalizeFaceKey(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        return name.Replace("_", "").Replace(" ", "").ToLowerInvariant();
    }

    private Texture GetFace(string faceName)
    {
        if (string.IsNullOrEmpty(faceName)) return null;
        _faces.TryGetValue(NormalizeFaceKey(faceName), out var tex);
        return tex;
    }

    private void ApplyFaceForLine(DialogueLine line)
    {
        if (!showPortrait || _portrait == null || portraitTexture != null) return;
        if (line == null) return;

        var tex = GetFace(line.motion);
        if (tex == null) tex = GetFace(defaultFaceName);
        if (tex == null) return;

        if (_portrait.texture != tex)
        {
            _portrait.texture = tex;
            ApplyPortraitRect();
        }
    }

    // =====================================================================
    // UI 构建（运行时生成）
    // =====================================================================
    private static Sprite _whiteSprite;

    private static Sprite WhiteSprite
    {
        get
        {
            if (_whiteSprite == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.Apply();
                tex.hideFlags = HideFlags.HideAndDontSave;
                _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                _whiteSprite.hideFlags = HideFlags.HideAndDontSave;
            }
            return _whiteSprite;
        }
    }

    private void BuildUI()
    {
        if (_built) return;
        _built = true;

        var canvasGo = new GameObject("[InGame Dialogue]", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));

        _canvas = canvasGo.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = canvasSortingOrder;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var group = canvasGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        var font = ResolveFont();

        // ---- 对话框（图片底板）----
        _panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        var panelRt = (RectTransform)_panel.transform;
        panelRt.SetParent(canvasGo.transform, false);

        float halfW = panelWidth * 0.5f;
        panelRt.anchorMin = new Vector2(0.5f - halfW + panelOffsetX, panelBottom);
        panelRt.anchorMax = new Vector2(0.5f + halfW + panelOffsetX, panelBottom + panelHeight);
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;

        var panelImg = _panel.GetComponent<Image>();
        panelImg.sprite = ResolvePanelSprite();
        panelImg.color = Color.white;
        panelImg.raycastTarget = false;
        if (panelImg.sprite != null)
        {
            panelImg.type = (panelSliced && HasBorder(panelImg.sprite)) ? Image.Type.Sliced : Image.Type.Simple;
        }

        // ---- 名字 ----
        _nameText = CreateText(panelRt, "NameText", nameFontSize, nameColor, TextAlignmentOptions.TopLeft, font);
        _nameRt = (RectTransform)_nameText.transform;
        _nameRt.anchorMin = new Vector2(0f, 1f);
        _nameRt.anchorMax = new Vector2(0.5f, 1f);
        _nameRt.pivot = new Vector2(0f, 0f);

        // ---- 正文 ----
        _bodyText = CreateText(panelRt, "Body", bodyFontSize, bodyColor, TextAlignmentOptions.TopLeft, font);
        _bodyRt = (RectTransform)_bodyText.transform;
        _bodyRt.anchorMin = Vector2.zero;
        _bodyRt.anchorMax = Vector2.one;

        // ---- 继续提示 ----
        var hint = CreateText(panelRt, "Hint", 26f, new Color(0.2f, 0.15f, 0.1f, 0.8f), TextAlignmentOptions.BottomRight, font);
        _hintRt = (RectTransform)hint.transform;
        _hintRt.anchorMin = Vector2.zero;
        _hintRt.anchorMax = Vector2.one;
        hint.text = "▼";

        ApplyTextLayout();

        // ---- 头像：最后建，所以盖在对话框上面 ----
        var portraitGo = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
        portraitGo.transform.SetParent(canvasGo.transform, false);
        _portrait = portraitGo.GetComponent<RawImage>();
        LoadFaces();
        _portrait.texture = portraitTexture != null ? portraitTexture : GetFace(defaultFaceName);
        _portrait.color = new Color(1f, 1f, 1f, 0f);
        _portrait.raycastTarget = false;
        _portrait.gameObject.SetActive(false);
        ApplyPortraitRect();

        // ---- DialogueManager（复用现成的对话流程）----
        _manager = canvasGo.AddComponent<DialogueManager>();
        _manager.dialogueRoot = _panel;
        _manager.speakerNameText = _nameText;
        _manager.dialogueText = _bodyText;
        _manager.continueHint = hint.gameObject;
        _manager.dialogueCanvasGroup = group;
        _manager.dimBackgroundSprite = null;
        _manager.fadeDuration = 0.2f;
        _manager.useTypewriter = true;
        _manager.typewriterSpeed = 0.03f;
        _manager.enableLive2D = false;
        _manager.live2DActors.Clear();

        _panel.SetActive(false);
    }

    private static bool HasBorder(Sprite s)
    {
        var b = s.border;
        return b.x > 0f || b.y > 0f || b.z > 0f || b.w > 0f;
    }

    private Sprite ResolvePanelSprite()
    {
        if (panelSprite != null) return panelSprite;
        if (string.IsNullOrEmpty(panelSpriteResourcePath)) return WhiteSprite;

        var s = Resources.Load<Sprite>(panelSpriteResourcePath);
        if (s != null) return s;

        Debug.LogWarning($"[InGameDialogue] 没找到对话框底板 Resources/{panelSpriteResourcePath}，用纯色代替。");
        return WhiteSprite;
    }

    /// <summary>加载 hanatotyoutyo 并运行时生成 TMP 字体资源（整套对话统一用这一个）。</summary>
    private Font ResolveFont()
    {
        if (textFont != null) return textFont;
        if (string.IsNullOrEmpty(textFontResourcePath)) return null;

        var f = Resources.Load<Font>(textFontResourcePath);
        if (f == null) Debug.LogWarning($"[InGameDialogue] 没找到字体 Resources/{textFontResourcePath}");
        return f;
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, float size, Color color,
        TextAlignmentOptions align, Font font)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var text = go.AddComponent<TextMeshProUGUI>();
        var tmpFont = GetRuntimeFontAsset(font);
        if (tmpFont != null) text.font = tmpFont;
        else if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;

        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static TMP_FontAsset GetRuntimeFontAsset(Font font)
    {
        if (font == null) return null;
        if (_fontTried) return _runtimeFont;
        _fontTried = true;
        try
        {
            _runtimeFont = TMP_FontAsset.CreateFontAsset(font);
            if (_runtimeFont != null) _runtimeFont.name = font.name + " (Runtime)";
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[InGameDialogue] 运行时生成 TMP 字体失败: " + e.Message);
        }
        return _runtimeFont;
    }
}
