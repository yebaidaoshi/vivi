using System.Collections;
using System.Collections.Generic;
using Chronos;
using Enemy;
using Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// 游玩中按 ESC 打开的暂停菜单：还原原作 <b>UIMaster/Canvas/UIs/Menu/Menu1</b> 的布局与贴图
/// （Paper2 全屏纸 + Paper2_2 撕边 + 黑压暗条 + UIband 顶部横幅 + 左侧四项菜单）。
///
/// - 只在有 PlayerController 的场景里自动创建（运行时，不需要往场景里摆东西）；
/// - 打开时停 Time.timeScale + Chronos 时钟，并把玩家的 cutsceneMode 打开（不响应操作）；
/// - 继续 / 从检查点重新开始 / 设置 / 返回标题；
/// - 设置页：音量、全屏、分辨率（操作后立刻生效并记在 PlayerPrefs）。
///
/// 外观与文案都在 <c>Assets/Resources/UI/Pause/PauseMenuConfig.asset</c> 里调。
/// </summary>
[DisallowMultipleComponent]
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }

    public static bool IsOpen
    {
        get { return Instance != null && Instance._open; }
    }

    private static bool _checkpointAvailable;

    /// <summary>有检查点时才让"从检查点重新开始"可选（没有检查点显示成原作的灰色禁用态）。</summary>
    public static bool CheckpointAvailable
    {
        get { return _checkpointAvailable; }
        set
        {
            _checkpointAvailable = value;
            if (Instance != null) Instance.RefreshEntryState();
        }
    }

    private const string ConfigPath = "UI/Pause/PauseMenuConfig";
    private const string VolumeKey = "vivi.audio.master";
    private const string FullscreenKey = "vivi.display.fullscreen";
    private const string ResolutionKey = "vivi.display.resIndex";

    /// <summary>原作每个场景都有的 MENU VolumeProfile（压暗 + 去饱和），本工程复刻在 Resources/PostFX/MenuPostFX。</summary>
    private const string MenuPostFXPath = "PostFX/MenuPostFX";

    private static readonly Vector2Int[] ResolutionOptions =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080),
        new Vector2Int(2560, 1440),
        new Vector2Int(3840, 2160),
    };

    private class MenuEntry
    {
        public TextMeshProUGUI text;
        public Button button;
        public bool enabled = true;
    }

    private class SettingRow
    {
        public RectTransform root;
        public TextMeshProUGUI label;
        public TextMeshProUGUI value;
        public Slider slider;
        public int kind; // 0 音量滑块 / 1 全屏 / 2 分辨率 / 3 返回
    }

    private static TMP_FontAsset _cachedFont;
    private static bool _fontTried;

    private PauseMenuConfig _cfg;
    private PlayerController _player;
    private TMP_FontAsset _font;
    private Canvas _canvas;
    private CanvasGroup _group;
    private RectTransform _menuRoot;
    private RectTransform _menuBand;
    private RectTransform _settingsRoot;
    private PauseSettingsPanel _settingsPanel;
    private TextMeshProUGUI _resolutionInfoText;
    private TextMeshProUGUI _fullscreenInfoText;
    private Image _fadeImage;
    private AudioSource _sfx;
    private Volume _menuVolume;

    private readonly List<MenuEntry> _entries = new List<MenuEntry>();
    private readonly List<SettingRow> _settingsRows = new List<SettingRow>();
    private readonly List<Clock> _pausedClocks = new List<Clock>();
    private readonly List<EnemyController> _hiddenEnemyDebug = new List<EnemyController>();
    private readonly List<bool> _hiddenEnemyDebugStates = new List<bool>();
    private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();

    private int _selected;
    private int _settingsSelected;
    private int _resolutionIndex;
    private bool _open;
    private bool _busy;
    private bool _settingsOpen;
    private float _savedTimeScale = 1f;
    private bool _savedCutsceneMode;

    // ==================================================================
    //  自动创建 / 启动
    // ==================================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindObjectOfType<PauseMenu>() != null) return;
        if (FindObjectOfType<PlayerController>() == null) return;

        var go = new GameObject("[Pause Menu]");
        go.AddComponent<PauseMenu>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedVolumeOnBoot()
    {
        PauseSettingsPanel.ApplySavedAudio();
    }

    private void Awake()
    {
        Instance = this;

        _cfg = Resources.Load<PauseMenuConfig>(ConfigPath);
        if (_cfg == null)
        {
            Debug.LogWarning("[PauseMenu] 没找到 Resources/UI/Pause/PauseMenuConfig.asset，改用默认配置。");
            _cfg = ScriptableObject.CreateInstance<PauseMenuConfig>();
        }

        _player = FindObjectOfType<PlayerController>();
        _font = ResolveRuntimeFont(_cfg.ResolveFont);
        _resolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt(ResolutionKey, CurrentResolutionIndex()), 0, ResolutionOptions.Length - 1);

        EnsureEventSystem();
        BuildCanvas();
        BuildMenu();
        BuildSettings();
        BuildFade();

        _canvas.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;

        var go = new GameObject("[Pause Menu EventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
        go.transform.SetParent(null, false);
    }

    // ==================================================================
    //  每帧输入
    // ==================================================================

    private void Update()
    {
        if (_busy) return;

        if (!_open)
        {
            if (Input.GetKeyDown(KeyCode.Escape) && CanPause()) Open();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (_settingsOpen)
            {
                if (_settingsPanel != null && _settingsPanel.IsKeyConfigOpen) _settingsPanel.CloseKeyConfig();
                else CloseSettings();
            }
            else
            {
                Close();
            }
            return;
        }

        if (_settingsOpen) TickSettings();
        else TickMenu();
    }

    private bool CanPause()
    {
        if (_player == null) _player = FindObjectOfType<PlayerController>();
        if (_player == null) return false;
        if (_player.cutsceneMode) return false;
        // 开场 / 对话场景（CgDialogueScene 自己会用 ESC 跳过）不弹暂停
        if (FindObjectOfType<CgDialogueScene>() != null) return false;
        return true;
    }

    private void TickMenu()
    {
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
        {
            MoveSelection(-1);
        }
        else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
        {
            MoveSelection(1);
        }
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
        {
            Activate(_selected);
        }
    }

    private void TickSettings()
    {
        if (_settingsPanel != null) _settingsPanel.Tick();
    }

    // ==================================================================
    //  开 / 关
    // ==================================================================

    public void Open()
    {
        if (_open || _busy) return;

        _open = true;
        _settingsOpen = false;
        if (_settingsPanel != null) _settingsPanel.Close();
        _canvas.gameObject.SetActive(true);
        _group.alpha = 0f;
        _group.blocksRaycasts = true;
        _group.interactable = true;

        _selected = FirstEnabledIndex();
        for (int i = 0; i < _entries.Count; i++) ApplyEntryColor(i);

        ApplyPauseState(true);
        PlaySfx(_cfg.ClickClip);
        StartCoroutine(FadeCanvas(0f, 1f, 0.12f));
    }

    public void Close()
    {
        if (!_open || _busy) return;
        StartCoroutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        _busy = true;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        yield return FadeCanvas(_group.alpha, 0f, 0.1f);

        _canvas.gameObject.SetActive(false);
        _open = false;
        _settingsOpen = false;
        if (_settingsPanel != null) _settingsPanel.Close();
        _busy = false;

        ApplyPauseState(false);
        PlaySfx(_cfg.HoverClip);
    }

    private void ApplyPauseState(bool paused)
    {
        SetMenuPostFX(paused);

        if (paused)
        {
            _savedTimeScale = Time.timeScale > 0.0001f ? Time.timeScale : 1f;
            Time.timeScale = 0f;

            if (_player == null) _player = FindObjectOfType<PlayerController>();
            if (_player != null)
            {
                _savedCutsceneMode = _player.cutsceneMode;
                _player.cutsceneMode = true;
            }

            _pausedClocks.Clear();
            Timekeeper timekeeper = FindObjectOfType<Timekeeper>();
            if (timekeeper != null)
            {
                foreach (GlobalClock clock in timekeeper.clocks)
                {
                    if (clock == null || clock.paused) continue;
                    clock.paused = true;
                    _pausedClocks.Add(clock);
                }
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // 左上角的敌人调试行是 IMGUI，层级压不住，暂停时先临时关掉
            _hiddenEnemyDebug.Clear();
            _hiddenEnemyDebugStates.Clear();
            EnemyController[] enemies = FindObjectsOfType<EnemyController>();
            for (int i = 0; i < enemies.Length; i++)
            {
                _hiddenEnemyDebug.Add(enemies[i]);
                _hiddenEnemyDebugStates.Add(enemies[i].DebugOverlay);
                enemies[i].DebugOverlay = false;
            }

            // 暂停时把其它 Canvas（HUD / 立绘 / 字幕）临时关掉，只留游戏世界从纸面下透出来
            _hiddenCanvases.Clear();
            Canvas[] canvases = FindObjectsOfType<Canvas>();
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas other = canvases[i];
                if (other == null || other == _canvas || !other.enabled) continue;
                other.enabled = false;
                _hiddenCanvases.Add(other);
            }
        }
        else
        {
            Time.timeScale = _savedTimeScale > 0.0001f ? _savedTimeScale : 1f;

            if (_player != null) _player.cutsceneMode = _savedCutsceneMode;

            for (int i = 0; i < _pausedClocks.Count; i++)
            {
                if (_pausedClocks[i] != null) _pausedClocks[i].paused = false;
            }
            _pausedClocks.Clear();

            for (int i = 0; i < _hiddenEnemyDebug.Count; i++)
            {
                if (_hiddenEnemyDebug[i] != null) _hiddenEnemyDebug[i].DebugOverlay = _hiddenEnemyDebugStates[i];
            }
            _hiddenEnemyDebug.Clear();
            _hiddenEnemyDebugStates.Clear();

            for (int i = 0; i < _hiddenCanvases.Count; i++)
            {
                if (_hiddenCanvases[i] != null) _hiddenCanvases[i].enabled = true;
            }
            _hiddenCanvases.Clear();
        }
    }

    // ==================================================================
    //  原作 MENU 后处理（开菜单时压暗 + 去饱和）
    // ==================================================================

    /// <summary>
    /// 原作每个场景都挂了一个 MENU profile：开菜单时 ColorAdjustments
    /// postExposure -0.15 / contrast 55 / saturation -100（背景整套变暗去色）。
    /// 第一次开菜单时才创建 Volume，免得 GamePostFX 把「场景里已经有 Volume」当真而不再加游玩调色。
    /// </summary>
    private void SetMenuPostFX(bool on)
    {
        if (on)
        {
            if (_menuVolume == null) _menuVolume = CreateMenuVolume();
            if (_menuVolume != null) _menuVolume.weight = 1f;
        }
        else if (_menuVolume != null)
        {
            _menuVolume.weight = 0f;
        }
    }

    private Volume CreateMenuVolume()
    {
        VolumeProfile profile = Resources.Load<VolumeProfile>(MenuPostFXPath);
        if (profile == null)
        {
            Debug.LogWarning("[PauseMenu] 没找到 Resources/" + MenuPostFXPath + "，改用代码内置的 MENU 参数。");
            profile = BuildFallbackMenuProfile();
        }
        if (profile == null) return null;

        var go = new GameObject("[Menu Volume]");
        go.layer = 0; // 主相机的 Volume Layer Mask = Default
        go.transform.SetParent(transform, false);

        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;   // 高于 GamePostFX 的 0：ColorAdjustments 用这份，Bloom/暗角落回游玩那套
        volume.blendDistance = 0f;
        volume.weight = 0f;       // 关着的时候完全不参与混合
        volume.sharedProfile = profile;
        return volume;
    }

    /// <summary>原作 MENU profile 的 ColorAdjustments 三个值（备用，缺资产时用）。</summary>
    private static VolumeProfile BuildFallbackMenuProfile()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "MenuPostFX (Runtime)";

        var color = profile.Add<ColorAdjustments>();
        color.active = true;
        color.postExposure.Override(-0.15f);
        color.contrast.Override(55f);
        color.saturation.Override(-100f);

        return profile;
    }

    // ==================================================================
    //  菜单项
    // ==================================================================

    private void RefreshEntryState()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            MenuEntry entry = _entries[i];
            entry.enabled = i != 1 || _checkpointAvailable; // 第 1 项 = 从检查点重新开始
            if (entry.button != null) entry.button.interactable = entry.enabled;
            ApplyEntryColor(i);
        }

        if (_open && _entries.Count > 0 && !_entries[_selected].enabled)
        {
            _selected = FirstEnabledIndex();
            ApplyEntryColor(_selected);
        }
    }

    private void ApplyEntryColor(int index)
    {
        if (index < 0 || index >= _entries.Count) return;

        MenuEntry entry = _entries[index];
        Color color;
        if (!entry.enabled) color = _cfg.disabledColor;
        else if (_open && index == _selected) color = _cfg.selectedColor;
        else color = _cfg.normalColor;

        entry.text.color = color;
    }

    private int FirstEnabledIndex()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].enabled) return i;
        }
        return 0;
    }

    private void MoveSelection(int delta)
    {
        if (_entries.Count == 0) return;

        for (int step = 1; step <= _entries.Count; step++)
        {
            int index = ((_selected + delta * step) % _entries.Count + _entries.Count) % _entries.Count;
            if (_entries[index].enabled)
            {
                Select(index);
                return;
            }
        }
    }

    private void Select(int index)
    {
        if (index < 0 || index >= _entries.Count) return;
        if (!_entries[index].enabled) return;
        if (index == _selected) return;

        int old = _selected;
        _selected = index;
        ApplyEntryColor(old);
        ApplyEntryColor(index);
        PlaySfx(_cfg.HoverClip);
    }

    private void HoverEntry(int index)
    {
        if (!_open || _settingsOpen) return;
        Select(index);
    }

    private void Activate(int index)
    {
        if (!_open || _busy) return;
        if (index < 0 || index >= _entries.Count || !_entries[index].enabled) return;

        PlaySfx(_cfg.ClickClip);

        switch (index)
        {
            case 0: // 继续
                Close();
                break;
            case 1: // 从检查点重新开始
                RestartFromCheckpoint();
                break;
            case 2: // 设置
                OpenSettings();
                break;
            case 3: // 返回标题
                ReturnToTitle();
                break;
        }
    }

    private void RestartFromCheckpoint()
    {
        if (!_checkpointAvailable || _busy) return;
        StartCoroutine(RestartRoutine());
    }

    private IEnumerator RestartRoutine()
    {
        _busy = true;
        _group.blocksRaycasts = false;
        yield return FadeToBlack(0.35f);

        ApplyPauseState(false);
        _open = false;
        _busy = false;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
    }

    private void ReturnToTitle()
    {
        if (_busy) return;
        StartCoroutine(ReturnToTitleRoutine());
    }

    private IEnumerator ReturnToTitleRoutine()
    {
        _busy = true;
        _group.blocksRaycasts = false;
        yield return FadeToBlack(0.45f);

        ApplyPauseState(false);
        _open = false;
        _busy = false;

        string sceneName = string.IsNullOrEmpty(_cfg.titleSceneName) ? "MainMenu" : _cfg.titleSceneName;
        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
        else
        {
            Debug.LogError("[PauseMenu] 标题场景不在 Build Settings 里：" + sceneName);
        }
    }

    private IEnumerator FadeToBlack(float duration)
    {
        _fadeImage.gameObject.SetActive(true);
        _fadeImage.color = new Color(0f, 0f, 0f, 0f);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _fadeImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        _fadeImage.color = Color.black;
    }

    private IEnumerator FadeCanvas(float from, float to, float duration)
    {
        _group.alpha = from;
        if (duration <= 0f)
        {
            _group.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        _group.alpha = to;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (clip == null || _sfx == null) return;
        _sfx.PlayOneShot(clip);
    }

    // ==================================================================
    //  设置页
    // ==================================================================

    private void OpenSettings()
    {
        if (_settingsOpen) return;

        _settingsOpen = true;
        if (_settingsPanel != null) _settingsPanel.Open();
        PlaySfx(_cfg.ClickClip);
    }

    private void CloseSettings()
    {
        if (!_settingsOpen) return;

        _settingsOpen = false;
        if (_settingsPanel != null) _settingsPanel.Close();
        for (int i = 0; i < _entries.Count; i++) ApplyEntryColor(i);
        PlayerPrefs.Save();
        PlaySfx(_cfg.HoverClip);
    }

    private void MoveSettingSelection(int delta)
    {
        if (_settingsRows.Count == 0) return;

        int next = ((_settingsSelected + delta) % _settingsRows.Count + _settingsRows.Count) % _settingsRows.Count;
        if (next == _settingsSelected) return;

        _settingsSelected = next;
        RefreshSettings();
        PlaySfx(_cfg.HoverClip);
    }

    private void ActivateSettingRow(int index)
    {
        if (index < 0 || index >= _settingsRows.Count) return;

        switch (_settingsRows[index].kind)
        {
            case 1:
                ToggleFullscreen();
                break;
            case 2:
                ChangeResolution(1);
                break;
            case 3:
                CloseSettings();
                break;
        }
    }

    private void SetVolume(float value)
    {
        value = Mathf.Clamp01(value);
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);

        if (_settingsRows.Count > 0 && _settingsRows[0].slider != null)
            _settingsRows[0].slider.SetValueWithoutNotify(value);
    }

    private void ToggleFullscreen()
    {
        Screen.fullScreen = !Screen.fullScreen;
        PlayerPrefs.SetInt(FullscreenKey, Screen.fullScreen ? 1 : 0);
        PlayerPrefs.Save();
        RefreshSettings();
    }

    private void ChangeResolution(int delta)
    {
        _resolutionIndex = ((_resolutionIndex + delta) % ResolutionOptions.Length + ResolutionOptions.Length) % ResolutionOptions.Length;
        ApplyResolution();
    }

    private void ApplyResolution()
    {
        Vector2Int resolution = ResolutionOptions[Mathf.Clamp(_resolutionIndex, 0, ResolutionOptions.Length - 1)];
        Screen.SetResolution(resolution.x, resolution.y, Screen.fullScreen);
        PlayerPrefs.SetInt(ResolutionKey, _resolutionIndex);
        PlayerPrefs.Save();
        RefreshSettings();
    }

    private static int CurrentResolutionIndex()
    {
        for (int i = 0; i < ResolutionOptions.Length; i++)
        {
            if (ResolutionOptions[i].x == Screen.width && ResolutionOptions[i].y == Screen.height) return i;
        }
        return 2; // 1920x1080
    }

    private void RefreshSettings()
    {
        for (int i = 0; i < _settingsRows.Count; i++)
        {
            SettingRow row = _settingsRows[i];
            bool selected = i == _settingsSelected;
            Color color = selected ? _cfg.selectedColor : _cfg.settingsTextColor;

            if (row.label != null) row.label.color = color;
            if (row.value != null)
            {
                row.value.color = color;
                if (row.kind == 1) row.value.text = Screen.fullScreen ? "开" : "关";
                else if (row.kind == 2)
                {
                    Vector2Int resolution = ResolutionOptions[Mathf.Clamp(_resolutionIndex, 0, ResolutionOptions.Length - 1)];
                    row.value.text = resolution.x + " x " + resolution.y;
                }
            }

            if (row.slider != null) row.slider.SetValueWithoutNotify(Mathf.Clamp01(AudioListener.volume));
        }

        if (_resolutionInfoText != null)
        {
            _resolutionInfoText.text = _cfg.resolutionLabel + "  " + Screen.width + " x " + Screen.height + "（固定）";
        }
        if (_fullscreenInfoText != null)
        {
            _fullscreenInfoText.text = _cfg.fullscreenLabel + "  " + (Screen.fullScreen ? "开" : "关") + "（固定）";
        }
    }

    // ==================================================================
    //  搭 UI
    // ==================================================================

    private void BuildCanvas()
    {
        var go = new GameObject("[Pause Menu Canvas]", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);

        _canvas = go.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 900;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(_cfg.referenceWidth, _cfg.referenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        _group = go.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = false;
        _group.blocksRaycasts = false;

        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _sfx.spatialBlend = 0f;
    }

    private void BuildMenu()
    {
        // 全屏压暗
        RectTransform dim = CreateRect(_canvas.transform, "Dim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        AddImage(dim, null, _cfg.dimColor, true);

        // 左侧菜单栏（原作 425x720，锚在左下角）
        _menuRoot = CreateRect(_canvas.transform, "Menu", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero,
            new Vector2(_cfg.columnWidth, _cfg.referenceHeight));

        // 1) Paper2 全屏粗纸
        RectTransform paper = CreateRect(_menuRoot, "PaperBG", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(_cfg.paperCenterX, 0f), new Vector2(_cfg.paperWidth, _cfg.paperHeight));
        AddImage(paper, _cfg.Paper2Sprite, _cfg.paperColor, false);

        // 2) Paper2_2 撕边（只有边缘不透明）
        RectTransform edge = CreateRect(_menuRoot, "PaperBG (1)", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(_cfg.paperWidth, _cfg.paperHeight));
        AddImage(edge, _cfg.PaperEdgeSprite, _cfg.paperEdgeColor, false);

        // 3) 左侧压暗块
        RectTransform leftPanel = CreateRect(_menuRoot, "Paper (1)", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero,
            new Vector2(_cfg.columnWidth, _cfg.leftPanelHeight));
        AddImage(leftPanel, null, _cfg.leftPanelColor, false);

        // 4) 点击区 + 文字
        RectTransform clickRoot = CreateRect(_menuRoot, "Menu1Buttons", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));
        RectTransform labelRoot = CreateRect(_menuRoot, "Menu1Label", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));

        for (int i = 0; i < 4; i++)
        {
            float y = _cfg.GetItemY(i);

            RectTransform click = CreateRect(clickRoot, "Item" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(_cfg.clickWidth, _cfg.clickHeight));
            Image hit = AddImage(click, null, new Color(0f, 0f, 0f, 0f), true);

            Button button = click.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            int index = i;
            button.onClick.AddListener(delegate { Activate(index); });
            AddHoverTrigger(click.gameObject, index);

            RectTransform textRect = CreateRect(labelRoot, "Text" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(_cfg.itemWidth, _cfg.itemHeight));
            TextMeshProUGUI text = AddText(textRect, _cfg.GetLabel(i), _cfg.GetItemFontSize(i), _cfg.normalColor, TextAlignmentOptions.Center);

            _entries.Add(new MenuEntry { text = text, button = button, enabled = true });
        }

        // 5) 顶部横幅（原作在文字之后画，盖在上面）
        RectTransform band = CreateRect(_menuRoot, "Band", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, _cfg.bandY), new Vector2(_cfg.paperWidth, _cfg.bandHeight));
        AddImage(band, _cfg.BandSprite, Color.white, false);
        _menuBand = band;

        RefreshEntryState();
    }

    private void BuildSettings()
    {
        _settingsPanel = gameObject.AddComponent<PauseSettingsPanel>();
        _settingsPanel.Build(_canvas.transform, _cfg, _font, _player, CloseSettings);
    }

    private SettingRow BuildSettingButton(string name, float y, string label, int kind)
    {
        RectTransform root = CreateRect(_settingsRoot, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, y), new Vector2(250f, 44f));
        Image hit = AddImage(root, null, new Color(0f, 0f, 0f, 0f), true);

        Button button = root.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = hit;
        int index = _settingsRows.Count;
        button.onClick.AddListener(delegate { SelectSettingRow(index); ActivateSettingRow(index); });

        var trigger = root.gameObject.AddComponent<EventTrigger>();
        var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        int hoverIndex = index;
        hover.callback.AddListener(delegate { SelectSettingRow(hoverIndex); });
        trigger.triggers.Add(hover);

        RectTransform labelRect = CreateRect(root, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        labelRect.offsetMin = new Vector2(8f, 0f);
        labelRect.offsetMax = new Vector2(-70f, 0f);
        TextMeshProUGUI labelText = AddText(labelRect, label, 28f, _cfg.settingsTextColor, TextAlignmentOptions.MidlineLeft);

        RectTransform valueRect = CreateRect(root, "Value", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        valueRect.offsetMin = new Vector2(150f, 0f);
        valueRect.offsetMax = new Vector2(-8f, 0f);
        TextMeshProUGUI valueText = AddText(valueRect, string.Empty, 28f, _cfg.settingsTextColor, TextAlignmentOptions.MidlineRight);

        // "返回"这种整行按钮：文字居中占满整行
        if (kind == 3)
        {
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            labelText.alignment = TextAlignmentOptions.Center;
            valueRect.gameObject.SetActive(false);
        }

        return new SettingRow { root = root, label = labelText, value = valueText, slider = null, kind = kind };
    }

    private void SelectSettingRow(int index)
    {
        if (index == _settingsSelected) return;
        _settingsSelected = index;
        RefreshSettings();
        PlaySfx(_cfg.HoverClip);
    }

    private Slider BuildSlider(RectTransform parent, float value, UnityEngine.Events.UnityAction<float> onChanged)
    {
        Slider slider = parent.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;

        RectTransform background = CreateRect(parent, "Background", new Vector2(0f, 0.25f), new Vector2(1f, 0.75f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        AddImage(background, null, new Color(0f, 0f, 0f, 0.55f), false);

        RectTransform fillArea = CreateRect(parent, "Fill Area", new Vector2(0f, 0.25f), new Vector2(1f, 0.75f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fillArea.offsetMin = new Vector2(5f, 0f);
        fillArea.offsetMax = new Vector2(-15f, 0f);

        RectTransform fill = CreateRect(fillArea, "Fill", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(10f, 0f));
        AddImage(fill, null, new Color(0.85f, 0.75f, 0.6f, 1f), false);

        RectTransform handleArea = CreateRect(parent, "Handle Slide Area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-20f, 0f));
        RectTransform handle = CreateRect(handleArea, "Handle", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(20f, 0f));
        Image handleImage = AddImage(handle, null, new Color(0.95f, 0.9f, 0.8f, 1f), true);

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(Mathf.Clamp01(value));
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    private void BuildFade()
    {
        RectTransform fade = CreateRect(_canvas.transform, "Fade", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        _fadeImage = AddImage(fade, null, Color.black, false);
        _fadeImage.gameObject.SetActive(false);
    }

    // ==================================================================
    //  小工具
    // ==================================================================

    private void AddHoverTrigger(GameObject go, int index)
    {
        var trigger = go.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(delegate { HoverEntry(index); });
        trigger.triggers.Add(entry);
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        return rect;
    }

    private static Image AddImage(RectTransform rect, Sprite sprite, Color color, bool raycastTarget)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycastTarget;
        image.type = Image.Type.Simple;
        return image;
    }

    private TextMeshProUGUI AddText(RectTransform rect, string content, float size, Color color, TextAlignmentOptions alignment)
    {
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) text.font = _font;
        else if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;

        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static TMP_FontAsset ResolveRuntimeFont(Font font)
    {
        if (font == null) return null;
        if (_fontTried) return _cachedFont;
        _fontTried = true;

        try
        {
            _cachedFont = TMP_FontAsset.CreateFontAsset(
                font,
                64,
                5,
                GlyphRenderMode.SDFAA,
                2048,
                2048,
                AtlasPopulationMode.Dynamic,
                true);

            if (_cachedFont != null)
            {
                _cachedFont.name = font.name + " (Pause Menu Runtime)";
                PrewarmFont(_cachedFont);
            }
            else
            {
                Debug.LogError("[PauseMenu] 动态 SDF 字体生成失败，检查字体导入设置是否勾了 Include Font Data");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[PauseMenu] 运行时生成 TMP 字体失败：" + e.Message);
        }

        return _cachedFont;
    }

    private static void PrewarmFont(TMP_FontAsset fontAsset)
    {
        const string characters = "继续从检查点重新开始设置返回标题音量全屏分辨率开关0123456789 x";
        string missing;
        if (!fontAsset.TryAddCharacters(characters, out missing) && !string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning("[PauseMenu] 字体缺少 " + missing.Length + " 个字符，可能显示为方块：" + missing);
        }
    }
}
