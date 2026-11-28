using System;
using System.Collections.Generic;
using System.Reflection;
using Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 暂停菜单的「设置」页：按原作 設定 画面复刻。
/// 羊皮纸竖条 + 竖着的 UIband 装饰条，内容为 SE / BGM / 语音音量滑条、分辨率、全屏、键位设置、返回。
/// 由 PauseMenu 创建，挂在同一个 PauseMenu 物体上。
/// </summary>
public class PauseSettingsPanel : MonoBehaviour
{
    private const string BarHandlePath = "UI/Pause/BarHandle";

    private const string SeKey = "vivi.audio.se";
    private const string BgmKey = "vivi.audio.bgm";
    private const string VoiceKey = "vivi.audio.voice";
    private const string ResKey = "vivi.display.resIndex";
    private const string FullKey = "vivi.display.fullscreen";

    private static readonly Vector2Int[] Resolutions =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080),
        new Vector2Int(2560, 1440),
        new Vector2Int(3840, 2160),
    };

    private class Row
    {
        public int kind; // 0 音量滑条 / 1 分辨率 / 2 全屏 / 3 键位设置 / 4 返回
        public int index;
        public TextMeshProUGUI label;
        public Slider slider;
    }

    private PauseMenuConfig _cfg;
    private TMP_FontAsset _font;
    private PlayerController _player;
    private Action _onBack;

    private RectTransform _root;
    private RectTransform _panel;
    private RectTransform _keyRoot;
    private readonly List<Row> _rows = new List<Row>();
    private readonly Slider[] _sliders = new Slider[3];

    private TextMeshProUGUI _resolutionValue;
    private TextMeshProUGUI _fullscreenLabel;
    private Image _checkImage;
    private TextMeshProUGUI _keyLabel;
    private TextMeshProUGUI _backLabel;
    private Sprite _barHandle;

    private int _selected;
    private int _resIndex;
    private bool _open;
    private bool _keyOpen;

    private static Sprite _boxSprite;
    private static Sprite _checkSprite;
    private static Sprite _arrowSprite;

    public bool IsKeyConfigOpen { get { return _keyOpen; } }
    public bool IsOpen { get { return _open; } }

    // ==================================================================
    //  创建
    // ==================================================================

    public void Build(Transform canvasParent, PauseMenuConfig cfg, TMP_FontAsset font, PlayerController player, Action onBack)
    {
        _cfg = cfg;
        _font = font;
        _player = player;
        _onBack = onBack;

        _root = CreateRect(canvasParent, "Settings", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        // 全屏压暗
        RectTransform dim = CreateRect(_root, "Dim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        AddImage(dim, _cfg.PaperPlainSprite, _cfg.settingsDimColor, true);

        // 羊皮纸竖条（原作 UI_Config，保持原色）
        _panel = CreateRect(_root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(75f, 0f), new Vector2(340f, 720f));
        AddImage(_panel, _cfg.SettingsPanelSprite, Color.white, false);

        // 竖着的 UIband 装饰条（原作是横条，旋转 90° 贴在羊皮纸右侧）
        RectTransform strip = CreateRect(_root, "BandStrip", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(275f, 0f), new Vector2(1280f, 66f));
        strip.localEulerAngles = new Vector3(0f, 0f, 90f);
        AddImage(strip, _cfg.BandSprite, Color.white, false);

        BuildMain();
        BuildKeyConfig();

        _resIndex = Mathf.Clamp(PlayerPrefs.GetInt(ResKey, CurrentResolutionIndex()), 0, Resolutions.Length - 1);
        UpdateResolutionText();
        UpdateFullscreenVisual();

        _root.gameObject.SetActive(false);
    }

    private void BuildMain()
    {
        // 标题
        RectTransform title = CreateRect(_panel, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 275f), new Vector2(300f, 60f));
        AddText(title, _cfg.settingsTitle, 40f, _cfg.settingsTextColor, TextAlignmentOptions.Center);

        // SE / BGM / 语音 音量
        string[] labels = { "SE音量", "BGM音量", "语音音量" };
        for (int i = 0; i < 3; i++)
        {
            float labelY = 166f - 75f * i;
            float sliderY = 125f - 75f * i;

            RectTransform labelRect = CreateRect(_panel, "VolumeLabel" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, labelY), new Vector2(300f, 36f));
            TextMeshProUGUI label = AddText(labelRect, labels[i], 28f, _cfg.settingsTextColor, TextAlignmentOptions.Center);

            Slider slider = BuildVolumeSlider(sliderY, i);
            Row row = new Row { kind = 0, index = i, label = label, slider = slider };
            _rows.Add(row);
            _sliders[i] = slider;
        }

        // 分辨率
        RectTransform resLabelRect = CreateRect(_panel, "ResolutionLabel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -59f), new Vector2(300f, 36f));
        TextMeshProUGUI resLabel = AddText(resLabelRect, _cfg.resolutionLabel, 28f, _cfg.settingsTextColor, TextAlignmentOptions.Center);

        RectTransform dropdown = CreateRect(_panel, "ResolutionDropdown", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(170f, 27f));
        AddImage(dropdown, BoxSprite, Color.white, true).type = Image.Type.Sliced;

        RectTransform resValueRect = CreateRect(dropdown, "Value", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        resValueRect.offsetMin = new Vector2(10f, 0f);
        resValueRect.offsetMax = new Vector2(-28f, 0f);
        _resolutionValue = AddText(resValueRect, string.Empty, 20f, _cfg.settingsTextColor, TextAlignmentOptions.MidlineLeft);

        RectTransform arrow = CreateRect(dropdown, "Arrow", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-8f, 0f), new Vector2(14f, 9f));
        AddImage(arrow, ArrowSprite, _cfg.settingsTextColor, false);

        Button dropdownButton = dropdown.gameObject.AddComponent<Button>();
        dropdownButton.transition = Selectable.Transition.None;
        dropdownButton.targetGraphic = dropdown.GetComponent<Image>();
        int dropdownIndex = _rows.Count;
        dropdownButton.onClick.AddListener(delegate { SelectRow(dropdownIndex); ActivateRow(dropdownIndex); });
        AddHoverTrigger(dropdown.gameObject, dropdownIndex);

        _rows.Add(new Row { kind = 1, index = 0, label = resLabel, slider = null });

        // 全屏
        RectTransform fsRow = CreateRect(_panel, "FullscreenRow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -147f), new Vector2(320f, 46f));
        Image fsRowImage = AddImage(fsRow, null, new Color(0f, 0f, 0f, 0f), true);
        Button fsButton = fsRow.gameObject.AddComponent<Button>();
        fsButton.transition = Selectable.Transition.None;
        fsButton.targetGraphic = fsRowImage;
        int fsIndex = _rows.Count;
        fsButton.onClick.AddListener(delegate { SelectRow(fsIndex); ActivateRow(fsIndex); });
        AddHoverTrigger(fsRow.gameObject, fsIndex);

        RectTransform checkbox = CreateRect(fsRow, "CheckBox", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-110f, 0f), new Vector2(26f, 26f));
        AddImage(checkbox, BoxSprite, Color.white, false).type = Image.Type.Sliced;
        RectTransform checkRect = CreateRect(checkbox, "Check", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(18f, 18f));
        _checkImage = AddImage(checkRect, CheckSprite, _cfg.settingsTextColor, false);

        RectTransform fsLabelRect = CreateRect(fsRow, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        _fullscreenLabel = AddText(fsLabelRect, _cfg.fullscreenLabel, 28f, _cfg.settingsTextColor, TextAlignmentOptions.Center);

        _rows.Add(new Row { kind = 2, index = 0, label = _fullscreenLabel, slider = null });

        // 键位设置
        RectTransform keyRow = CreateRect(_panel, "KeyConfigRow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -193f), new Vector2(320f, 54f));
        Image keyRowImage = AddImage(keyRow, null, new Color(0f, 0f, 0f, 0f), true);
        Button keyButton = keyRow.gameObject.AddComponent<Button>();
        keyButton.transition = Selectable.Transition.None;
        keyButton.targetGraphic = keyRowImage;
        int keyIndex = _rows.Count;
        keyButton.onClick.AddListener(delegate { SelectRow(keyIndex); ActivateRow(keyIndex); });
        AddHoverTrigger(keyRow.gameObject, keyIndex);
        RectTransform keyLabelRect = CreateRect(keyRow, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        _keyLabel = AddText(keyLabelRect, "键位设置", 40f, _cfg.settingsTextColor, TextAlignmentOptions.Center);
        _rows.Add(new Row { kind = 3, index = 0, label = _keyLabel, slider = null });

        // 返回
        RectTransform backRow = CreateRect(_panel, "BackRow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -270f), new Vector2(320f, 54f));
        Image backRowImage = AddImage(backRow, null, new Color(0f, 0f, 0f, 0f), true);
        Button backButton = backRow.gameObject.AddComponent<Button>();
        backButton.transition = Selectable.Transition.None;
        backButton.targetGraphic = backRowImage;
        int backIndex = _rows.Count;
        backButton.onClick.AddListener(delegate { SelectRow(backIndex); ActivateRow(backIndex); });
        AddHoverTrigger(backRow.gameObject, backIndex);
        RectTransform backLabelRect = CreateRect(backRow, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        _backLabel = AddText(backLabelRect, _cfg.backLabel, 34f, _cfg.settingsTextColor, TextAlignmentOptions.Center);
        _rows.Add(new Row { kind = 4, index = 0, label = _backLabel, slider = null });

        RefreshColors();
    }

    private Slider BuildVolumeSlider(float y, int index)
    {
        RectTransform root = CreateRect(_panel, "VolumeSlider" + index, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(330f, 26f));

        // 滑条底：原作直接拿 UIband 当滑条外观
        Image track = AddImage(root, _cfg.BandSprite, Color.white, true);
        track.raycastTarget = true;

        RectTransform background = CreateRect(root, "Background", new Vector2(0f, 0.3f), new Vector2(1f, 0.7f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(-10f, 0f));
        AddImage(background, null, new Color(0.02f, 0.02f, 0.02f, 1f), false);

        RectTransform fillArea = CreateRect(root, "Fill Area", new Vector2(0f, 0.3f), new Vector2(1f, 0.7f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(-10f, 0f));
        fillArea.offsetMin = new Vector2(7f, 0f);
        fillArea.offsetMax = new Vector2(-7f, 0f);

        RectTransform fill = CreateRect(fillArea, "Fill", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(10f, 0f));
        AddImage(fill, null, new Color(0.96f, 0.94f, 0.9f, 1f), false);

        RectTransform handleArea = CreateRect(root, "Handle Slide Area", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-30f, 40f));

        RectTransform handle = CreateRect(handleArea, "Handle", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(36f, 40f));
        Image handleImage = AddImage(handle, BarHandleSprite, Color.white, false);
        handleImage.preserveAspect = true;

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;

        float value = GetCategoryVolume(index);
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(delegate (float v) { SetCategoryVolume(index, v); });

        int rowIndex = _rows.Count;
        AddHoverTrigger(root.gameObject, rowIndex);
        return slider;
    }

    private void BuildKeyConfig()
    {
        _keyRoot = CreateRect(_root, "KeyConfig", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        RectTransform dim = CreateRect(_keyRoot, "Dim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        AddImage(dim, null, new Color(0f, 0f, 0f, 0.45f), true);

        RectTransform panel = CreateRect(_keyRoot, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(75f, 0f), new Vector2(340f, 720f));
        AddImage(panel, _cfg.SettingsPanelSprite, Color.white, false);

        RectTransform title = CreateRect(panel, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 275f), new Vector2(300f, 60f));
        AddText(title, "键位设置", 40f, _cfg.settingsTextColor, TextAlignmentOptions.Center);

        string[] lines = BuildKeyLines();
        for (int i = 0; i < lines.Length; i++)
        {
            RectTransform lineRect = CreateRect(panel, "KeyLine" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 190f - 46f * i), new Vector2(320f, 38f));
            AddText(lineRect, lines[i], 24f, _cfg.settingsTextColor, TextAlignmentOptions.Center);
        }

        RectTransform backRow = CreateRect(panel, "BackRow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -290f), new Vector2(320f, 54f));
        Image backRowImage = AddImage(backRow, null, new Color(0f, 0f, 0f, 0f), true);
        Button backButton = backRow.gameObject.AddComponent<Button>();
        backButton.transition = Selectable.Transition.None;
        backButton.targetGraphic = backRowImage;
        backButton.onClick.AddListener(CloseKeyConfig);
        RectTransform backLabelRect = CreateRect(backRow, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        AddText(backLabelRect, _cfg.backLabel, 34f, _cfg.settingsTextColor, TextAlignmentOptions.Center);

        _keyRoot.gameObject.SetActive(false);
    }

    private string[] BuildKeyLines()
    {
        PlayerInputReader input = _player != null ? _player.GetComponent<PlayerInputReader>() : null;

        return new[]
        {
            "移动：" + Key(input, "left") + " / " + Key(input, "right"),
            "跳跃 / 闪避：" + Key(input, "jump"),
            "近战：" + Key(input, "slashKey") + "（鼠标左键）",
            "开火：" + Key(input, "keyFire") + "（鼠标左键）",
            "瞄准：" + Key(input, "keyAds") + "（鼠标右键）",
            "换弹：" + Key(input, "reload"),
            "技能蓄力：" + Key(input, "skill"),
            "狂暴：" + Key(input, "berserk"),
            "道具：" + Key(input, "items"),
            "菜单：" + Key(input, "menu"),
        };
    }

    private static string Key(PlayerInputReader input, string fieldName)
    {
        if (input == null) return "?";
        FieldInfo field = typeof(PlayerInputReader).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) return "?";
        object value = field.GetValue(input);
        return value == null ? "?" : value.ToString();
    }

    // ==================================================================
    //  开 / 关 / 输入
    // ==================================================================

    public void Open()
    {
        _open = true;
        _keyOpen = false;
        _root.gameObject.SetActive(true);
        _keyRoot.gameObject.SetActive(false);
        _selected = 0;
        RefreshColors();
    }

    public void Close()
    {
        _open = false;
        _keyOpen = false;
        _root.gameObject.SetActive(false);
    }

    public void Back()
    {
        if (_keyOpen)
        {
            CloseKeyConfig();
            return;
        }
        if (_onBack != null) _onBack();
    }

    public void CloseKeyConfig()
    {
        _keyOpen = false;
        _keyRoot.gameObject.SetActive(false);
        RefreshColors();
    }

    public void Tick()
    {
        if (!_open) return;
        if (_keyOpen) return;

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
            ActivateRow(_selected);
        }
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
        {
            AdjustRow(_selected, -1);
        }
        else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
        {
            AdjustRow(_selected, 1);
        }
    }

    private void MoveSelection(int delta)
    {
        if (_rows.Count == 0) return;
        _selected = ((_selected + delta) % _rows.Count + _rows.Count) % _rows.Count;
        RefreshColors();
    }

    private void AdjustRow(int index, int delta)
    {
        if (index < 0 || index >= _rows.Count) return;
        Row row = _rows[index];
        if (row.kind == 0 && row.slider != null)
        {
            row.slider.value = Mathf.Clamp01(row.slider.value + delta * 0.1f);
        }
        else if (row.kind == 1)
        {
            CycleResolution(delta);
        }
    }

    private void ActivateRow(int index)
    {
        if (index < 0 || index >= _rows.Count) return;
        Row row = _rows[index];
        switch (row.kind)
        {
            case 1:
                CycleResolution(1);
                break;
            case 2:
                ToggleFullscreen();
                break;
            case 3:
                _keyOpen = true;
                _keyRoot.gameObject.SetActive(true);
                break;
            case 4:
                Back();
                break;
        }
    }

    private void SelectRow(int index)
    {
        if (index < 0 || index >= _rows.Count) return;
        if (_selected == index) return;
        _selected = index;
        RefreshColors();
    }

    private void AddHoverTrigger(GameObject go, int index)
    {
        EventTrigger trigger = go.GetComponent<EventTrigger>();
        if (trigger == null) trigger = go.AddComponent<EventTrigger>();
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        int rowIndex = index;
        entry.callback.AddListener(delegate { SelectRow(rowIndex); });
        trigger.triggers.Add(entry);
    }

    private void RefreshColors()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            Row row = _rows[i];
            Color color = i == _selected ? _cfg.selectedColor : _cfg.settingsTextColor;
            if (row.label != null) row.label.color = color;
            if (row.kind == 1 && _resolutionValue != null) _resolutionValue.color = color;
        }
    }

    // ==================================================================
    //  音量 / 分辨率 / 全屏
    // ==================================================================

    public static void ApplySavedAudio()
    {
        AudioListener.volume = Mathf.Clamp01(GetCategoryVolume(0) * GetCategoryVolume(1) * GetCategoryVolume(2));
    }

    public static float GetCategoryVolume(int index)
    {
        string key = index == 0 ? SeKey : (index == 1 ? BgmKey : VoiceKey);
        return Mathf.Clamp01(PlayerPrefs.GetFloat(key, 1f));
    }

    private void SetCategoryVolume(int index, float value)
    {
        string key = index == 0 ? SeKey : (index == 1 ? BgmKey : VoiceKey);
        PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
        ApplySavedAudio();
    }

    private static int CurrentResolutionIndex()
    {
        for (int i = 0; i < Resolutions.Length; i++)
        {
            if (Resolutions[i].x == Screen.width && Resolutions[i].y == Screen.height) return i;
        }
        return 2;
    }

    private void UpdateResolutionText()
    {
        if (_resolutionValue == null) return;
        Vector2Int r = Resolutions[Mathf.Clamp(_resIndex, 0, Resolutions.Length - 1)];
        _resolutionValue.text = r.x + " x " + r.y;
    }

    private void CycleResolution(int delta)
    {
        _resIndex = ((_resIndex + delta) % Resolutions.Length + Resolutions.Length) % Resolutions.Length;
        Vector2Int r = Resolutions[_resIndex];
        PlayerPrefs.SetInt(ResKey, _resIndex);
        PlayerPrefs.Save();
        Screen.SetResolution(r.x, r.y, Screen.fullScreen);
        UpdateResolutionText();
        RefreshColors();
    }

    private void ToggleFullscreen()
    {
        Screen.fullScreen = !Screen.fullScreen;
        PlayerPrefs.SetInt(FullKey, Screen.fullScreen ? 1 : 0);
        PlayerPrefs.Save();
        UpdateFullscreenVisual();
    }

    private void UpdateFullscreenVisual()
    {
        if (_checkImage != null) _checkImage.enabled = Screen.fullScreen;
    }

    // ==================================================================
    //  工具
    // ==================================================================

    private Sprite BarHandleSprite
    {
        get
        {
            if (_barHandle == null) _barHandle = Resources.Load<Sprite>(BarHandlePath);
            return _barHandle;
        }
    }

    private TextMeshProUGUI AddText(RectTransform rect, string content, float size, Color color, TextAlignmentOptions alignment)
    {
        if (rect == null)
        {
            Debug.LogError("[PauseSettingsPanel] AddText rect is null: " + content);
            return null;
        }

        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (text == null)
        {
            Debug.LogError("[PauseSettingsPanel] AddComponent<TextMeshProUGUI> failed: " + content);
            return null;
        }

        if (_font != null)
        {
            try
            {
                text.font = _font;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PauseSettingsPanel] assign font failed: " + e.Message);
            }
        }

        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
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
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycastTarget;
        image.type = Image.Type.Simple;
        return image;
    }

    private static Sprite BoxSprite
    {
        get
        {
            if (_boxSprite == null) _boxSprite = MakeRoundedBoxSprite();
            return _boxSprite;
        }
    }

    private static Sprite CheckSprite
    {
        get
        {
            if (_checkSprite == null) _checkSprite = MakeCheckSprite();
            return _checkSprite;
        }
    }

    private static Sprite ArrowSprite
    {
        get
        {
            if (_arrowSprite == null) _arrowSprite = MakeArrowSprite();
            return _arrowSprite;
        }
    }

    private static Sprite MakeRoundedBoxSprite()
    {
        const int size = 32;
        const int radius = 7;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = 0f;
                float dy = 0f;
                if (x < radius) dx = radius - x - 0.5f;
                else if (x > size - radius - 1) dx = x - (size - radius - 1) + 0.5f;
                if (y < radius) dy = radius - y - 0.5f;
                else if (y > size - radius - 1) dy = y - (size - radius - 1) + 0.5f;
                bool inside = dx * dx + dy * dy <= (radius - 0.5f) * (radius - 0.5f);
                pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(8, 8, 8, 8));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static Sprite MakeCheckSprite()
    {
        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 0);
        for (int i = 0; i < 10; i++)
        {
            int x1 = 6 + i;
            int y1 = 14 + (i / 3);
            int x2 = 14 + i;
            int y2 = 22 - (i * 2 / 3);
            SetPixel(pixels, size, x1, y1);
            SetPixel(pixels, size, x1 + 1, y1);
            SetPixel(pixels, size, x2, y2);
            SetPixel(pixels, size, x2, y2 + 1);
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static Sprite MakeArrowSprite()
    {
        const int w = 20;
        const int h = 12;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 0);
        for (int y = 0; y < h; y++)
        {
            int start = (w - (int)((float)(h - y) / h * w)) / 2;
            int end = w - start;
            for (int x = start; x < end; x++) SetPixel(pixels, w, x, y);
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static void SetPixel(Color32[] pixels, int size, int x, int y)
    {
        if (x < 0 || y < 0 || x >= size || y >= size) return;
        pixels[y * size + x] = new Color32(255, 255, 255, 255);
    }
}
